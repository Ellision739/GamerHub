using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GamerHub.UI.Converters;

public class StatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isRunning = value is bool b && b;
        return isRunning
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2ECC71"))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8F8B9B"));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}