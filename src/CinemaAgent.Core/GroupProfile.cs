namespace CinemaAgent.Core;

public record UserPreferences(
    string[] Liked, string[] Excluded, bool SubtitlesOnly, int Age = 0, string City = "");

public record GroupProfile(
    Dictionary<string, double> GenreScores, string[] Excluded, bool SubtitlesOnly,
    int MinAge, string? City, int MemberCount)
{
    public static GroupProfile From(IReadOnlyCollection<UserPreferences> members)
    {
        var ignoreCase = StringComparer.OrdinalIgnoreCase;
        var excluded = members.SelectMany(m => m.Excluded).Distinct(ignoreCase).ToArray();

        var scores = members
            .SelectMany(m => m.Liked)
            .Distinct(ignoreCase)
            .Except(excluded, ignoreCase)
            .ToDictionary(genre => genre, genre =>
            {
                var votes = members
                    .Select(m => m.Liked.Contains(genre, ignoreCase) ? 1.0 : 0.0)
                    .ToList();
                // średnia z poprawką na najmniej zadowoloną osobę
                return 0.7 * votes.Average() + 0.3 * votes.Min();
            });

        var city = members.Select(m => m.City)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .GroupBy(c => c, ignoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();

        return new GroupProfile(scores, excluded, members.Any(m => m.SubtitlesOnly),
            members.Min(m => m.Age), city, members.Count);
    }
}