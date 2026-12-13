namespace GamerHub.UI.Helpers;

public static class TextFormatters
{
    public static string FormatTimeSpan(TimeSpan time)
    {
        if (time.TotalHours >= 1)
            return $"{(int)time.TotalHours} ч. {time.Minutes} мин.";
        if (time.TotalMinutes >= 1)
            return $"{time.Minutes} мин.";

        return time.TotalSeconds >= 1 ? $"{time.Seconds} сек." : "0 мин.";
    }

    public static string GetDeclension(int number, string nominative, string genitiveSingular, string genitivePlural)
    {
        int n = Math.Abs(number) % 100;
        int n1 = n % 10;
        if (n > 10 && n < 20) return genitivePlural;
        if (n1 > 1 && n1 < 5) return genitiveSingular;
        if (n1 == 1) return nominative;
        return genitivePlural;
    }
}