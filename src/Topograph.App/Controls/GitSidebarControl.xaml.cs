using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class GitSidebarControl : UserControl
{
    private StudioViewModel? _vm;
    private bool _isChangesExpanded = true;
    private bool _isCommitsExpanded = true;
    private bool _isSyncingCommitMessage;

    public GitSidebarControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.GitStateChanged += () => RunOnUi(RefreshUI);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.CurrentFilePath)
                or nameof(StudioViewModel.IsLoadingGit)
                or nameof(StudioViewModel.GitShowDiagramsOnly)
                or nameof(StudioViewModel.GitHistoryScope)
                or nameof(StudioViewModel.IsRunningGitAction)
                or nameof(StudioViewModel.GitActionStatusText)
                or nameof(StudioViewModel.GitLastErrorMessage)
                or nameof(StudioViewModel.GitCommitMessage))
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

        bool isRepo = _vm.IsGitRepository;
        NotGitPanel.Visibility = isRepo ? Visibility.Collapsed : Visibility.Visible;
        GitActivePanel.Visibility = isRepo ? Visibility.Visible : Visibility.Collapsed;
        if (!isRepo) return;

        var snap = _vm.GitSnapshot;
        var branchLabel = snap.IsDetachedHead ? $"⎇ @{snap.BranchName}" : $"⎇ {snap.BranchName}";
        if (snap.AheadCount > 0 || snap.BehindCount > 0)
        {
            branchLabel += $" ↑{snap.AheadCount} ↓{snap.BehindCount}";
        }
        BranchBadgeText.Text = branchLabel;
        BranchBadgeText.ToolTip = snap.RepoRootPath;

        bool busy = _vm.IsRunningGitAction;
        FetchButton.IsEnabled = snap.HasRemote && !busy;
        PullButton.IsEnabled = snap.HasRemote && !busy;
        PullButtonLabel.Text = snap.BehindCount > 0 ? $"↓{snap.BehindCount}" : "↓";
        PushButton.IsEnabled = _vm.CanGitPush;
        PushButtonLabel.Text = snap.AheadCount > 0 ? $"↑{snap.AheadCount}" : "↑";

        GitDiagFilterToggle.IsChecked = _vm.GitShowDiagramsOnly;
        RefreshGitButton.IsEnabled = !_vm.IsLoadingGit && !busy;
        CompareActiveHeadButton.IsEnabled = _vm.CanCompareActiveWithGitHead;
        StageAllButton.IsEnabled = !busy && _vm.GitWorkingChangesCount > 0;

        if (!_isSyncingCommitMessage && CommitMessageBox.Text != _vm.GitCommitMessage)
        {
            _isSyncingCommitMessage = true;
            CommitMessageBox.Text = _vm.GitCommitMessage;
            _isSyncingCommitMessage = false;
        }
        CommitButton.IsEnabled = _vm.CanGitCommit;
        CommitAndPushButton.IsEnabled = _vm.CanGitCommit && snap.HasRemote && !snap.IsDetachedHead;

        if (busy && !string.IsNullOrEmpty(_vm.GitActionStatusText))
        {
            GitRunningBanner.Visibility = Visibility.Visible;
            GitRunningText.Text = _vm.GitActionStatusText;
        }
        else
        {
            GitRunningBanner.Visibility = Visibility.Collapsed;
        }

        if (!string.IsNullOrEmpty(_vm.GitLastErrorMessage))
        {
            GitErrorBanner.Visibility = Visibility.Visible;
            GitErrorText.Text = _vm.GitLastErrorMessage;
        }
        else
        {
            GitErrorBanner.Visibility = Visibility.Collapsed;
        }

        BuildChangesList();
        BuildCommitsList();
    }

    private void BuildChangesList()
    {
        if (_vm is null) return;
        ChangesChevronText.Text = _isChangesExpanded ? "▾ " : "▸ ";

        var staged = _vm.StagedGitChanges;
        StagedSectionPanel.Visibility = staged.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        StagedCountText.Text = staged.Count.ToString();
        StagedHostPanel.Children.Clear();
        var activeCanon = _vm.CurrentFilePath is not null ? WorkspaceScanner.CanonicalPath(_vm.CurrentFilePath) : null;
        foreach (var change in staged)
        {
            bool isActive = activeCanon == change.CanonicalPath;
            StagedHostPanel.Children.Add(MakeChangedFileButton(change, isActive, isStagedRow: true));
        }

        var unstaged = _vm.UnstagedGitChanges;
        var total = _vm.GitWorkingChangesCount;
        ChangesCountText.Text = unstaged.Count.ToString();
        ChangesHostPanel.Children.Clear();
        ChangesHostPanel.Visibility = _isChangesExpanded ? Visibility.Visible : Visibility.Collapsed;
        if (!_isChangesExpanded) return;

        if (total == 0)
        {
            ChangesHostPanel.Children.Add(MakeMutedHint("Working tree clean"));
            return;
        }
        if (unstaged.Count == 0 && staged.Count == 0)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 4, 8, 4) };
            row.Children.Add(MakeMutedHint($"{total} non-diagram change(s) hidden  "));
            var showAllBtn = new Button { Content = "Show All", FontSize = 10.5 };
            showAllBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            showAllBtn.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
            showAllBtn.Click += (_, _) => _vm.GitShowDiagramsOnly = false;
            row.Children.Add(showAllBtn);
            ChangesHostPanel.Children.Add(row);
            return;
        }
        if (unstaged.Count == 0)
        {
            ChangesHostPanel.Children.Add(MakeMutedHint("No unstaged changes"));
            return;
        }

        foreach (var change in unstaged)
        {
            bool isActive = activeCanon == change.CanonicalPath;
            ChangesHostPanel.Children.Add(MakeChangedFileButton(change, isActive, isStagedRow: false));
        }
    }

    private void BuildCommitsList()
    {
        if (_vm is null) return;
        CommitsChevronText.Text = _isCommitsExpanded ? "▾ " : "▸ ";
        bool isFileScope = _vm.GitHistoryScope == GitHistoryScope.File;

        ScopeFileBtn.SetResourceReference(Control.ForegroundProperty, isFileScope ? "AccentBrush" : "SecondaryTextBrush");
        ScopeFileBtn.FontWeight = isFileScope ? FontWeights.Bold : FontWeights.Normal;
        ScopeRepoBtn.SetResourceReference(Control.ForegroundProperty, !isFileScope ? "AccentBrush" : "SecondaryTextBrush");
        ScopeRepoBtn.FontWeight = !isFileScope ? FontWeights.Bold : FontWeights.Normal;

        CommitsHostPanel.Visibility = _isCommitsExpanded ? Visibility.Visible : Visibility.Collapsed;
        ActiveFileHistorySubtitle.Visibility = (_isCommitsExpanded && isFileScope) ? Visibility.Visible : Visibility.Collapsed;
        CommitsHostPanel.Children.Clear();
        if (!_isCommitsExpanded) return;

        if (isFileScope)
        {
            if (_vm.CurrentFilePath is null)
            {
                ActiveFileHistorySubtitle.Text = "No active file";
                CommitsHostPanel.Children.Add(MakeMutedHint("Open a tracked diagram file to see its commit timeline."));
                return;
            }
            ActiveFileHistorySubtitle.Text = Path.GetFileName(_vm.CurrentFilePath) + (_vm.IsLoadingActiveFileCommits ? "  (loading…)" : string.Empty);

            if (_vm.ActiveFileGitCommits.Count == 0 && !_vm.IsLoadingActiveFileCommits)
            {
                CommitsHostPanel.Children.Add(MakeMutedHint(_vm.GitRelativePathForActiveFile is null
                    ? "File is outside Git repository"
                    : "No commits yet for this file"));
                return;
            }

            foreach (var commit in _vm.ActiveFileGitCommits)
            {
                CommitsHostPanel.Children.Add(MakeFileCommitRow(commit));
            }
        }
        else
        {
            if (_vm.GitSnapshot.RecentCommits.Count == 0)
            {
                CommitsHostPanel.Children.Add(MakeMutedHint("No commits in repository"));
                return;
            }

            foreach (var commit in _vm.GitSnapshot.RecentCommits)
            {
                CommitsHostPanel.Children.Add(MakeRepoCommitBlock(commit));
            }
        }
    }

    private FrameworkElement MakeChangedFileButton(GitChangedFile change, bool isActive, bool isStagedRow)
    {
        var dock = new DockPanel();
        var effectiveStatus = isStagedRow
            ? (change.StagedStatus ?? change.EffectiveStatus)
            : (change.UnstagedStatus ?? change.EffectiveStatus);

        var badge = new TextBlock
        {
            Text = effectiveStatus.BadgeLetter(),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 11,
            Margin = new Thickness(4, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        badge.SetResourceReference(TextBlock.ForegroundProperty, StatusBrushResource(effectiveStatus));
        DockPanel.SetDock(badge, Dock.Right);
        dock.Children.Add(badge);

        if (isStagedRow)
        {
            var unstageBtn = new Button
            {
                Content = "−",
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Unstage file"
            };
            unstageBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            unstageBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _vm?.GitUnstageFile(change);
            };
            DockPanel.SetDock(unstageBtn, Dock.Right);
            dock.Children.Add(unstageBtn);
        }
        else
        {
            var stageBtn = new Button
            {
                Content = "+",
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Stage file"
            };
            stageBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            stageBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _vm?.GitStageFile(change);
            };
            DockPanel.SetDock(stageBtn, Dock.Right);
            dock.Children.Add(stageBtn);

            var discardBtn = new Button
            {
                Content = "↺",
                FontWeight = FontWeights.Bold,
                FontSize = 10.5,
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(2, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = change.EffectiveStatus == GitChangeStatus.Untracked ? "Delete untracked file" : "Discard changes"
            };
            discardBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            discardBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _vm?.GitDiscardFile(change);
            };
            DockPanel.SetDock(discardBtn, Dock.Right);
            dock.Children.Add(discardBtn);
        }

        var icon = new TextBlock
        {
            Text = change.IsBpmnFile ? "⬡" : (change.IsPlantUmlFile ? "◈" : "▤"),
            FontSize = 11,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, change.IsBpmnFile ? "AccentAmberBrush" : (change.IsPlantUmlFile ? "AccentBrush" : "SecondaryTextBrush"));
        DockPanel.SetDock(icon, Dock.Left);
        dock.Children.Add(icon);

        var textStack = new StackPanel();
        var nameBlock = new TextBlock
        {
            Text = change.FileName,
            FontSize = 11.5,
            FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        nameBlock.SetResourceReference(TextBlock.ForegroundProperty, effectiveStatus == GitChangeStatus.Deleted ? "SecondaryTextBrush" : "PrimaryTextBrush");
        if (effectiveStatus == GitChangeStatus.Deleted)
        {
            nameBlock.TextDecorations = TextDecorations.Strikethrough;
        }
        textStack.Children.Add(nameBlock);

        if (!string.IsNullOrEmpty(change.DirectoryPath))
        {
            var dirBlock = new TextBlock
            {
                Text = change.DirectoryPath,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            dirBlock.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            textStack.Children.Add(dirBlock);
        }
        dock.Children.Add(textStack);

        var btn = new Button
        {
            Content = dock,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 4, 6, 4),
            Margin = new Thickness(0, 1, 0, 1),
            ToolTip = change.IsDiagramFile
                ? $"Click to compare HEAD \u2192 {change.FileName} in Overlay Mode"
                : "Click to open file"
        };
        btn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        if (isActive)
        {
            btn.SetResourceReference(Control.BackgroundProperty, "AccentTintBrush");
        }
        btn.Click += (_, _) => _vm?.CompareWorkingChangeWithGitHead(change);

        var ctx = new ContextMenu();
        if (isStagedRow)
        {
            var unstageMenu = new MenuItem { Header = "Unstage Changes" };
            unstageMenu.Click += (_, _) => _vm?.GitUnstageFile(change);
            ctx.Items.Add(unstageMenu);
        }
        else
        {
            var stageMenu = new MenuItem { Header = "Stage Changes" };
            stageMenu.Click += (_, _) => _vm?.GitStageFile(change);
            ctx.Items.Add(stageMenu);

            var discardMenu = new MenuItem { Header = effectiveStatus == GitChangeStatus.Untracked ? "Delete Untracked File\u2026" : "Discard Changes\u2026" };
            discardMenu.Click += (_, _) => _vm?.GitDiscardFile(change);
            ctx.Items.Add(discardMenu);
        }
        ctx.Items.Add(new Separator());
        if (change.IsDiagramFile)
        {
            var cmp = new MenuItem { Header = "Compare with Git HEAD" };
            cmp.Click += (_, _) => _vm?.CompareWorkingChangeWithGitHead(change);
            ctx.Items.Add(cmp);
        }
        if (File.Exists(change.FullPath))
        {
            var open = new MenuItem { Header = "Open in Editor" };
            open.Click += (_, _) => _vm?.OpenFile(change.FullPath);
            ctx.Items.Add(open);

            var rev = new MenuItem { Header = "Reveal in Explorer" };
            rev.Click += (_, _) => _vm?.OpenInExplorer(change.FullPath);
            ctx.Items.Add(rev);
        }
        btn.ContextMenu = ctx;
        return btn;
    }

    private FrameworkElement MakeFileCommitRow(GitCommitEntry commit)
    {
        var dock = new DockPanel();

        var diffBtn = new Button
        {
            Content = "Δ",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 10.5,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Inspect commit diff (Parent \u2192 Commit)"
        };
        diffBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
        diffBtn.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
        diffBtn.Click += (_, e) =>
        {
            e.Handled = true;
            _vm?.CompareActiveFileCommitDiff(commit);
        };
        DockPanel.SetDock(diffBtn, Dock.Right);
        dock.Children.Add(diffBtn);

        var infoStack = new StackPanel();
        var topRow = new StackPanel { Orientation = Orientation.Horizontal };
        topRow.Children.Add(MakeHashPill(commit.ShortHash));
        var dateText = new TextBlock
        {
            Text = commit.RelativeDate,
            FontSize = 10,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        dateText.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        topRow.Children.Add(dateText);
        infoStack.Children.Add(topRow);

        var subj = new TextBlock
        {
            Text = commit.Subject,
            FontSize = 11.5,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 1)
        };
        subj.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        infoStack.Children.Add(subj);

        var author = new TextBlock
        {
            Text = commit.AuthorName,
            FontSize = 10
        };
        author.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        infoStack.Children.Add(author);

        dock.Children.Add(infoStack);

        var btn = new Button
        {
            Content = dock,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 5, 8, 5),
            Margin = new Thickness(0, 1, 0, 1),
            ToolTip = $"Click to compare {commit.ShortHash} \u2192 Active diagram"
        };
        btn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        btn.Click += (_, _) => _vm?.CompareActiveWithGitCommit(commit);

        var ctx = new ContextMenu();
        var cmpActive = new MenuItem { Header = $"Compare {commit.ShortHash} vs. Active Diagram" };
        cmpActive.Click += (_, _) => _vm?.CompareActiveWithGitCommit(commit);
        ctx.Items.Add(cmpActive);
        var cmpDiff = new MenuItem { Header = $"Inspect Commit Diff (Parent \u2192 {commit.ShortHash})" };
        cmpDiff.Click += (_, _) => _vm?.CompareActiveFileCommitDiff(commit);
        ctx.Items.Add(cmpDiff);
        ctx.Items.Add(new Separator());
        var copyHash = new MenuItem { Header = "Copy Commit Hash" };
        copyHash.Click += (_, _) => Clipboard.SetText(commit.Hash);
        ctx.Items.Add(copyHash);
        btn.ContextMenu = ctx;

        return btn;
    }

    private FrameworkElement MakeRepoCommitBlock(GitCommitEntry commit)
    {
        var container = new StackPanel();
        bool expanded = _vm is not null && _vm.IsGitCommitExpanded(commit.Hash);

        var dock = new DockPanel();
        var chev = new TextBlock
        {
            Text = expanded ? "▾" : "▸",
            FontSize = 10.5,
            Margin = new Thickness(0, 1, 6, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        chev.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        DockPanel.SetDock(chev, Dock.Left);
        dock.Children.Add(chev);

        var stack = new StackPanel();
        var topRow = new StackPanel { Orientation = Orientation.Horizontal };
        topRow.Children.Add(MakeHashPill(commit.ShortHash));
        foreach (var r in commit.Refs.Take(2))
        {
            var refPill = new Border
            {
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            refPill.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
            var refTxt = new TextBlock
            {
                Text = r,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9,
                FontWeight = FontWeights.SemiBold
            };
            refTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            refPill.Child = refTxt;
            topRow.Children.Add(refPill);
        }
        var dateTxt = new TextBlock
        {
            Text = commit.RelativeDate,
            FontSize = 9.5,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        dateTxt.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        topRow.Children.Add(dateTxt);
        stack.Children.Add(topRow);

        var subj = new TextBlock
        {
            Text = commit.Subject,
            FontSize = 11.5,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 1)
        };
        subj.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        stack.Children.Add(subj);

        var author = new TextBlock
        {
            Text = commit.AuthorName,
            FontSize = 10
        };
        author.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        stack.Children.Add(author);

        dock.Children.Add(stack);

        var headerBtn = new Button
        {
            Content = dock,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 5, 8, 5),
            Margin = new Thickness(0, 1, 0, 1)
        };
        headerBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        headerBtn.Click += (_, _) => _vm?.ToggleGitCommitExpanded(commit.Hash);

        var ctx = new ContextMenu();
        var copyHash = new MenuItem { Header = "Copy Commit Hash" };
        copyHash.Click += (_, _) => Clipboard.SetText(commit.Hash);
        ctx.Items.Add(copyHash);
        var copyMsg = new MenuItem { Header = "Copy Commit Message" };
        copyMsg.Click += (_, _) => Clipboard.SetText(commit.Subject);
        ctx.Items.Add(copyMsg);
        headerBtn.ContextMenu = ctx;
        container.Children.Add(headerBtn);

        if (expanded && _vm is not null)
        {
            if (_vm.IsGitCommitLoading(commit.Hash))
            {
                container.Children.Add(MakeMutedHint("Loading changed files…", 22));
            }
            else
            {
                var visibleFiles = _vm.VisibleCommitFiles(commit.Hash);
                var totalFiles = _vm.TotalCommitFilesCount(commit.Hash);
                if (totalFiles == 0)
                {
                    container.Children.Add(MakeMutedHint("No file changes recorded", 22));
                }
                else if (visibleFiles.Count == 0)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 2, 8, 4) };
                    row.Children.Add(MakeMutedHint($"{totalFiles} non-diagram file(s)  ", 0));
                    var showBtn = new Button { Content = "Show All", FontSize = 10 };
                    showBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
                    showBtn.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
                    showBtn.Click += (_, _) => _vm.GitShowDiagramsOnly = false;
                    row.Children.Add(showBtn);
                    container.Children.Add(row);
                }
                else
                {
                    foreach (var file in visibleFiles)
                    {
                        container.Children.Add(MakeCommitFileRow(commit, file));
                    }
                }
            }
        }

        return container;
    }

    private FrameworkElement MakeCommitFileRow(GitCommitEntry commit, GitCommitFileChange file)
    {
        var dock = new DockPanel();
        var statusTxt = new TextBlock
        {
            Text = file.Status.BadgeLetter(),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 10.5,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        statusTxt.SetResourceReference(TextBlock.ForegroundProperty, StatusBrushResource(file.Status));
        DockPanel.SetDock(statusTxt, Dock.Right);
        dock.Children.Add(statusTxt);

        var icon = new TextBlock
        {
            Text = file.IsBpmnFile ? "⬡" : (file.IsPlantUmlFile ? "◈" : "▤"),
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, file.IsBpmnFile ? "AccentAmberBrush" : (file.IsPlantUmlFile ? "AccentBrush" : "TertiaryTextBrush"));
        DockPanel.SetDock(icon, Dock.Left);
        dock.Children.Add(icon);

        var nameTxt = new TextBlock
        {
            Text = file.FileName,
            FontSize = 11.5,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        nameTxt.SetResourceReference(TextBlock.ForegroundProperty, file.Status == GitChangeStatus.Deleted ? "SecondaryTextBrush" : "PrimaryTextBrush");
        if (file.Status == GitChangeStatus.Deleted)
        {
            nameTxt.TextDecorations = TextDecorations.Strikethrough;
        }
        dock.Children.Add(nameTxt);

        var btn = new Button
        {
            Content = dock,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(22, 3, 8, 3),
            ToolTip = file.IsDiagramFile
                ? $"Click to inspect commit diff (Parent \u2192 {commit.ShortHash})"
                : "Click to open file"
        };
        btn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
        btn.Click += (_, _) => _vm?.CompareCommitFileDiff(commit, file);

        var ctx = new ContextMenu();
        if (file.IsDiagramFile)
        {
            var cmpDiff = new MenuItem { Header = "Inspect Commit Diff (Parent \u2192 Commit)" };
            cmpDiff.Click += (_, _) => _vm?.CompareCommitFileDiff(commit, file);
            ctx.Items.Add(cmpDiff);

            if (File.Exists(file.FullPath))
            {
                var cmpWork = new MenuItem { Header = "Compare Commit vs. Working File" };
                cmpWork.Click += (_, _) => _vm?.CompareCommitFileWithWorking(commit, file);
                ctx.Items.Add(cmpWork);
            }
        }
        if (File.Exists(file.FullPath))
        {
            var openWork = new MenuItem { Header = "Open Working File" };
            openWork.Click += (_, _) => _vm?.OpenFile(file.FullPath);
            ctx.Items.Add(openWork);
        }
        btn.ContextMenu = ctx;
        return btn;
    }

    private static Border MakeHashPill(string shortHash)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center
        };
        border.SetResourceReference(Border.BackgroundProperty, "AccentTintBrush");
        var txt = new TextBlock
        {
            Text = shortHash,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold
        };
        txt.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        border.Child = txt;
        return border;
    }

    private static TextBlock MakeMutedHint(string text, double leftMargin = 12)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(leftMargin, 4, 8, 6)
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
        return tb;
    }

    private static string StatusBrushResource(GitChangeStatus status) => status switch
    {
        GitChangeStatus.Modified => "AccentAmberBrush",
        GitChangeStatus.Added or GitChangeStatus.Untracked => "AccentNominalBrush",
        GitChangeStatus.Deleted => "AccentDangerBrush",
        GitChangeStatus.Renamed => "AccentBrush",
        GitChangeStatus.Conflicted => "AccentAmberBrush",
        _ => "SecondaryTextBrush"
    };

    private void OnRefreshGitClick(object sender, RoutedEventArgs e) => _vm?.RefreshGitStatus();
    private void OnFetchClick(object sender, RoutedEventArgs e) => _vm?.GitFetch();
    private void OnPullClick(object sender, RoutedEventArgs e) => _vm?.GitPull();
    private void OnPushClick(object sender, RoutedEventArgs e) => _vm?.GitPush();
    private void OnStageAllClick(object sender, RoutedEventArgs e) => _vm?.GitStageAll();
    private void OnUnstageAllClick(object sender, RoutedEventArgs e) => _vm?.GitUnstageAll();
    private void OnCommitClick(object sender, RoutedEventArgs e) => _vm?.GitCommit(andPush: false);
    private void OnCommitAndPushClick(object sender, RoutedEventArgs e) => _vm?.GitCommit(andPush: true);
    private void OnDismissGitErrorClick(object sender, RoutedEventArgs e) => _vm?.DismissGitError();

    private void OnCommitMessageChanged(object sender, TextChangedEventArgs e)
    {
        if (_isSyncingCommitMessage || _vm is null) return;
        _isSyncingCommitMessage = true;
        _vm.GitCommitMessage = CommitMessageBox.Text;
        _isSyncingCommitMessage = false;
    }

    private void OnCommitMessageKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            e.Handled = true;
            _vm?.GitCommit(andPush: false);
        }
    }

    private void OnBranchButtonClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var menu = new ContextMenu();
        foreach (var branch in _vm.GitSnapshot.LocalBranches)
        {
            var item = new MenuItem
            {
                Header = branch == _vm.GitSnapshot.BranchName ? $"\u2713 {branch}" : branch,
                IsEnabled = branch != _vm.GitSnapshot.BranchName
            };
            item.Click += (_, _) => _vm.GitSwitchBranch(branch);
            menu.Items.Add(item);
        }
        if (_vm.GitSnapshot.LocalBranches.Count > 0)
        {
            menu.Items.Add(new Separator());
        }
        var newBranch = new MenuItem { Header = "+ Create New Branch\u2026" };
        newBranch.Click += (_, _) => _vm.PromptGitNewBranch();
        menu.Items.Add(newBranch);

        menu.PlacementTarget = BranchButton;
        menu.IsOpen = true;
    }

    private void OnGitDiagFilterClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) _vm.GitShowDiagramsOnly = GitDiagFilterToggle.IsChecked == true;
    }
    private void OnCompareActiveHeadClick(object sender, RoutedEventArgs e) => _vm?.CompareActiveWithGitHead();
    private void OnToggleChangesSectionClick(object sender, RoutedEventArgs e)
    {
        _isChangesExpanded = !_isChangesExpanded;
        BuildChangesList();
    }
    private void OnToggleCommitsSectionClick(object sender, RoutedEventArgs e)
    {
        _isCommitsExpanded = !_isCommitsExpanded;
        BuildCommitsList();
    }
    private void OnScopeFileClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) _vm.GitHistoryScope = GitHistoryScope.File;
    }
    private void OnScopeRepoClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) _vm.GitHistoryScope = GitHistoryScope.Repo;
    }
}
