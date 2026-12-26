using Microsoft.Extensions.Time.Testing;

namespace TaskApi.Tests;

public class ClockTests
{
    [Fact]
    public void Today_follows_the_team_time_zone_and_not_utc()
    {
        var lateEveningInUtc = new DateTimeOffset(2026, 12, 26, 22, 30, 0, TimeSpan.Zero);

        var clock = new Clock(new FakeTimeProvider(lateEveningInUtc));

        Assert.Equal(new DateOnly(2026, 12, 27), clock.Today);
    }
}
