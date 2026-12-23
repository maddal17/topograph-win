using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class GitProvenanceWindow : Window
{
    private readonly StudioViewModel _vm;

    public GitProvenanceWindow(StudioViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        await _vm.LoadActiveFileProvenanceAsync();
        ContentStack.Children.Clear();
        var prov = _vm.ActiveFileProvenance;
        if (prov is null)
        {
            ContentStack.Children.Add(new TextBlock
            {
                Text = "No Git provenance available for this file.",
                FontSize = 12
            });
            return;
        }

        PromotedAheadBadge.Visibility = prov.IsPromotedAhead ? Visibility.Visible : Visibility.Collapsed;

        if (prov.LatestCommit is { } latest)
        {
            ContentStack.Children.Add(BuildCommitCard("LATEST COMMIT", latest, latest.IsPromoteCommit));
        }
        else
        {
            var tb = new TextBlock { Text = "This file has not been committed yet.", FontSize = 12, Margin = new Thickness(0, 0, 0, 10) };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            ContentStack.Children.Add(tb);
        }

        if (prov.LatestPromoteCommit is { } promote &&
            !string.Equals(promote.Hash, prov.LatestCommit?.Hash, StringComparison.OrdinalIgnoreCase))
        {
            ContentStack.Children.Add(BuildCommitCard("LATEST SANDBOX PROMOTION", promote, true));
        }

        if (prov.RecentCommits.Count > 0)
        {
            var header = new TextBlock
            {
                Text = "RECENT COMMITS",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 6, 0, 6)
            };
            header.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            ContentStack.Children.Add(header);

            foreach (var c in prov.RecentCommits.Take(10))
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                if (_vm.DocumentMode.SupportsCompareMode())
                {
                    var diffBtn = new Button
                    {
                        Content = "Diff",
                        Padding = new Thickness(8, 2, 8, 2),
                        FontSize = 10.5,
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    diffBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
                    var captured = c;
                    diffBtn.Click += (_, _) =>
                    {
                        var entry = new GitCommitEntry(captured.Hash, captured.ShortHash, captured.AuthorName, captured.Timestamp, captured.RelativeDate, captured.Subject, []);
                        _vm.CompareActiveFileCommitDiff(entry);
                        Close();
                    };
                    DockPanel.SetDock(diffBtn, Dock.Right);
                    row.Children.Add(diffBtn);
                }

                var shaBtn = new Button
                {
                    Content = c.ShortHash,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = $"Click to copy full SHA: {c.Hash}"
                };
                shaBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
                var sha = c.Hash;
                shaBtn.Click += (_, _) => _vm.CopyTextWithStatus(sha, $"commit SHA {c.ShortHash}");
                DockPanel.SetDock(shaBtn, Dock.Left);
                row.Children.Add(shaBtn);

                var info = new StackPanel();
                var subj = new TextBlock { Text = c.Subject, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
                subj.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                var meta = new TextBlock { Text = $"{c.AuthorName} \u00B7 {c.RelativeDate}", FontSize = 10 };
                meta.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                info.Children.Add(subj);
                info.Children.Add(meta);
                row.Children.Add(info);

                ContentStack.Children.Add(row);
            }
        }
    }

    private Border BuildCommitCard(string title, GitDetailedCommit commit, bool highlight)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 10),
            BorderThickness = new Thickness(1)
        };
        if (highlight)
        {
            card.Background = new SolidColorBrush(Color.FromArgb(26, 52, 211, 153));
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 52, 211, 153));
        }
        else
        {
            card.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");
        }

        var stack = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var shaBtn = new Button
        {
            Content = $"{commit.ShortHash}  ⧉",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(6, 1, 6, 1),
            ToolTip = $"Copy full SHA: {commit.Hash}"
        };
        shaBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        shaBtn.Click += (_, _) => _vm.CopyTextWithStatus(commit.Hash, $"commit SHA {commit.ShortHash}");
        DockPanel.SetDock(shaBtn, Dock.Right);
        top.Children.Add(shaBtn);

        var titleText = new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, highlight ? "AccentNominalBrush" : "SecondaryTextBrush");
        top.Children.Add(titleText);
        stack.Children.Add(top);

        var subj = new TextBlock { Text = commit.Subject, FontSize = 12, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap };
        subj.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        stack.Children.Add(subj);

        if (!string.IsNullOrEmpty(commit.PromotedFrom))
        {
            var fromText = new TextBlock
            {
                Text = $"Promoted from: {commit.PromotedFrom}",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10.5,
                Margin = new Thickness(0, 3, 0, 0)
            };
            fromText.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            stack.Children.Add(fromText);
        }

        var meta = new TextBlock
        {
            Text = $"{commit.AuthorName} \u00B7 {commit.RelativeDate} ({commit.IsoDate})",
            FontSize = 10,
            Margin = new Thickness(0, 3, 0, 0)
        };
        meta.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        stack.Children.Add(meta);

        card.Child = stack;
        return card;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
