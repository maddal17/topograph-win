using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;
using Topograph.App.Theme;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class CodeEditorControl : UserControl
{
    private bool _isApplyingExternalUpdate;
    private string _lastDocumentIdentity = string.Empty;
    private DiagramDocumentMode _documentMode = DiagramDocumentMode.PlantUML;
    private StructuredDataFlavor _jsonDataFlavor = StructuredDataFlavor.Json;
    private PgDatabaseCatalog? _livePgCatalog;
    private Guid _lastInsertNonce;
    private StudioAppearanceTheme _theme = StudioAppearanceTheme.System;
    private bool _lastEffectiveDark = StudioAppearanceTheme.System.IsEffectivelyDark();
    private int? _errorLine;
    private CompletionWindow? _completionWindow;
    private readonly SyntaxColorizer _colorizer;
    private readonly ErrorLineBackgroundRenderer _errorRenderer;

    public event Action<string>? TextEdited;
    public event Action<int, int>? CursorPositionChanged;
    public event Action<int, int>? SelectionRangeChanged;
    public event Action? RunStatementShortcutRequested;
    public event Action? RunScriptShortcutRequested;

    public CodeEditorControl()
    {
        InitializeComponent();

        _colorizer = new SyntaxColorizer(() => _documentMode, () => _jsonDataFlavor, () => StudioThemePalette.For(_theme));
        _errorRenderer = new ErrorLineBackgroundRenderer(() => _errorLine);

        Editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_errorRenderer);

        Editor.Options.IndentationSize = 2;
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.HighlightCurrentLine = true;

        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.TextArea.SelectionChanged += OnSelectionChanged;
        Editor.TextArea.KeyDown += OnTextAreaKeyDown;
        Editor.TextArea.TextEntered += OnTextAreaTextEntered;

        ApplyTheme(_theme);
    }

    public void UpdateState(
        string text,
        string documentIdentity,
        DiagramDocumentMode mode,
        StudioAppearanceTheme theme,
        int? errorLine,
        StructuredDataFlavor jsonDataFlavor = StructuredDataFlavor.Json,
        PgDatabaseCatalog? livePgCatalog = null,
        string? insertText = null,
        Guid insertTextNonce = default)
    {
        bool switchedDoc = _lastDocumentIdentity != documentIdentity;
        bool switchedMode = _documentMode != mode;
        bool switchedFlavor = _jsonDataFlavor != jsonDataFlavor;
        bool switchedTheme = _theme != theme || _lastEffectiveDark != theme.IsEffectivelyDark();
        bool errorChanged = _errorLine != errorLine;

        _documentMode = mode;
        _jsonDataFlavor = jsonDataFlavor;
        _livePgCatalog = livePgCatalog;
        _errorLine = errorLine;

        if (switchedTheme)
        {
            _theme = theme;
            _lastEffectiveDark = theme.IsEffectivelyDark();
            ApplyTheme(theme);
        }

        if (switchedDoc)
        {
            _lastDocumentIdentity = documentIdentity;
            CloseCompletion();
            _isApplyingExternalUpdate = true;
            Editor.Document.Text = text ?? string.Empty;
            Editor.Document.UndoStack.ClearAll();
            Editor.CaretOffset = 0;
            Editor.ScrollToHome();
            _isApplyingExternalUpdate = false;
            Editor.TextArea.TextView.Redraw();
            NotifyCursor();
        }
        else if (!string.Equals(Editor.Text, text, StringComparison.Ordinal))
        {
            _isApplyingExternalUpdate = true;
            int oldOffset = Math.Clamp(Editor.CaretOffset, 0, (text ?? string.Empty).Length);
            Editor.Document.Text = text ?? string.Empty;
            Editor.CaretOffset = oldOffset;
            _isApplyingExternalUpdate = false;
            Editor.TextArea.TextView.Redraw();
        }
        else if (switchedMode || switchedFlavor || errorChanged)
        {
            Editor.TextArea.TextView.Redraw();
        }

        if (insertTextNonce != Guid.Empty && insertTextNonce != _lastInsertNonce)
        {
            _lastInsertNonce = insertTextNonce;
            if (!string.IsNullOrEmpty(insertText))
                InsertTextAtCursor(insertText);
        }
    }

    public void InsertTextAtCursor(string text)
    {
        if (Editor.Document is null) return;
        int start = Editor.SelectionStart;
        int length = Editor.SelectionLength;
        Editor.Document.Replace(start, length, text);
        Editor.Select(start + text.Length, 0);
        Editor.Focus();
    }

    public void ScrollToLine(int line)
    {
        if (Editor.Document is null || Editor.Document.LineCount == 0) return;
        int target = Math.Clamp(line, 1, Editor.Document.LineCount);
        var docLine = Editor.Document.GetLineByNumber(target);
        Editor.Select(docLine.Offset, 0);
        Editor.ScrollToLine(target);
        Editor.Focus();
    }

    public void CloseCompletion()
    {
        _completionWindow?.Close();
        _completionWindow = null;
    }

    public void RefreshTheme()
    {
        _lastEffectiveDark = _theme.IsEffectivelyDark();
        ApplyTheme(_theme);
    }

    private void ApplyTheme(StudioAppearanceTheme theme)
    {
        var p = StudioThemePalette.For(theme);
        Editor.Background = new SolidColorBrush(p.EditorBackground);
        Editor.Foreground = new SolidColorBrush(p.EditorForeground);
        Editor.LineNumbersForeground = new SolidColorBrush(p.EditorGutterText);
        Editor.TextArea.Caret.CaretBrush = new SolidColorBrush(p.EditorCaret);
        Editor.TextArea.SelectionBrush = new SolidColorBrush(Color.FromArgb(p.IsDark ? (byte)75 : (byte)55, p.Accent.R, p.Accent.G, p.Accent.B));
        Editor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(Color.FromArgb(p.IsDark ? (byte)24 : (byte)16, p.Accent.R, p.Accent.G, p.Accent.B));
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(new SolidColorBrush(Color.FromArgb(p.IsDark ? (byte)40 : (byte)28, p.Accent.R, p.Accent.G, p.Accent.B)), 1);
        Editor.TextArea.TextView.Redraw();
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_isApplyingExternalUpdate) return;
        TextEdited?.Invoke(Editor.Text);
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        NotifyCursor();
        SelectionRangeChanged?.Invoke(Editor.SelectionStart, Editor.SelectionLength);
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        SelectionRangeChanged?.Invoke(Editor.SelectionStart, Editor.SelectionLength);
    }

    private void NotifyCursor()
    {
        var loc = Editor.TextArea.Caret.Location;
        CursorPositionChanged?.Invoke(Math.Max(1, loc.Line), Math.Max(1, loc.Column));
    }

    private void OnTextAreaKeyDown(object sender, KeyEventArgs e)
    {
        if (_documentMode == DiagramDocumentMode.SqlDdl
            && e.Key is Key.Enter or Key.Return
            && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            e.Handled = true;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                RunScriptShortcutRequested?.Invoke();
            else
                RunStatementShortcutRequested?.Invoke();
            return;
        }
        if (_documentMode is not (DiagramDocumentMode.PlantUML or DiagramDocumentMode.SqlDdl)) return;
        if (e.Key == Key.Space && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            e.Handled = true;
            ShowCompletion(forceTrigger: true);
        }
    }

    private void OnTextAreaTextEntered(object sender, TextCompositionEventArgs e)
    {
        if (_documentMode is not (DiagramDocumentMode.PlantUML or DiagramDocumentMode.SqlDdl)) return;
        if (e.Text is "@" or "!" or " " or "." || char.IsLetterOrDigit(e.Text.FirstOrDefault()))
        {
            ShowCompletion(forceTrigger: false);
        }
    }

    private void ShowCompletion(bool forceTrigger)
    {
        var text = Editor.Text;
        int offset = Editor.CaretOffset;
        var (repStart, repLen, items) = _documentMode == DiagramDocumentMode.SqlDdl
            ? SqlDdlAutocompleteEngine.Complete(text, offset, forceTrigger, _livePgCatalog)
            : PlantUmlAutocompleteEngine.Complete(text, offset, forceTrigger);
        if (items.Count == 0)
        {
            CloseCompletion();
            return;
        }

        _completionWindow?.Close();
        _completionWindow = new CompletionWindow(Editor.TextArea)
        {
            StartOffset = repStart,
            EndOffset = repStart + repLen,
            Width = 340
        };
        var data = _completionWindow.CompletionList.CompletionData;
        foreach (var item in items)
        {
            data.Add(new PlantUmlCompletionData(item));
        }
        _completionWindow.Closed += (_, _) => _completionWindow = null;
        _completionWindow.Show();
    }

    private sealed class PlantUmlCompletionData(CompletionItem item) : ICompletionData
    {
        public ImageSource? Image => null;
        public string Text => item.InsertText;
        public object Content => $"{item.Label}   [{item.Category}]";
        public object Description => item.Detail;
        public double Priority => 0;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            textArea.Document.Replace(completionSegment, item.InsertText);
        }
    }

    private sealed class SyntaxColorizer(
        Func<DiagramDocumentMode> getMode,
        Func<StructuredDataFlavor> getJsonFlavor,
        Func<StudioThemePalette> getPalette)
        : DocumentColorizingTransformer
    {
        private string _cachedText = string.Empty;
        private DiagramDocumentMode _cachedMode;
        private StructuredDataFlavor _cachedFlavor;
        private List<HighlightToken> _cachedTokens = [];

        protected override void ColorizeLine(DocumentLine line)
        {
            var docText = CurrentContext.Document.Text;
            var mode = getMode();
            var flavor = getJsonFlavor();
            if (!string.Equals(docText, _cachedText, StringComparison.Ordinal) || _cachedMode != mode || _cachedFlavor != flavor)
            {
                _cachedText = docText;
                _cachedMode = mode;
                _cachedFlavor = flavor;
                _cachedTokens = mode switch
                {
                    DiagramDocumentMode.Bpmn or DiagramDocumentMode.Whiteboard => XmlSyntaxHighlighter.Tokenize(docText),
                    DiagramDocumentMode.SqlDdl => SqlDdlSyntaxHighlighter.Tokenize(docText),
                    DiagramDocumentMode.Markdown => MarkdownSyntaxHighlighter.Tokenize(docText),
                    DiagramDocumentMode.Swagger => JsonSyntaxHighlighter.Tokenize(docText),
                    DiagramDocumentMode.JsonData => StructuredDataSyntaxHighlighter.Tokenize(docText, flavor),
                    _ => PlantUmlSyntaxHighlighter.Tokenize(docText)
                };
            }

            if (_cachedTokens.Count == 0) return;
            int lineStart = line.Offset;
            int lineEnd = line.EndOffset;
            var palette = getPalette();

            foreach (var tok in _cachedTokens)
            {
                int tokStart = tok.Start;
                int tokEnd = tokStart + tok.Length;
                if (tokEnd <= lineStart || tokStart >= lineEnd) continue;

                int segStart = Math.Max(lineStart, tokStart);
                int segEnd = Math.Min(lineEnd, tokEnd);
                if (segEnd <= segStart) continue;

                var color = palette.TokenColorFor(tok.Kind);
                ChangeLinePart(segStart, segEnd, element =>
                {
                    element.TextRunProperties.SetForegroundBrush(new SolidColorBrush(color));
                });
            }
        }
    }

    private sealed class ErrorLineBackgroundRenderer(Func<int?> getErrorLine) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Background;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (getErrorLine() is not int errLine || textView.Document is null) return;
            if (errLine < 1 || errLine > textView.Document.LineCount) return;

            var docLine = textView.Document.GetLineByNumber(errLine);
            var rects = BackgroundGeometryBuilder.GetRectsForSegment(textView, docLine);
            var brush = new SolidColorBrush(Color.FromArgb(46, 245, 158, 11));
            brush.Freeze();
            foreach (var rect in rects)
            {
                drawingContext.DrawRectangle(brush, null, new Rect(0, rect.Top, textView.ActualWidth, rect.Height));
            }
        }
    }
}
