namespace CinemaAgent.Core;

public record UserPreferences(string[] Liked, string[] Excluded, bool SubtitlesOnly);

public record GroupProfile(
    Dictionary<string, double> GenreScores, string[] Excluded, bool SubtitlesOnly)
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

        return new GroupProfile(scores, excluded, members.Any(m => m.SubtitlesOnly));
    }
}