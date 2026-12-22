using System.Windows;
using System.Windows.Controls;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class MarkdownFormattingToolbarControl : UserControl
{
    public event Action<MarkdownFormatAction>? FormatRequested;

    public MarkdownFormattingToolbarControl()
    {
        InitializeComponent();
    }

    private void OnH1Click(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Heading1);
    private void OnH2Click(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Heading2);
    private void OnH3Click(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Heading3);
    private void OnBoldClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Bold);
    private void OnItalicClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Italic);
    private void OnStrikeClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Strikethrough);
    private void OnCodeClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.InlineCode);
    private void OnBulletClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.BulletList);
    private void OnNumberedClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.NumberedList);
    private void OnTaskClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.TaskList);
    private void OnQuoteClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Blockquote);
    private void OnLinkClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Link);
    private void OnImageClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Image);
    private void OnTableClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.Table);
    private void OnHrClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.HorizontalRule);
    private void OnCodeBlockClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.CodeBlock);
    private void OnPlantUmlClick(object sender, RoutedEventArgs e) => FormatRequested?.Invoke(MarkdownFormatAction.PlantUmlBlock);
}
