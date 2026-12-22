using System.Windows;
using Topograph.App.Theme;

namespace Topograph.App.Windows;

public partial class TextPromptDialog : Window
{
    public string? EnteredText { get; private set; }

    public TextPromptDialog(string title, string message, StudioAppearanceTheme theme, string initialValue = "")
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        InputBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, theme);
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        EnteredText = InputBox.Text;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
