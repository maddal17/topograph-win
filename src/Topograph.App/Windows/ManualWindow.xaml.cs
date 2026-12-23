using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class ManualWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly PlantUmlRenderService _renderService;
    private readonly string? _manualDir;
    private readonly List<ManualChapterEntry> _allChapters;
    private List<ManualChapterEntry> _filteredChapters = [];
    private ulong _docRevision;
    private ulong _embedRevision;
    private CancellationTokenSource? _embedCts;

    internal Controls.MarkdownPreviewControl PreviewControl => ChapterPreview;

    public ManualWindow(StudioViewModel vm, PlantUmlRenderService? renderService = null, string? initialChapterId = null)
    {
        _vm = vm;
        _renderService = renderService ?? vm.SharedRenderService;
        _manualDir = ManualCatalog.ResolveManualDirectory();
        _allChapters = ManualCatalog.LoadChapters(_manualDir);
        _filteredChapters = [.. _allChapters];

        InitializeComponent();
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            RebuildChapterList();
            if (!string.IsNullOrEmpty(initialChapterId))
                SelectChapter(initialChapterId);
            else if (_filteredChapters.Count > 0)
                ChaptersListBox.SelectedIndex = 0;
        };
        Closed += (_, _) =>
        {
            _embedCts?.Cancel();
            _embedCts?.Dispose();
            _embedCts = null;
            ChapterPreview.DisposeWebView();
        };
    }

    public bool SelectChapter(string chapterId)
    {
        int idx = _filteredChapters.FindIndex(c => string.Equals(c.Id, chapterId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            ManualSearchBox.Text = string.Empty;
            _filteredChapters = [.. _allChapters];
            RebuildChapterList();
            idx = _filteredChapters.FindIndex(c => string.Equals(c.Id, chapterId, StringComparison.OrdinalIgnoreCase));
        }
        if (idx < 0) return false;
        ChaptersListBox.SelectedIndex = idx;
        return true;
    }

    private void RebuildChapterList()
    {
        ChaptersListBox.Items.Clear();
        for (int i = 0; i < _filteredChapters.Count; i++)
        {
            var ch = _filteredChapters[i];
            var sp = new StackPanel { Margin = new Thickness(6, 5, 6, 5) };
            var titleTb = new TextBlock
            {
                Text = $"{i + 1}. {ch.Title}",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            titleTb.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            var sumTb = new TextBlock
            {
                Text = ch.Summary,
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };
            sumTb.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            sp.Children.Add(titleTb);
            sp.Children.Add(sumTb);

            var item = new ListBoxItem { Content = sp, Tag = ch, Padding = new Thickness(2) };
            ChaptersListBox.Items.Add(item);
        }
    }

    private void OnChapterSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ChaptersListBox.SelectedItem is not ListBoxItem { Tag: ManualChapterEntry ch }) return;
        int idx = _filteredChapters.IndexOf(ch);
        PrevChapterBtn.IsEnabled = idx > 0;
        NextChapterBtn.IsEnabled = idx >= 0 && idx < _filteredChapters.Count - 1;

        ChapterTitleText.Text = ch.Title;
        ChapterSummaryText.Text = ch.Summary;

        var md = ManualCatalog.LoadChapterContent(ch, _manualDir);
        _docRevision++;
        _embedCts?.Cancel();
        var blocks = MarkdownPlantUmlSupport.ExtractBlocks(md);
        var entries = blocks.Select(b => new MarkdownEmbeddedDiagramEntry(b.Index, b.ContentHash, null, null, b.StartLine, Pending: true)).ToList();
        var initialEmbedJson = JsonSerializer.Serialize(entries);
        _embedRevision++;

        ChapterPreview.UpdateState(
            md,
            null,
            $"manual-{ch.Id}",
            _docRevision,
            100,
            _vm.CanvasBackdrop,
            Guid.Empty,
            initialEmbedJson,
            _embedRevision);

        if (blocks.Count > 0)
        {
            _embedCts = new CancellationTokenSource();
            var token = _embedCts.Token;
            var chapterId = ch.Id;
            var docRev = _docRevision;
            _ = Task.Run(async () =>
            {
                foreach (var block in blocks)
                {
                    if (token.IsCancellationRequested) return;
                    MarkdownEmbeddedDiagramEntry updated;
                    try
                    {
                        var res = await _renderService.RenderSvgAsync(block.NormalizedSource, null, token).ConfigureAwait(false);
                        updated = res.SyntaxError is { } synErr
                            ? new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, null, synErr.Message, block.StartLine, false)
                            : new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, res.SvgString, null, block.StartLine, false);
                    }
                    catch (OperationCanceledException) { return; }
                    catch (Exception ex)
                    {
                        updated = new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, null, ex.Message, block.StartLine, false);
                    }

                    int pos = entries.FindIndex(x => x.Index == block.Index);
                    if (pos >= 0) entries[pos] = updated;
                    var jsonSnap = JsonSerializer.Serialize(entries);
                    _ = Dispatcher.BeginInvoke(() =>
                    {
                        if (token.IsCancellationRequested || _docRevision != docRev) return;
                        _embedRevision++;
                        ChapterPreview.UpdateState(
                            md,
                            null,
                            $"manual-{chapterId}",
                            docRev,
                            100,
                            _vm.CanvasBackdrop,
                            Guid.Empty,
                            jsonSnap,
                            _embedRevision);
                    });
                }
            }, token);
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        var q = ManualSearchBox.Text;
        _filteredChapters = ManualCatalog.SearchChapters(_allChapters, q, _manualDir);
        RebuildChapterList();
        if (_filteredChapters.Count > 0)
            ChaptersListBox.SelectedIndex = 0;
    }

    private void OnPrevClick(object sender, RoutedEventArgs e)
    {
        if (ChaptersListBox.SelectedIndex > 0)
            ChaptersListBox.SelectedIndex--;
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (ChaptersListBox.SelectedIndex >= 0 && ChaptersListBox.SelectedIndex < _filteredChapters.Count - 1)
            ChaptersListBox.SelectedIndex++;
    }
}
