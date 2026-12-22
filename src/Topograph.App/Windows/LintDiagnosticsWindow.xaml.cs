using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class LintDiagnosticsWindow : Window
{
    private readonly StudioViewModel _vm;
    private WorkspaceLintSeverity? _severityFilter;

    public int DisplayedIssueCount { get; private set; }

    public LintDiagnosticsWindow(StudioViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        _vm.PropertyChanged += OnVmPropertyChanged;
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            if (_vm.WorkspaceLintReport is null && _vm.WorkspaceFolderPath is not null)
                _vm.RunWorkspaceLint(silent: true);
            Rebuild();
        };
        Closed += (_, _) => _vm.PropertyChanged -= OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StudioViewModel.WorkspaceLintReport) or nameof(StudioViewModel.IsLintingWorkspace))
            Dispatcher.BeginInvoke(Rebuild);
    }

    public void SetFilter(string query, WorkspaceLintSeverity? severity = null)
    {
        _severityFilter = severity;
        FilterBox.Text = query ?? string.Empty;
        Rebuild();
    }

    private void Rebuild()
    {
        var report = _vm.WorkspaceLintReport;
        bool hasFolder = _vm.WorkspaceFolderPath is not null;
        ConfigBtn.IsEnabled = hasFolder;
        RerunBtn.IsEnabled = hasFolder && !_vm.IsLintingWorkspace;
        bool hasConfig = hasFolder && File.Exists(Path.Combine(_vm.WorkspaceFolderPath!, TopographLintConfig.ConfigFilename));
        ConfigBtn.Content = hasConfig ? "Edit .topograph.json" : "Create .topograph.json";

        SummaryText.Text = report is not null
            ? $"{report.ScannedFileCount} files checked \u2022 {report.ErrorCount} errors \u2022 {report.WarningCount} warnings ({report.DurationMs} ms)"
            : (_vm.IsLintingWorkspace ? "Scanning workspace\u2026" : "Open a folder to run workspace linting.");

        ChipsHost.Children.Clear();
        ChipsHost.Children.Add(MakeChip("All", report?.Issues.Count ?? 0, null, Color.FromRgb(56, 189, 248)));
        ChipsHost.Children.Add(MakeChip("Errors", report?.ErrorCount ?? 0, WorkspaceLintSeverity.Error, Color.FromRgb(248, 113, 113)));
        ChipsHost.Children.Add(MakeChip("Warnings", report?.WarningCount ?? 0, WorkspaceLintSeverity.Warning, Color.FromRgb(245, 158, 11)));
        ChipsHost.Children.Add(MakeChip("Info", report?.InfoCount ?? 0, WorkspaceLintSeverity.Info, Color.FromRgb(34, 211, 238)));

        IssuesHost.Children.Clear();
        var needle = (FilterBox.Text ?? string.Empty).Trim();
        var filtered = (report?.Issues ?? [])
            .Where(i =>
            {
                if (_severityFilter is { } sf && i.Severity != sf) return false;
                if (needle.Length > 0)
                {
                    return i.Message.Contains(needle, StringComparison.OrdinalIgnoreCase)
                        || i.RelativePath.Contains(needle, StringComparison.OrdinalIgnoreCase)
                        || i.RuleId.Contains(needle, StringComparison.OrdinalIgnoreCase);
                }
                return true;
            })
            .ToList();

        DisplayedIssueCount = filtered.Count;

        if (filtered.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = (report?.Issues.Count ?? 0) == 0 ? "No issues found." : "No diagnostics match the current filter.",
                FontSize = 12.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 48, 0, 0)
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            IssuesHost.Children.Add(empty);
            return;
        }

        foreach (var issue in filtered)
        {
            IssuesHost.Children.Add(BuildIssueRow(issue));
        }
    }

    private Button MakeChip(string title, int count, WorkspaceLintSeverity? target, Color color)
    {
        bool isOn = _severityFilter == target;
        var btn = new Button
        {
            Content = $"{title} {count}",
            FontSize = 11,
            FontWeight = isOn ? FontWeights.Bold : FontWeights.Normal,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 5, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(1),
            Background = isOn ? new SolidColorBrush(Color.FromArgb(44, color.R, color.G, color.B)) : Brushes.Transparent,
            BorderBrush = new SolidColorBrush(isOn ? color : Color.FromArgb(90, 120, 130, 150)),
            Foreground = new SolidColorBrush(isOn ? color : Color.FromRgb(160, 170, 185))
        };
        btn.Click += (_, _) =>
        {
            _severityFilter = target;
            Rebuild();
        };
        return btn;
    }

    private Border BuildIssueRow(WorkspaceLintIssue issue)
    {
        var sevColor = issue.Severity switch
        {
            WorkspaceLintSeverity.Error => Color.FromRgb(248, 113, 113),
            WorkspaceLintSeverity.Warning => Color.FromRgb(245, 158, 11),
            _ => Color.FromRgb(34, 211, 238)
        };

        var card = new Border
        {
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");

        var stack = new StackPanel();
        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(new TextBlock
        {
            Text = issue.Severity == WorkspaceLintSeverity.Error ? "\u2716 " : (issue.Severity == WorkspaceLintSeverity.Warning ? "\u26A0 " : "\u2139 "),
            Foreground = new SolidColorBrush(sevColor),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        });
        var locTxt = new TextBlock
        {
            Text = $"{issue.RelativePath}:{issue.Line}",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.SemiBold,
            FontSize = 11,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        locTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        top.Children.Add(locTxt);

        var rulePill = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(5, 1, 5, 1),
            VerticalAlignment = VerticalAlignment.Center
        };
        rulePill.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
        var ruleTxt = new TextBlock
        {
            Text = issue.RuleId,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            FontWeight = FontWeights.Bold
        };
        ruleTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        rulePill.Child = ruleTxt;
        top.Children.Add(rulePill);
        stack.Children.Add(top);

        var msgTxt = new TextBlock
        {
            Text = issue.Message,
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        msgTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        stack.Children.Add(msgTxt);

        if (!string.IsNullOrEmpty(issue.Suggestion))
        {
            var sugTxt = new TextBlock
            {
                Text = issue.Suggestion,
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            sugTxt.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            stack.Children.Add(sugTxt);
        }

        card.Child = stack;
        var captured = issue;
        card.MouseLeftButtonUp += (_, _) =>
        {
            _vm.OpenLintIssue(captured);
            Close();
        };
        return card;
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e) => Rebuild();
    private void OnRerunClick(object sender, RoutedEventArgs e) => _vm.RunWorkspaceLint(silent: false);
    private void OnConfigClick(object sender, RoutedEventArgs e)
    {
        _vm.CreateOrOpenTopographConfig();
        Close();
    }
    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
}
