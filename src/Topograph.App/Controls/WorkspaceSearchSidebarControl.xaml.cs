using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class WorkspaceSearchSidebarControl : UserControl
{
    private StudioViewModel? _vm;
    private readonly WorkspaceFileTypeFilter[] _filters = Enum.GetValues<WorkspaceFileTypeFilter>();
    private bool _isSyncing;

    public WorkspaceSearchSidebarControl()
    {
        InitializeComponent();
        foreach (var f in _filters)
            FileTypeCombo.Items.Add(f.ShortLabel());
        FileTypeCombo.SelectedIndex = 0;
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.FocusWorkspaceSearchRequested += () => RunOnUi(() =>
        {
            QueryBox.Focus();
            QueryBox.SelectAll();
        });
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.WorkspaceSearchResult)
                or nameof(StudioViewModel.IsSearchingWorkspace)
                or nameof(StudioViewModel.WorkspaceSearchQuery)
                or nameof(StudioViewModel.WorkspaceFolderPath))
            {
                RunOnUi(RefreshResults);
            }
        };
        RefreshResults();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess()) action();
        else Dispatcher.BeginInvoke(action);
    }

    private void RefreshResults()
    {
        if (_vm is null) return;
        _isSyncing = true;
        if (!string.Equals(QueryBox.Text, _vm.WorkspaceSearchQuery, StringComparison.Ordinal))
            QueryBox.Text = _vm.WorkspaceSearchQuery;
        _isSyncing = false;

        ResultsHost.Children.Clear();

        if (string.IsNullOrEmpty(_vm.WorkspaceFolderPath))
        {
            SummaryText.Text = "Open a folder to search across workspace files.";
            SummaryText.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            return;
        }
        if (string.IsNullOrEmpty(_vm.WorkspaceSearchQuery))
        {
            SummaryText.Text = "Type to search workspace files (Ctrl+Shift+F)";
            SummaryText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            return;
        }
        if (_vm.IsSearchingWorkspace)
        {
            SummaryText.Text = "Searching…";
            SummaryText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            return;
        }

        var res = _vm.WorkspaceSearchResult;
        if (!string.IsNullOrEmpty(res.RegexError))
        {
            SummaryText.Text = $"Regex error: {res.RegexError}";
            SummaryText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
            return;
        }

        var truncNote = res.IsTruncated ? "+" : string.Empty;
        SummaryText.Text = $"{res.TotalMatchCount}{truncNote} results in {res.Files.Count} files ({res.DurationMs} ms)";
        SummaryText.SetResourceReference(TextBlock.ForegroundProperty, res.TotalMatchCount > 0 ? "AccentNominalBrush" : "SecondaryTextBrush");

        foreach (var file in res.Files)
        {
            var headerPanel = new DockPanel { Margin = new Thickness(4, 6, 4, 2) };
            var badge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(5, 0, 5, 0),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
            var badgeText = new TextBlock
            {
                Text = file.Matches.Count.ToString(),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold
            };
            badgeText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            badge.Child = badgeText;
            DockPanel.SetDock(badge, Dock.Right);
            headerPanel.Children.Add(badge);

            var fileLabel = new TextBlock
            {
                Text = file.RelativePath,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            fileLabel.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            headerPanel.Children.Add(fileLabel);
            ResultsHost.Children.Add(headerPanel);

            foreach (var match in file.Matches)
            {
                var rowBtn = new Button
                {
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 3, 6, 3),
                    Margin = new Thickness(4, 0, 2, 1),
                    Cursor = Cursors.Hand,
                    ToolTip = $"{file.RelativePath}:{match.LineNumber}:{match.Column}"
                };
                rowBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");

                var tb = new TextBlock
                {
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 10.5,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var lineRun = new Run($"{match.LineNumber}: ") { FontWeight = FontWeights.SemiBold };
                lineRun.SetResourceReference(TextElement.ForegroundProperty, "TertiaryTextBrush");
                tb.Inlines.Add(lineRun);

                var snippet = match.LineText;
                int ms = Math.Clamp(match.MatchStartOffset, 0, snippet.Length);
                int ml = Math.Clamp(match.MatchLength, 0, snippet.Length - ms);
                if (ml > 0)
                {
                    if (ms > 0)
                    {
                        var before = new Run(snippet[..ms]);
                        before.SetResourceReference(TextElement.ForegroundProperty, "SecondaryTextBrush");
                        tb.Inlines.Add(before);
                    }
                    var hit = new Run(snippet.Substring(ms, ml)) { FontWeight = FontWeights.Bold };
                    hit.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                    tb.Inlines.Add(hit);
                    if (ms + ml < snippet.Length)
                    {
                        var after = new Run(snippet[(ms + ml)..]);
                        after.SetResourceReference(TextElement.ForegroundProperty, "SecondaryTextBrush");
                        tb.Inlines.Add(after);
                    }
                }
                else
                {
                    var plain = new Run(snippet);
                    plain.SetResourceReference(TextElement.ForegroundProperty, "SecondaryTextBrush");
                    tb.Inlines.Add(plain);
                }

                rowBtn.Content = tb;
                var capturedFile = file;
                var capturedMatch = match;
                rowBtn.Click += (_, _) => _vm.OpenWorkspaceSearchMatch(capturedFile, capturedMatch);
                ResultsHost.Children.Add(rowBtn);
            }
        }
    }

    private void OnQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isSyncing || _vm is null) return;
        _vm.WorkspaceSearchQuery = QueryBox.Text;
    }

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm is not null)
        {
            _ = _vm.RunWorkspaceSearchNowAsync();
        }
    }

    private void OnOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncing || _vm is null) return;
        _vm.WorkspaceSearchCaseSensitive = CaseToggle.IsChecked == true;
        _vm.WorkspaceSearchWholeWord = WholeWordToggle.IsChecked == true;
        _vm.WorkspaceSearchUseRegex = RegexToggle.IsChecked == true;
    }

    private void OnFileTypeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing || _vm is null) return;
        if (FileTypeCombo.SelectedIndex >= 0 && FileTypeCombo.SelectedIndex < _filters.Length)
            _vm.WorkspaceSearchFileTypeFilter = _filters[FileTypeCombo.SelectedIndex];
    }

    private void OnClearClick(object sender, RoutedEventArgs e) => _vm?.ClearWorkspaceSearch();
}
