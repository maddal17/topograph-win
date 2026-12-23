using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class QuickOpenWindow : Window
{
    private readonly StudioViewModel _vm;
    private List<QuickOpenCandidate> _candidates = [];

    public QuickOpenWindow(StudioViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            RefreshResults();
            QueryBox.Focus();
        };
    }

    private void RefreshResults()
    {
        ResultsList.Items.Clear();
        if (_vm.WorkspaceScanResult is null)
        {
            _candidates = [];
            MatchCountText.Text = "No workspace folder open";
            return;
        }

        _candidates = WorkspaceScanner.QuickOpenMatches(_vm.WorkspaceScanResult.RootNode, QueryBox.Text, 40);
        foreach (var cand in _candidates)
        {
            ResultsList.Items.Add(BuildRow(cand));
        }

        MatchCountText.Text = $"{_candidates.Count} match{(_candidates.Count == 1 ? "" : "es")}";
        if (ResultsList.Items.Count > 0) ResultsList.SelectedIndex = 0;
    }

    private UIElement BuildRow(QuickOpenCandidate cand)
    {
        var dock = new DockPanel();
        var badgeText = cand.Node.Kind switch
        {
            WorkspaceFileKind.PlantUML => "PUML",
            WorkspaceFileKind.Bpmn => "BPMN",
            WorkspaceFileKind.Mermaid => "MMD",
            WorkspaceFileKind.Whiteboard => "DRAW",
            WorkspaceFileKind.SqlDdl => "SQL",
            WorkspaceFileKind.Markdown => "MD",
            WorkspaceFileKind.Swagger => "API",
            WorkspaceFileKind.JsonData => "JSON",
            _ => System.IO.Path.GetExtension(cand.Node.Name).TrimStart('.').ToUpperInvariant() is { Length: > 0 } e ? e : "FILE"
        };

        var badge = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 2, 6, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        badge.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
        var badgeLbl = new TextBlock
        {
            Text = badgeText,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            FontWeight = FontWeights.Bold
        };
        badgeLbl.SetResourceReference(TextBlock.ForegroundProperty, cand.Node.Kind switch
        {
            WorkspaceFileKind.Bpmn => "AccentAmberBrush",
            WorkspaceFileKind.Whiteboard => "AccentAmberBrush",
            WorkspaceFileKind.SqlDdl => "AccentNominalBrush",
            WorkspaceFileKind.Swagger => "AccentNominalBrush",
            WorkspaceFileKind.JsonData => "AccentAmberBrush",
            _ => "AccentBrush"
        });
        badge.Child = badgeLbl;
        DockPanel.SetDock(badge, Dock.Right);
        dock.Children.Add(badge);

        var textStack = new StackPanel();
        var nameLbl = new TextBlock
        {
            Text = cand.Node.Name,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold
        };
        nameLbl.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        textStack.Children.Add(nameLbl);

        var relLbl = new TextBlock
        {
            Text = cand.RelativePath,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10.5
        };
        relLbl.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        textStack.Children.Add(relLbl);

        dock.Children.Add(textStack);
        return dock;
    }

    private void OnQueryChanged(object sender, TextChangedEventArgs e) => RefreshResults();

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Min(ResultsList.Items.Count - 1, ResultsList.SelectedIndex + 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Max(0, ResultsList.SelectedIndex - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            OpenSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnResultsKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OpenSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnResultDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenSelected()
    {
        int idx = ResultsList.SelectedIndex;
        if (idx < 0 || idx >= _candidates.Count) return;
        _vm.SelectTreeNode(_candidates[idx].Node);
        Close();
    }
}
