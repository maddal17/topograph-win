using System.Windows;
using System.Windows.Controls;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class CompareSnapshotWindow : Window
{
    private readonly StudioViewModel _vm;

    public CompareSnapshotWindow(StudioViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        SubtitleText.Text = $"Base (A) will be overlaid against your active {(_vm.DocumentMode == DiagramDocumentMode.Bpmn ? "BPMN 2.0" : "PlantUML")} diagram as Target (B).";
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
        try
        {
            if (Clipboard.ContainsText())
            {
                var clip = Clipboard.GetText();
                if (!string.IsNullOrWhiteSpace(clip) && BpmnSupport.DetectMode(null, clip) == _vm.DocumentMode)
                {
                    SourceBox.Text = clip;
                }
            }
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Clipboard temporarily locked by another process
        }
        UpdateValidation();
        SourceBox.Focus();
    }

    private void OnPasteClipboardClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText())
                SourceBox.Text = Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Clipboard temporarily locked by another process
        }
    }

    private void OnUseActiveCodeClick(object sender, RoutedEventArgs e)
    {
        SourceBox.Text = _vm.SourceCode;
    }

    private void OnSourceChanged(object sender, TextChangedEventArgs e) => UpdateValidation();

    private void UpdateValidation()
    {
        var text = SourceBox.Text ?? string.Empty;
        var trimmed = text.Trim();
        string? err = null;
        if (trimmed.Length == 0)
        {
            err = $"Paste or type a {(_vm.DocumentMode == DiagramDocumentMode.Bpmn ? "BPMN 2.0 XML" : "PlantUML")} diagram to use as Base (A).";
        }
        else
        {
            var detected = BpmnSupport.DetectMode(null, trimmed);
            if (detected != _vm.DocumentMode)
            {
                err = $"Format mismatch: active diagram is {_vm.DocumentMode}, pasted snippet looks like {detected}.";
            }
            else if (_vm.DocumentMode == DiagramDocumentMode.Bpmn && BpmnXmlValidator.Validate(text) is { } xmlErr)
            {
                err = $"BPMN XML error at line {xmlErr.Line}: {xmlErr.Message}";
            }
        }

        ValidationText.Text = err ?? string.Empty;
        ValidationText.Visibility = err is null ? Visibility.Collapsed : Visibility.Visible;
        StartButton.IsEnabled = err is null;
    }

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        _vm.StartCompareWithPastedSnapshot(SourceBox.Text, LabelBox.Text);
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
