using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace GamerHub.UI.Views.Details;

public partial class DetailsView : UserControl
{
    private bool _ready;
    private readonly System.Windows.Threading.DispatcherTimer _autosave = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private const string Prefix = "gj-rtf:1:";

    public DetailsView()
    {
        InitializeComponent();
        _autosave.Tick += (_, _) =>
        {
            _autosave.Stop();
            if (DataContext is MainViewModel model) model.FlushNote();
        };
        Unloaded += (_, _) => _autosave.Stop();
        Loaded += (_, _) =>
        {
            if (_ready || DataContext is not MainViewModel model) return;
            LoadNote(Editor.Document, model.Note);
            _ready = true;
        };
        Editor.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control) return;
            e.Handled = true;
            SaveNote(this, e);
        };
        DataObject.AddPastingHandler(Editor, (_, e) =>
        {
            if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText;
            else e.CancelCommand();
        });
        Picker.Picked += face =>
        {
            Editor.Focus();
            Editor.Selection.Text = face;
            Editor.CaretPosition = Editor.Selection.End;
        };
    }

    public static string SerializeNote(FlowDocument document)
    {
        var range = new TextRange(document.ContentStart, document.ContentEnd);
        if (range.IsEmpty) return "";
        using var buffer = new MemoryStream();
        range.Save(buffer, DataFormats.Rtf);
        return Prefix + Convert.ToBase64String(buffer.ToArray());
    }

    public static void LoadNote(FlowDocument document, string source)
    {
        var range = new TextRange(document.ContentStart, document.ContentEnd);
        if (source.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                using var buffer = new MemoryStream(Convert.FromBase64String(source[Prefix.Length..]));
                range.Load(buffer, DataFormats.Rtf);
                return;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or IOException) { }
        }
        range.Text = source;
    }

    private void Changed(object sender, TextChangedEventArgs e)
    {
        if (!_ready || DataContext is not MainViewModel model) return;
        model.NoteChanged(() => SerializeNote(Editor.Document));
        _autosave.Stop();
        _autosave.Start();
    }

    private void ResizeRatingGrid(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged || e.NewSize.Width < 1) return;
        var columns = Math.Clamp((int)(e.NewSize.Width / 318), 1, 4);
        ((WrapPanel)sender).ItemWidth = Math.Floor(e.NewSize.Width / columns);
    }

    private void ToggleOutlines(object sender, RoutedEventArgs e)
    {
        bool open = OutlinePanel.Visibility != Visibility.Visible;
        OutlinePanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        OutlineChevron.Text = open ? "\uE70E" : "\uE70D";
    }

    private void InsertOutline(object sender, RoutedEventArgs e)
    {
        if (!_ready || sender is not Button { DataContext: ReviewOutline outline }) return;
        ToggleOutlines(sender, e);
        Editor.Focus();
        AppendOutline(Editor, outline);
    }

    public static void AppendOutline(RichTextBox editor, ReviewOutline outline)
    {
        // Append even when the user has selected some of their existing review.
        using (editor.DeclareChangeBlock())
        {
            var doc = editor.Document;
            if (doc.Blocks.Count == 1 && doc.Blocks.FirstBlock is Paragraph first &&
                new TextRange(first.ContentStart, first.ContentEnd).IsEmpty)
                doc.Blocks.Clear();

            Paragraph? firstAnswer = null;
            foreach (var question in outline.Questions)
            {
                doc.Blocks.Add(new Paragraph(new Run(question))
                {
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Plum,
                    Margin = new Thickness(0, 8, 0, 4)
                });
                var answer = new Paragraph { Margin = new Thickness(0, 0, 0, 8) };
                doc.Blocks.Add(answer);
                firstAnswer ??= answer;
            }

            if (firstAnswer != null)
            {
                editor.CaretPosition = firstAnswer.ContentStart;
                firstAnswer.BringIntoView();
            }
        }
    }

    private void Format(object sender, RoutedEventArgs e)
    {
        Editor.Focus();
        if (sender is Button { Tag: RoutedCommand command } && command.CanExecute(null, Editor))
            command.Execute(null, Editor);
    }

    private void ChangeFont(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || sender is not ComboBox { SelectedItem: ComboBoxItem { Content: string value } }) return;
        Editor.Focus();
        if (sender == Typeface) Editor.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily(value));
        else Editor.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, double.Parse(value));
    }

    private void SaveNote(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).FlushNote();
}
