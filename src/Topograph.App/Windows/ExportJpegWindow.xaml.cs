using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class ExportJpegWindow : Window
{
    private readonly StudioViewModel _vm;
    private bool _isReady;

    public ExportJpegWindow(StudioViewModel vm)
    {
        _vm = vm;
        InitializeComponent();

        PresetCombo.SelectedIndex = _vm.ExportOptions.SizingMode switch
        {
            JpegSizingMode.ScaleMultiplier sm when Math.Abs(sm.Factor - 1.0) < 0.05 => 0,
            JpegSizingMode.ScaleMultiplier sm when Math.Abs(sm.Factor - 2.0) < 0.05 => 1,
            JpegSizingMode.ScaleMultiplier sm when Math.Abs(sm.Factor - 4.0) < 0.05 => 3,
            JpegSizingMode.CustomPixelWidth => 4,
            _ => 2
        };
        if (_vm.ExportOptions.SizingMode is JpegSizingMode.CustomPixelWidth cpw)
        {
            CustomWidthBox.Text = cpw.TargetWidth.ToString(CultureInfo.InvariantCulture);
            CustomWidthPanel.Visibility = Visibility.Visible;
        }
        QualitySlider.Value = _vm.ExportOptions.Quality;
        BgColorBox.Text = _vm.ExportOptions.BackgroundColorHex;
        _isReady = true;
        UpdateEstimate();

        Loaded += (_, _) => WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
    }

    private void UpdateEstimate()
    {
        if (!_isReady) return;
        int baseW = Math.Max(100, _vm.DiagramPixelWidth);
        int baseH = Math.Max(100, _vm.DiagramPixelHeight);
        var metrics = PlantUmlRenderService.ComputeExportMetrics(baseW, baseH, _vm.ExportOptions.SizingMode);
        EstimateText.Text = $"{metrics.PixelWidth} \u00D7 {metrics.PixelHeight} px  \u2022  {metrics.EffectiveDpi} DPI";
        QualityValueText.Text = $"{(int)Math.Round(QualitySlider.Value * 100)}%";
    }

    private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isReady) return;
        CustomWidthPanel.Visibility = PresetCombo.SelectedIndex == 4 ? Visibility.Visible : Visibility.Collapsed;
        _vm.ExportOptions.SizingMode = PresetCombo.SelectedIndex switch
        {
            0 => new JpegSizingMode.ScaleMultiplier(1.0),
            1 => new JpegSizingMode.ScaleMultiplier(2.0),
            2 => new JpegSizingMode.ScaleMultiplier(3.0),
            3 => new JpegSizingMode.ScaleMultiplier(4.0),
            _ => new JpegSizingMode.CustomPixelWidth(ParseCustomWidth())
        };
        UpdateEstimate();
    }

    private void OnCustomWidthChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isReady || PresetCombo.SelectedIndex != 4) return;
        _vm.ExportOptions.SizingMode = new JpegSizingMode.CustomPixelWidth(ParseCustomWidth());
        UpdateEstimate();
    }

    private int ParseCustomWidth() =>
        int.TryParse(CustomWidthBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w)
            ? Math.Clamp(w, 200, 10000)
            : 2400;

    private void OnQualityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isReady) return;
        _vm.ExportOptions.Quality = QualitySlider.Value;
        UpdateEstimate();
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        _vm.ExportOptions.BackgroundColorHex = DiagramParamsSyncEngine.NormalizeHex(BgColorBox.Text) ?? "#FFFFFF";

        var dlg = new SaveFileDialog
        {
            Title = "Export High-Resolution JPEG",
            Filter = "JPEG Image (*.jpg)|*.jpg;*.jpeg",
            DefaultExt = ".jpg",
            FileName = $"{_vm.DocumentBaseName}-highres.jpg",
            InitialDirectory = _vm.CurrentFilePath is not null
                ? Path.GetDirectoryName(_vm.CurrentFilePath)
                : _vm.WorkspaceFolderPath
        };
        if (dlg.ShowDialog() != true) return;

        ExportButton.IsEnabled = false;
        try
        {
            var result = await _vm.ExportCurrentDiagramJpegAsync(_vm.ExportOptions);
            await File.WriteAllBytesAsync(dlg.FileName, result.JpegData);
            _vm.ShowTransientStatus($"Exported JPEG ({result.PixelWidth}\u00D7{result.PixelHeight} px @ {result.EffectiveDpi} DPI)");
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "JPEG Export Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();
}
