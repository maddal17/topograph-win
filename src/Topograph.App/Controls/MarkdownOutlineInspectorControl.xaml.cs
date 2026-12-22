using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class MarkdownOutlineInspectorControl : UserControl
{
    private StudioViewModel? _vm;

    public int HeadingCount { get; private set; }
    public int DiagramBlockCount { get; private set; }

    public MarkdownOutlineInspectorControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.SourceCode)
                or nameof(StudioViewModel.CursorLine)
                or nameof(StudioViewModel.DocumentMode))
            {
                if (_vm.DocumentMode == DiagramDocumentMode.Markdown)
                    Dispatcher.BeginInvoke(RefreshUI);
            }
        };
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (_vm is null) return;
        var outline = MarkdownOutlineParser.Parse(_vm.SourceCode);
        var diagrams = MarkdownPlantUmlSupport.ExtractBlocks(_vm.SourceCode);
        HeadingCount = outline.Headings.Count;
        DiagramBlockCount = diagrams.Count;

        WordsCountText.Text = outline.WordCount.ToString();
        ReadTimeText.Text = outline.ReadingMinutes == 0 ? "\u2014" : $"{outline.ReadingMinutes}m";
        DiagramsCountText.Text = diagrams.Count.ToString();

        int? activeLine = outline.Headings.LastOrDefault(h => h.Line <= _vm.CursorLine)?.Line;

        HeadingsHost.Children.Clear();
        if (outline.Headings.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No headings found (add `# Title`).",
                FontSize = 11,
                Margin = new Thickness(4, 4, 4, 4),
                TextWrapping = TextWrapping.Wrap
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            HeadingsHost.Children.Add(empty);
        }
        else
        {
            foreach (var h in outline.Headings)
            {
                bool isActive = activeLine == h.Line;
                var btn = new Button
                {
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(Math.Max(0, h.Level - 1) * 10 + 6, 4, 6, 4),
                    Margin = new Thickness(0, 0, 0, 2),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                if (isActive) btn.SetResourceReference(BackgroundProperty, "ControlBgBrush");

                var row = new DockPanel();
                var lineTb = new TextBlock
                {
                    Text = $"L{h.Line}",
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 9.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                lineTb.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                DockPanel.SetDock(lineTb, Dock.Right);
                row.Children.Add(lineTb);

                var lvlTb = new TextBlock
                {
                    Text = $"H{h.Level}",
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 8.5,
                    FontWeight = FontWeights.Bold,
                    Width = 18,
                    VerticalAlignment = VerticalAlignment.Center
                };
                lvlTb.SetResourceReference(TextBlock.ForegroundProperty, isActive ? "AccentBrush" : "TertiaryTextBrush");
                row.Children.Add(lvlTb);

                var titleTb = new TextBlock
                {
                    Text = h.Title,
                    FontSize = h.Level == 1 ? 11.5 : 11,
                    FontWeight = (isActive || h.Level == 1) ? FontWeights.SemiBold : FontWeights.Normal,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                titleTb.SetResourceReference(TextBlock.ForegroundProperty, isActive ? "AccentBrush" : "PrimaryTextBrush");
                row.Children.Add(titleTb);
                btn.Content = row;
                int targetLine = h.Line;
                btn.Click += (_, _) => _vm.JumpToLine(targetLine);
                HeadingsHost.Children.Add(btn);
            }
        }

        DiagramsHost.Children.Clear();
        if (diagrams.Count == 0)
        {
            var addBtn = new Button
            {
                Content = "Insert PlantUML Diagram Block",
                Padding = new Thickness(8, 6, 8, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            addBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            addBtn.Click += (_, _) => _vm.ApplyMarkdownFormat(MarkdownFormatAction.PlantUmlBlock);
            DiagramsHost.Children.Add(addBtn);
        }
        else
        {
            for (int i = 0; i < diagrams.Count; i++)
            {
                var blk = diagrams[i];
                var dBtn = new Button
                {
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                dBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
                var row = new DockPanel();
                var lTb = new TextBlock
                {
                    Text = $"L{blk.StartLine}",
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 9.5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                lTb.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                DockPanel.SetDock(lTb, Dock.Right);
                row.Children.Add(lTb);

                var nameTb = new TextBlock
                {
                    Text = $"\u25C8 Diagram {i + 1}",
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    VerticalAlignment = VerticalAlignment.Center
                };
                nameTb.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                row.Children.Add(nameTb);
                dBtn.Content = row;
                int targetLine = blk.StartLine;
                dBtn.Click += (_, _) => _vm.JumpToLine(targetLine);
                DiagramsHost.Children.Add(dBtn);
            }
        }
    }

    private void OnInsertPlantUmlClick(object sender, RoutedEventArgs e) => _vm?.ApplyMarkdownFormat(MarkdownFormatAction.PlantUmlBlock);
    private void OnExportPdfClick(object sender, RoutedEventArgs e) => _vm?.RequestExportMarkdownPdf();
    private void OnExportHtmlClick(object sender, RoutedEventArgs e) => _vm?.RequestExportMarkdownHtml();
}
