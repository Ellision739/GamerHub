namespace GamerHub.UI.Helpers;

public static class TextFormatters
{
    public static string FormatTimeSpan(TimeSpan time)
    {
        if (time.TotalHours >= 1)
            return (Locale.English ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{(int)time.TotalHours} ч. {time.Minutes} мин.");
        if (time.TotalMinutes >= 1)
            return (Locale.English ? $"{time.Minutes} min" : $"{time.Minutes} мин.");

        return time.TotalSeconds >= 1 ? (Locale.English ? $"{time.Seconds} sec" : $"{time.Seconds} сек.") : T("0 мин.", "0 min");
    }

    public static string GetDeclension(int number, string nominative, string genitiveSingular, string genitivePlural)
    {
        if (Locale.English) return number == 1 ? nominative : genitivePlural;
        int n = Math.Abs(number) % 100;
        int n1 = n % 10;
        if (n > 10 && n < 20) return genitivePlural;
        if (n1 > 1 && n1 < 5) return genitiveSingular;
        if (n1 == 1) return nominative;
        return genitivePlural;
    }
}
