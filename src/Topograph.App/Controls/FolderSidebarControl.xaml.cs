using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class FolderSidebarControl : UserControl
{
    private StudioViewModel? _vm;
    private bool _isUpdatingSelection;
    private bool _isOpenEditorsExpanded = true;
    private bool _isPinnedExpanded = true;

    public FolderSidebarControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        GitSidebar.Bind(viewModel);
        _vm.VisibleWorkspaceEntries.CollectionChanged += (_, _) => RunOnUi(RebuildRows);
        _vm.OpenEditorsChanged += () => RunOnUi(RebuildOpenEditors);
        _vm.GitStateChanged += () => RunOnUi(RefreshHeaderAndRows);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.WorkspaceFolderPath)
                or nameof(StudioViewModel.WorkspaceScanResult)
                or nameof(StudioViewModel.HasAnyUnsavedChanges)
                or nameof(StudioViewModel.UnsavedBufferCount)
                or nameof(StudioViewModel.HasActiveDocument)
                or nameof(StudioViewModel.FocusedTreeEntryId)
                or nameof(StudioViewModel.FilterPlantUmlOnly)
                or nameof(StudioViewModel.ExplorerFileTypeFilter)
                or nameof(StudioViewModel.ExplorerViewMode)
                or nameof(StudioViewModel.ExplorerScopeFilter)
                or nameof(StudioViewModel.PinnedFilePaths)
                or nameof(StudioViewModel.IsCompareModeActive)
                or nameof(StudioViewModel.CompareBaseDescriptor)
                or nameof(StudioViewModel.SidebarTab)
                or nameof(StudioViewModel.IsGitRepository)
                or nameof(StudioViewModel.GitWorkingChangesCount))
            {
                RunOnUi(RefreshHeaderAndRows);
            }
        };
        RefreshHeaderAndRows();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.BeginInvoke(action);
    }

    private void RefreshHeaderAndRows()
    {
        if (_vm is null) return;

        RebuildOpenEditors();

        bool hasFolder = _vm.WorkspaceFolderPath is not null;
        WorkspacePanel.Visibility = hasFolder ? Visibility.Visible : Visibility.Collapsed;
        EmptyStatePanel.Visibility = hasFolder ? Visibility.Collapsed : Visibility.Visible;

        bool isGitTab = _vm.SidebarTab == SidebarTab.Git;
        FilesTabContentGrid.Visibility = isGitTab ? Visibility.Collapsed : Visibility.Visible;
        GitSidebar.Visibility = isGitTab ? Visibility.Visible : Visibility.Collapsed;

        FilesTabBtn.SetResourceReference(Control.ForegroundProperty, !isGitTab ? "AccentBrush" : "SecondaryTextBrush");
        FilesTabBtn.FontWeight = !isGitTab ? FontWeights.Bold : FontWeights.Normal;
        GitTabText.SetResourceReference(TextBlock.ForegroundProperty, isGitTab ? "AccentBrush" : "SecondaryTextBrush");
        GitTabText.FontWeight = isGitTab ? FontWeights.Bold : FontWeights.Normal;

        int gitChanges = _vm.IsGitRepository ? _vm.GitWorkingChangesCount : 0;
        GitTabBadge.Visibility = gitChanges > 0 ? Visibility.Visible : Visibility.Collapsed;
        GitTabBadgeText.Text = gitChanges.ToString();

        SaveButton.IsEnabled = _vm.HasAnyUnsavedChanges;
        SaveButtonLabel.Text = _vm.UnsavedBufferCount > 1 ? $"Save All ({_vm.UnsavedBufferCount})" : "Save";

        if (hasFolder && _vm.WorkspaceFolderPath is { } wsPath)
        {
            WorkspaceNameText.Text = Path.GetFileName(wsPath);
            if (_vm.WorkspaceScanResult is { } scan)
            {
                FooterStatsText.Text = $"{scan.PlantUmlFiles} diagrams • {scan.TotalFiles} files";
            }
        }

        bool isFiltered = _vm.ExplorerFileTypeFilter != WorkspaceFileTypeFilter.All;
        FilterTypeLabel.Text = isFiltered ? _vm.ExplorerFileTypeFilter.ShortLabel() : string.Empty;
        FilterTypeLabel.Visibility = isFiltered ? Visibility.Visible : Visibility.Collapsed;
        FilterTypeButton.SetResourceReference(StyleProperty, isFiltered ? "AccentButtonStyle" : "BlueprintButtonStyle");
        FilterTypeButton.ToolTip = $"Filter Explorer by File Type ({_vm.ExplorerFileTypeFilter.DisplayName()})";

        bool isExtended = _vm.ExplorerViewMode == ExplorerViewMode.Extended;
        ExplorerViewModeIcon.Text = isExtended ? "▤" : "☰";
        ExplorerViewModeButton.SetResourceReference(Control.ForegroundProperty, isExtended ? "AccentBrush" : "SecondaryTextBrush");
        ExplorerViewModeButton.ToolTip = isExtended ? "Switch to Compact File View" : "Switch to Extended File View (Date & Commit)";

        UpdateScopeButtons();
        RebuildPinnedFiles();
        RebuildRows();
    }

    private void UpdateScopeButtons()
    {
        if (_vm is null) return;
        var scope = _vm.ExplorerScopeFilter;
        void StyleBtn(Button btn, bool active)
        {
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
            btn.SetResourceReference(Control.ForegroundProperty, active ? "AccentBrush" : "SecondaryTextBrush");
            if (active) btn.SetResourceReference(Control.BackgroundProperty, "AccentTintBrush");
            else btn.Background = Brushes.Transparent;
        }
        StyleBtn(ScopeAllBtn, scope == WorkspaceScopeFilter.All);
        StyleBtn(ScopeMainBtn, scope == WorkspaceScopeFilter.Canonical);
        StyleBtn(ScopeSandboxBtn, scope == WorkspaceScopeFilter.Sandbox);
    }

    private void RebuildPinnedFiles()
    {
        if (_vm is null) return;
        var pinned = _vm.PinnedFilePaths;
        PinnedFilesSection.Visibility = pinned.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PinnedChevron.Text = _isPinnedExpanded ? "▾ " : "▸ ";
        PinnedCountText.Text = $" {pinned.Count}";
        PinnedHostPanel.Visibility = _isPinnedExpanded ? Visibility.Visible : Visibility.Collapsed;
        PinnedHostPanel.Children.Clear();
        if (!_isPinnedExpanded || pinned.Count == 0) return;

        foreach (var path in pinned)
        {
            var dock = new DockPanel();
            if (_vm.IsSandboxFile(path))
            {
                var sb = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(4, 0, 4, 0),
                    Margin = new Thickness(4, 0, 0, 0),
                    Background = new SolidColorBrush(Color.FromArgb(40, 245, 158, 11)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                sb.Child = new TextBlock { Text = "S", FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11)) };
                DockPanel.SetDock(sb, Dock.Right);
                dock.Children.Add(sb);
            }
            var pinIcon = new TextBlock { Text = "\u2316 ", FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            pinIcon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            DockPanel.SetDock(pinIcon, Dock.Left);
            dock.Children.Add(pinIcon);

            var nameTxt = new TextBlock { Text = Path.GetFileName(path), FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            nameTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            dock.Children.Add(nameTxt);

            var btn = new Button
            {
                Content = dock,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 2, 4, 2),
                Margin = new Thickness(0, 1, 0, 1),
                ToolTip = _vm.RelativeWorkspacePath(path)
            };
            btn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            var capturedPath = path;
            btn.Click += (_, _) => _vm.OpenFile(capturedPath, asPreview: true);
            var ctx = new ContextMenu();
            var unpin = new MenuItem { Header = "Unpin File" };
            unpin.Click += (_, _) => _vm.TogglePinned(capturedPath);
            ctx.Items.Add(unpin);
            var reveal = new MenuItem { Header = "Reveal in Explorer" };
            reveal.Click += (_, _) => _vm.OpenInExplorer(capturedPath);
            ctx.Items.Add(reveal);
            btn.ContextMenu = ctx;
            PinnedHostPanel.Children.Add(btn);
        }
    }

    private void RebuildOpenEditors()
    {
        if (_vm is null) return;
        var items = _vm.OpenEditorsList;
        OpenEditorsSection.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        OpenEditorsCountText.Text = items.Count.ToString();
        OpenEditorsChevron.Text = _isOpenEditorsExpanded ? "▾ " : "▸ ";
        OpenEditorsHostPanel.Visibility = _isOpenEditorsExpanded ? Visibility.Visible : Visibility.Collapsed;
        OpenEditorsHostPanel.Children.Clear();
        if (!_isOpenEditorsExpanded || items.Count == 0) return;

        foreach (var item in items)
        {
            var rowDock = new DockPanel();

            var closeBtn = new Button
            {
                Content = "×",
                FontSize = 11.5,
                Padding = new Thickness(5, 0, 5, 0),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Close"
            };
            closeBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            closeBtn.Click += (_, e) =>
            {
                e.Handled = true;
                _vm.CloseOpenEditor(item);
            };
            DockPanel.SetDock(closeBtn, Dock.Right);
            rowDock.Children.Add(closeBtn);

            if (item.IsDirty)
            {
                var dot = new System.Windows.Shapes.Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentAmberBrush");
                DockPanel.SetDock(dot, Dock.Right);
                rowDock.Children.Add(dot);
            }

            var modeIcon = item.DocumentMode switch
            {
                DiagramDocumentMode.Bpmn => "⬡",
                DiagramDocumentMode.Mermaid => "≈",
                DiagramDocumentMode.Whiteboard => "◻",
                DiagramDocumentMode.SqlDdl => "⊞",
                DiagramDocumentMode.Markdown => "M↓",
                DiagramDocumentMode.Swagger => "{}",
                DiagramDocumentMode.JsonData => "[]",
                _ => "◈"
            };
            var iconBlock = new TextBlock
            {
                Text = modeIcon,
                FontFamily = new FontFamily("Segoe UI Symbol, Cascadia Mono"),
                FontSize = 10.5,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBlock.SetResourceReference(TextBlock.ForegroundProperty, item.DocumentMode switch
            {
                DiagramDocumentMode.Bpmn => "AccentAmberBrush",
                DiagramDocumentMode.Whiteboard => "AccentAmberBrush",
                DiagramDocumentMode.SqlDdl => "AccentNominalBrush",
                DiagramDocumentMode.Swagger => "AccentNominalBrush",
                DiagramDocumentMode.JsonData => "AccentAmberBrush",
                _ => "AccentBrush"
            });
            DockPanel.SetDock(iconBlock, Dock.Left);
            rowDock.Children.Add(iconBlock);

            var titleBlock = new TextBlock
            {
                Text = item.Title,
                FontSize = 11.5,
                FontStyle = item.IsPreview ? FontStyles.Italic : FontStyles.Normal,
                FontWeight = item.IsActive ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            rowDock.Children.Add(titleBlock);

            var rowBtn = new Button
            {
                Content = rowDock,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 2.5, 4, 2.5),
                Margin = new Thickness(0, 1, 0, 1),
                ToolTip = item.FilePath ?? item.Title
            };
            rowBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            if (item.IsActive)
            {
                rowBtn.SetResourceReference(Control.BackgroundProperty, "AccentTintBrush");
            }
            rowBtn.Click += (_, _) => _vm.SelectOpenEditor(item);
            rowBtn.MouseDoubleClick += (_, _) => _vm.PinOpenEditor(item);

            var ctx = new ContextMenu();
            if (item.IsPreview)
            {
                var keep = new MenuItem { Header = "Keep Open" };
                keep.Click += (_, _) => _vm.PinOpenEditor(item);
                ctx.Items.Add(keep);
            }
            var closeItem = new MenuItem { Header = "Close" };
            closeItem.Click += (_, _) => _vm.CloseOpenEditor(item);
            ctx.Items.Add(closeItem);
            var closeRight = new MenuItem
            {
                Header = "Close All to the Right",
                IsEnabled = _vm.CanCloseOpenEditorsToRight(item)
            };
            closeRight.Click += (_, _) => _vm.CloseOpenEditorsToRight(item);
            ctx.Items.Add(closeRight);
            var closeAll = new MenuItem { Header = "Close All" };
            closeAll.Click += (_, _) => _vm.CloseAllOpenEditors();
            ctx.Items.Add(closeAll);
            rowBtn.ContextMenu = ctx;

            OpenEditorsHostPanel.Children.Add(rowBtn);
        }
    }

    private void RebuildRows()
    {
        if (_vm is null) return;
        _isUpdatingSelection = true;
        TreeListBox.Items.Clear();

        var collidingPaths = CollidingStemPaths(_vm.WorkspaceScanResult?.RootNode);
        foreach (var entry in _vm.VisibleWorkspaceEntries)
        {
            var item = CreateRowItem(entry, collidingPaths);
            TreeListBox.Items.Add(item);
            if (_vm.FocusedTreeEntryId == entry.Id)
            {
                TreeListBox.SelectedItem = item;
                TreeListBox.ScrollIntoView(item);
            }
        }
        bool hasVisible = TreeListBox.Items.Count > 0;
        bool hasFilter = !string.IsNullOrWhiteSpace(_vm.SidebarSearchQuery) || _vm.ExplorerFileTypeFilter != WorkspaceFileTypeFilter.All;
        TreeListBox.Visibility = hasVisible ? Visibility.Visible : Visibility.Collapsed;
        FilteredEmptyPanel.Visibility = (!hasVisible && _vm.WorkspaceFolderPath is not null) ? Visibility.Visible : Visibility.Collapsed;
        FilteredEmptyTitle.Text = hasFilter ? "No matching files" : "Folder is empty";
        ResetFiltersButton.Visibility = hasFilter ? Visibility.Visible : Visibility.Collapsed;
        _isUpdatingSelection = false;
    }

    private static HashSet<string> CollidingStemPaths(FileTreeNode? root)
    {
        var collisions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root is null) return collisions;

        void Visit(FileTreeNode dir)
        {
            var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var child in dir.Children)
            {
                if (child.IsDirectory)
                {
                    Visit(child);
                }
                else if (child.IsDiagramFile)
                {
                    var stem = Path.GetFileNameWithoutExtension(child.Name);
                    if (!groups.TryGetValue(stem, out var list))
                    {
                        list = [];
                        groups[stem] = list;
                    }
                    list.Add(child.Id);
                }
            }

            foreach (var ids in groups.Values)
            {
                if (ids.Count > 1)
                {
                    foreach (var id in ids) collisions.Add(id);
                }
            }
        }

        Visit(root);
        return collisions;
    }

    private ListBoxItem CreateRowItem(FlatTreeEntry entry, HashSet<string> collidingPaths)
    {
        var panel = new DockPanel
        {
            Margin = new Thickness(5 + entry.Depth * 10, 2, 4, 2)
        };

        var node = entry.Node;
        bool isDirty = _vm is not null && (node.IsDirectory
            ? (!entry.IsExpanded && _vm.DirectoryHasUnsavedChanges(node))
            : _vm.HasUnsavedChanges(node.Id));

        if (node.IsDirectory && !entry.IsExpanded && node.PlantUmlDescendantCount > 0)
        {
            var countText = new TextBlock
            {
                Text = node.PlantUmlDescendantCount.ToString(),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            countText.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            DockPanel.SetDock(countText, Dock.Right);
            panel.Children.Add(countText);
        }

        bool isSandboxRow = _vm is not null && _vm.IsSandboxFile(node.FullPath);
        if (isSandboxRow)
        {
            var sbBadge = new Border
            {
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(4, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(38, 245, 158, 11)),
                VerticalAlignment = VerticalAlignment.Center
            };
            sbBadge.Child = new TextBlock
            {
                Text = "SANDBOX",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 7.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11))
            };
            DockPanel.SetDock(sbBadge, Dock.Right);
            panel.Children.Add(sbBadge);
        }

        bool isCompareBase = _vm is not null && _vm.IsCompareModeActive && _vm.CompareBaseDescriptor?.CanonicalPath == node.Id;
        if (isCompareBase)
        {
            var baseBadge = new Border
            {
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            baseBadge.SetResourceReference(Border.BorderBrushProperty, "AccentDangerBrush");
            baseBadge.BorderThickness = new Thickness(1);
            var baseTxt = new TextBlock
            {
                Text = "BASE",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 8.5,
                FontWeight = FontWeights.Bold
            };
            baseTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
            baseBadge.Child = baseTxt;
            DockPanel.SetDock(baseBadge, Dock.Right);
            panel.Children.Add(baseBadge);
        }

        if (isDirty)
        {
            var dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            dot.SetResourceReference(Border.BackgroundProperty, "AccentAmberBrush");
            DockPanel.SetDock(dot, Dock.Right);
            panel.Children.Add(dot);
        }

        if (!node.IsDirectory && _vm?.GitStatusForCanonicalPath(node.Id) is { } gitStatus)
        {
            var gitText = new TextBlock
            {
                Text = gitStatus.BadgeLetter(),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 10,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = $"Git: {gitStatus.DisplayName()}"
            };
            gitText.SetResourceReference(TextBlock.ForegroundProperty, gitStatus switch
            {
                GitChangeStatus.Modified => "AccentAmberBrush",
                GitChangeStatus.Added or GitChangeStatus.Untracked => "AccentNominalBrush",
                GitChangeStatus.Deleted => "AccentDangerBrush",
                GitChangeStatus.Renamed => "AccentBrush",
                _ => "AccentAmberBrush"
            });
            DockPanel.SetDock(gitText, Dock.Right);
            panel.Children.Add(gitText);
        }
        else if (node.IsDirectory && !entry.IsExpanded && !isDirty && _vm is not null && _vm.DirectoryHasGitChanges(node))
        {
            var gitDot = new Border
            {
                Width = 5,
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Contains Git working-tree changes"
            };
            gitDot.SetResourceReference(Border.BackgroundProperty, "AccentNominalBrush");
            DockPanel.SetDock(gitDot, Dock.Right);
            panel.Children.Add(gitDot);
        }

        string badge = node.Kind switch
        {
            WorkspaceFileKind.Directory => entry.IsExpanded ? "▾ 📁" : "▸ 📁",
            WorkspaceFileKind.PlantUML => "◈",
            WorkspaceFileKind.Bpmn => "⬡",
            WorkspaceFileKind.Mermaid => "≈",
            WorkspaceFileKind.Whiteboard => "◻",
            WorkspaceFileKind.SqlDdl => "⊞",
            WorkspaceFileKind.Markdown => "M↓",
            WorkspaceFileKind.Swagger => "{}",
            WorkspaceFileKind.JsonData => "[]",
            WorkspaceFileKind.TextDocument => "▤",
            _ => "·"
        };

        var iconText = new TextBlock
        {
            Text = badge,
            FontFamily = new FontFamily("Segoe UI Symbol, Cascadia Mono"),
            FontSize = 11.5,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        iconText.SetResourceReference(TextBlock.ForegroundProperty, node.Kind switch
        {
            WorkspaceFileKind.PlantUML => "AccentBrush",
            WorkspaceFileKind.Bpmn => "AccentAmberBrush",
            WorkspaceFileKind.Whiteboard => "AccentAmberBrush",
            WorkspaceFileKind.SqlDdl => "AccentNominalBrush",
            WorkspaceFileKind.Markdown => "AccentBrush",
            WorkspaceFileKind.Swagger => "AccentNominalBrush",
            WorkspaceFileKind.JsonData => "AccentAmberBrush",
            _ => "SecondaryTextBrush"
        });
        DockPanel.SetDock(iconText, Dock.Left);
        panel.Children.Add(iconText);

        bool showExtension = node.IsDirectory || !node.IsDiagramFile || collidingPaths.Contains(node.Id);
        var displayName = showExtension ? node.Name : Path.GetFileNameWithoutExtension(node.Name);

        var nameText = new TextBlock
        {
            Text = displayName,
            FontFamily = new FontFamily("Segoe UI, Sans-Serif"),
            FontWeight = node.IsDirectory ? FontWeights.SemiBold : FontWeights.Normal,
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        nameText.SetResourceReference(TextBlock.ForegroundProperty, node.IsEditableText || node.IsDirectory
            ? "PrimaryTextBrush"
            : "TertiaryTextBrush");
        panel.Children.Add(nameText);

        var lastCommit = !node.IsDirectory ? _vm?.FileLastCommitForCanonicalPath(node.Id) : null;
        string tooltip = lastCommit is not null && !string.IsNullOrWhiteSpace(lastCommit.Subject)
            ? $"{node.Name}\n{lastCommit.RelativeDate} — {lastCommit.Subject}"
            : node.Name;

        object content = panel;
        if (!node.IsDirectory && _vm?.ExplorerViewMode == ExplorerViewMode.Extended)
        {
            var metaLine = BuildExtendedMetadataLine(node, lastCommit, _vm.GitStatusForCanonicalPath(node.Id));
            var outer = new StackPanel();
            outer.Children.Add(panel);
            var subText = new TextBlock
            {
                Text = metaLine,
                FontSize = 10,
                Margin = new Thickness(5 + entry.Depth * 10 + 17, 0, 4, 2),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            subText.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            outer.Children.Add(subText);
            content = outer;
        }

        var lbi = new ListBoxItem
        {
            Content = content,
            Tag = entry,
            ToolTip = tooltip,
            ContextMenu = BuildContextMenu(node)
        };
        System.Windows.Automation.AutomationProperties.SetName(lbi, node.Name);
        return lbi;
    }

    private static string BuildExtendedMetadataLine(FileTreeNode node, GitFileLastCommit? lastCommit, GitChangeStatus? gitStatus)
    {
        string dateText = string.Empty;
        if (lastCommit is not null && !string.IsNullOrWhiteSpace(lastCommit.RelativeDate))
        {
            dateText = CompactRelativeDate(lastCommit.RelativeDate);
        }
        else if (node.ModifiedDate is { } modDate)
        {
            dateText = modDate.ToLocalTime().ToString("d");
        }

        string commentText = lastCommit is not null && !string.IsNullOrWhiteSpace(lastCommit.Subject)
            ? lastCommit.Subject
            : (gitStatus is GitChangeStatus.Untracked or GitChangeStatus.Added ? "Uncommitted" : "Local file");

        return string.IsNullOrEmpty(dateText) ? commentText : $"{dateText} \u00B7 {commentText}";
    }

    private static string CompactRelativeDate(string raw) => raw
        .Replace(" seconds ago", "s ago")
        .Replace(" second ago", "s ago")
        .Replace(" minutes ago", "m ago")
        .Replace(" minute ago", "m ago")
        .Replace(" hours ago", "h ago")
        .Replace(" hour ago", "h ago")
        .Replace(" days ago", "d ago")
        .Replace(" day ago", "d ago")
        .Replace(" weeks ago", "w ago")
        .Replace(" week ago", "w ago")
        .Replace(" months ago", "mo ago")
        .Replace(" month ago", "mo ago")
        .Replace(" years ago", "y ago")
        .Replace(" year ago", "y ago");

    private ContextMenu BuildContextMenu(FileTreeNode node)
    {
        var menu = new ContextMenu();
        if (node.IsDirectory)
        {
            var newHere = new MenuItem { Header = "New File Here…" };
            newHere.Click += (_, _) => _vm?.CreateNewDiagramInFolder(targetDirectory: node.FullPath);
            menu.Items.Add(newHere);
        }
        else
        {
            if (_vm is not null)
            {
                var nodeMode = BpmnSupport.DetectMode(node.FullPath, string.Empty);
                bool isCompatibleWithActive = _vm.DocumentMode.SupportsCompareMode()
                    && _vm.ActiveDocumentIdentity != node.Id
                    && (nodeMode == _vm.DocumentMode
                        || (_vm.DocumentMode == DiagramDocumentMode.Swagger && nodeMode == DiagramDocumentMode.JsonData)
                        || (_vm.DocumentMode == DiagramDocumentMode.JsonData && nodeMode == DiagramDocumentMode.Swagger));
                if (isCompatibleWithActive)
                {
                    var compareItem = new MenuItem { Header = "Compare with Active Document" };
                    compareItem.Click += (_, _) => _vm?.StartCompareWithFile(node.FullPath);
                    menu.Items.Add(compareItem);
                    menu.Items.Add(new Separator());
                }
                if (_vm.IsGitRepository && (node.IsDiagramFile || nodeMode.SupportsCompareMode())
                    && _vm.GitSnapshot.RepoRootPath is { } repoRoot
                    && GitService.RelativePath(node.FullPath, repoRoot) is not null)
                {
                    var headItem = new MenuItem { Header = "Compare with Git HEAD" };
                    headItem.Click += (_, _) => _vm?.CompareFileWithGitHead(node.FullPath);
                    menu.Items.Add(headItem);
                    menu.Items.Add(new Separator());
                }
                if (_vm.CanPromoteToModule(node.FullPath))
                {
                    var cp = _vm.SandboxCounterpart(node.FullPath);
                    if (cp is { IsSandboxToCanonical: true, Exists: true })
                    {
                        var cmpBase = new MenuItem { Header = "Compare with Module Baseline" };
                        cmpBase.Click += (_, _) => _vm.CompareWithModuleBaseline(node.FullPath);
                        menu.Items.Add(cmpBase);
                    }
                    var promote = new MenuItem { Header = "Promote to Module\u2026" };
                    promote.Click += (_, _) => _vm.RequestOpenPromoteSandbox(node.FullPath);
                    menu.Items.Add(promote);
                    menu.Items.Add(new Separator());
                }
                var isPinned = _vm.IsPinned(node.FullPath);
                var pinItem = new MenuItem { Header = isPinned ? "Unpin File" : "Pin to Top" };
                pinItem.Click += (_, _) => _vm.TogglePinned(node.FullPath);
                menu.Items.Add(pinItem);
                menu.Items.Add(new Separator());
            }
            if (node.IsPlantUmlFile)
            {
                var copyInc = new MenuItem { Header = "Copy !include Directive" };
                copyInc.Click += (_, _) =>
                {
                    if (_vm is null) return;
                    var inc = _vm.BuildIncludeDirective(node.FullPath);
                    Clipboard.SetText(inc);
                    _vm.ShowTransientStatus($"Copied: {inc}");
                };
                menu.Items.Add(copyInc);
            }
        }

        var reveal = new MenuItem { Header = "Reveal in Explorer" };
        reveal.Click += (_, _) => _vm?.OpenInExplorer(node.FullPath);
        menu.Items.Add(reveal);
        return menu;
    }

    private void OnNewMenuButtonClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var menu = new ContextMenu();

        foreach (var tpl in _vm.BuiltInTemplates)
        {
            var item = new MenuItem { Header = tpl.Name };
            item.Click += (_, _) => _vm.CreateFromTemplate(tpl);
            menu.Items.Add(item);
        }

        var customs = _vm.CustomTemplates.ToList();
        if (customs.Count > 0)
        {
            menu.Items.Add(new Separator());
            foreach (var tpl in customs)
            {
                var item = new MenuItem { Header = tpl.Name };
                item.Click += (_, _) => _vm.CreateFromTemplate(tpl);
                menu.Items.Add(item);
            }
        }

        menu.Items.Add(new Separator());
        var blankPuml = new MenuItem { Header = "Blank PlantUML Diagram" };
        blankPuml.Click += (_, _) => _vm.CreateBlankDiagram();
        menu.Items.Add(blankPuml);

        var blankBpmn = new MenuItem { Header = "Blank BPMN 2.0 Diagram" };
        blankBpmn.Click += (_, _) => _vm.CreateBlankBpmnDiagram();
        menu.Items.Add(blankBpmn);

        var blankMermaid = new MenuItem { Header = "Blank Mermaid Diagram (.mmd)" };
        blankMermaid.Click += (_, _) => _vm.CreateBlankMermaidDiagram();
        menu.Items.Add(blankMermaid);

        var blankWhiteboard = new MenuItem { Header = "Blank Whiteboard (.drawio)" };
        blankWhiteboard.Click += (_, _) => _vm.CreateBlankWhiteboardDiagram();
        menu.Items.Add(blankWhiteboard);

        var blankMarkdown = new MenuItem { Header = "Blank Markdown (.md)" };
        blankMarkdown.Click += (_, _) => _vm.CreateBlankMarkdownDocument();
        menu.Items.Add(blankMarkdown);

        var blankSqlConsole = new MenuItem { Header = "SQL Query Console (.sql)" };
        blankSqlConsole.Click += (_, _) => _vm.CreateBlankSqlConsole();
        menu.Items.Add(blankSqlConsole);

        var blankJson = new MenuItem { Header = "Blank JSON Document (.json)" };
        blankJson.Click += (_, _) => _vm.CreateBlankJsonDocument();
        menu.Items.Add(blankJson);

        var blankHttp = new MenuItem { Header = "Blank HTTP Requests (.http)" };
        blankHttp.Click += (_, _) => _vm.CreateBlankHttpDocument();
        menu.Items.Add(blankHttp);

        var importEf = new MenuItem { Header = "Import EF Core Migrations…" };
        importEf.Click += (_, _) => _vm.ImportEfMigrationsDialog();
        menu.Items.Add(importEf);

        if (_vm.WorkspaceFolderPath is not null)
        {
            var inFolder = new MenuItem { Header = "New File in Folder…" };
            inFolder.Click += (_, _) => _vm.CreateNewDiagramInFolder();
            menu.Items.Add(inFolder);
        }

        menu.Items.Add(new Separator());
        var saveCurTpl = new MenuItem { Header = "Save Current as Template…" };
        saveCurTpl.Click += (_, _) => _vm.CreateNewTemplateInManager(fromCurrentEditor: true);
        menu.Items.Add(saveCurTpl);

        var manage = new MenuItem { Header = "Manage Templates…" };
        manage.Click += (_, _) => _vm.OpenTemplateManager();
        menu.Items.Add(manage);

        menu.PlacementTarget = NewMenuButton;
        menu.IsOpen = true;
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) => _vm?.OpenFolderPanel();
    private void OnOpenImpactMapClick(object sender, RoutedEventArgs e) => _vm?.RequestOpenImpactMap();
    private void OnTogglePinnedSectionClick(object sender, RoutedEventArgs e) { _isPinnedExpanded = !_isPinnedExpanded; RebuildPinnedFiles(); }
    private void OnScopeAllClick(object sender, RoutedEventArgs e) { if (_vm is not null) _vm.ExplorerScopeFilter = WorkspaceScopeFilter.All; }
    private void OnScopeMainClick(object sender, RoutedEventArgs e) { if (_vm is not null) _vm.ExplorerScopeFilter = WorkspaceScopeFilter.Canonical; }
    private void OnScopeSandboxClick(object sender, RoutedEventArgs e) { if (_vm is not null) _vm.ExplorerScopeFilter = WorkspaceScopeFilter.Sandbox; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (_vm.UnsavedBufferCount > 1) _vm.SaveAllDocuments();
        else _vm.SaveDocument();
    }

    private void OnWorkspaceMenuClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var menu = new ContextMenu();

        var compactItem = new MenuItem
        {
            Header = "Compact View",
            IsCheckable = true,
            IsChecked = _vm.ExplorerViewMode == ExplorerViewMode.Compact
        };
        compactItem.Click += (_, _) => _vm.ExplorerViewMode = ExplorerViewMode.Compact;
        menu.Items.Add(compactItem);

        var extendedItem = new MenuItem
        {
            Header = "Extended View (Date & Commit)",
            IsCheckable = true,
            IsChecked = _vm.ExplorerViewMode == ExplorerViewMode.Extended
        };
        extendedItem.Click += (_, _) => _vm.ExplorerViewMode = ExplorerViewMode.Extended;
        menu.Items.Add(extendedItem);

        menu.Items.Add(new Separator());

        var expandAll = new MenuItem { Header = "Expand All Folders" };
        expandAll.Click += (_, _) => _vm.ExpandAllFolders();
        menu.Items.Add(expandAll);

        var collapseAll = new MenuItem { Header = "Collapse All Folders" };
        collapseAll.Click += (_, _) => _vm.CollapseAllFolders();
        menu.Items.Add(collapseAll);

        var refresh = new MenuItem { Header = "Refresh Workspace" };
        refresh.Click += (_, _) => _vm.RefreshWorkspaceTree(silent: false);
        menu.Items.Add(refresh);

        if (_vm.WorkspaceFolderPath is { } wsPath)
        {
            menu.Items.Add(new Separator());
            var reveal = new MenuItem { Header = "Reveal Folder in Explorer" };
            reveal.Click += (_, _) => _vm.OpenInExplorer(wsPath);
            menu.Items.Add(reveal);
        }

        menu.Items.Add(new Separator());
        var closeFolder = new MenuItem { Header = "Close Folder" };
        closeFolder.Click += (_, _) => _vm.CloseWorkspaceFolder();
        menu.Items.Add(closeFolder);

        menu.PlacementTarget = WorkspaceMenuButton;
        menu.IsOpen = true;
    }

    private void OnFilterTypeButtonClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var menu = new ContextMenu();
        foreach (var filter in Enum.GetValues<WorkspaceFileTypeFilter>())
        {
            var mi = new MenuItem
            {
                Header = filter.DisplayName(),
                IsCheckable = true,
                IsChecked = _vm.ExplorerFileTypeFilter == filter
            };
            mi.Click += (_, _) => _vm.ExplorerFileTypeFilter = filter;
            menu.Items.Add(mi);
        }
        menu.PlacementTarget = FilterTypeButton;
        menu.IsOpen = true;
    }

    private void OnToggleExplorerViewModeClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.ExplorerViewMode = _vm.ExplorerViewMode == ExplorerViewMode.Compact
            ? ExplorerViewMode.Extended
            : ExplorerViewMode.Compact;
    }

    private void OnResetFiltersClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        SearchBox.Text = string.Empty;
        _vm.SidebarSearchQuery = string.Empty;
        _vm.ExplorerFileTypeFilter = WorkspaceFileTypeFilter.All;
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_vm is not null) _vm.SidebarSearchQuery = SearchBox.Text;
    }

    private void OnTreeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelection || _vm is null) return;
        if (TreeListBox.SelectedItem is ListBoxItem lbi && lbi.Tag is FlatTreeEntry entry)
        {
            if (!entry.Node.IsDirectory && entry.Node.IsEditableText)
            {
                _vm.SelectTreeNode(entry.Node, asPreview: true);
            }
            else
            {
                _vm.FocusedTreeEntryId = entry.Id;
            }
        }
    }

    private void OnToggleOpenEditorsClick(object sender, RoutedEventArgs e)
    {
        _isOpenEditorsExpanded = !_isOpenEditorsExpanded;
        RebuildOpenEditors();
    }

    private void OnCloseAllEditorsClick(object sender, RoutedEventArgs e) => _vm?.CloseAllOpenEditors();

    private void OnFilesTabClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) _vm.SidebarTab = SidebarTab.Files;
    }

    private void OnGitTabClick(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) _vm.SidebarTab = SidebarTab.Git;
    }

    private void OnTreeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm is null) return;
        if (TreeListBox.SelectedItem is ListBoxItem lbi && lbi.Tag is FlatTreeEntry entry)
        {
            _vm.SelectTreeNode(entry.Node, asPreview: false);
        }
    }
}
