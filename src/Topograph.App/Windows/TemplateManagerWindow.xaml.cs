using System.Windows;
using System.Windows.Controls;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class TemplateManagerWindow : Window
{
    private readonly StudioViewModel _vm;
    private string _selectedId = string.Empty;
    private bool _isLoading;

    public TemplateManagerWindow(StudioViewModel vm, string? initialSelectionId = null)
    {
        _vm = vm;
        InitializeComponent();

        KindCombo.ItemsSource = Enum.GetValues<DiagramKind>();
        _selectedId = initialSelectionId ?? _vm.Templates.FirstOrDefault()?.Id ?? string.Empty;

        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            ReloadList();
        };
    }

    private void ReloadList()
    {
        _isLoading = true;
        TemplateListBox.Items.Clear();
        int targetIdx = 0;
        int i = 0;
        foreach (var tpl in _vm.Templates)
        {
            var tag = tpl.IsBuiltIn
                ? (_vm.IsTemplateCustomized(tpl) ? " [edited]" : string.Empty)
                : " [custom]";
            var item = new ListBoxItem
            {
                Content = $"{tpl.Name}{tag}",
                Tag = tpl.Id,
                Foreground = FindResource("PrimaryTextBrush") as System.Windows.Media.Brush
            };
            TemplateListBox.Items.Add(item);
            if (tpl.Id == _selectedId) targetIdx = i;
            i++;
        }
        _isLoading = false;
        if (TemplateListBox.Items.Count > 0)
        {
            TemplateListBox.SelectedIndex = targetIdx;
            LoadSelectedDraft();
        }
    }

    private void LoadSelectedDraft()
    {
        var tpl = _vm.Templates.FirstOrDefault(t => t.Id == _selectedId);
        if (tpl is null) return;
        _isLoading = true;
        NameBox.Text = tpl.Name;
        KindCombo.SelectedItem = tpl.Kind;
        CodeBox.Text = tpl.Code;
        ResetButton.Visibility = tpl.IsBuiltIn && _vm.IsTemplateCustomized(tpl) ? Visibility.Visible : Visibility.Collapsed;
        DeleteButton.Visibility = !tpl.IsBuiltIn ? Visibility.Visible : Visibility.Collapsed;
        _isLoading = false;
    }

    private void CommitDraft()
    {
        var tpl = _vm.Templates.FirstOrDefault(t => t.Id == _selectedId);
        if (tpl is null) return;
        var kind = KindCombo.SelectedItem is DiagramKind k ? k : tpl.Kind;
        var updated = new DiagramTemplate(tpl.Id, NameBox.Text, kind, CodeBox.Text, tpl.IsBuiltIn);
        _vm.TemplateStore.SaveTemplate(updated);
        _vm.ReloadTemplates();
    }

    private void OnTemplateSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (TemplateListBox.SelectedItem is ListBoxItem lbi && lbi.Tag is string id)
        {
            CommitDraft();
            _selectedId = id;
            LoadSelectedDraft();
        }
    }

    private void OnNewCustomClick(object sender, RoutedEventArgs e)
    {
        CommitDraft();
        var created = _vm.TemplateStore.CreateCustomTemplate("New Template", DiagramKind.Custom, TemplateStore.BlankTemplateCode);
        _vm.ReloadTemplates();
        _selectedId = created.Id;
        ReloadList();
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _vm.TemplateStore.ResetBuiltInTemplate(_selectedId);
        _vm.ReloadTemplates();
        ReloadList();
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        _vm.TemplateStore.DeleteCustomTemplate(_selectedId);
        _vm.ReloadTemplates();
        _selectedId = _vm.Templates.FirstOrDefault()?.Id ?? string.Empty;
        ReloadList();
    }

    private void OnSaveDraftClick(object sender, RoutedEventArgs e)
    {
        CommitDraft();
        ReloadList();
    }

    private void OnUseTemplateClick(object sender, RoutedEventArgs e)
    {
        CommitDraft();
        var tpl = _vm.Templates.FirstOrDefault(t => t.Id == _selectedId);
        if (tpl is not null)
        {
            _vm.CreateFromTemplate(tpl);
        }
        Close();
    }

    private void OnDoneClick(object sender, RoutedEventArgs e)
    {
        CommitDraft();
        Close();
    }
}
