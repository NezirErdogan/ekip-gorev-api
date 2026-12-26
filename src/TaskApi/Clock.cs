namespace TaskApi;

public class Clock(TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo TeamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public DateTimeOffset Now => timeProvider.GetUtcNow();

    // Due dates are calendar days for the team, so "today" must not depend on where the server runs.
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Now, TeamTimeZone).DateTime);
}
