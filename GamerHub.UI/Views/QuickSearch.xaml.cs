using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GamerHub.UI.Views;

public partial class QuickSearch : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(QuickSearch),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty PromptProperty = DependencyProperty.Register(
        nameof(Prompt), typeof(string), typeof(QuickSearch), new PropertyMetadata(""));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Prompt { get => (string)GetValue(PromptProperty); set => SetValue(PromptProperty, value); }

    public QuickSearch() => InitializeComponent();

    public void StartSearch()
    {
        Input.Focus();
        Input.SelectAll();
    }

    private void Clear(object sender, RoutedEventArgs e)
    {
        Input.Clear();
        Input.Focus();
    }

    private void HandleKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Input.Text.Length == 0) return;
        Input.Clear();
        e.Handled = true;
    }
}
