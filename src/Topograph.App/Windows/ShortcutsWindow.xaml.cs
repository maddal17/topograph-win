using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.Theme;

namespace Topograph.App.Windows;

public partial class ShortcutsWindow : Window
{
    private sealed record ShortcutRow(string Category, string Action, string Keys);

    private static readonly ShortcutRow[] AllShortcuts =
    [
        new("Files & Windows", "New Diagram", "Ctrl+N"),
        new("Files & Windows", "New Window", "Ctrl+Shift+N"),
        new("Files & Windows", "New File in Folder", "Ctrl+Alt+N"),
        new("Files & Windows", "Open File", "Ctrl+O"),
        new("Files & Windows", "Open Folder", "Ctrl+Shift+O"),
        new("Files & Windows", "Quick Open", "Ctrl+P"),
        new("Files & Windows", "Save", "Ctrl+S"),
        new("Files & Windows", "Save As", "Ctrl+Shift+S"),
        new("Files & Windows", "Save All", "Ctrl+Alt+S"),
        new("Files & Windows", "Close Active Tab / Window", "Ctrl+W / Ctrl+Shift+W"),
        new("Files & Windows", "Export High-Res JPEG", "Ctrl+Shift+E"),
        new("Files & Windows", "Copy Diagram as JPEG", "Ctrl+Shift+C"),
        new("Editing & Search", "Find in Editor", "Ctrl+F"),
        new("Editing & Search", "Find and Replace", "Ctrl+H"),
        new("Editing & Search", "Find Next / Previous", "F3 / Shift+F3"),
        new("Editing & Search", "Search in Workspace", "Ctrl+Shift+F"),
        new("Editing & Search", "Trigger Autocomplete", "Ctrl+Space"),
        new("Editing & Search", "Toggle Line Comment", "Ctrl+Alt+/"),
        new("Editing & Search", "Duplicate Line / Selection", "Ctrl+D"),
        new("Editing & Search", "Move Line(s) Up / Down", "Alt+Up / Alt+Down"),
        new("Editing & Search", "Indent / Dedent Selection", "Tab / Shift+Tab"),
        new("Editing & Search", "Markdown Bold / Italic", "Ctrl+Shift+B / Ctrl+I"),
        new("Editing & Search", "Markdown Code / Link", "Ctrl+Shift+K / Ctrl+K"),
        new("View & Layout", "Command Palette", "Ctrl+Shift+P"),
        new("View & Layout", "Workspace Lint Diagnostics", "Ctrl+Shift+I"),
        new("View & Layout", "Toggle Files Sidebar", "Ctrl+B"),
        new("View & Layout", "Toggle Code Pane", "Ctrl+1"),
        new("View & Layout", "Toggle Diagram Pane", "Ctrl+2"),
        new("View & Layout", "Toggle Params / Inspector", "Ctrl+3"),
        new("View & Layout", "Whole Screen Diagram", "F11"),
        new("View & Layout", "Cycle Appearance Theme", "Ctrl+Alt+T"),
        new("View & Layout", "Zoom In / Out", "Ctrl++ / Ctrl+-"),
        new("View & Layout", "Actual Size (100%) / Fit", "Ctrl+0 / Ctrl+9"),
        new("View & Layout", "Navigate Back / Forward", "Alt+Left / Alt+Right"),
        new("Git, Compare & SQL", "Source Control (Git)", "Ctrl+Shift+G"),
        new("Git, Compare & SQL", "Database Navigator (PG)", "Ctrl+Shift+D"),
        new("Git, Compare & SQL", "Compare with File", "Ctrl+Alt+Shift+D"),
        new("Git, Compare & SQL", "Compare with Git HEAD", "Ctrl+Alt+D"),
        new("Git, Compare & SQL", "Run SQL Statement", "Ctrl+Enter"),
        new("Git, Compare & SQL", "Run Full SQL Script", "Ctrl+Shift+Enter"),
        new("Help & Settings", "Topograph Manual", "F1"),
        new("Help & Settings", "Keyboard Shortcuts", "Ctrl+/"),
        new("Help & Settings", "Settings", "Ctrl+,")
    ];

    public int DisplayedShortcutCount { get; private set; }

    public ShortcutsWindow(StudioAppearanceTheme theme)
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, theme);
            RebuildList(string.Empty);
            FilterBox.Focus();
        };
    }

    public void SetFilter(string query)
    {
        FilterBox.Text = query ?? string.Empty;
        RebuildList(FilterBox.Text);
    }

    private void RebuildList(string query)
    {
        ShortcutsHost.Children.Clear();
        var q = (query ?? string.Empty).Trim();
        var matches = string.IsNullOrEmpty(q)
            ? AllShortcuts.ToList()
            : AllShortcuts.Where(s =>
                s.Action.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Keys.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Category.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        DisplayedShortcutCount = matches.Count;
        foreach (var group in matches.GroupBy(s => s.Category))
        {
            var header = new TextBlock
            {
                Text = group.Key.ToUpperInvariant(),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 10,
                Margin = new Thickness(0, 10, 0, 5)
            };
            header.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            ShortcutsHost.Children.Add(header);

            var card = new Border
            {
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6)
            };
            card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");
            var stack = new StackPanel();
            foreach (var row in group)
            {
                var line = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(7, 2, 7, 2),
                    VerticalAlignment = VerticalAlignment.Center
                };
                pill.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
                var keyText = new TextBlock
                {
                    Text = row.Keys,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold
                };
                keyText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                pill.Child = keyText;
                DockPanel.SetDock(pill, Dock.Right);
                line.Children.Add(pill);

                var actText = new TextBlock { Text = row.Action, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
                actText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                line.Children.Add(actText);
                stack.Children.Add(line);
            }
            card.Child = stack;
            ShortcutsHost.Children.Add(card);
        }
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e) => RebuildList(FilterBox.Text);
    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
}
