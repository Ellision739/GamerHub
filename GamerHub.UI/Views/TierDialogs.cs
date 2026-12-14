using GamerHub.UI.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GamerHub.UI.Views;

public static partial class Dialogs
{
    private sealed record DialogOwner(IntPtr Handle) : System.Windows.Forms.IWin32Window;

    public static void EditBand(TierBand? band, Action<TierBand> save)
    {
        var form = new Form(band == null ? "Новый тир" : "Изменить тир");
        var name = form.Field("Название", new TextBox { Text = band?.Name ?? "", MaxLength = 32 });
        var palette = form.Field("Цвет", new WrapPanel());
        var selected = band?.Color ?? "#AC8AFF";
        var custom = form.Field("Предпросмотр", new Button { Content = "Открыть палитру…" });
        void Select(string hex)
        {
            selected = hex;
            var c = (Color)ColorConverter.ConvertFromString(hex);
            custom.Background = new SolidColorBrush(c);
            custom.Foreground = .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB > .2 ? Brushes.Black : Brushes.White;
        }
        foreach (var color in new[] { "#FF868E", "#FFB576", "#F8D56A", "#84DAB4", "#53D4DC", "#85BDF9", "#BD9AF8", "#F989C8", "#ADB6D0", "#46415E" })
        {
            var tile = new Button { Width = 42, Height = 38, Background = (Brush)new BrushConverter().ConvertFromString(color)!,
                Margin = new Thickness(0, 0, 6, 0) };
            tile.Click += (_, _) => Select(color);
            palette.Children.Add(tile);
        }
        Select(selected);
        custom.Click += (_, _) =>
        {
            using var picker = new System.Windows.Forms.ColorDialog
            {
                FullOpen = true, AnyColor = true, Color = System.Drawing.ColorTranslator.FromHtml(selected)
            };
            var owner = new DialogOwner(new System.Windows.Interop.WindowInteropHelper(form).Handle);
            if (picker.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK)
                Select($"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}");
        };
        form.Submit("Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException("Введите название тира.");
            save(new TierBand(band?.Key ?? Guid.NewGuid().ToString("N"), name.Text.Trim(), selected));
        });
    }

    public static void RenameList(string current, Action<string> save)
    {
        var form = new Form("Переименовать тир-лист");
        var name = form.Field("Название", new TextBox { Text = current, MaxLength = 60 });
        form.Submit("Сохранить", () => save(name.Text.Trim()));
    }

    public static void EditExtra(SteamGridDbService api, string root, ExtraGame? game, Action<ExtraGame> save)
    {
        var title = game?.Title ?? "";
        if (game == null)
        {
            var search = new TitleSearch(api);
            if (search.ShowDialog() != true) return;
            if (search.Extra != null) { save(search.Extra); return; }
            title = search.NameEntered;
        }

        var form = new Form(game == null ? "Своя игра" : "Изменить игру");
        var name = form.Field("Название", new TextBox { Text = title, MaxLength = 160 });
        var preview = form.Field("Обложка · 600 × 900", new Image { Width = 148, Height = 222, Stretch = Stretch.Uniform });
        var path = game?.CoverPath;
        System.Windows.Media.Imaging.BitmapSource? custom = null;
        if (System.IO.File.Exists(path))
        {
            try { preview.Source = PosterImage.Fit(path); }
            catch (Exception) { path = null; }
        }
        var controls = form.Field("Изображение сохранится целиком, без обрезки", new WrapPanel());
        var upload = new Button { Content = "Загрузить фото" };
        var online = new Button { Content = "SteamGridDB", Margin = new Thickness(8,0,8,0) };
        var clear = new Button { Content = "Убрать" };
        controls.Children.Add(upload);
        controls.Children.Add(online);
        controls.Children.Add(clear);
        clear.Click += (_, _) => { path = null; custom = null; preview.Source = null; };
        upload.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Images };
            if (dialog.ShowDialog(form) != true) return;
            try { preview.Source = custom = PosterImage.Fit(dialog.FileName); }
            catch (Exception) { MessageBox.Show(form, "Не удалось открыть фото. Выберите другой файл.", "GameJournal"); }
        };
        online.Click += (_, _) =>
        {
            var picker = new CoverPicker(form, api, name.Text.Trim());
            if (picker.ShowDialog() != true || picker.LocalPath == null) return;
            try
            {
                preview.Source = PosterImage.Fit(picker.LocalPath);
                path = picker.LocalPath;
                custom = null;
            }
            catch (Exception) { MessageBox.Show(form, "Не удалось прочитать обложку.", "GameJournal"); }
        };
        form.Submit(game == null ? "Добавить в список" : "Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException("Введите название игры.");
            save(new ExtraGame(game?.Id ?? Guid.NewGuid(), name.Text.Trim(), custom == null ? path : PosterImage.Save(custom, root)));
        });
    }
}
