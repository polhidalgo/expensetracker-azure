namespace ExpenseTracker.Api.Domain;

/// <summary>
/// "Today" and week boundaries in Brisbane time. Azure runs in UTC, so using the server
/// date would put anything logged before 10:00 on the previous day.
/// </summary>
public class BrisbaneClock(TimeProvider time)
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, Zone));

    public DateOnly CurrentWeekStart => GetMonday(Today);

    /// <summary>Monday of the week that contains <paramref name="date"/>.</summary>
    public static DateOnly GetMonday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static TimeZoneInfo FindZone()
    {
        // IANA id on Linux; Windows id as a fallback. Brisbane has no daylight saving.
        foreach (var id in new[] { "Australia/Brisbane", "E. Australia Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)) return zone;
        }
        return TimeZoneInfo.CreateCustomTimeZone("Brisbane", TimeSpan.FromHours(10), "Brisbane", "AEST");
    }
}
