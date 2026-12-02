namespace Huxley.Booking.Core.Helpers;

public static class StringHelpers
{
    public static string TrimLength(this string value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];

    // TARSC takes dates and times as separate strings in these two formats.
    private const string TarscDateFormat = "yyyy-MM-dd";
    private const string TarscTimeFormat = "HH:mm";

    public static string ToTarscDate(this DateTime value) => value.ToString(TarscDateFormat);
    public static string ToTarscDate(this DateOnly value) => value.ToString(TarscDateFormat);
    public static string ToTarscTime(this DateTime value) => value.ToString(TarscTimeFormat);
    public static string ToTarscTime(this TimeOnly value) => value.ToString(TarscTimeFormat);
    public static string ToTarscTime(this TimeOnly? value) => value?.ToString(TarscTimeFormat) ?? "";

    public static string BoolToString(this bool value)
    {
        return value ? "Y" : "N";
    }

    public static bool StringToBool(this string value)
    {
        return value == "Y";
    }
    
    public static TimeOnly ParseTimeOnly(this string time)
    {
        var modifiedTime = time.Replace("T", "").Replace("Z", "");
        if (TimeOnly.TryParse(modifiedTime, out var result))
        {
            return result;
        }
        return TimeOnly.MinValue;
    }
    
    
    public static DateOnly ParseDateOnly(this string date)
    {
        if (DateOnly.TryParse(date, out var result))
        {
            return result;
        }
        return DateOnly.MinValue;
    }
    
    public static DateTime ParseDateTime(this string date, string time)
    {
        if (DateTime.TryParse($"{date} {time}", out var result))
        {
            return result;
        }
        return DateTime.MinValue;
    }
}