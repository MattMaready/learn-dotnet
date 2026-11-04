namespace L11.Testing;

// Exercise 2: a business-hours rule that depends on TimeProvider instead of DateTime.Now,
// so tests can control the clock.
public sealed class BusinessHours(TimeProvider time, TimeZoneInfo timeZone)
{
    private static readonly TimeOnly Open = new(9, 0);
    private static readonly TimeOnly Close = new(17, 0);

    public bool IsOpenNow()
    {
        var local = TimeZoneInfo.ConvertTime(time.GetUtcNow(), timeZone);
        if (local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return false;

        var now = TimeOnly.FromDateTime(local.DateTime);
        return now >= Open && now < Close;   // 17:00 exactly is closed
    }
}
