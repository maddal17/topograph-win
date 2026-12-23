using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.ViewModels;

namespace Topograph.App.Windows;

public partial class PromoteSandboxWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly List<PendingPromotionItem> _items;

    public PromoteSandboxWindow(StudioViewModel viewModel, string initialSandboxFilePath)
    {
        InitializeComponent();
        _vm = viewModel;
        _items = _vm.BuildPendingPromotionItems([initialSandboxFilePath]);

        GitCommitPanel.Visibility = _vm.IsGitRepository ? Visibility.Visible : Visibility.Collapsed;
        CreateCommitCheck.IsChecked = _vm.IsGitRepository;

        if (_items.Count == 1)
        {
            var action = _items[0].ReplacesExisting ? "update" : "add";
            SummaryBox.Text = $"{action} {Path.GetFileName(_items[0].SourcePath)}";
        }
        else if (_items.Count > 1)
        {
            SummaryBox.Text = $"promote {_items.Count} files";
        }

        foreach (var item in _items)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 7, 9, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };
            card.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");

            var dock = new DockPanel();
            var badge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(item.ReplacesExisting
                    ? Color.FromArgb(40, 245, 158, 11)
                    : Color.FromArgb(40, 52, 211, 153))
            };
            var badgeText = new TextBlock
            {
                Text = item.ReplacesExisting ? "Replaces Baseline" : "New Canonical",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(item.ReplacesExisting
                    ? Color.FromRgb(245, 158, 11)
                    : Color.FromRgb(52, 211, 153))
            };
            badge.Child = badgeText;
            DockPanel.SetDock(badge, Dock.Right);
            dock.Children.Add(badge);

            var paths = new StackPanel();
            var fromText = new TextBlock
            {
                Text = item.SourceRelative,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10.5
            };
            fromText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            var toText = new TextBlock
            {
                Text = $"\u2192 {item.DestinationRelative}",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            toText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            paths.Children.Add(fromText);
            paths.Children.Add(toText);
            dock.Children.Add(paths);

            card.Child = dock;
            ItemsPanel.Children.Add(card);
        }

        PromoteBtn.IsEnabled = _items.Count > 0;
    }

    private void OnCommitToggleChanged(object sender, RoutedEventArgs e)
    {
        if (SummaryBox is not null)
            SummaryBox.IsEnabled = CreateCommitCheck.IsChecked == true;
    }

    private void OnPromoteClick(object sender, RoutedEventArgs e)
    {
        var (ok, err, _) = _vm.ExecutePromotion(
            _items,
            SummaryBox.Text,
            CreateCommitCheck.IsChecked == true && _vm.IsGitRepository);
        if (ok)
        {
            DialogResult = true;
            Close();
        }
        else
        {
            ErrorText.Text = err ?? "Promotion failed.";
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();
}
