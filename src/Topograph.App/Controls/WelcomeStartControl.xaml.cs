using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class WelcomeStartControl : UserControl
{
    private StudioViewModel? _vm;

    public WelcomeStartControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.Templates.CollectionChanged += (_, _) => RunOnUi(RefreshUI);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.WorkspaceFolderPath)
                or nameof(StudioViewModel.HasActiveDocument)
                or nameof(StudioViewModel.AppearanceTheme))
            {
                RunOnUi(RefreshUI);
            }
        };
        RefreshUI();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.BeginInvoke(action);
    }

    public void RefreshUI()
    {
        if (_vm is null) return;

        bool hasFolder = !string.IsNullOrEmpty(_vm.WorkspaceFolderPath);
        if (hasFolder && _vm.WorkspaceFolderPath is { } folderPath)
        {
            WelcomeTitleText.Text = $"Continue working in {Path.GetFileName(folderPath)}";
            WelcomePathText.Text = folderPath;
            WelcomePathText.Visibility = Visibility.Visible;
            WelcomeSubtitleText.Text = "Pick a file from the Explorer on the left, jump directly to a diagram, or start from a template below.";
            QuickBlankPumlButton.Visibility = Visibility.Visible;
            QuickBlankBpmnButton.Visibility = Visibility.Visible;
            QuickBlankWhiteboardButton.Visibility = Visibility.Visible;
            QuickBlankMarkdownButton.Visibility = Visibility.Visible;
        }
        else
        {
            WelcomeTitleText.Text = "Welcome to Topograph";
            WelcomePathText.Visibility = Visibility.Collapsed;
            WelcomeSubtitleText.Text = "Open a workspace folder to browse PlantUML, BPMN, Whiteboard, Markdown, and Swagger files, or start with a template.";
            QuickBlankPumlButton.Visibility = Visibility.Collapsed;
            QuickBlankBpmnButton.Visibility = Visibility.Collapsed;
            QuickBlankWhiteboardButton.Visibility = Visibility.Collapsed;
            QuickBlankMarkdownButton.Visibility = Visibility.Visible;
        }

        BuildActionCards(hasFolder);
        BuildTemplateCards();
    }

    private void BuildActionCards(bool hasFolder)
    {
        if (_vm is null) return;
        ActionsGrid.Children.Clear();

        if (hasFolder)
        {
            ActionsGrid.Children.Add(MakeActionCard(
                "Quick Open File\u2026",
                "Search files inside the open folder",
                "Ctrl+P",
                isPrimary: true,
                () => _vm.OpenQuickOpen()));
            ActionsGrid.Children.Add(MakeActionCard(
                "New File in Folder\u2026",
                "Create a diagram or Markdown file in the workspace",
                "Ctrl+Alt+N",
                isPrimary: false,
                () => _vm.CreateNewDiagramInFolder()));
            ActionsGrid.Children.Add(MakeActionCard(
                "Open Another Folder\u2026",
                "Switch to a different workspace folder",
                "Ctrl+Shift+O",
                isPrimary: false,
                () => _vm.OpenFolderPanel()));
            ActionsGrid.Children.Add(MakeActionCard(
                "Open File\u2026",
                "Open any diagram, Markdown, or Swagger file",
                "Ctrl+O",
                isPrimary: false,
                () => _vm.OpenDocumentPanel()));
        }
        else
        {
            ActionsGrid.Children.Add(MakeActionCard(
                "Open Folder\u2026",
                "Explore diagrams, specs, and Git changes",
                "Ctrl+Shift+O",
                isPrimary: true,
                () => _vm.OpenFolderPanel()));
            ActionsGrid.Children.Add(MakeActionCard(
                "Open File\u2026",
                "Open a .puml, .bpmn, .md, or swagger.json",
                "Ctrl+O",
                isPrimary: false,
                () => _vm.OpenDocumentPanel()));
            ActionsGrid.Children.Add(MakeActionCard(
                "New Blank PlantUML",
                "Start with an empty @startuml buffer",
                "Ctrl+N",
                isPrimary: false,
                () => _vm.CreateBlankDiagram()));
            ActionsGrid.Children.Add(MakeActionCard(
                "New Blank Whiteboard",
                "Sketch boxes, icons & arrows (.drawio)",
                null,
                isPrimary: false,
                () => _vm.CreateBlankWhiteboardDiagram()));
        }
    }

    private void BuildTemplateCards()
    {
        if (_vm is null) return;
        CustomTemplatesPanel.Children.Clear();
        BuiltInTemplatesPanel.Children.Clear();

        var custom = _vm.CustomTemplates.ToList();
        var builtIn = _vm.BuiltInTemplates.ToList();

        CustomTemplatesSection.Visibility = custom.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BuiltInTemplatesHeading.Visibility = (custom.Count > 0 && builtIn.Count > 0) ? Visibility.Visible : Visibility.Collapsed;

        foreach (var tpl in custom)
        {
            CustomTemplatesPanel.Children.Add(MakeTemplateCard(tpl));
        }
        foreach (var tpl in builtIn)
        {
            BuiltInTemplatesPanel.Children.Add(MakeTemplateCard(tpl));
        }
    }

    private Button MakeActionCard(string title, string subtitle, string? shortcut, bool isPrimary, Action onClick)
    {
        var content = new StackPanel();
        var header = new DockPanel();
        if (!string.IsNullOrEmpty(shortcut))
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            pill.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
            var scText = new TextBlock
            {
                Text = shortcut,
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10
            };
            scText.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            pill.Child = scText;
            DockPanel.SetDock(pill, Dock.Right);
            header.Children.Add(pill);
        }

        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, isPrimary ? "AccentBrush" : "PrimaryTextBrush");
        header.Children.Add(titleText);
        content.Children.Add(header);

        var subText = new TextBlock
        {
            Text = subtitle,
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        subText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        content.Children.Add(subText);

        var btn = new Button
        {
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(14, 11, 14, 11),
            Margin = new Thickness(0, 0, 10, 10),
            Cursor = Cursors.Hand
        };
        btn.SetResourceReference(StyleProperty, isPrimary ? "AccentButtonStyle" : "BlueprintButtonStyle");
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button MakeTemplateCard(DiagramTemplate template)
    {
        var stack = new StackPanel();
        var nameBlock = new TextBlock
        {
            Text = template.Name,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        nameBlock.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        stack.Children.Add(nameBlock);

        var kindBlock = new TextBlock
        {
            Text = $"{template.Kind.DisplayName()} \u2022 .{template.Kind.FileExtension()}",
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10,
            Margin = new Thickness(0, 2, 0, 0)
        };
        kindBlock.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        stack.Children.Add(kindBlock);

        var btn = new Button
        {
            Content = stack,
            Width = 216,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 10, 10),
            Cursor = Cursors.Hand
        };
        btn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
        btn.Click += (_, _) => _vm?.CreateFromTemplate(template);
        return btn;
    }

    private void OnBlankPlantUmlClick(object sender, RoutedEventArgs e) => _vm?.CreateBlankDiagram();
    private void OnBlankBpmnClick(object sender, RoutedEventArgs e) => _vm?.CreateBlankBpmnDiagram();
    private void OnBlankWhiteboardClick(object sender, RoutedEventArgs e) => _vm?.CreateBlankWhiteboardDiagram();
    private void OnBlankMarkdownClick(object sender, RoutedEventArgs e) => _vm?.CreateBlankMarkdownDocument();
    private void OnManageTemplatesClick(object sender, RoutedEventArgs e) => _vm?.OpenTemplateManager();
}
