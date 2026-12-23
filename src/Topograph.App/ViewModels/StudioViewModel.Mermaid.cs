using Topograph.Core;

namespace Topograph.App.ViewModels;

public interface IMermaidCanvasBridge
{
    Task<string> ExportSvgAsync();
    Task<byte[]> ExportPngBytesAsync(double scale);
}

public sealed partial class StudioViewModel
{
    private IMermaidCanvasBridge? _mermaidBridge;
    private bool _mermaidSessionTextVisible = true;
    private bool _mermaidSessionInspectorVisible;

    public void AttachMermaidBridge(IMermaidCanvasBridge? bridge)
    {
        _mermaidBridge = bridge;
    }

    public void CreateBlankMermaidDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "flowchart";
        LoadFreshContent(
            MermaidSupport.BlankFlowchart,
            null,
            MermaidSupport.BlankFlowchart,
            dirty: false,
            preferredMode: DiagramDocumentMode.Mermaid);
        if (!_isTextVisible && !_isDiagramVisible)
        {
            _isDiagramVisible = true;
            OnPropertyChanged(nameof(IsDiagramVisible));
        }
        ShowTransientStatus("New blank Mermaid diagram (.mmd)");
    }

    public void ScheduleMermaidPreviewRefresh(int debounceMs = 140)
    {
        _webPreviewCts?.Cancel();
        _webPreviewCts = new CancellationTokenSource();
        var token = _webPreviewCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested || _documentMode != DiagramDocumentMode.Mermaid) return;
                var err = MermaidValidator.Validate(_sourceCode);
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (_documentMode != DiagramDocumentMode.Mermaid) return;
                    _syntaxError = err;
                    _isRendering = true;
                    _webPreviewRevision++;
                    OnPropertyChanged(nameof(SyntaxError));
                    OnPropertyChanged(nameof(IsRendering));
                    OnPropertyChanged(nameof(WebPreviewRevision));
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    public void HandleMermaidRendered(bool ok, int width, int height, int durationMs, string? error)
    {
        _isRendering = false;
        _renderDurationMs = durationMs;
        if (ok)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
            _engineErrorMessage = null;
            if (_syntaxError is null)
                OnPropertyChanged(nameof(SyntaxError));
        }
        else if (!string.IsNullOrWhiteSpace(error))
        {
            _syntaxError = new DiagramSyntaxError(_syntaxError?.Line ?? 1, error);
            OnPropertyChanged(nameof(SyntaxError));
        }
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(DiagramPixelWidth));
        OnPropertyChanged(nameof(DiagramPixelHeight));
        OnPropertyChanged(nameof(EngineErrorMessage));
    }
}
