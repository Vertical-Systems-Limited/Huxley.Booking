namespace Huxley.Booking.Core.Helpers;

public static class StringHelpers
{
    public static string TrimLength(this string value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];

    // An itinerary line's remarks and special requests are one line of this many characters in TARSC
    // (dsTarscBookingAccommodationItinerary, ...TransferItinerary and ...RailItinerary alike).
    public const int TarscRemarkLength = 57;

    // A note as TARSC can hold it on an itinerary line: the agent's line breaks and runs of spaces become single
    // spaces, as the line is one line, then it is cut to fit, as typing it into VTARSC would.
    public static string ToTarscRemark(this string value) =>
        string.Join(' ', (value ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).TrimLength(TarscRemarkLength);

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