namespace StajEvrakSistemi.Services;

public static class TurkiyeSaati
{
    private static readonly TimeZoneInfo Istanbul = SaatDiliminiBul();

    public static DateTime Simdi => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Istanbul);

    public static DateTime Bugun => Simdi.Date;

    public static DateTime Yerel(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Istanbul);

    private static TimeZoneInfo SaatDiliminiBul()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
    }
}
