using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class PgWorkbenchResultsControl : UserControl
{
    private StudioViewModel? _vm;
    private int _activeTab; // 0=Results, 1=Messages, 2=History
    private int? _lastErrorLine;

    public bool ShowDismissButton
    {
        get => DismissBtn.Visibility == Visibility.Visible;
        set => DismissBtn.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public PgWorkbenchResultsControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.PgQueryResult)
                or nameof(StudioViewModel.IsPgRunningQuery)
                or nameof(StudioViewModel.PgQueryHistory))
            {
                RunOnUi(RefreshUI);
            }
        };
        RefreshUI();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess()) action();
        else Dispatcher.BeginInvoke(action);
    }

    public void RefreshUI()
    {
        if (_vm is null) return;
        var res = _vm.PgQueryResult;

        if (_vm.IsPgRunningQuery)
        {
            StatusSummaryText.Text = "Running query…";
            StatusSummaryText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        else if (res is not null)
        {
            if (res.Succeeded)
            {
                StatusSummaryText.Text = $"OK • {res.RowCount} rows • {res.DurationMs} ms • DB: {res.Database}";
                StatusSummaryText.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            }
            else
            {
                StatusSummaryText.Text = $"ERROR • {res.DurationMs} ms • DB: {res.Database}";
                StatusSummaryText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
            }
        }
        else
        {
            StatusSummaryText.Text = "Ready — press Ctrl+Enter to run statement";
            StatusSummaryText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        }

        if (res is { Succeeded: false, ErrorMessage.Length: > 0 })
        {
            ErrorBanner.Visibility = Visibility.Visible;
            ErrorText.Text = res.ErrorMessage;
            _lastErrorLine = res.ErrorLine;
            JumpErrorLineBtn.Visibility = res.ErrorLine.HasValue ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            ErrorBanner.Visibility = Visibility.Collapsed;
            _lastErrorLine = null;
        }

        bool hasRows = res is { Columns.Count: > 0 };
        CopyCsvBtn.IsEnabled = hasRows;
        CopyJsonBtn.IsEnabled = hasRows;
        CopyMdBtn.IsEnabled = hasRows;
        ExportCsvBtn.IsEnabled = hasRows;

        TabResultsBtn.SetResourceReference(ForegroundProperty, _activeTab == 0 ? "AccentBrush" : "SecondaryTextBrush");
        TabMessagesBtn.SetResourceReference(ForegroundProperty, _activeTab == 1 ? "AccentBrush" : "SecondaryTextBrush");
        TabHistoryBtn.SetResourceReference(ForegroundProperty, _activeTab == 2 ? "AccentBrush" : "SecondaryTextBrush");

        ResultsGrid.Visibility = Visibility.Collapsed;
        MessagesBox.Visibility = Visibility.Collapsed;
        HistoryListBox.Visibility = Visibility.Collapsed;
        EmptyPlaceholderText.Visibility = Visibility.Collapsed;

        if (_activeTab == 0)
        {
            if (hasRows && res is not null)
            {
                var table = new DataTable();
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < res.Columns.Count; i++)
                {
                    var colName = string.IsNullOrEmpty(res.Columns[i]) ? $"col_{i + 1}" : res.Columns[i];
                    var unique = colName;
                    int suffix = 2;
                    while (!usedNames.Add(unique)) unique = $"{colName}_{suffix++}";
                    table.Columns.Add(unique, typeof(string));
                }
                foreach (var row in res.Rows)
                {
                    var dr = table.NewRow();
                    for (int i = 0; i < table.Columns.Count; i++)
                    {
                        var val = i < row.Count ? row[i] : string.Empty;
                        dr[i] = val == PgDockerRunner.NullSentinel ? "NULL" : val;
                    }
                    table.Rows.Add(dr);
                }
                ResultsGrid.ItemsSource = table.DefaultView;
                ResultsGrid.Visibility = Visibility.Visible;
            }
            else if (res is not null && res.Notices.Count > 0)
            {
                MessagesBox.Text = string.Join('\n', res.Notices);
                MessagesBox.Visibility = Visibility.Visible;
            }
            else
            {
                EmptyPlaceholderText.Text = res is null
                    ? "No query executed yet. Start local PostgreSQL Docker or import an EF Core snapshot."
                    : (res.Succeeded ? "Query succeeded (0 rows returned)." : "Query failed — check error banner above.");
                EmptyPlaceholderText.Visibility = Visibility.Visible;
            }
        }
        else if (_activeTab == 1)
        {
            var lines = new List<string>();
            if (res?.Notices is { Count: > 0 }) lines.AddRange(res.Notices);
            if (!string.IsNullOrEmpty(res?.ErrorMessage)) lines.Add(res.ErrorMessage);
            MessagesBox.Text = lines.Count == 0 ? "(No messages)" : string.Join('\n', lines);
            MessagesBox.Visibility = Visibility.Visible;
        }
        else
        {
            HistoryListBox.Items.Clear();
            foreach (var h in _vm.PgQueryHistory)
            {
                var status = h.Succeeded ? "OK" : "ERR";
                var preview = h.Sql.Replace('\n', ' ').Replace('\r', ' ');
                if (preview.Length > 100) preview = preview[..100] + "…";
                HistoryListBox.Items.Add(new ListBoxItem
                {
                    Content = $"[{h.Timestamp:HH:mm:ss}] {status} ({h.DurationMs} ms, {h.RowCount} rows) {h.Database}: {preview}",
                    Tag = h
                });
            }
            HistoryListBox.Visibility = Visibility.Visible;
        }
    }

    private void OnTabResultsClick(object sender, RoutedEventArgs e) { _activeTab = 0; RefreshUI(); }
    private void OnTabMessagesClick(object sender, RoutedEventArgs e) { _activeTab = 1; RefreshUI(); }
    private void OnTabHistoryClick(object sender, RoutedEventArgs e) { _activeTab = 2; RefreshUI(); }

    private void OnCopyCsvClick(object sender, RoutedEventArgs e) => _vm?.CopyPgResultAsCsv();
    private void OnCopyJsonClick(object sender, RoutedEventArgs e) => _vm?.CopyPgResultAsJSON();
    private void OnCopyMdClick(object sender, RoutedEventArgs e) => _vm?.CopyPgResultAsMarkdown();
    private void OnExportCsvClick(object sender, RoutedEventArgs e) => _vm?.ExportPgResultToFile(asJson: false);
    private void OnDismissClick(object sender, RoutedEventArgs e) => _vm?.DismissPgResultsDrawer();

    private void OnJumpErrorLineClick(object sender, RoutedEventArgs e)
    {
        if (_lastErrorLine is int line && _vm is not null)
            _vm.JumpToLine(line);
    }

    private void OnHistoryDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (HistoryListBox.SelectedItem is ListBoxItem { Tag: PgQueryHistoryItem item } && _vm is not null)
            _vm.InsertTextInEditor(item.Sql);
    }
}
