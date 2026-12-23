using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class StructuredCompareControl : UserControl
{
    private StudioViewModel? _vm;

    public int DisplayedItemCount { get; private set; }
    public bool BreakingOnlyFilter
    {
        get => BreakingOnlyCheck.IsChecked == true;
        set
        {
            BreakingOnlyCheck.IsChecked = value;
            Rebuild();
        }
    }

    public string SearchFilter
    {
        get => SearchBox.Text;
        set => SearchBox.Text = value;
    }

    public StructuredCompareControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.CompareReport)
                or nameof(StudioViewModel.CompareDocumentMode)
                or nameof(StudioViewModel.CompareGeneratedMigrationSql)
                or nameof(StudioViewModel.CompareErrorMessage)
                or nameof(StudioViewModel.IsCompareComputing)
                or nameof(StudioViewModel.CompareShowAdded)
                or nameof(StudioViewModel.CompareShowRemoved)
                or nameof(StudioViewModel.CompareShowModified)
                or nameof(StudioViewModel.CompareShowMoved)
                or nameof(StudioViewModel.SelectedDiffItemId)
                or nameof(StudioViewModel.IsCompareModeActive))
            {
                RunOnUi(Rebuild);
            }
        };
        Rebuild();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess()) action();
        else Dispatcher.BeginInvoke(action);
    }

    public void Rebuild()
    {
        if (_vm is null) return;
        var mode = _vm.CompareDocumentMode;
        FormatBadgeText.Text = mode switch
        {
            DiagramDocumentMode.Mermaid => "Mermaid Structural Diff",
            DiagramDocumentMode.SqlDdl => "SQL / DBML Schema",
            DiagramDocumentMode.Swagger => "OpenAPI Contract",
            DiagramDocumentMode.JsonData => "Structured Data",
            _ => mode.DisplayName()
        };

        bool isSwagger = mode == DiagramDocumentMode.Swagger;
        BreakingOnlyCheck.Visibility = isSwagger ? Visibility.Visible : Visibility.Collapsed;
        if (!isSwagger && BreakingOnlyCheck.IsChecked == true)
            BreakingOnlyCheck.IsChecked = false;

        var report = _vm.CompareReport;
        if (report is not null)
        {
            AddedCountText.Text = $"+{report.Counts.Added}";
            RemovedCountText.Text = $"\u2212{report.Counts.Removed}";
            ModifiedCountText.Text = $"~{report.Counts.Modified}";
            int breakingCount = report.Items.Count(i => i.ElementType.StartsWith("BREAKING", StringComparison.Ordinal));
            BreakingBadge.Visibility = (isSwagger && breakingCount > 0) ? Visibility.Visible : Visibility.Collapsed;
            BreakingCountText.Text = $"{breakingCount} Breaking";
        }
        else
        {
            AddedCountText.Text = "+0";
            RemovedCountText.Text = "\u22120";
            ModifiedCountText.Text = "~0";
            BreakingBadge.Visibility = Visibility.Collapsed;
        }

        bool hasMigration = mode == DiagramDocumentMode.SqlDdl && !string.IsNullOrWhiteSpace(_vm.CompareGeneratedMigrationSql);
        CopyMigrationSqlBtn.Visibility = hasMigration ? Visibility.Visible : Visibility.Collapsed;
        OpenMigrationSqlBtn.Visibility = hasMigration ? Visibility.Visible : Visibility.Collapsed;

        ContentHost.Children.Clear();

        if (!string.IsNullOrEmpty(_vm.CompareErrorMessage))
        {
            var err = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10),
                Background = new SolidColorBrush(Color.FromArgb(36, 245, 158, 11))
            };
            err.SetResourceReference(Border.BorderBrushProperty, "AccentAmberBrush");
            err.Child = new TextBlock
            {
                Text = _vm.CompareErrorMessage,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11.5
            };
            ContentHost.Children.Add(err);
        }

        if (_vm.IsCompareComputing && report is null)
        {
            var loading = new TextBlock
            {
                Text = "Computing structured diff\u2026",
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 40, 0, 0)
            };
            loading.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            ContentHost.Children.Add(loading);
            DisplayedItemCount = 0;
            ShownCountText.Text = "0 shown";
            return;
        }

        if (report is null)
        {
            AddEmptyState(0);
            DisplayedItemCount = 0;
            ShownCountText.Text = "0 shown";
            return;
        }

        if (report.Warnings.Count > 0)
        {
            bool hasBreakingWarn = report.Warnings.Any(w => w.Contains("BREAKING", StringComparison.Ordinal));
            var warnColor = hasBreakingWarn ? Color.FromRgb(248, 113, 113) : Color.FromRgb(245, 158, 11);
            var warnBox = new Border
            {
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10),
                Background = new SolidColorBrush(Color.FromArgb(26, warnColor.R, warnColor.G, warnColor.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, warnColor.R, warnColor.G, warnColor.B))
            };
            var warnStack = new StackPanel();
            foreach (var w in report.Warnings)
            {
                var wt = new TextBlock
                {
                    Text = w,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 1, 0, 1)
                };
                wt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                warnStack.Children.Add(wt);
            }
            warnBox.Child = warnStack;
            ContentHost.Children.Add(warnBox);
        }

        var needle = (SearchBox.Text ?? string.Empty).Trim();
        bool breakingOnly = isSwagger && BreakingOnlyCheck.IsChecked == true;
        var displayed = _vm.FilteredCompareDiffItems
            .Where(item =>
            {
                if (breakingOnly && !item.ElementType.StartsWith("BREAKING", StringComparison.Ordinal))
                    return false;
                if (needle.Length > 0)
                {
                    return item.Label.Contains(needle, StringComparison.OrdinalIgnoreCase)
                        || item.ElementType.Contains(needle, StringComparison.OrdinalIgnoreCase)
                        || item.Summary.Contains(needle, StringComparison.OrdinalIgnoreCase);
                }
                return true;
            })
            .ToList();

        DisplayedItemCount = displayed.Count;
        ShownCountText.Text = $"{displayed.Count.ToString(CultureInfo.InvariantCulture)} shown";

        if (displayed.Count == 0)
        {
            AddEmptyState(report.Counts.TotalChanges);
            return;
        }

        foreach (var item in displayed)
        {
            ContentHost.Children.Add(BuildDiffCard(item));
        }
    }

    private void AddEmptyState(int totalChanges)
    {
        var box = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(28),
            Margin = new Thickness(0, 8, 0, 0)
        };
        box.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        box.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var title = new TextBlock
        {
            Text = totalChanges == 0 ? "No differences detected" : "No changes match the current filter",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        var sub = new TextBlock
        {
            Text = totalChanges == 0 ? "Base and Target are structurally identical." : "Clear the search box or enable more change filters.",
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        stack.Children.Add(title);
        stack.Children.Add(sub);
        box.Child = stack;
        ContentHost.Children.Add(box);
    }

    private Border BuildDiffCard(DiagramDiffItem item)
    {
        bool isSelected = _vm?.SelectedDiffItemId == item.Id;
        bool isBreaking = item.ElementType.StartsWith("BREAKING", StringComparison.Ordinal);
        var badgeColor = item.Kind switch
        {
            DiagramDiffKind.Added => Color.FromRgb(52, 211, 153),
            DiagramDiffKind.Removed => Color.FromRgb(248, 113, 113),
            DiagramDiffKind.Modified => Color.FromRgb(245, 158, 11),
            DiagramDiffKind.Moved => Color.FromRgb(34, 211, 238),
            _ => Color.FromRgb(148, 163, 184)
        };

        var card = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(isSelected ? 1.5 : 1),
            Padding = new Thickness(11),
            Margin = new Thickness(0, 0, 0, 8),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        card.SetResourceReference(Border.BackgroundProperty, isSelected ? "ControlBgBrush" : "CardBgBrush");
        if (isSelected)
            card.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        else if (isBreaking)
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(110, 248, 113, 113));
        else
            card.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");

        card.MouseLeftButtonUp += (_, _) => _vm?.SelectDiffItem(item.Id);

        var stack = new StackPanel();
        var header = new DockPanel();

        var symBorder = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromArgb(46, badgeColor.R, badgeColor.G, badgeColor.B)),
            VerticalAlignment = VerticalAlignment.Center
        };
        symBorder.Child = new TextBlock
        {
            Text = item.Kind.BadgeSymbol(),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = new SolidColorBrush(badgeColor),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(symBorder);

        var jumpLine = item.TargetLine ?? item.BaseLine;
        if (jumpLine is not null)
        {
            var lineBtn = new Button
            {
                Content = $"L{jumpLine.Value}",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10,
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Jump to source line"
            };
            lineBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            var captured = item;
            lineBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _vm?.JumpToDiffItemCode(captured);
            };
            DockPanel.SetDock(lineBtn, Dock.Right);
            header.Children.Add(lineBtn);
        }

        var typePill = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        if (isBreaking)
            typePill.Background = new SolidColorBrush(Color.FromArgb(40, 248, 113, 113));
        else
            typePill.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");

        var typeTxt = new TextBlock
        {
            Text = item.ElementType,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            FontWeight = FontWeights.Bold
        };
        if (isBreaking)
            typeTxt.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
        else
            typeTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        typePill.Child = typeTxt;
        header.Children.Add(typePill);

        var labelTxt = new TextBlock
        {
            Text = item.Label,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        labelTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        header.Children.Add(labelTxt);
        stack.Children.Add(header);

        if (!string.IsNullOrEmpty(item.Summary))
        {
            var sumTxt = new TextBlock
            {
                Text = item.Summary,
                FontSize = 11.5,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            sumTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            stack.Children.Add(sumTxt);
        }

        var propDiffs = item.SafePropertyDiffs;
        if (propDiffs.Count > 0)
        {
            var propsPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var pd in propDiffs)
            {
                var row = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 0, 0, 3)
                };
                row.SetResourceReference(Border.BackgroundProperty, "WindowBgBrush");
                var rowPanel = new WrapPanel();
                var fieldTxt = new TextBlock
                {
                    Text = pd.Field,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    MinWidth = 64,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                fieldTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                rowPanel.Children.Add(fieldTxt);

                if (pd.BeforeValue is not null)
                {
                    rowPanel.Children.Add(new TextBlock
                    {
                        Text = pd.BeforeValue,
                        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113)),
                        TextDecorations = TextDecorations.Strikethrough,
                        Margin = new Thickness(0, 0, 6, 0)
                    });
                }
                if (pd.BeforeValue is not null && pd.AfterValue is not null)
                {
                    var arrow = new TextBlock
                    {
                        Text = "\u2192",
                        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                        FontSize = 11,
                        Margin = new Thickness(0, 0, 6, 0)
                    };
                    arrow.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                    rowPanel.Children.Add(arrow);
                }
                if (pd.AfterValue is not null)
                {
                    rowPanel.Children.Add(new TextBlock
                    {
                        Text = pd.AfterValue,
                        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153))
                    });
                }
                row.Child = rowPanel;
                propsPanel.Children.Add(row);
            }
            stack.Children.Add(propsPanel);
        }

        card.Child = stack;
        return card;
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ClearSearchBtn.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Collapsed : Visibility.Visible;
        Rebuild();
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e) => SearchBox.Text = string.Empty;
    private void OnFilterChanged(object sender, RoutedEventArgs e) => Rebuild();

    private void OnCopyMigrationSqlClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null && !string.IsNullOrWhiteSpace(_vm.CompareGeneratedMigrationSql))
            _vm.CopyTextWithStatus(_vm.CompareGeneratedMigrationSql, "ALTER migration SQL");
    }

    private void OnOpenMigrationSqlClick(object sender, RoutedEventArgs e) => _vm?.OpenCompareMigrationSql();

    private void OnExportReportClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var menu = new ContextMenu();
        var md = new MenuItem { Header = "Export as Markdown\u2026" };
        md.Click += (_, _) => ExportReportWithDialog(asHtml: false);
        menu.Items.Add(md);
        var html = new MenuItem { Header = "Export as HTML\u2026" };
        html.Click += (_, _) => ExportReportWithDialog(asHtml: true);
        menu.Items.Add(html);
        menu.PlacementTarget = ExportReportBtn;
        menu.IsOpen = true;
    }

    private void ExportReportWithDialog(bool asHtml)
    {
        if (_vm is null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = asHtml ? "Export Compare Report (HTML)" : "Export Compare Report (Markdown)",
            Filter = asHtml ? "HTML Report (*.html)|*.html" : "Markdown Report (*.md)|*.md",
            DefaultExt = asHtml ? ".html" : ".md",
            FileName = asHtml ? "compare-report.html" : "compare-report.md"
        };
        if (dlg.ShowDialog() == true)
            _vm.ExportCompareReport(dlg.FileName, asHtml);
    }
}
