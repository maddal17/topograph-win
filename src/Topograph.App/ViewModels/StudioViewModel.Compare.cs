using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Microsoft.Win32;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public sealed partial class StudioViewModel
{
    private sealed record ComparePayloadEnvelope(
        [property: JsonPropertyName("format")] string Format,
        [property: JsonPropertyName("strategy")] string Strategy,
        [property: JsonPropertyName("baseLabel")] string BaseLabel,
        [property: JsonPropertyName("targetLabel")] string TargetLabel,
        [property: JsonPropertyName("baseSVG")] string? BaseSvg,
        [property: JsonPropertyName("targetSVG")] string? TargetSvg,
        [property: JsonPropertyName("mergedSVG")] string? MergedSvg,
        [property: JsonPropertyName("baseXML")] string? BaseXml,
        [property: JsonPropertyName("targetXML")] string? TargetXml,
        [property: JsonPropertyName("diffReport")] DiagramDiffReport DiffReport);

    private bool _isCompareModeActive;
    private bool _isCompareComputing;
    private CompareLens _compareLens = CompareLens.Diff;
    private CompareSideDescriptor? _compareBaseDescriptor;
    private CompareSideDescriptor? _compareTargetDescriptor;
    private string _compareBaseSource = string.Empty;
    private string _compareTargetSource = string.Empty;
    private string? _compareBaseFilePath;
    private string? _compareTargetFilePath;
    private DiagramDiffReport? _compareReport;
    private string? _compareGeneratedMigrationSql;
    private string _comparePayloadJson = string.Empty;
    private ulong _comparePayloadRevision;
    private Guid _compareSessionNonce = Guid.NewGuid();
    private double _compareOnionOpacity = 0.5;
    private double _compareContextOpacity = 0.36;
    private bool _compareAutoAlign = true;
    private bool _compareShowAdded = true;
    private bool _compareShowRemoved = true;
    private bool _compareShowModified = true;
    private bool _compareShowMoved = true;
    private bool _comparePreferUnifiedPlantUml = true;
    private bool _compareCanToggleUnifiedPlantUml;
    private double _compareLayoutDriftPx;
    private string? _compareErrorMessage;
    private string? _selectedDiffItemId;
    private string? _focusDiffItemId;
    private Guid _focusDiffItemNonce = Guid.NewGuid();
    private bool _isCompareBlinkingBase;

    private ulong _compareRevision;
    private CancellationTokenSource? _compareCts;
    private (bool Text, bool Diagram, bool Inspector)? _savedPaneVisibilityBeforeCompare;

    public event Action? OpenCompareSnapshotRequested;

    public bool IsCompareModeActive => _isCompareModeActive;
    public bool IsCompareComputing => _isCompareComputing;
    public CompareLens CompareLens
    {
        get => _compareLens;
        set => SetProperty(ref _compareLens, value);
    }
    public CompareSideDescriptor? CompareBaseDescriptor => _compareBaseDescriptor;
    public CompareSideDescriptor? CompareTargetDescriptor => _compareTargetDescriptor;
    public DiagramDiffReport? CompareReport => _compareReport;
    public string? CompareGeneratedMigrationSql => _compareGeneratedMigrationSql;
    public string ComparePayloadJson => _comparePayloadJson;
    public ulong ComparePayloadRevision => _comparePayloadRevision;
    public Guid CompareSessionNonce => _compareSessionNonce;
    public double CompareOnionOpacity
    {
        get => _compareOnionOpacity;
        set => SetProperty(ref _compareOnionOpacity, Math.Clamp(value, 0, 1));
    }
    public double CompareContextOpacity
    {
        get => _compareContextOpacity;
        set => SetProperty(ref _compareContextOpacity, Math.Clamp(value, 0.1, 0.85));
    }
    public bool CompareAutoAlign
    {
        get => _compareAutoAlign;
        set => SetProperty(ref _compareAutoAlign, value);
    }
    public bool CompareShowAdded
    {
        get => _compareShowAdded;
        set => SetProperty(ref _compareShowAdded, value);
    }
    public bool CompareShowRemoved
    {
        get => _compareShowRemoved;
        set => SetProperty(ref _compareShowRemoved, value);
    }
    public bool CompareShowModified
    {
        get => _compareShowModified;
        set => SetProperty(ref _compareShowModified, value);
    }
    public bool CompareShowMoved
    {
        get => _compareShowMoved;
        set => SetProperty(ref _compareShowMoved, value);
    }
    public bool ComparePreferUnifiedPlantUml => _comparePreferUnifiedPlantUml;
    public bool CompareCanToggleUnifiedPlantUml => _compareCanToggleUnifiedPlantUml;
    public double CompareLayoutDriftPx => _compareLayoutDriftPx;
    public string? CompareErrorMessage => _compareErrorMessage;
    public string? SelectedDiffItemId
    {
        get => _selectedDiffItemId;
        set => SetProperty(ref _selectedDiffItemId, value);
    }
    public string? FocusDiffItemId => _focusDiffItemId;
    public Guid FocusDiffItemNonce => _focusDiffItemNonce;
    public bool IsCompareBlinkingBase
    {
        get => _isCompareBlinkingBase;
        set => SetProperty(ref _isCompareBlinkingBase, value);
    }

    public bool CanCompareSavedOnDisk =>
        _hasActiveDocument && _documentMode.SupportsCompareMode() && (_currentFilePath is not null || (_currentSavedBaseline is not null && _isDirty));

    public IEnumerable<DiagramDiffItem> FilteredCompareDiffItems
    {
        get
        {
            if (_compareReport is null) return [];
            return _compareReport.Items.Where(item => item.Kind switch
            {
                DiagramDiffKind.Added => _compareShowAdded,
                DiagramDiffKind.Removed => _compareShowRemoved,
                DiagramDiffKind.Modified => _compareShowModified,
                DiagramDiffKind.Moved => _compareShowMoved,
                _ => true
            });
        }
    }

    public void OpenCompareFilePanel()
    {
        if (!_hasActiveDocument || !_documentMode.SupportsCompareMode())
        {
            ShowTransientStatus("Compare Mode is available for PlantUML, BPMN, SQL/DBML, OpenAPI, and JSON/YAML files", isWarning: true);
            return;
        }
        var filter = _documentMode switch
        {
            DiagramDocumentMode.Bpmn => "BPMN 2.0 Diagrams|*.bpmn;*.bpmn2;*.xml|All Files|*.*",
            DiagramDocumentMode.Mermaid => "Mermaid Diagrams|*.mmd;*.mermaid|All Files|*.*",
            DiagramDocumentMode.SqlDdl => "SQL / DBML Schemas|*.sql;*.dbml;*.ddl;*.psql|All Files|*.*",
            DiagramDocumentMode.Swagger => "OpenAPI / Swagger|*.json;*.yaml;*.yml|All Files|*.*",
            DiagramDocumentMode.JsonData => "JSON / YAML / HTTP|*.json;*.jsonc;*.jsonl;*.ndjson;*.yaml;*.yml;*.http;*.rest|All Files|*.*",
            _ => "PlantUML Diagrams|*.puml;*.plantuml;*.iuml;*.wsd;*.pu|All Files|*.*"
        };
        var dlg = new OpenFileDialog
        {
            Title = $"Compare Against {_documentMode.DisplayName()} File (Base)",
            Filter = filter,
            InitialDirectory = _currentFilePath is not null
                ? Path.GetDirectoryName(_currentFilePath)
                : (_workspaceFolderPath ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))
        };
        if (dlg.ShowDialog() == true)
        {
            StartCompareWithFile(dlg.FileName);
        }
    }

    public void StartCompareWithFile(string filePath)
    {
        if (!_hasActiveDocument || !_documentMode.SupportsCompareMode())
        {
            ShowTransientStatus("Compare Mode is available for PlantUML, BPMN, SQL/DBML, OpenAPI, and JSON/YAML files", isWarning: true);
            return;
        }
        var fullPath = Path.GetFullPath(filePath);
        var canonical = WorkspaceScanner.CanonicalPath(fullPath);

        string baseContent;
        if (_currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == canonical)
        {
            baseContent = _sourceCode;
        }
        else if (_unsavedBuffers.TryGetValue(canonical, out var buf))
        {
            baseContent = buf.Content;
        }
        else
        {
            try
            {
                baseContent = File.ReadAllText(fullPath, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                ErrorAlertRequested?.Invoke("Could Not Open Compare File", ex.Message);
                return;
            }
        }

        var detected = BpmnSupport.DetectMode(fullPath, baseContent);
        bool isCompatible = detected == _documentMode
            || (_documentMode == DiagramDocumentMode.JsonData && detected == DiagramDocumentMode.Swagger)
            || (_documentMode == DiagramDocumentMode.Swagger && detected == DiagramDocumentMode.JsonData);
        if (!isCompatible)
        {
            ErrorAlertRequested?.Invoke(
                "Incompatible Document Format",
                $"Cannot compare {Path.GetFileName(fullPath)} ({detected.DisplayName()}) with the active {_documentMode.DisplayName()} document.");
            return;
        }

        var suffix = _unsavedBuffers.ContainsKey(canonical) ? " (Unsaved)" : string.Empty;
        EnterCompareMode(
            new CompareSideDescriptor(CompareSourceKind.File, Path.GetFileName(fullPath) + suffix, fullPath, canonical),
            ActiveSideDescriptor(),
            baseContent,
            _sourceCode,
            fullPath,
            _currentFilePath);
    }

    public void StartCompareWithSavedOnDisk()
    {
        if (!_hasActiveDocument || !_documentMode.SupportsCompareMode())
        {
            ShowTransientStatus("Compare Mode is available for PlantUML, BPMN, SQL/DBML, OpenAPI, and JSON/YAML files", isWarning: true);
            return;
        }
        string diskContent;
        string label;
        if (_currentFilePath is not null)
        {
            try
            {
                diskContent = File.ReadAllText(_currentFilePath, Encoding.UTF8);
                label = $"{Path.GetFileName(_currentFilePath)} (Saved)";
            }
            catch (Exception ex)
            {
                if (_currentSavedBaseline is null)
                {
                    ErrorAlertRequested?.Invoke("Could Not Read Saved File", ex.Message);
                    return;
                }
                diskContent = _currentSavedBaseline;
                label = $"{Path.GetFileName(_currentFilePath)} (Baseline)";
            }
        }
        else if (_currentSavedBaseline is not null)
        {
            diskContent = _currentSavedBaseline;
            label = "Initial Baseline";
        }
        else
        {
            ShowTransientStatus("No saved version available to compare", isWarning: true);
            return;
        }

        EnterCompareMode(
            new CompareSideDescriptor(
                CompareSourceKind.SavedOnDisk,
                label,
                _currentFilePath,
                _currentFilePath is not null ? WorkspaceScanner.CanonicalPath(_currentFilePath) : null),
            ActiveSideDescriptor(),
            diskContent,
            _sourceCode,
            _currentFilePath,
            _currentFilePath);
    }

    public void OpenCompareSnapshotDialog()
    {
        if (!_hasActiveDocument || !_documentMode.SupportsCompareMode())
        {
            ShowTransientStatus("Compare Mode is available for PlantUML, BPMN, SQL/DBML, OpenAPI, and JSON/YAML files", isWarning: true);
            return;
        }
        OpenCompareSnapshotRequested?.Invoke();
    }

    public void StartCompareWithPastedSnapshot(string source, string label = "Pasted Snapshot")
    {
        var cleanLabel = string.IsNullOrWhiteSpace(label) ? "Pasted Snapshot" : label.Trim();
        if (!_documentMode.IsStructuredCompareMode())
        {
            var detected = BpmnSupport.DetectMode(null, source);
            if (detected != _documentMode)
            {
                ErrorAlertRequested?.Invoke("Incompatible Diagram Format", $"Pasted diagram looks like {detected.DisplayName()}, not {_documentMode.DisplayName()}.");
                return;
            }
        }

        EnterCompareMode(
            new CompareSideDescriptor(CompareSourceKind.PastedSnapshot, cleanLabel),
            ActiveSideDescriptor(),
            source,
            _sourceCode,
            _currentFilePath,
            _currentFilePath);
    }

    public void CaptureSnapshotAndCompare()
    {
        if (!_hasActiveDocument || !_documentMode.SupportsCompareMode())
        {
            ShowTransientStatus("Compare Mode is available for PlantUML, BPMN, SQL/DBML, OpenAPI, and JSON/YAML files", isWarning: true);
            return;
        }
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        EnterCompareMode(
            new CompareSideDescriptor(CompareSourceKind.CapturedSnapshot, $"Snapshot ({stamp})"),
            ActiveSideDescriptor(),
            _sourceCode,
            _sourceCode,
            _currentFilePath,
            _currentFilePath);
        ShowTransientStatus($"Captured current {_documentMode.DisplayName()} as Base \u2014 edit to see live diff");
    }

    public void SwapCompareSides()
    {
        if (!_isCompareModeActive) return;
        (_compareBaseDescriptor, _compareTargetDescriptor) = (_compareTargetDescriptor, _compareBaseDescriptor);
        (_compareBaseSource, _compareTargetSource) = (_compareTargetSource, _compareBaseSource);
        (_compareBaseFilePath, _compareTargetFilePath) = (_compareTargetFilePath, _compareBaseFilePath);
        OnPropertyChanged(nameof(CompareBaseDescriptor));
        OnPropertyChanged(nameof(CompareTargetDescriptor));
        RecomputeCompare(0);
        ShowTransientStatus("Swapped Base \u2194 Target");
    }

    public void ExitCompareMode()
    {
        if (!_isCompareModeActive) return;
        _compareCts?.Cancel();
        _isCompareModeActive = false;
        _isCompareComputing = false;
        _isCompareBlinkingBase = false;
        _compareErrorMessage = null;
        _compareReport = null;
        _compareGeneratedMigrationSql = null;
        _comparePayloadJson = string.Empty;
        _compareLayoutDriftPx = 0;
        _selectedDiffItemId = null;

        if (_savedPaneVisibilityBeforeCompare is { } saved)
        {
            _isTextVisible = saved.Text;
            _isDiagramVisible = saved.Diagram;
            _isInspectorVisible = saved.Inspector;
            _savedPaneVisibilityBeforeCompare = null;
            OnPropertyChanged(nameof(IsTextVisible));
            OnPropertyChanged(nameof(IsDiagramVisible));
            OnPropertyChanged(nameof(IsInspectorVisible));
        }

        OnPropertyChanged(nameof(IsCompareModeActive));
        OnPropertyChanged(nameof(IsCompareComputing));
        OnPropertyChanged(nameof(IsCompareBlinkingBase));
        OnPropertyChanged(nameof(CompareErrorMessage));
        OnPropertyChanged(nameof(CompareReport));
        OnPropertyChanged(nameof(CompareGeneratedMigrationSql));
        OnPropertyChanged(nameof(ComparePayloadJson));
        OnPropertyChanged(nameof(SelectedDiffItemId));
    }

    public void SelectDiffItem(string id)
    {
        _selectedDiffItemId = id;
        _focusDiffItemId = id;
        _focusDiffItemNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(SelectedDiffItemId));
        OnPropertyChanged(nameof(FocusDiffItemId));
        OnPropertyChanged(nameof(FocusDiffItemNonce));
    }

    public void StepDiffItem(int delta)
    {
        var items = FilteredCompareDiffItems.ToList();
        if (items.Count == 0) return;
        int nextIdx;
        if (_selectedDiffItemId is not null)
        {
            int cur = items.FindIndex(i => i.Id == _selectedDiffItemId);
            nextIdx = cur >= 0 ? (cur + delta + items.Count) % items.Count : (delta >= 0 ? 0 : items.Count - 1);
        }
        else
        {
            nextIdx = delta >= 0 ? 0 : items.Count - 1;
        }
        SelectDiffItem(items[nextIdx].Id);
    }

    public void JumpToDiffItemCode(DiagramDiffItem item)
    {
        var line = item.TargetLine ?? item.BaseLine;
        if (line is null) return;
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        JumpToLineRequested?.Invoke(line.Value);
    }

    public void HandleCompareReady(string? strategy, double driftPx)
    {
        _compareLayoutDriftPx = driftPx;
        OnPropertyChanged(nameof(CompareLayoutDriftPx));
    }

    public void HandleCompareError(string message)
    {
        _compareErrorMessage = message;
        OnPropertyChanged(nameof(CompareErrorMessage));
    }

    public void SetComparePreferUnifiedPlantUml(bool prefer)
    {
        if (_comparePreferUnifiedPlantUml == prefer) return;
        _comparePreferUnifiedPlantUml = prefer;
        OnPropertyChanged(nameof(ComparePreferUnifiedPlantUml));
        RecomputeCompare(0);
    }

    private void SyncActiveDocumentIntoCompareIfNeeded()
    {
        if (!_isCompareModeActive) return;
        if (_compareTargetDescriptor?.Kind == CompareSourceKind.ActiveDocument)
        {
            _compareTargetSource = _sourceCode;
            _compareTargetDescriptor = ActiveSideDescriptor();
            _compareTargetFilePath = _currentFilePath;
            OnPropertyChanged(nameof(CompareTargetDescriptor));
        }
        if (_compareBaseDescriptor?.Kind == CompareSourceKind.ActiveDocument)
        {
            _compareBaseSource = _sourceCode;
            _compareBaseDescriptor = ActiveSideDescriptor();
            _compareBaseFilePath = _currentFilePath;
            OnPropertyChanged(nameof(CompareBaseDescriptor));
        }
        RecomputeCompare(260);
    }

    private const string EmptyCompareBpmnXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                          xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                          id="Definitions_CompareEmpty"
                          targetNamespace="http://topograph.app/schema/bpmn">
          <bpmn:process id="Process_CompareEmpty" isExecutable="false" />
          <bpmndi:BPMNDiagram id="BPMNDiagram_CompareEmpty">
            <bpmndi:BPMNPlane id="BPMNPlane_CompareEmpty" bpmnElement="Process_CompareEmpty" />
          </bpmndi:BPMNDiagram>
        </bpmn:definitions>
        """;

    private const string EmptyComparePlantUmlSource = "@startuml\n@enduml";
    private const string EmptyComparePlaceholderSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"16\" height=\"16\" viewBox=\"0 0 16 16\"></svg>";

    private DiagramDocumentMode _compareDocumentMode = DiagramDocumentMode.PlantUML;

    public DiagramDocumentMode CompareDocumentMode => _compareDocumentMode;

    private void EnterCompareMode(
        CompareSideDescriptor baseDesc,
        CompareSideDescriptor targetDesc,
        string baseSrc,
        string targetSrc,
        string? basePath,
        string? targetPath,
        DiagramDocumentMode? explicitMode = null)
    {
        if (!_isCompareModeActive)
        {
            _savedPaneVisibilityBeforeCompare = (_isTextVisible, _isDiagramVisible, _isInspectorVisible);
            _compareSessionNonce = Guid.NewGuid();
        }
        if (_isBpmnSimulationActive)
        {
            _isBpmnSimulationActive = false;
            _bpmnSimulationToggleNonce = Guid.NewGuid();
            OnPropertyChanged(nameof(IsBpmnSimulationActive));
            OnPropertyChanged(nameof(BpmnSimulationToggleNonce));
        }

        _isDiagramVisible = true;
        _isInspectorVisible = true;
        _isCompareModeActive = true;
        _compareDocumentMode = explicitMode ?? _documentMode;
        _compareLens = CompareLens.Diff;
        _compareBaseDescriptor = baseDesc;
        _compareTargetDescriptor = targetDesc;
        _compareBaseSource = baseSrc;
        _compareTargetSource = targetSrc;
        _compareBaseFilePath = basePath;
        _compareTargetFilePath = targetPath;
        _selectedDiffItemId = null;
        _compareLayoutDriftPx = 0;

        OnPropertyChanged(nameof(IsDiagramVisible));
        OnPropertyChanged(nameof(IsInspectorVisible));
        OnPropertyChanged(nameof(IsCompareModeActive));
        OnPropertyChanged(nameof(CompareDocumentMode));
        OnPropertyChanged(nameof(CompareSessionNonce));
        OnPropertyChanged(nameof(CompareLens));
        OnPropertyChanged(nameof(CompareBaseDescriptor));
        OnPropertyChanged(nameof(CompareTargetDescriptor));
        OnPropertyChanged(nameof(SelectedDiffItemId));
        OnPropertyChanged(nameof(CompareLayoutDriftPx));

        RecomputeCompare(0);
    }

    private void RecomputeCompare(int debounceMs)
    {
        if (!_isCompareModeActive) return;
        _compareRevision++;
        var rev = _compareRevision;
        var mode = _compareDocumentMode;
        var rawBaseSrc = _compareBaseSource;
        var rawTargetSrc = _compareTargetSource;
        var basePath = _compareBaseFilePath;
        var targetPath = _compareTargetFilePath;
        var baseLabel = _compareBaseDescriptor?.Label ?? "Base";
        var targetLabel = _compareTargetDescriptor?.Label ?? "Target";
        bool preferUnified = _comparePreferUnifiedPlantUml;
        bool isDarkCanvas = _canvasBackdrop == CanvasBackdrop.Dark;

        _compareCts?.Cancel();
        _compareCts = new CancellationTokenSource();
        var token = _compareCts.Token;

        _isCompareComputing = true;
        _compareErrorMessage = null;
        OnPropertyChanged(nameof(IsCompareComputing));
        OnPropertyChanged(nameof(CompareErrorMessage));

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested) return;

                if (mode == DiagramDocumentMode.Mermaid)
                {
                    var report = MermaidDiffEngine.Diff(rawBaseSrc, rawTargetSrc);
                    if (token.IsCancellationRequested) return;
                    PublishStructuredCompareOnUi(rev, report, null);
                    return;
                }

                if (mode == DiagramDocumentMode.SqlDdl)
                {
                    var result = SqlSchemaDiffEngine.Diff(rawBaseSrc, rawTargetSrc);
                    if (token.IsCancellationRequested) return;
                    PublishStructuredCompareOnUi(rev, result.Report, result.MigrationSql);
                    return;
                }

                if (mode == DiagramDocumentMode.Swagger)
                {
                    var report = OpenApiDiffEngine.Diff(rawBaseSrc, rawTargetSrc);
                    if (token.IsCancellationRequested) return;
                    PublishStructuredCompareOnUi(rev, report, null);
                    return;
                }

                if (mode == DiagramDocumentMode.JsonData)
                {
                    var report = StructuredDataDiffEngine.Diff(rawBaseSrc, rawTargetSrc);
                    if (token.IsCancellationRequested) return;
                    PublishStructuredCompareOnUi(rev, report, null);
                    return;
                }

                if (mode == DiagramDocumentMode.Bpmn)
                {
                    var baseSrc = string.IsNullOrWhiteSpace(rawBaseSrc) ? EmptyCompareBpmnXml : rawBaseSrc;
                    var targetSrc = string.IsNullOrWhiteSpace(rawTargetSrc) ? EmptyCompareBpmnXml : rawTargetSrc;

                    if (BpmnXmlValidator.Validate(baseSrc) is { } bErr)
                    {
                        PublishCompareErrorOnUi(rev, $"Base BPMN XML error (Line {bErr.Line}): {bErr.Message}");
                        return;
                    }
                    if (BpmnXmlValidator.Validate(targetSrc) is { } tErr)
                    {
                        PublishCompareErrorOnUi(rev, $"Target BPMN XML error (Line {tErr.Line}): {tErr.Message}");
                        return;
                    }

                    var report = BpmnDiffEngine.Diff(baseSrc, targetSrc);
                    if (token.IsCancellationRequested) return;
                    var envelope = new ComparePayloadEnvelope(
                        "bpmn",
                        report.StrategyWire,
                        baseLabel,
                        targetLabel,
                        null, null, null,
                        baseSrc,
                        targetSrc,
                        report);
                    PublishCompareEnvelopeOnUi(rev, envelope, canToggleUnified: false);
                    return;
                }

                bool baseIsEmpty = string.IsNullOrWhiteSpace(rawBaseSrc);
                bool targetIsEmpty = string.IsNullOrWhiteSpace(rawTargetSrc);
                var pumlBaseSrc = baseIsEmpty ? EmptyComparePlantUmlSource : rawBaseSrc;
                var pumlTargetSrc = targetIsEmpty ? EmptyComparePlantUmlSource : rawTargetSrc;

                var mergeResult = PlantUmlDiffEngine.AnalyzeAndMerge(pumlBaseSrc, pumlTargetSrc, isDarkCanvas);
                if (token.IsCancellationRequested) return;

                var placeholderResult = new RenderResult(
                    Encoding.UTF8.GetBytes(EmptyComparePlaceholderSvg),
                    EmptyComparePlaceholderSvg,
                    16,
                    16,
                    null,
                    null,
                    0);
                var baseTask = baseIsEmpty
                    ? Task.FromResult(placeholderResult)
                    : _renderService.RenderSvgAsync(pumlBaseSrc, basePath, token);
                var targetTask = targetIsEmpty
                    ? Task.FromResult(placeholderResult)
                    : _renderService.RenderSvgAsync(pumlTargetSrc, targetPath, token);
                await Task.WhenAll(baseTask, targetTask);

                var baseRender = await baseTask;
                var targetRender = await targetTask;
                if (token.IsCancellationRequested) return;

                if (baseRender.SyntaxError is { } brErr)
                {
                    PublishCompareErrorOnUi(rev, $"Base PlantUML error (Line {brErr.Line}): {brErr.Message}");
                    return;
                }
                if (targetRender.SyntaxError is { } trErr)
                {
                    PublishCompareErrorOnUi(rev, $"Target PlantUML error (Line {trErr.Line}): {trErr.Message}");
                    return;
                }

                var finalReport = mergeResult.Report;
                string? mergedSvg = null;
                bool canToggle = false;

                if (!baseIsEmpty && !targetIsEmpty && mergeResult.CanUseUnifiedGraph && !string.IsNullOrEmpty(mergeResult.MergedSource))
                {
                    canToggle = true;
                    if (preferUnified)
                    {
                        var mergedRender = await _renderService.RenderSvgAsync(mergeResult.MergedSource, targetPath, token);
                        if (mergedRender.SyntaxError is null && !string.IsNullOrEmpty(mergedRender.SvgString))
                        {
                            mergedSvg = mergedRender.SvgString;
                            finalReport = finalReport.WithStrategy(CompareStrategy.PlantUmlUnifiedGraph);
                        }
                        else
                        {
                            canToggle = false;
                            finalReport = finalReport.WithStrategy(
                                CompareStrategy.PlantUmlSvgOverlay,
                                "Merged graph could not be rendered; using Aligned SVG Overlay.");
                        }
                    }
                    else
                    {
                        finalReport = finalReport.WithStrategy(CompareStrategy.PlantUmlSvgOverlay);
                    }
                }
                else
                {
                    finalReport = finalReport.WithStrategy(
                        CompareStrategy.PlantUmlSvgOverlay,
                        (baseIsEmpty || targetIsEmpty) ? "One side is empty \u2014 showing Aligned SVG Overlay." : mergeResult.FallbackReason);
                }

                if (token.IsCancellationRequested) return;
                var pumlEnvelope = new ComparePayloadEnvelope(
                    "plantUML",
                    finalReport.StrategyWire,
                    baseLabel,
                    targetLabel,
                    baseRender.SvgString,
                    targetRender.SvgString,
                    mergedSvg,
                    null, null,
                    finalReport);
                PublishCompareEnvelopeOnUi(rev, pumlEnvelope, canToggle);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                PublishCompareErrorOnUi(rev, ex.Message);
            }
        }, token);
    }

    private void PublishCompareErrorOnUi(ulong rev, string message)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (rev != _compareRevision) return;
            _isCompareComputing = false;
            _compareErrorMessage = message;
            OnPropertyChanged(nameof(IsCompareComputing));
            OnPropertyChanged(nameof(CompareErrorMessage));
        });
    }

    private void PublishStructuredCompareOnUi(ulong rev, DiagramDiffReport report, string? migrationSql)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (rev != _compareRevision) return;
            _compareReport = report;
            _compareGeneratedMigrationSql = migrationSql;
            _compareCanToggleUnifiedPlantUml = false;
            _comparePayloadJson = string.Empty;
            _isCompareComputing = false;
            OnPropertyChanged(nameof(CompareReport));
            OnPropertyChanged(nameof(CompareGeneratedMigrationSql));
            OnPropertyChanged(nameof(CompareCanToggleUnifiedPlantUml));
            OnPropertyChanged(nameof(ComparePayloadJson));
            OnPropertyChanged(nameof(IsCompareComputing));
        });
    }

    public void OpenCompareMigrationSql()
    {
        if (string.IsNullOrWhiteSpace(_compareGeneratedMigrationSql))
        {
            ShowTransientStatus("No migration SQL generated for this compare session", isWarning: true);
            return;
        }
        var sql = _compareGeneratedMigrationSql;
        ExitCompareMode();
        if (!ConfirmDiscardIfDirty()) return;
        _sqlDdlSyntax = SqlSchemaSyntax.Sql;
        _sqlDdlDialect = SqlDialect.PostgreSql;
        _suggestedUntitledStem = "migration";
        LoadFreshContent(sql, null, sql, dirty: true, preferredMode: DiagramDocumentMode.SqlDdl);
        _isTextVisible = true;
        OnPropertyChanged(nameof(IsTextVisible));
        ShowTransientStatus("Opened generated ALTER TABLE migration SQL");
    }

    private void PublishCompareEnvelopeOnUi(ulong rev, ComparePayloadEnvelope envelope, bool canToggleUnified)
    {
        var json = JsonSerializer.Serialize(envelope);
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (rev != _compareRevision) return;
            _compareReport = envelope.DiffReport;
            _compareGeneratedMigrationSql = null;
            _compareCanToggleUnifiedPlantUml = canToggleUnified;
            _comparePayloadJson = json;
            _comparePayloadRevision++;
            _isCompareComputing = false;
            OnPropertyChanged(nameof(CompareReport));
            OnPropertyChanged(nameof(CompareGeneratedMigrationSql));
            OnPropertyChanged(nameof(CompareCanToggleUnifiedPlantUml));
            OnPropertyChanged(nameof(ComparePayloadJson));
            OnPropertyChanged(nameof(ComparePayloadRevision));
            OnPropertyChanged(nameof(IsCompareComputing));
        });
    }

    private CompareSideDescriptor ActiveSideDescriptor()
    {
        var name = _currentFilePath is not null ? Path.GetFileName(_currentFilePath) : DefaultUntitledFilename;
        var label = _isDirty ? $"{name} (Active \u2022 Unsaved)" : $"{name} (Active)";
        return new CompareSideDescriptor(
            CompareSourceKind.ActiveDocument,
            label,
            _currentFilePath,
            _currentFilePath is not null ? WorkspaceScanner.CanonicalPath(_currentFilePath) : null);
    }
}
