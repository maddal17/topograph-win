using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class InspectorPanelControl : UserControl
{
    private StudioViewModel? _vm;
    private bool _isRefreshing;

    public InspectorPanelControl()
    {
        InitializeComponent();
    }

    internal MarkdownOutlineInspectorControl MarkdownOutlineInspectorPanel => MarkdownOutlineInspector;

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        SqlDdlInspector.Bind(viewModel);
        MarkdownOutlineInspector.Bind(viewModel);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.DocumentMode)
                or nameof(StudioViewModel.Params)
                or nameof(StudioViewModel.DiagramPixelWidth)
                or nameof(StudioViewModel.DiagramPixelHeight)
                or nameof(StudioViewModel.ZoomPercent)
                or nameof(StudioViewModel.IsBpmnSimulationActive)
                or nameof(StudioViewModel.WhiteboardElementCount)
                or nameof(StudioViewModel.WhiteboardSnapToGrid)
                or nameof(StudioViewModel.WhiteboardInspectorState)
                or nameof(StudioViewModel.IsCompareModeActive)
                or nameof(StudioViewModel.CompareDocumentMode)
                or nameof(StudioViewModel.CompareGeneratedMigrationSql)
                or nameof(StudioViewModel.CompareReport)
                or nameof(StudioViewModel.CompareErrorMessage)
                or nameof(StudioViewModel.CompareShowAdded)
                or nameof(StudioViewModel.CompareShowRemoved)
                or nameof(StudioViewModel.CompareShowModified)
                or nameof(StudioViewModel.CompareShowMoved)
                or nameof(StudioViewModel.SelectedDiffItemId)
                or nameof(StudioViewModel.CompareLayoutDriftPx)
                or nameof(StudioViewModel.MarkdownWordCount)
                or nameof(StudioViewModel.SwaggerEndpointCount)
                or nameof(StudioViewModel.SwaggerSpecTitle)
                or nameof(StudioViewModel.JsonDataFlavor)
                or nameof(StudioViewModel.JsonDataNodeCount))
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

    private void RefreshUI()
    {
        if (_vm is null) return;
        MarkdownOutlineInspector.Visibility = Visibility.Collapsed;
        if (_vm.IsCompareModeActive)
        {
            PlantUmlInspectorGrid.Visibility = Visibility.Collapsed;
            BpmnInspectorGrid.Visibility = Visibility.Collapsed;
            WhiteboardInspectorGrid.Visibility = Visibility.Collapsed;
            SqlDdlInspector.Visibility = Visibility.Collapsed;
            WebDocInspectorGrid.Visibility = Visibility.Collapsed;
            CompareInspectorGrid.Visibility = Visibility.Visible;
            BuildCompareInspector();
            return;
        }
        CompareInspectorGrid.Visibility = Visibility.Collapsed;
        if (_vm.DocumentMode == DiagramDocumentMode.SqlDdl)
        {
            PlantUmlInspectorGrid.Visibility = Visibility.Collapsed;
            BpmnInspectorGrid.Visibility = Visibility.Collapsed;
            WhiteboardInspectorGrid.Visibility = Visibility.Collapsed;
            WebDocInspectorGrid.Visibility = Visibility.Collapsed;
            SqlDdlInspector.Visibility = Visibility.Visible;
            SqlDdlInspector.RefreshUI();
            return;
        }
        SqlDdlInspector.Visibility = Visibility.Collapsed;
        if (_vm.DocumentMode == DiagramDocumentMode.Markdown)
        {
            PlantUmlInspectorGrid.Visibility = Visibility.Collapsed;
            BpmnInspectorGrid.Visibility = Visibility.Collapsed;
            WhiteboardInspectorGrid.Visibility = Visibility.Collapsed;
            WebDocInspectorGrid.Visibility = Visibility.Collapsed;
            MarkdownOutlineInspector.Visibility = Visibility.Visible;
            MarkdownOutlineInspector.RefreshUI();
            return;
        }
        if (_vm.DocumentMode is DiagramDocumentMode.Swagger or DiagramDocumentMode.JsonData)
        {
            PlantUmlInspectorGrid.Visibility = Visibility.Collapsed;
            BpmnInspectorGrid.Visibility = Visibility.Collapsed;
            WhiteboardInspectorGrid.Visibility = Visibility.Collapsed;
            WebDocInspectorGrid.Visibility = Visibility.Visible;
            if (_vm.DocumentMode == DiagramDocumentMode.JsonData)
            {
                var flv = _vm.JsonDataFlavor;
                WebDocHeaderTitle.Text = $"{flv.BadgeLabel()} // DATA";
                WebDocFormatText.Text = flv.DisplayName();
                WebDocSpecRow.Visibility = Visibility.Collapsed;
                WebDocMetricLabel.Text = "Nodes";
                WebDocMetricValue.Text = _vm.JsonDataNodeCount.ToString(CultureInfo.InvariantCulture);
                WebDocZoomText.Text = $"{_vm.ZoomPercent}%";
                bool canTransform = flv.SupportsJsonFormatting() || flv == StructuredDataFlavor.Yaml;
                JsonDataActionsCard.Visibility = canTransform ? Visibility.Visible : Visibility.Collapsed;
                JsonFormatRow.Visibility = flv.SupportsJsonFormatting() ? Visibility.Visible : Visibility.Collapsed;
                JsonConvertBtn.Content = flv == StructuredDataFlavor.Yaml ? "To JSON" : "To YAML";
                return;
            }
            JsonDataActionsCard.Visibility = Visibility.Collapsed;
            bool isSwagger = _vm.DocumentMode == DiagramDocumentMode.Swagger;
            WebDocHeaderTitle.Text = isSwagger ? "SWAGGER // OPENAPI" : "MARKDOWN // READER";
            WebDocFormatText.Text = isSwagger ? "OpenAPI Spec" : "GitHub Markdown";
            WebDocSpecRow.Visibility = (isSwagger && !string.IsNullOrEmpty(_vm.SwaggerSpecTitle)) ? Visibility.Visible : Visibility.Collapsed;
            WebDocSpecTitleText.Text = _vm.SwaggerSpecTitle ?? string.Empty;
            WebDocMetricLabel.Text = isSwagger ? "Endpoints" : "Words";
            WebDocMetricValue.Text = (isSwagger ? _vm.SwaggerEndpointCount : _vm.MarkdownWordCount).ToString();
            WebDocZoomText.Text = $"{_vm.ZoomPercent}%";
            return;
        }

        WebDocInspectorGrid.Visibility = Visibility.Collapsed;
        if (_vm.DocumentMode == DiagramDocumentMode.Whiteboard)
        {
            PlantUmlInspectorGrid.Visibility = Visibility.Collapsed;
            BpmnInspectorGrid.Visibility = Visibility.Collapsed;
            WhiteboardInspectorGrid.Visibility = Visibility.Visible;
            _isRefreshing = true;
            WhiteboardItemsText.Text = _vm.WhiteboardElementCount.ToString(CultureInfo.InvariantCulture);
            WhiteboardSizeText.Text = _vm.DiagramPixelWidth > 0 ? $"{_vm.DiagramPixelWidth} \u00D7 {_vm.DiagramPixelHeight} px" : "\u2014";
            WhiteboardZoomText.Text = $"{_vm.ZoomPercent}%";
            WhiteboardSnapCheck.IsChecked = _vm.WhiteboardSnapToGrid;
            BuildWhiteboardFormatControls(_vm.WhiteboardInspectorState);
            _isRefreshing = false;
            return;
        }

        WhiteboardInspectorGrid.Visibility = Visibility.Collapsed;
        bool isBpmn = _vm.DocumentMode == DiagramDocumentMode.Bpmn;
        PlantUmlInspectorGrid.Visibility = isBpmn ? Visibility.Collapsed : Visibility.Visible;
        BpmnInspectorGrid.Visibility = isBpmn ? Visibility.Visible : Visibility.Collapsed;

        if (isBpmn)
        {
            BpmnSizeText.Text = _vm.DiagramPixelWidth > 0 ? $"{_vm.DiagramPixelWidth} \u00D7 {_vm.DiagramPixelHeight} px" : "\u2014";
            BpmnZoomText.Text = $"{_vm.ZoomPercent}%";
            BpmnSimButton.Content = _vm.IsBpmnSimulationActive ? "Stop Simulation" : "Run Marbles";
            BpmnSimResetButton.Visibility = _vm.IsBpmnSimulationActive ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        ResetAllButton.Visibility = _vm.Params.HasAnyCustomValue ? Visibility.Visible : Visibility.Collapsed;
        BuildPlantUmlSections();
    }

    private void BuildPlantUmlSections()
    {
        if (_vm is null) return;
        _isRefreshing = true;
        PlantUmlSectionsHost.Children.Clear();

        var p = _vm.Params;

        // Dimensions & Scale
        var dimStack = new StackPanel();
        dimStack.Children.Add(MakeOptionalIntRow("Target Width (px)", p.TargetWidth, 1000, 300, 3000, 50, v =>
        {
            MutateParams(copy => { copy.TargetWidth = v; if (v is not null) copy.ScaleFactor = null; });
        }));
        dimStack.Children.Add(MakeOptionalIntRow("Target Height (px)", p.TargetHeight, 800, 300, 3000, 50, v =>
        {
            MutateParams(copy => { copy.TargetHeight = v; if (v is not null) copy.ScaleFactor = null; });
        }));
        dimStack.Children.Add(MakeOptionalDoubleRow("Scale Factor", p.ScaleFactor, 1.5, 0.5, 4.0, 0.1, v =>
        {
            MutateParams(copy => { copy.ScaleFactor = v; if (v is not null) { copy.TargetWidth = null; copy.TargetHeight = null; } });
        }));
        PlantUmlSectionsHost.Children.Add(MakeCard("DIMENSIONS & SCALE", dimStack));

        // Layout & Routing
        var layoutStack = new StackPanel();
        layoutStack.Children.Add(MakeEnumComboRow("Flow Direction", Enum.GetValues<LayoutDirection>(), p.Direction, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.Direction = v)));
        layoutStack.Children.Add(MakeEnumComboRow("Line Routing", Enum.GetValues<LineRoutingType>(), p.LineType, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.LineType = v)));
        layoutStack.Children.Add(MakeOptionalIntRow("Node Spacing (px)", p.NodeSpacing, 40, 10, 150, 5, v => MutateParams(c => c.NodeSpacing = v)));
        layoutStack.Children.Add(MakeOptionalIntRow("Rank Spacing (px)", p.RankSpacing, 50, 10, 150, 5, v => MutateParams(c => c.RankSpacing = v)));
        layoutStack.Children.Add(MakeOptionalIntRow("Padding (px)", p.Padding, 8, 0, 32, 2, v => MutateParams(c => c.Padding = v)));
        PlantUmlSectionsHost.Children.Add(MakeCard("LAYOUT & ROUTING", layoutStack));

        // Theme & Effects
        var themeStack = new StackPanel();
        var themes = new[] { "(Default)" }.Concat(PlantUmlCatalog.AvailableThemes).ToArray();
        themeStack.Children.Add(MakeStringComboRow("Theme", themes, string.IsNullOrEmpty(p.Theme) ? "(Default)" : p.Theme,
            v => MutateParams(c => c.Theme = v == "(Default)" ? null : v)));
        themeStack.Children.Add(MakeTriBoolRow("Drop Shadows", p.Shadowing, v => MutateParams(c => c.Shadowing = v)));
        themeStack.Children.Add(MakeTriBoolRow("Monochrome", p.Monochrome, v => MutateParams(c => c.Monochrome = v)));
        themeStack.Children.Add(MakeTriBoolRow("Sketch / Handwritten", p.Handwritten, v => MutateParams(c => c.Handwritten = v)));
        PlantUmlSectionsHost.Children.Add(MakeCard("THEME & EFFECTS", themeStack));

        // Colors
        var colorStack = new StackPanel();
        colorStack.Children.Add(MakeOptionalHexRow("Canvas Background", p.CanvasBackgroundColor, "#FFFFFF", v => MutateParams(c => c.CanvasBackgroundColor = v)));
        colorStack.Children.Add(MakeOptionalHexRow("Element Fill", p.ElementBackgroundColor, "#EFF6FF", v => MutateParams(c => c.ElementBackgroundColor = v)));
        colorStack.Children.Add(MakeOptionalHexRow("Element Border", p.ElementBorderColor, "#2563EB", v => MutateParams(c => c.ElementBorderColor = v)));
        colorStack.Children.Add(MakeOptionalHexRow("Font Color", p.FontColor, "#0F172A", v => MutateParams(c => c.FontColor = v)));
        colorStack.Children.Add(MakeOptionalHexRow("Arrow Color", p.ArrowColor, "#334155", v => MutateParams(c => c.ArrowColor = v)));
        PlantUmlSectionsHost.Children.Add(MakeCard("COLORS", colorStack));

        // Typography & Strokes
        var typoStack = new StackPanel();
        var fonts = new[] { "(Default)" }.Concat(PlantUmlCatalog.AvailableFonts).ToArray();
        typoStack.Children.Add(MakeStringComboRow("Font Family", fonts, string.IsNullOrEmpty(p.FontName) ? "(Default)" : p.FontName,
            v => MutateParams(c => c.FontName = v == "(Default)" ? null : v)));
        typoStack.Children.Add(MakeOptionalIntRow("Font Size (pt)", p.FontSize, 13, 9, 28, 1, v => MutateParams(c => c.FontSize = v)));
        typoStack.Children.Add(MakeOptionalIntRow("Corner Radius (px)", p.RoundCorner, 8, 0, 30, 2, v => MutateParams(c => c.RoundCorner = v)));
        typoStack.Children.Add(MakeOptionalDoubleRow("Border Thickness", p.ElementBorderThickness, 1.5, 0.5, 5.0, 0.5, v => MutateParams(c => c.ElementBorderThickness = v)));
        typoStack.Children.Add(MakeOptionalDoubleRow("Arrow Thickness", p.ArrowThickness, 1.5, 0.5, 5.0, 0.5, v => MutateParams(c => c.ArrowThickness = v)));
        PlantUmlSectionsHost.Children.Add(MakeCard("TYPOGRAPHY & STROKES", typoStack));

        // Diagram-Specific Expanders
        var seqStack = new StackPanel();
        seqStack.Children.Add(MakeBoolCheck("Auto-Number Messages", p.Autonumber, v => MutateParams(c => c.Autonumber = v)));
        seqStack.Children.Add(MakeBoolCheck("Hide Footbox Participants", p.HideFootbox, v => MutateParams(c => c.HideFootbox = v)));
        seqStack.Children.Add(MakeEnumComboRow("Message Align", Enum.GetValues<SequenceMessageAlignment>(), p.SequenceMessageAlign, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.SequenceMessageAlign = v)));
        seqStack.Children.Add(MakeTriBoolRow("Response Below Arrow", p.ResponseMessageBelowArrow, v => MutateParams(c => c.ResponseMessageBelowArrow = v)));
        seqStack.Children.Add(MakeEnumComboRow("Lifeline Strategy", Enum.GetValues<SequenceLifelineStrategy>(), p.LifelineStrategy, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.LifelineStrategy = v)));
        seqStack.Children.Add(MakeOptionalIntRow("Box Padding", p.BoxPadding, 10, 0, 40, 2, v => MutateParams(c => c.BoxPadding = v)));
        seqStack.Children.Add(MakeOptionalIntRow("Participant Padding", p.ParticipantPadding, 20, 0, 60, 5, v => MutateParams(c => c.ParticipantPadding = v)));
        PlantUmlSectionsHost.Children.Add(MakeExpander("Sequence", p.SequenceActiveCount, seqStack, () => MutateParams(c => c.ResetSequence())));

        var erStack = new StackPanel();
        erStack.Children.Add(MakeBoolCheck("Hide Entity / Class Circle", p.HideCircle, v => MutateParams(c => c.HideCircle = v)));
        erStack.Children.Add(MakeBoolCheck("Hide Empty Members", p.HideEmptyMembers, v => MutateParams(c => c.HideEmptyMembers = v)));
        erStack.Children.Add(MakeOptionalIntRow("Visibility Icon Size", p.ClassAttributeIconSize, 0, 0, 16, 2, v => MutateParams(c => c.ClassAttributeIconSize = v)));
        erStack.Children.Add(MakeEnumComboRow("Package Style", Enum.GetValues<PackageVisualStyle>(), p.PackageStyle, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.PackageStyle = v)));
        PlantUmlSectionsHost.Children.Add(MakeExpander("ER & Class", p.ErClassActiveCount, erStack, () => MutateParams(c => c.ResetErClass())));

        var compStack = new StackPanel();
        compStack.Children.Add(MakeEnumComboRow("Component Style", Enum.GetValues<ComponentVisualStyle>(), p.ComponentStyle, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.ComponentStyle = v)));
        compStack.Children.Add(MakeEnumComboRow("Actor Style", Enum.GetValues<ActorVisualStyle>(), p.ActorStyle, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.ActorStyle = v)));
        PlantUmlSectionsHost.Children.Add(MakeExpander("Component & Deployment", p.ComponentActiveCount, compStack, () => MutateParams(c => c.ResetComponentDeployment())));

        var actStack = new StackPanel();
        actStack.Children.Add(MakeBoolCheck("Hide Empty State Description", p.HideEmptyDescription, v => MutateParams(c => c.HideEmptyDescription = v)));
        actStack.Children.Add(MakeEnumComboRow("Condition Style", Enum.GetValues<ActivityConditionStyle>(), p.ConditionStyle, PlantUmlCatalog.DisplayName,
            v => MutateParams(c => c.ConditionStyle = v)));
        PlantUmlSectionsHost.Children.Add(MakeExpander("Activity & State", p.ActivityStateActiveCount, actStack, () => MutateParams(c => c.ResetActivityState())));

        var mmStack = new StackPanel();
        mmStack.Children.Add(MakeOptionalIntRow("Wrap Width", p.WrapWidth, 220, 100, 500, 25, v => MutateParams(c => c.WrapWidth = v)));
        mmStack.Children.Add(MakeOptionalIntRow("Node Padding", p.MindmapNodePadding, 10, 4, 28, 2, v => MutateParams(c => c.MindmapNodePadding = v)));
        mmStack.Children.Add(MakeOptionalIntRow("Node Margin", p.MindmapNodeMargin, 8, 2, 24, 2, v => MutateParams(c => c.MindmapNodeMargin = v)));
        PlantUmlSectionsHost.Children.Add(MakeExpander("MindMap & WBS", p.MindmapActiveCount, mmStack, () => MutateParams(c => c.ResetMindmap())));

        _isRefreshing = false;
    }

    private void MutateParams(Action<DiagramParameters> mutator)
    {
        if (_isRefreshing || _vm is null) return;
        var copy = _vm.Params.Clone();
        mutator(copy);
        _vm.UpdateParamsFromInspector(copy);
    }

    private Border MakeCard(string title, UIElement content)
    {
        var stack = new StackPanel();
        var header = new TextBlock
        {
            Text = title,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 0, 8)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        stack.Children.Add(header);
        stack.Children.Add(content);

        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = stack
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");
        return border;
    }

    private Expander MakeExpander(string title, int activeCount, UIElement content, Action onReset)
    {
        var headerDock = new DockPanel();
        if (activeCount > 0)
        {
            var resetBtn = new Button { Content = "Reset", FontSize = 10.5, Margin = new Thickness(8, 0, 0, 0) };
            resetBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            resetBtn.Click += (_, _) => onReset();
            DockPanel.SetDock(resetBtn, Dock.Right);
            headerDock.Children.Add(resetBtn);
        }

        var label = new TextBlock
        {
            Text = activeCount > 0 ? $"{title} ({activeCount})" : title,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, activeCount > 0 ? "AccentBrush" : "PrimaryTextBrush");
        headerDock.Children.Add(label);

        var exp = new Expander
        {
            Header = headerDock,
            IsExpanded = activeCount > 0,
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(8),
            Content = content
        };
        exp.SetResourceReference(Expander.BackgroundProperty, "CardBgBrush");
        exp.SetResourceReference(Expander.BorderBrushProperty, "HairlineBrush");
        exp.SetResourceReference(Expander.ForegroundProperty, "PrimaryTextBrush");
        exp.BorderThickness = new Thickness(1);
        return exp;
    }

    private UIElement MakeBoolCheck(string title, bool current, Action<bool> onChange)
    {
        var cb = new CheckBox
        {
            Content = title,
            IsChecked = current,
            Margin = new Thickness(0, 3, 0, 3),
            FontSize = 11.5
        };
        cb.SetResourceReference(CheckBox.ForegroundProperty, "PrimaryTextBrush");
        cb.Checked += (_, _) => onChange(true);
        cb.Unchecked += (_, _) => onChange(false);
        return cb;
    }

    private UIElement MakeTriBoolRow(string title, bool? current, Action<bool?> onChange)
    {
        var labels = new[] { "Auto", "On", "Off" };
        var currentLabel = current switch { true => "On", false => "Off", _ => "Auto" };
        return MakeStringComboRow(title, labels, currentLabel, v =>
        {
            onChange(v switch { "On" => true, "Off" => false, _ => null });
        });
    }

    private UIElement MakeStringComboRow(string title, string[] items, string? current, Action<string> onChange)
    {
        var dock = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        var combo = new ComboBox
        {
            ItemsSource = items,
            SelectedItem = current ?? items[0],
            Width = 125,
            FontSize = 11.5
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is string s) onChange(s);
        };
        DockPanel.SetDock(combo, Dock.Right);
        dock.Children.Add(combo);

        var lbl = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        dock.Children.Add(lbl);
        return dock;
    }

    private UIElement MakeEnumComboRow<T>(string title, T[] values, T current, Func<T, string> labelFn, Action<T> onChange)
        where T : struct, Enum
    {
        var names = values.Select(labelFn).ToArray();
        return MakeStringComboRow(title, names, labelFn(current), selected =>
        {
            int idx = Array.IndexOf(names, selected);
            if (idx >= 0) onChange(values[idx]);
        });
    }

    private UIElement MakeOptionalIntRow(string title, int? current, int defVal, int min, int max, int step, Action<int?> onChange)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
        var top = new DockPanel();
        var cb = new CheckBox { Content = title, IsChecked = current is not null, FontSize = 11.5 };
        cb.SetResourceReference(CheckBox.ForegroundProperty, "PrimaryTextBrush");
        var valText = new TextBlock
        {
            Text = current is int cv ? cv.ToString(CultureInfo.InvariantCulture) : "Auto",
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };
        valText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        DockPanel.SetDock(valText, Dock.Right);
        top.Children.Add(valText);
        top.Children.Add(cb);
        stack.Children.Add(top);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            SmallChange = step,
            LargeChange = step * 2,
            TickFrequency = step,
            IsSnapToTickEnabled = true,
            Value = current ?? defVal,
            Visibility = current is not null ? Visibility.Visible : Visibility.Collapsed,
            Margin = new Thickness(0, 2, 0, 0)
        };
        cb.Checked += (_, _) => onChange((int)slider.Value);
        cb.Unchecked += (_, _) => onChange(null);
        slider.ValueChanged += (_, e) =>
        {
            if (cb.IsChecked == true) onChange((int)e.NewValue);
        };
        stack.Children.Add(slider);
        return stack;
    }

    private UIElement MakeOptionalDoubleRow(string title, double? current, double defVal, double min, double max, double step, Action<double?> onChange)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
        var top = new DockPanel();
        var cb = new CheckBox { Content = title, IsChecked = current is not null, FontSize = 11.5 };
        cb.SetResourceReference(CheckBox.ForegroundProperty, "PrimaryTextBrush");
        var valText = new TextBlock
        {
            Text = current is double cv ? cv.ToString("F1", CultureInfo.InvariantCulture) : "Auto",
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };
        valText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        DockPanel.SetDock(valText, Dock.Right);
        top.Children.Add(valText);
        top.Children.Add(cb);
        stack.Children.Add(top);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            SmallChange = step,
            TickFrequency = step,
            IsSnapToTickEnabled = true,
            Value = current ?? defVal,
            Visibility = current is not null ? Visibility.Visible : Visibility.Collapsed,
            Margin = new Thickness(0, 2, 0, 0)
        };
        cb.Checked += (_, _) => onChange(Math.Round(slider.Value, 1));
        cb.Unchecked += (_, _) => onChange(null);
        slider.ValueChanged += (_, e) =>
        {
            if (cb.IsChecked == true) onChange(Math.Round(e.NewValue, 1));
        };
        stack.Children.Add(slider);
        return stack;
    }

    private UIElement MakeOptionalHexRow(string title, string? current, string defaultHex, Action<string?> onChange)
    {
        var dock = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        var cb = new CheckBox { Content = title, IsChecked = current is not null, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
        cb.SetResourceReference(CheckBox.ForegroundProperty, "PrimaryTextBrush");

        var tb = new TextBox
        {
            Text = current ?? defaultHex,
            Width = 78,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            IsEnabled = current is not null
        };
        tb.SetResourceReference(StyleProperty, "BlueprintTextBoxStyle");
        DockPanel.SetDock(tb, Dock.Right);

        cb.Checked += (_, _) => onChange(DiagramParamsSyncEngine.NormalizeHex(tb.Text) ?? defaultHex);
        cb.Unchecked += (_, _) => onChange(null);
        tb.LostFocus += (_, _) =>
        {
            if (cb.IsChecked == true && DiagramParamsSyncEngine.NormalizeHex(tb.Text) is { } norm)
            {
                onChange(norm);
            }
        };

        dock.Children.Add(tb);
        dock.Children.Add(cb);
        return dock;
    }

    private void OnResetAllClick(object sender, RoutedEventArgs e) => _vm?.ResetAllParameters();
    private void OnBpmnSimClick(object sender, RoutedEventArgs e) => _vm?.ToggleBpmnSimulation();
    private void OnBpmnSimResetClick(object sender, RoutedEventArgs e) => _vm?.ResetBpmnSimulation();
    private void OnFitClick(object sender, RoutedEventArgs e) => _vm?.ZoomToFit();
    private void OnResetZoomClick(object sender, RoutedEventArgs e) => _vm?.ResetZoom();
    private void OnExportSvgClick(object sender, RoutedEventArgs e) => _ = _vm?.ExportSvgWithDialogAsync();
    private void OnPrevDiffClick(object sender, RoutedEventArgs e) => _vm?.StepDiffItem(-1);
    private void OnNextDiffClick(object sender, RoutedEventArgs e) => _vm?.StepDiffItem(1);

    private void BuildCompareInspector()
    {
        if (_vm is null) return;
        CompareFilterBar.Children.Clear();
        CompareItemsHost.Children.Clear();

        if (!string.IsNullOrEmpty(_vm.CompareErrorMessage))
        {
            var errCard = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8),
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 245, 158, 11))
            };
            errCard.SetResourceReference(Border.BorderBrushProperty, "AccentAmberBrush");
            errCard.Child = new TextBlock
            {
                Text = _vm.CompareErrorMessage,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11.5
            };
            CompareItemsHost.Children.Add(errCard);
        }

        var report = _vm.CompareReport;
        if (report is null)
        {
            CompareTotalBadge.Text = "0";
            CompareItemsHost.Children.Add(new TextBlock
            {
                Text = _vm.IsCompareComputing ? "Computing graph diff\u2026" : "Select a diagram to compare.",
                FontSize = 11.5,
                Margin = new Thickness(4, 16, 4, 4)
            });
            return;
        }

        CompareTotalBadge.Text = report.Counts.TotalChanges.ToString(CultureInfo.InvariantCulture);

        CompareFilterBar.Children.Add(MakeDiffFilterChip("+", report.Counts.Added, _vm.CompareShowAdded, System.Windows.Media.Color.FromRgb(52, 211, 153), () => _vm.CompareShowAdded = !_vm.CompareShowAdded));
        CompareFilterBar.Children.Add(MakeDiffFilterChip("\u2212", report.Counts.Removed, _vm.CompareShowRemoved, System.Windows.Media.Color.FromRgb(248, 113, 113), () => _vm.CompareShowRemoved = !_vm.CompareShowRemoved));
        CompareFilterBar.Children.Add(MakeDiffFilterChip("~", report.Counts.Modified, _vm.CompareShowModified, System.Windows.Media.Color.FromRgb(245, 158, 11), () => _vm.CompareShowModified = !_vm.CompareShowModified));
        if (report.FormatWire == "bpmn" || report.Counts.Moved > 0)
        {
            CompareFilterBar.Children.Add(MakeDiffFilterChip("\u2194", report.Counts.Moved, _vm.CompareShowMoved, System.Windows.Media.Color.FromRgb(34, 211, 238), () => _vm.CompareShowMoved = !_vm.CompareShowMoved));
        }

        var summaryStack = new StackPanel();
        summaryStack.Children.Add(MakeKeyValueRow("Strategy", report.Strategy.DisplayName()));
        if (Math.Abs(report.AlignOffsetX) >= 1 || Math.Abs(report.AlignOffsetY) >= 1)
        {
            summaryStack.Children.Add(MakeKeyValueRow("Auto-Align", $"{report.AlignOffsetX:+0;-0;0}, {report.AlignOffsetY:+0;-0;0} px"));
        }
        summaryStack.Children.Add(MakeKeyValueRow("Unchanged Context", $"{report.Counts.Unchanged} elements"));
        if (_vm.CompareLayoutDriftPx > 48 && report.Strategy == CompareStrategy.PlantUmlSvgOverlay)
        {
            var driftRow = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var splitBtn = new Button { Content = "Split", Padding = new Thickness(6, 1, 6, 1) };
            splitBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            splitBtn.Click += (_, _) => _vm.CompareLens = CompareLens.Split;
            DockPanel.SetDock(splitBtn, Dock.Right);
            driftRow.Children.Add(splitBtn);
            var driftLbl = new TextBlock
            {
                Text = $"High drift (~{(int)_vm.CompareLayoutDriftPx}px)",
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            driftLbl.SetResourceReference(TextBlock.ForegroundProperty, "AccentAmberBrush");
            driftRow.Children.Add(driftLbl);
            summaryStack.Children.Add(driftRow);
        }
        foreach (var w in report.Warnings)
        {
            var wt = new TextBlock { Text = w, TextWrapping = TextWrapping.Wrap, FontSize = 10.5, Margin = new Thickness(0, 4, 0, 0) };
            wt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            summaryStack.Children.Add(wt);
        }
        if (_vm.CompareDocumentMode == DiagramDocumentMode.SqlDdl && !string.IsNullOrWhiteSpace(_vm.CompareGeneratedMigrationSql))
        {
            var openMigBtn = new Button
            {
                Content = "Open Migration SQL",
                Margin = new Thickness(0, 8, 0, 0),
                Padding = new Thickness(8, 4, 8, 4),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            openMigBtn.SetResourceReference(StyleProperty, "AccentButtonStyle");
            openMigBtn.Click += (_, _) => _vm.OpenCompareMigrationSql();
            summaryStack.Children.Add(openMigBtn);
        }
        CompareItemsHost.Children.Add(MakeCard("COMPARE SUMMARY", summaryStack));

        var items = _vm.FilteredCompareDiffItems.ToList();
        if (items.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = report.Counts.TotalChanges == 0 ? "Graphs are semantically identical." : "No changes match active filters.",
                FontSize = 11.5,
                Margin = new Thickness(4, 10, 4, 4)
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            CompareItemsHost.Children.Add(empty);
            return;
        }

        foreach (var item in items)
        {
            CompareItemsHost.Children.Add(MakeDiffItemCard(item));
        }
    }

    private Button MakeDiffFilterChip(string symbol, int count, bool isOn, System.Windows.Media.Color color, Action onClick)
    {
        var btn = new Button
        {
            Content = $"{symbol} {count}",
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10.5,
            FontWeight = isOn ? FontWeights.Bold : FontWeights.Normal,
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(0, 0, 5, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(1),
            Background = isOn
                ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(42, color.R, color.G, color.B))
                : System.Windows.Media.Brushes.Transparent,
            BorderBrush = new System.Windows.Media.SolidColorBrush(isOn ? color : System.Windows.Media.Color.FromArgb(90, 120, 130, 150)),
            Foreground = new System.Windows.Media.SolidColorBrush(isOn ? color : System.Windows.Media.Color.FromRgb(140, 150, 170))
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private DockPanel MakeKeyValueRow(string key, string val)
    {
        var dp = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var k = new TextBlock { Text = key, FontSize = 11 };
        k.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        var v = new TextBlock
        {
            Text = val,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10.5,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        v.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        DockPanel.SetDock(v, Dock.Right);
        dp.Children.Add(v);
        dp.Children.Add(k);
        return dp;
    }

    private Border MakeDiffItemCard(DiagramDiffItem item)
    {
        bool isSelected = _vm?.SelectedDiffItemId == item.Id;
        var accentColor = item.Kind switch
        {
            DiagramDiffKind.Added => System.Windows.Media.Color.FromRgb(52, 211, 153),
            DiagramDiffKind.Removed => System.Windows.Media.Color.FromRgb(248, 113, 113),
            DiagramDiffKind.Modified => System.Windows.Media.Color.FromRgb(245, 158, 11),
            DiagramDiffKind.Moved => System.Windows.Media.Color.FromRgb(34, 211, 238),
            _ => System.Windows.Media.Color.FromRgb(148, 163, 184)
        };

        var root = new StackPanel();
        var top = new DockPanel();

        int? line = item.TargetLine ?? item.BaseLine;
        if (line is int ln)
        {
            var jumpBtn = new Button
            {
                Content = $"L{ln}",
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9.5,
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(4, 0, 0, 0)
            };
            jumpBtn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            jumpBtn.Click += (s, ev) =>
            {
                ev.Handled = true;
                _vm?.JumpToDiffItemCode(item);
            };
            DockPanel.SetDock(jumpBtn, Dock.Right);
            top.Children.Add(jumpBtn);
        }

        var badge = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(46, accentColor.R, accentColor.G, accentColor.B)),
            Child = new TextBlock
            {
                Text = item.Kind.BadgeSymbol(),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new System.Windows.Media.SolidColorBrush(accentColor)
            }
        };
        DockPanel.SetDock(badge, Dock.Left);
        top.Children.Add(badge);

        var titleStack = new StackPanel();
        var titleTxt = new TextBlock { Text = item.Label, FontWeight = FontWeights.SemiBold, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
        titleTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        var subTxt = new TextBlock { Text = $"{item.ElementType} \u2022 {item.Summary}", FontSize = 10, TextWrapping = TextWrapping.Wrap };
        subTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        titleStack.Children.Add(titleTxt);
        titleStack.Children.Add(subTxt);
        top.Children.Add(titleStack);
        root.Children.Add(top);

        foreach (var pd in item.SafePropertyDiffs)
        {
            var propBorder = new Border
            {
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 3, 5, 3),
                Margin = new Thickness(0, 4, 0, 0)
            };
            propBorder.SetResourceReference(Border.BackgroundProperty, "WindowBgBrush");
            var propStack = new StackPanel();
            var fTxt = new TextBlock
            {
                Text = pd.Field,
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold
            };
            fTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            propStack.Children.Add(fTxt);

            var diffLine = new TextBlock
            {
                Text = $"{pd.BeforeValue ?? "\u2014"} \u2192 {pd.AfterValue ?? "\u2014"}",
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 10,
                TextWrapping = TextWrapping.Wrap
            };
            diffLine.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            propStack.Children.Add(diffLine);
            propBorder.Child = propStack;
            root.Children.Add(propBorder);
        }

        var card = new Border
        {
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(isSelected ? 1.5 : 1),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 7),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = root
        };
        card.SetResourceReference(Border.BackgroundProperty, isSelected ? "AccentTintBrush" : "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, isSelected ? "AccentBrush" : "HairlineBrush");
        card.MouseLeftButtonUp += (_, _) => _vm?.SelectDiffItem(item.Id);
        return card;
    }

    private void OnExportJpegClick(object sender, RoutedEventArgs e) => _vm?.OpenExportJpegSheet();
    private void OnToggleSourceEditorClick(object sender, RoutedEventArgs e) => _vm?.ToggleTextPane();
    private void OnReloadWebDocClick(object sender, RoutedEventArgs e) => _vm?.ReloadDiagramPreview();
    private void OnJsonPrettyClick(object sender, RoutedEventArgs e) => _vm?.RunJsonDataAction("format");
    private void OnJsonMinifyClick(object sender, RoutedEventArgs e) => _vm?.RunJsonDataAction("minify");
    private void OnJsonSortKeysClick(object sender, RoutedEventArgs e) => _vm?.RunJsonDataAction("sortKeys");
    private void OnJsonConvertClick(object sender, RoutedEventArgs e) => _vm?.RunJsonDataAction("convertFormat");
    private void OnWhiteboardSnapChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshing || _vm is null) return;
        bool enabled = WhiteboardSnapCheck.IsChecked == true;
        _vm.WhiteboardSnapToGrid = enabled;
        _vm.RunWhiteboardAction("setCanvasOption", new Dictionary<string, object?> { ["snapToGrid"] = enabled });
    }

    private void BuildWhiteboardFormatControls(WhiteboardInspectorState wb)
    {
        if (_vm is null) return;
        WhiteboardFormatHost.Children.Clear();

        // Canvas options
        var canvasStack = new StackPanel();
        canvasStack.Children.Add(MakeBoolCheck("Show Grid", wb.Canvas.GridEnabled, v => _vm.RunWhiteboardAction("setCanvasOption", new Dictionary<string, object?> { ["gridEnabled"] = v })));
        canvasStack.Children.Add(MakeBoolCheck("Alignment Guides", wb.Canvas.GuidesEnabled, v => _vm.RunWhiteboardAction("setCanvasOption", new Dictionary<string, object?> { ["guidesEnabled"] = v })));
        canvasStack.Children.Add(MakeBoolCheck("Page View", wb.Canvas.PageView, v => _vm.RunWhiteboardAction("setCanvasOption", new Dictionary<string, object?> { ["pageView"] = v })));
        WhiteboardFormatHost.Children.Add(MakeCard("CANVAS OPTIONS", canvasStack));

        if (wb.SelectionCount == 0)
        {
            var hint = new TextBlock
            {
                Text = "Select a shape or connector to edit fill, stroke, arrows, typography, and geometry.",
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            WhiteboardFormatHost.Children.Add(MakeCard("FORMAT INSPECTOR", hint));
            return;
        }

        // Style card
        var styleStack = new StackPanel();
        if (wb.HasVertex)
        {
            styleStack.Children.Add(MakeBoolCheck("Fill Enabled", wb.HasFill, v => _vm.ApplyWhiteboardStyle(new() { ["fillColor"] = v ? (wb.FillColor == "none" ? "#ffffff" : wb.FillColor) : "none" })));
            styleStack.Children.Add(MakeBoolCheck("Rounded Corners", wb.Rounded, v => _vm.ApplyWhiteboardStyle(new() { ["rounded"] = v })));
            styleStack.Children.Add(MakeBoolCheck("Drop Shadow", wb.Shadow, v => _vm.ApplyWhiteboardStyle(new() { ["shadow"] = v })));
        }
        styleStack.Children.Add(MakeBoolCheck("Stroke Enabled", wb.HasStroke, v => _vm.ApplyWhiteboardStyle(new() { ["strokeColor"] = v ? (wb.StrokeColor == "none" ? "#475569" : wb.StrokeColor) : "none" })));
        string[] dashes = ["solid", "dashed", "dotted"];
        styleStack.Children.Add(MakeStringComboRow("Dash", dashes, wb.DashStyle, v => _vm.ApplyWhiteboardStyle(new() { ["dashStyle"] = v })));
        WhiteboardFormatHost.Children.Add(MakeCard($"STYLE ({wb.SelectionCount} selected)", styleStack));

        // Connector options
        if (wb.HasEdge)
        {
            var edgeStack = new StackPanel();
            string[] routes = ["orthogonal", "straight", "curved", "entity"];
            edgeStack.Children.Add(MakeStringComboRow("Routing", routes, wb.EdgeRoute, v => _vm.ApplyWhiteboardStyle(new() { ["edgeRoute"] = v })));
            string[] arrows = ["none", "classic", "block", "open", "diamond", "oval"];
            edgeStack.Children.Add(MakeStringComboRow("Start Arrow", arrows, wb.StartArrow, v => _vm.ApplyWhiteboardStyle(new() { ["startArrow"] = v })));
            edgeStack.Children.Add(MakeStringComboRow("End Arrow", arrows, wb.EndArrow, v => _vm.ApplyWhiteboardStyle(new() { ["endArrow"] = v })));
            var edgeBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var revBtn = new Button { Content = "Reverse", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 3, 8, 3) };
            revBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            revBtn.Click += (_, _) => _vm.RunWhiteboardAction("reverseEdge");
            var rstBtn = new Button { Content = "Reset Route", Padding = new Thickness(8, 3, 8, 3) };
            rstBtn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            rstBtn.Click += (_, _) => _vm.RunWhiteboardAction("resetEdgeRoute");
            edgeBtns.Children.Add(revBtn);
            edgeBtns.Children.Add(rstBtn);
            edgeStack.Children.Add(edgeBtns);
            WhiteboardFormatHost.Children.Add(MakeCard("CONNECTOR", edgeStack));
        }

        // Typography card
        var txtStack = new StackPanel();
        txtStack.Children.Add(MakeBoolCheck("Bold", wb.Bold, v => _vm.ApplyWhiteboardStyle(new() { ["bold"] = v })));
        txtStack.Children.Add(MakeBoolCheck("Italic", wb.Italic, v => _vm.ApplyWhiteboardStyle(new() { ["italic"] = v })));
        txtStack.Children.Add(MakeBoolCheck("Underline", wb.Underline, v => _vm.ApplyWhiteboardStyle(new() { ["underline"] = v })));
        WhiteboardFormatHost.Children.Add(MakeCard("TEXT", txtStack));

        // Arrange card
        var arrGrid = new Grid();
        arrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        arrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        arrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        arrGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        arrGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        (string Label, string Action, int Col, int Row)[] zActions =
        [
            ("To Front", "bringToFront", 0, 0),
            ("Forward", "bringForward", 2, 0),
            ("Backward", "sendBackward", 0, 1),
            ("To Back", "sendToBack", 2, 1)
        ];
        foreach (var (lbl, act, col, row) in zActions)
        {
            var b = new Button { Content = lbl, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(6, 3, 6, 3) };
            b.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
            b.Click += (_, _) => _vm.RunWhiteboardAction(act);
            Grid.SetColumn(b, col);
            Grid.SetRow(b, row);
            arrGrid.Children.Add(b);
        }
        WhiteboardFormatHost.Children.Add(MakeCard("ARRANGE", arrGrid));
    }
}
