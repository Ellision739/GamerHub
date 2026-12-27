using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        Editor.PreviewMouseWheel += (_, e) =>
        {
            // Let the page continue scrolling once the note reaches either edge.
            if (e.Delta > 0 && Editor.VerticalOffset > 0) return;
            if (e.Delta < 0 && Editor.VerticalOffset + Editor.ViewportHeight < Editor.ExtentHeight - .5) return;
            var lines = SystemParameters.WheelScrollLines;
            double distance = lines < 0 ? DetailScroll.ViewportHeight : 16d * lines;
            DetailScroll.ScrollToVerticalOffset(DetailScroll.VerticalOffset - e.Delta / 120d * distance);
            e.Handled = true;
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

    private void Jump(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } || FindName(name) is not FrameworkElement target) return;
        var top = target.TranslatePoint(new Point(), Sections).Y;
        _jumpOffset = Math.Clamp(top - 8, 0, DetailScroll.ScrollableHeight);
        _jumpTarget = name;
        DetailScroll.ScrollToVerticalOffset(_jumpOffset);
        UpdateLinks(name);
    }

    private double _jumpOffset;
    private string? _jumpTarget;

    private void TrackSection(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource != DetailScroll || !IsLoaded) return;
        bool pastTitle = e.VerticalOffset > GameTitle.TranslatePoint(new Point(0, GameTitle.ActualHeight), Sections).Y;
        GameTitleButton.Visibility = pastTitle ? Visibility.Visible : Visibility.Collapsed;
        OriginButton.Visibility = pastTitle ? Visibility.Collapsed : Visibility.Visible;

        // Two short sections can share the last viewport. Keep the requested one highlighted.
        if (_jumpTarget != null && Math.Abs(e.VerticalOffset - _jumpOffset) < 1) return;
        _jumpTarget = null;
        var section = new FrameworkElement[] { Sessions, Media, Ratings, Review }
            .FirstOrDefault(item => item.TranslatePoint(new Point(), Sections).Y <= e.VerticalOffset + 24);
        if (e.VerticalOffset > 0 && e.VerticalOffset >= DetailScroll.ScrollableHeight - 1) section = Sessions;
        UpdateLinks(section?.Name);
    }

    private void UpdateLinks(string? section)
    {
        foreach (Button button in Links.Children)
            Selector.SetIsSelected(button, Equals(button.Tag, section));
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
            foreach (var heading in outline.Headings)
            {
                doc.Blocks.Add(new Paragraph(new Run(heading))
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
