using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class WelcomeStartControl : UserControl
{
    private StudioViewModel? _vm;

    private sealed record CategorySpec(
        string Title,
        string ExtLabel,
        string BlankLabel,
        string Icon,
        Func<StudioViewModel, Action> CreateBlank,
        Func<DiagramKind, bool> MatchesKind,
        bool IncludeSqlExtras = false);

    private static readonly CategorySpec[] Categories =
    [
        new("PlantUML", ".puml", "Blank PlantUML Diagram", "◈",
            vm => vm.CreateBlankDiagram,
            k => k is DiagramKind.Sequence or DiagramKind.Er or DiagramKind.ClassDiagram or DiagramKind.Component
                or DiagramKind.Activity or DiagramKind.State or DiagramKind.UseCase or DiagramKind.Deployment
                or DiagramKind.Mindmap or DiagramKind.Wbs or DiagramKind.Custom),
        new("BPMN 2.0", ".bpmn", "Blank BPMN 2.0 Process", "⬡",
            vm => vm.CreateBlankBpmnDiagram,
            k => k == DiagramKind.Bpmn),
        new("Whiteboard", ".drawio", "Blank Whiteboard Canvas", "◻",
            vm => vm.CreateBlankWhiteboardDiagram,
            k => k == DiagramKind.Whiteboard),
        new("SQL / DBML", ".sql • .dbml", "Blank SQL DDL Schema", "⊞",
            vm => vm.CreateBlankSqlDdlDiagram,
            k => k is DiagramKind.SqlDdl or DiagramKind.Dbml,
            IncludeSqlExtras: true),
        new("JSON / HTTP", ".json • .yaml • .http", "Blank JSON Document", "{}",
            vm => vm.CreateBlankJsonDocument,
            k => k is DiagramKind.JsonData or DiagramKind.HttpRequest),
        new("Markdown", ".md", "Blank Markdown Document", "M↓",
            vm => vm.CreateBlankMarkdownDocument,
            k => k == DiagramKind.Markdown)
    ];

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
                or nameof(StudioViewModel.AppearanceTheme)
                or nameof(StudioViewModel.RecentWorkspaces))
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

        bool hasFolder = !string.IsNullOrEmpty(_vm.WorkspaceFolderPath);
        if (hasFolder && _vm.WorkspaceFolderPath is { } folderPath)
        {
            WelcomeTitleText.Text = $"Continue working in {Path.GetFileName(folderPath)}";
            WelcomePathText.Text = folderPath;
            WelcomePathText.Visibility = Visibility.Visible;
            WelcomeSubtitleText.Text = "Pick a file from the Explorer on the left, jump directly to a file, or create a new document below.";
        }
        else
        {
            WelcomeTitleText.Text = "Welcome to Topograph";
            WelcomePathText.Visibility = Visibility.Collapsed;
            WelcomeSubtitleText.Text = "Open a workspace folder to browse diagrams, specs, SQL schemas, JSON/HTTP files, and Git history, or create a new document below.";
        }

        BuildActionCards(hasFolder);
        BuildCategoryCards();
        BuildRecentWorkspaces();
    }

    private void BuildRecentWorkspaces()
    {
        if (_vm is null) return;
        RecentWorkspacesPanel.Children.Clear();
        var recents = _vm.RecentWorkspaces.Take(6).ToList();
        RecentWorkspacesSection.Visibility = recents.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var entry in recents)
        {
            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 6, 8, 6)
            };
            rowBorder.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
            rowBorder.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");

            var dock = new DockPanel();
            var newWinBtn = new Button
            {
                Content = "↗ New Window",
                FontSize = 10.5,
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            newWinBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            var captured = entry.Path;
            newWinBtn.Click += (_, _) => _vm.RequestOpenFolderInNewWindow(captured);
            DockPanel.SetDock(newWinBtn, Dock.Right);
            dock.Children.Add(newWinBtn);

            var openBtn = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(2),
                Cursor = Cursors.Hand
            };
            openBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            var stack = new StackPanel();
            var nameTb = new TextBlock { Text = entry.Name, FontSize = 12, FontWeight = FontWeights.SemiBold };
            nameTb.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            var pathTb = new TextBlock { Text = entry.Path, FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
            pathTb.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            stack.Children.Add(nameTb);
            stack.Children.Add(pathTb);
            openBtn.Content = stack;
            openBtn.Click += (_, _) => _vm.OpenFolder(captured);
            dock.Children.Add(openBtn);

            rowBorder.Child = dock;
            RecentWorkspacesPanel.Children.Add(rowBorder);
        }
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
                "Create a diagram, SQL, JSON, or Markdown file",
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
                "Open any diagram, SQL, JSON, HTTP, or Markdown file",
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
                "Open .puml, .bpmn, .sql, .json, .http, or .md",
                "Ctrl+O",
                isPrimary: false,
                () => _vm.OpenDocumentPanel()));
            ActionsGrid.Children.Add(MakeActionCard(
                "SQL Query Console",
                "Run PostgreSQL queries & test schemas locally",
                null,
                isPrimary: false,
                () => _vm.CreateBlankSqlConsole()));
            ActionsGrid.Children.Add(MakeActionCard(
                "Import EF Core Migrations\u2026",
                "Extract PostgreSQL DDL from *ModelSnapshot.cs",
                null,
                isPrimary: false,
                () => _vm.ImportEfMigrationsDialog()));
        }
    }

    private void BuildCategoryCards()
    {
        if (_vm is null) return;
        CategoriesGrid.Children.Clear();
        var builtIn = _vm.BuiltInTemplates.ToList();
        var custom = _vm.CustomTemplates.ToList();

        foreach (var cat in Categories)
        {
            var catBuiltIn = builtIn.Where(t => cat.MatchesKind(t.Kind)).ToList();
            var catCustom = custom.Where(t => cat.MatchesKind(t.Kind)).ToList();
            CategoriesGrid.Children.Add(MakeCategorySplitCard(cat, catBuiltIn, catCustom));
        }
    }

    private Border MakeCategorySplitCard(CategorySpec cat, List<DiagramTemplate> builtIns, List<DiagramTemplate> customs)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 10)
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });

        var mainStack = new DockPanel();
        var iconBlock = new TextBlock
        {
            Text = cat.Icon,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        iconBlock.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        mainStack.Children.Add(iconBlock);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock
        {
            Text = cat.Title,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        var extBlock = new TextBlock
        {
            Text = cat.ExtLabel,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            Margin = new Thickness(0, 1, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        extBlock.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        textStack.Children.Add(titleBlock);
        textStack.Children.Add(extBlock);
        mainStack.Children.Add(textStack);

        var mainBtn = new Button
        {
            Content = mainStack,
            Padding = new Thickness(11, 10, 8, 10),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Cursor = Cursors.Hand,
            ToolTip = $"Create {cat.BlankLabel}"
        };
        mainBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        mainBtn.Click += (_, _) =>
        {
            if (_vm is not null) cat.CreateBlank(_vm)();
        };
        Grid.SetColumn(mainBtn, 0);
        grid.Children.Add(mainBtn);

        var sep = new Border { Width = 1, Margin = new Thickness(0, 8, 0, 8) };
        sep.SetResourceReference(Border.BackgroundProperty, "HairlineBrush");
        Grid.SetColumn(sep, 1);
        grid.Children.Add(sep);

        var dropBtn = new Button
        {
            Content = "▾",
            FontSize = 10,
            Padding = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = $"Templates for {cat.Title}"
        };
        dropBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        dropBtn.Click += (_, _) =>
        {
            if (_vm is null) return;
            var menu = new ContextMenu();

            var blankItem = new MenuItem { Header = cat.BlankLabel };
            blankItem.Click += (_, _) => cat.CreateBlank(_vm)();
            menu.Items.Add(blankItem);

            if (cat.IncludeSqlExtras)
            {
                var consoleItem = new MenuItem { Header = "SQL Query Console (.sql)" };
                consoleItem.Click += (_, _) => _vm.CreateBlankSqlConsole();
                menu.Items.Add(consoleItem);

                var dbmlItem = new MenuItem { Header = "Blank DBML Schema (.dbml)" };
                dbmlItem.Click += (_, _) => _vm.CreateBlankDbmlDiagram();
                menu.Items.Add(dbmlItem);

                var efItem = new MenuItem { Header = "Import EF Core Migrations…" };
                efItem.Click += (_, _) => _vm.ImportEfMigrationsDialog();
                menu.Items.Add(efItem);
            }

            if (builtIns.Count > 0)
            {
                menu.Items.Add(new Separator());
                foreach (var tpl in builtIns)
                {
                    var captured = tpl;
                    var item = new MenuItem { Header = captured.Name };
                    item.Click += (_, _) => _vm.CreateFromTemplate(captured);
                    menu.Items.Add(item);
                }
            }

            if (customs.Count > 0)
            {
                menu.Items.Add(new Separator());
                foreach (var tpl in customs)
                {
                    var captured = tpl;
                    var item = new MenuItem { Header = $"{captured.Name} (Custom)" };
                    item.Click += (_, _) => _vm.CreateFromTemplate(captured);
                    menu.Items.Add(item);
                }
            }

            menu.Items.Add(new Separator());
            var manageItem = new MenuItem { Header = "Manage Templates…" };
            manageItem.Click += (_, _) => _vm.OpenTemplateManager();
            menu.Items.Add(manageItem);

            menu.PlacementTarget = dropBtn;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        };
        Grid.SetColumn(dropBtn, 2);
        grid.Children.Add(dropBtn);

        border.Child = grid;
        return border;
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

    private void OnManageTemplatesClick(object sender, RoutedEventArgs e) => _vm?.OpenTemplateManager();
    private void OnClearRecentClick(object sender, RoutedEventArgs e) => _vm?.ClearRecentWorkspaces();
    private void OnOpenManualClick(object sender, RoutedEventArgs e) => _vm?.RequestOpenManual(null);
    private void OnOpenShortcutsClick(object sender, RoutedEventArgs e) => _vm?.RequestOpenShortcuts();
}
