namespace Haushalt.App.Services;

public static class ClockExtensions
{
    /// <summary>Booking "today" in the device's local time zone (core-api section 1).</summary>
    public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
}
