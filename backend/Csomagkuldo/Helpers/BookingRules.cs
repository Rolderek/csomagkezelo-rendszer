namespace Csomagkuldo.Helpers;

public static class BookingRules
{
    public static bool CanPickup(DateTime pickupDate, DateTime utcNow)
    {
        return pickupDate.Date <= DateRangeHelper.ToLocalDate(utcNow);
    }

    public static bool IsValidPickupDate(DateOnly pickupDate, DateTime utcNow)
    {
        TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest");
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, timeZone);
        return pickupDate > DateOnly.FromDateTime(localNow);
    }
}
