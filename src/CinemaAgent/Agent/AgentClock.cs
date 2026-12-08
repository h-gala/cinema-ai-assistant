using System.Globalization;

namespace CinemaAgent.Agent;

public static class AgentClock
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static DateTimeOffset Now(string? configuredTime)
    {
        if (configuredTime is null)
            return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Warsaw);

        var parsed = DateTime.Parse(configuredTime, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        var offsetTime = parsed.Kind == DateTimeKind.Unspecified
            ? new DateTimeOffset(parsed, Warsaw.GetUtcOffset(parsed))
            : new DateTimeOffset(parsed);
        return TimeZoneInfo.ConvertTime(offsetTime, Warsaw);
    }
}
