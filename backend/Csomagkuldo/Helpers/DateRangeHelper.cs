namespace Csomagkuldo.Helpers;

public static class DateRangeHelper
{
    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest");

    public static DateTime ToLocalDate(DateTime utc)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone).Date;
    }

    public static (DateTime Start, DateTime End) GetUtcRange(string period, DateTime date)
    {
        DateTime start = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
        DateTime end;
        if (period == "day")
        {
            end = start.AddDays(1);
        }
        else if (period == "week")
        {
            int daysFromMonday = ((int)start.DayOfWeek + 6) % 7;
            start = start.AddDays(-daysFromMonday);
            end = start.AddDays(7);
        }
        else if (period == "month")
        {
            start = new DateTime(start.Year, start.Month, 1);
            end = start.AddMonths(1);
        }
        else
        {
            throw new ArgumentException("Az időszak day, week vagy month lehet.");
        }

        return (TimeZoneInfo.ConvertTimeToUtc(start, TimeZone), TimeZoneInfo.ConvertTimeToUtc(end, TimeZone));
    }
}
