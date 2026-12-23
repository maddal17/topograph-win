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
    private readonly FindMatchBackgroundRenderer _findRenderer;
    private readonly List<(int Start, int Length)> _findMatches = [];
    private int _activeFindMatchIndex = -1;

    public bool IsFindBarOpen => FindReplaceBar.Visibility == Visibility.Visible;
    public string FindQuery { get => FindQueryBox.Text; set { FindQueryBox.Text = value ?? string.Empty; RebuildFindMatches(selectNearest: true); } }
    public string ReplaceText { get => ReplaceTextBox.Text; set => ReplaceTextBox.Text = value ?? string.Empty; }
    public int FindMatchCount => _findMatches.Count;
    public bool FindCaseSensitive { get => FindCaseToggle.IsChecked == true; set { FindCaseToggle.IsChecked = value; RebuildFindMatches(selectNearest: true); } }
    public bool FindWholeWord { get => FindWordToggle.IsChecked == true; set { FindWordToggle.IsChecked = value; RebuildFindMatches(selectNearest: true); } }
    public bool FindUseRegex { get => FindRegexToggle.IsChecked == true; set { FindRegexToggle.IsChecked = value; RebuildFindMatches(selectNearest: true); } }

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
        _findRenderer = new FindMatchBackgroundRenderer(() => _findMatches, () => _activeFindMatchIndex);

        Editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_errorRenderer);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_findRenderer);

        Editor.Options.IndentationSize = 2;
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.HighlightCurrentLine = true;

        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.TextArea.SelectionChanged += OnSelectionChanged;
        Editor.TextArea.KeyDown += OnTextAreaKeyDown;
        Editor.TextArea.TextEntered += OnTextAreaTextEntered;

        // Remove AvalonEdit's built-in Ctrl+D (DeleteLine) so Topograph's Ctrl+D Duplicate Line works reliably
        RemoveBuiltInDeleteLineBinding();

        ApplyTheme(_theme);
    }

    private void RemoveBuiltInDeleteLineBinding()
    {
        var bindings = Editor.TextArea.DefaultInputHandler.Editing.InputBindings;
        var toRemove = bindings
            .OfType<KeyBinding>()
            .Where(kb => kb.Key == Key.D
                && kb.Modifiers == ModifierKeys.Control
                && kb.Command == ICSharpCode.AvalonEdit.AvalonEditCommands.DeleteLine)
            .ToList();
        foreach (var kb in toRemove)
        {
            bindings.Remove(kb);
        }
    }

    internal bool HasBuiltInCtrlDDeleteLineBinding()
    {
        foreach (var b in Editor.TextArea.DefaultInputHandler.Editing.InputBindings)
        {
            if (b is KeyBinding kb
                && kb.Key == Key.D
                && kb.Modifiers == ModifierKeys.Control
                && kb.Command == ICSharpCode.AvalonEdit.AvalonEditCommands.DeleteLine)
            {
                return true;
            }
        }
        return false;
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

    public void ApplyMarkdownFormat(MarkdownFormatAction action)
    {
        if (Editor.Document is null) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (Editor.Document is null) return;
            var res = MarkdownFormatter.ComputeEdit(action, Editor.Document.Text, Editor.SelectionStart, Editor.SelectionLength);
            Editor.Document.Replace(res.ReplacementStart, res.ReplacementLength, res.ReplacementText);
            Editor.Select(res.NewSelectionStart, res.NewSelectionLength);
            var loc = Editor.Document.GetLocation(Math.Clamp(res.NewSelectionStart, 0, Editor.Document.TextLength));
            Editor.ScrollToLine(loc.Line);
            Editor.Focus();
        });
    }

    public void ApplyEditorUtility(EditorTextUtilityAction action)
    {
        if (Editor.Document is null) return;
        var text = Editor.Document.Text;
        int selStart = Editor.SelectionStart;
        int selLen = Editor.SelectionLength;
        EditorTextEditResult? res = action switch
        {
            EditorTextUtilityAction.Indent => EditorTextUtilities.IndentSelection(text, selStart, selLen),
            EditorTextUtilityAction.Dedent => EditorTextUtilities.DedentSelection(text, selStart, selLen),
            EditorTextUtilityAction.ToggleComment => EditorTextUtilities.ToggleLineComment(text, selStart, selLen, _documentMode, _jsonDataFlavor),
            EditorTextUtilityAction.DuplicateLine => EditorTextUtilities.DuplicateLineOrSelection(text, selStart, selLen),
            EditorTextUtilityAction.MoveLineUp => EditorTextUtilities.MoveLines(text, selStart, selLen, EditorLineMoveDirection.Up),
            EditorTextUtilityAction.MoveLineDown => EditorTextUtilities.MoveLines(text, selStart, selLen, EditorLineMoveDirection.Down),
            _ => null
        };
        if (res is null) return;
        Editor.Document.Replace(res.ReplacementStart, res.ReplacementLength, res.ReplacementText);
        Editor.Select(Math.Clamp(res.NewSelectionStart, 0, Editor.Document.TextLength), Math.Clamp(res.NewSelectionLength, 0, Math.Max(0, Editor.Document.TextLength - Math.Clamp(res.NewSelectionStart, 0, Editor.Document.TextLength))));
        var loc = Editor.Document.GetLocation(Math.Clamp(res.NewSelectionStart, 0, Editor.Document.TextLength));
        Editor.ScrollToLine(loc.Line);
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

    public void Undo() => Editor.Undo();
    public void Redo() => Editor.Redo();
    public void Cut() => Editor.Cut();
    public void Copy() => Editor.Copy();
    public void Paste() => Editor.Paste();
    public void SelectAll() => Editor.SelectAll();

    public void OpenFind(bool showReplace = false)
    {
        FindReplaceBar.Visibility = Visibility.Visible;
        ReplaceRowPanel.Visibility = showReplace ? Visibility.Visible : Visibility.Collapsed;
        ToggleReplaceRowBtn.Content = showReplace ? "▴" : "▾";

        var sel = Editor.SelectedText;
        if (!string.IsNullOrEmpty(sel) && !sel.Contains('\n') && !sel.Contains('\r'))
            FindQueryBox.Text = sel;

        RebuildFindMatches(selectNearest: false);
        FindQueryBox.Focus();
        FindQueryBox.SelectAll();
    }

    public void CloseFind()
    {
        FindReplaceBar.Visibility = Visibility.Collapsed;
        ReplaceRowPanel.Visibility = Visibility.Collapsed;
        _findMatches.Clear();
        _activeFindMatchIndex = -1;
        FindMatchCountText.Text = string.Empty;
        Editor.TextArea.TextView.Redraw();
        Editor.Focus();
    }

    public void FindNext()
    {
        if (!IsFindBarOpen) { OpenFind(false); return; }
        if (_findMatches.Count == 0) RebuildFindMatches(selectNearest: false);
        if (_findMatches.Count == 0) return;
        _activeFindMatchIndex = (_activeFindMatchIndex + 1) % _findMatches.Count;
        SelectActiveFindMatch();
    }

    public void FindPrevious()
    {
        if (!IsFindBarOpen) { OpenFind(false); return; }
        if (_findMatches.Count == 0) RebuildFindMatches(selectNearest: false);
        if (_findMatches.Count == 0) return;
        _activeFindMatchIndex = _activeFindMatchIndex <= 0 ? _findMatches.Count - 1 : _activeFindMatchIndex - 1;
        SelectActiveFindMatch();
    }

    public void ReplaceCurrent()
    {
        if (_findMatches.Count == 0) return;
        if (_activeFindMatchIndex < 0 || _activeFindMatchIndex >= _findMatches.Count)
            _activeFindMatchIndex = 0;

        var (start, len) = _findMatches[_activeFindMatchIndex];
        var replacement = ReplaceTextBox.Text ?? string.Empty;
        if (FindUseRegex && BuildFindRegex() is { } rx)
        {
            var matched = Editor.Document.GetText(start, len);
            replacement = rx.Replace(matched, replacement, 1);
        }
        Editor.Document.Replace(start, len, replacement);
        RebuildFindMatches(selectNearest: false);
        if (_findMatches.Count > 0)
        {
            _activeFindMatchIndex = Math.Clamp(_activeFindMatchIndex, 0, _findMatches.Count - 1);
            SelectActiveFindMatch();
        }
    }

    public void ReplaceAll()
    {
        var rx = BuildFindRegex();
        if (rx is null) return;
        var text = Editor.Document.Text;
        var replacement = ReplaceTextBox.Text ?? string.Empty;
        var updated = FindUseRegex
            ? rx.Replace(text, replacement)
            : rx.Replace(text, _ => replacement);
        if (!string.Equals(text, updated, StringComparison.Ordinal))
        {
            Editor.Document.Replace(0, Editor.Document.TextLength, updated);
            RebuildFindMatches(selectNearest: false);
        }
    }

    private System.Text.RegularExpressions.Regex? BuildFindRegex()
    {
        var q = FindQueryBox.Text;
        if (string.IsNullOrEmpty(q)) return null;
        try
        {
            var basePat = FindUseRegex ? q : System.Text.RegularExpressions.Regex.Escape(q);
            var pat = FindWholeWord ? $@"\b(?:{basePat})\b" : basePat;
            var opts = FindCaseSensitive ? System.Text.RegularExpressions.RegexOptions.None : System.Text.RegularExpressions.RegexOptions.IgnoreCase;
            return new System.Text.RegularExpressions.Regex(pat, opts, TimeSpan.FromMilliseconds(250));
        }
        catch
        {
            return null;
        }
    }

    private void RebuildFindMatches(bool selectNearest)
    {
        _findMatches.Clear();
        _activeFindMatchIndex = -1;
        var q = FindQueryBox.Text;
        if (string.IsNullOrEmpty(q) || Editor.Document is null)
        {
            FindMatchCountText.Text = string.Empty;
            Editor.TextArea.TextView.Redraw();
            return;
        }

        var rx = BuildFindRegex();
        if (rx is null)
        {
            FindMatchCountText.Text = "Regex!";
            FindMatchCountText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
            Editor.TextArea.TextView.Redraw();
            return;
        }

        try
        {
            var text = Editor.Document.Text;
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(text))
            {
                if (!m.Success || m.Length <= 0) continue;
                _findMatches.Add((m.Index, m.Length));
                if (_findMatches.Count >= 5000) break;
            }
        }
        catch { }

        if (_findMatches.Count == 0)
        {
            FindMatchCountText.Text = "0 / 0";
            FindMatchCountText.SetResourceReference(TextBlock.ForegroundProperty, "AccentAmberBrush");
        }
        else
        {
            int caret = Editor.CaretOffset;
            _activeFindMatchIndex = _findMatches.FindIndex(m => m.Start >= caret);
            if (_activeFindMatchIndex < 0) _activeFindMatchIndex = 0;
            FindMatchCountText.Text = $"{_activeFindMatchIndex + 1} / {_findMatches.Count}";
            FindMatchCountText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            if (selectNearest) SelectActiveFindMatch();
        }
        Editor.TextArea.TextView.Redraw();
    }

    private void SelectActiveFindMatch()
    {
        if (_activeFindMatchIndex < 0 || _activeFindMatchIndex >= _findMatches.Count) return;
        var (start, len) = _findMatches[_activeFindMatchIndex];
        Editor.Select(start, len);
        var loc = Editor.Document.GetLocation(start);
        Editor.ScrollTo(loc.Line, loc.Column);
        FindMatchCountText.Text = $"{_activeFindMatchIndex + 1} / {_findMatches.Count}";
        Editor.TextArea.TextView.Redraw();
    }

    private void OnFindQueryChanged(object sender, TextChangedEventArgs e) => RebuildFindMatches(selectNearest: false);
    private void OnFindOptionChanged(object sender, RoutedEventArgs e) => RebuildFindMatches(selectNearest: false);
    private void OnFindNextClick(object sender, RoutedEventArgs e) => FindNext();
    private void OnFindPrevClick(object sender, RoutedEventArgs e) => FindPrevious();
    private void OnCloseFindClick(object sender, RoutedEventArgs e) => CloseFind();
    private void OnReplaceCurrentClick(object sender, RoutedEventArgs e) => ReplaceCurrent();
    private void OnReplaceAllClick(object sender, RoutedEventArgs e) => ReplaceAll();

    private void OnToggleReplaceRowClick(object sender, RoutedEventArgs e)
    {
        bool show = ReplaceRowPanel.Visibility != Visibility.Visible;
        ReplaceRowPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ToggleReplaceRowBtn.Content = show ? "▴" : "▾";
        if (show) ReplaceTextBox.Focus();
    }

    private void OnFindQueryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift) FindPrevious();
            else FindNext();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseFind();
        }
    }

    private void OnReplaceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ReplaceCurrent();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseFind();
        }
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
        if (IsFindBarOpen) RebuildFindMatches(selectNearest: false);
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
        var mods = Keyboard.Modifiers;
        var effectiveKey = e.Key == Key.System ? e.SystemKey : e.Key;

        // Alt+Up / Alt+Down move lines up/down
        if ((mods & ModifierKeys.Alt) == ModifierKeys.Alt && (mods & ModifierKeys.Control) == 0)
        {
            if (effectiveKey == Key.Up) { e.Handled = true; ApplyEditorUtility(EditorTextUtilityAction.MoveLineUp); return; }
            if (effectiveKey == Key.Down) { e.Handled = true; ApplyEditorUtility(EditorTextUtilityAction.MoveLineDown); return; }
        }

        // Multi-line Tab / Shift+Tab indent/dedent
        if (e.Key == Key.Tab && (mods & ModifierKeys.Control) == 0)
        {
            if ((mods & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                e.Handled = true;
                ApplyEditorUtility(EditorTextUtilityAction.Dedent);
                return;
            }
            if (Editor.SelectionLength > 0 && Editor.SelectedText.Contains('\n'))
            {
                e.Handled = true;
                ApplyEditorUtility(EditorTextUtilityAction.Indent);
                return;
            }
        }

        // Markdown smart list continuation
        if (_documentMode == DiagramDocumentMode.Markdown
            && e.Key is Key.Enter or Key.Return
            && mods == ModifierKeys.None
            && Editor.Document is not null)
        {
            var smart = EditorTextUtilities.MarkdownSmartNewline(Editor.Document.Text, Editor.SelectionStart, Editor.SelectionLength);
            if (smart is not null)
            {
                e.Handled = true;
                Editor.Document.Replace(smart.ReplacementStart, smart.ReplacementLength, smart.ReplacementText);
                Editor.Select(smart.NewSelectionStart, smart.NewSelectionLength);
                Editor.ScrollToLine(Editor.Document.GetLocation(Math.Clamp(smart.NewSelectionStart, 0, Editor.Document.TextLength)).Line);
                return;
            }
        }

        if (_documentMode == DiagramDocumentMode.SqlDdl
            && e.Key is Key.Enter or Key.Return
            && (mods & ModifierKeys.Control) == ModifierKeys.Control)
        {
            e.Handled = true;
            if ((mods & ModifierKeys.Shift) == ModifierKeys.Shift)
                RunScriptShortcutRequested?.Invoke();
            else
                RunStatementShortcutRequested?.Invoke();
            return;
        }
        if (_documentMode is not (DiagramDocumentMode.PlantUML or DiagramDocumentMode.SqlDdl)) return;
        if (e.Key == Key.Space && (mods & ModifierKeys.Control) == ModifierKeys.Control)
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
                    DiagramDocumentMode.Mermaid => MermaidSyntaxHighlighter.Tokenize(docText),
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

    private sealed class FindMatchBackgroundRenderer(
        Func<List<(int Start, int Length)>> getMatches,
        Func<int> getActiveIndex) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Selection;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            var matches = getMatches();
            if (matches.Count == 0 || textView.Document is null) return;
            int active = getActiveIndex();
            var docLen = textView.Document.TextLength;

            var passiveBrush = new SolidColorBrush(Color.FromArgb(65, 250, 204, 21));
            var activeBrush = new SolidColorBrush(Color.FromArgb(125, 249, 115, 22));
            passiveBrush.Freeze();
            activeBrush.Freeze();

            for (int i = 0; i < matches.Count; i++)
            {
                var (start, len) = matches[i];
                if (start < 0 || start + len > docLen || len <= 0) continue;
                var seg = new TextSegment { StartOffset = start, Length = len };
                var rects = BackgroundGeometryBuilder.GetRectsForSegment(textView, seg);
                var brush = i == active ? activeBrush : passiveBrush;
                foreach (var r in rects)
                    drawingContext.DrawRectangle(brush, null, r);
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
