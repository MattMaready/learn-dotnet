using Microsoft.Extensions.Time.Testing;

namespace L11.Testing.Tests;

public class BusinessHoursTests
{
    // UTC keeps the test independent of the machine's time zone.
    private static BusinessHours At(DateTimeOffset utc, out FakeTimeProvider time)
    {
        time = new FakeTimeProvider(utc);
        return new BusinessHours(time, TimeZoneInfo.Utc);
    }

    [Fact]
    public void Friday_4_59pm_IsOpen() =>
        At(new DateTimeOffset(2026, 1, 9, 16, 59, 0, TimeSpan.Zero), out _).IsOpenNow().ShouldBeTrue();   // Jan 9 2026 is a Friday

    [Fact]
    public void Friday_5pm_IsClosed() =>
        At(new DateTimeOffset(2026, 1, 9, 17, 0, 0, TimeSpan.Zero), out _).IsOpenNow().ShouldBeFalse();

    [Fact]
    public void Saturday_IsClosed() =>
        At(new DateTimeOffset(2026, 1, 10, 11, 0, 0, TimeSpan.Zero), out _).IsOpenNow().ShouldBeFalse();

    [Fact]
    public void AdvancingTime_ChangesTheAnswer()
    {
        var hours = At(new DateTimeOffset(2026, 1, 9, 16, 59, 0, TimeSpan.Zero), out var time);
        hours.IsOpenNow().ShouldBeTrue();

        time.Advance(TimeSpan.FromMinutes(1));   // time travel

        hours.IsOpenNow().ShouldBeFalse();
    }
}
