using GamerHub.UI.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GamerHub.UI.Views;

public static partial class Dialogs
{
    public static void EditBand(TierBand? band, Action<TierBand> save)
    {
        var form = new Form(band == null ? "Новый тир" : "Изменить тир");
        var name = form.Field("Название", new TextBox { Text = band?.Name ?? "", MaxLength = 32 });
        var palette = form.Field("Цвет", new WrapPanel());
        var hex = form.Field("Свой цвет · #RRGGBB", new TextBox { Text = band?.Color ?? "#AC8AFF", MaxLength = 7 });
        foreach (var color in new[] { "#FF868E", "#FFB576", "#F8D56A", "#84DAB4", "#53D4DC", "#85BDF9", "#BD9AF8", "#F989C8", "#ADB6D0", "#46415E" })
        {
            var tile = new Button { Width = 42, Height = 38, Background = (Brush)new BrushConverter().ConvertFromString(color)!,
                ToolTip = color, Margin = new Thickness(0, 0, 6, 0) };
            tile.Click += (_, _) => hex.Text = color;
            palette.Children.Add(tile);
        }
        form.Submit("Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException("Введите название тира.");
            if (hex.Text.Length != 7 || hex.Text[0] != '#' || !hex.Text.Skip(1).All(Uri.IsHexDigit))
                throw new InvalidOperationException("Выберите цвет или введите код в формате #RRGGBB.");
            save(new TierBand(band?.Key ?? Guid.NewGuid().ToString("N"), name.Text.Trim(), hex.Text));
        });
    }

    public static void RenameList(string current, Action<string> save)
    {
        var form = new Form("Переименовать тир-лист");
        var name = form.Field("Название", new TextBox { Text = current, MaxLength = 60 });
        form.Submit("Сохранить", () => save(name.Text.Trim()));
    }

    public static void EditExtra(SteamGridDbService api, ExtraGame? game, Action<ExtraGame> save)
    {
        var form = new Form("Игра вне библиотеки");
        var name = form.Field("Название · только для этого тир-листа", new TextBox { Text = game?.Title ?? "", MaxLength = 160 });
        var image = form.FileField("Обложка · необязательно", game?.CoverPath, true);
        var online = form.Field("Обложки по названию", new Button { Content = "Найти в SteamGridDB" });
        online.Click += (_, _) =>
        {
            var picker = new CoverPicker(form, api, name.Text.Trim());
            if (picker.ShowDialog() == true) image.Text = picker.LocalPath ?? "";
        };
        form.Submit(game == null ? "Добавить в список" : "Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException("Введите название игры.");
            save(new ExtraGame(game?.Id ?? Guid.NewGuid(), name.Text.Trim(), image.Text.Length == 0 ? null : image.Text));
        });
    }
}
