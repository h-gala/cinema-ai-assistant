using System.ComponentModel;
using Microsoft.Extensions.AI;

namespace CinemaAgent.Tools;

public sealed record ScreeningOption(string Reference, string Cinema, string City, string Date,
    string Time, string? Format, string? Room, string? TicketUrl);

public sealed record RecommendedFilm(string MovieId, string Title, string? AgeRating,
    string[] Genres, int? Minutes, string? Reason, IReadOnlyList<ScreeningOption> Screenings);

public sealed record RecommendationSelection(
    [property: Description("The film id returned by get_screenings.")] string MovieId,
    [property: Description("One to four screening references for this film returned by get_screenings.")]
    string[] ScreeningRefs,
    [property: Description("Optional short reason in Polish, based on the request and tool data.")] string? Reason = null);

/// <summary>Przechowuje wyniki wyszukiwania i wybór agenta z jednej tury.</summary>
public sealed class RecommendationTools
{
    private readonly Dictionary<string, (RecommendedFilm Film, ScreeningOption Screening)> options =
        new(StringComparer.Ordinal);

    public IReadOnlyList<RecommendedFilm> Cards { get; private set; } = [];

    internal string Register(RecommendedFilm film, ScreeningOption screening)
    {
        var reference = $"s{options.Count + 1}";
        options.Add(reference, (film, screening with { Reference = reference }));
        return reference;
    }

    public AIFunction Create() => AIFunctionFactory.Create(
        (Func<RecommendationSelection[], string>)ShowRecommendations,
        new AIFunctionFactoryOptions { Name = "show_recommendations" });

    [Description("Show film cards to the user in the order provided. Use after get_screenings and before the final answer. " +
        "Use only film ids and screening references returned in this turn.")]
    public string ShowRecommendations(
        [Description("One to three different films, in recommendation order.")] RecommendationSelection[] selections)
    {
        if (selections is null || selections.Length is < 1 or > 3)
            return "Select one to three films.";

        var cards = new List<RecommendedFilm>();
        foreach (var selection in selections)
        {
            if (selection is null || string.IsNullOrWhiteSpace(selection.MovieId) ||
                cards.Any(card => card.MovieId == selection.MovieId) ||
                selection.ScreeningRefs is not { Length: >= 1 and <= 4 })
                return "Select distinct films with one to four screening references per film.";

            RecommendedFilm? film = null;
            var screenings = new List<ScreeningOption>();
            foreach (var reference in selection.ScreeningRefs.Distinct(StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(reference) || !options.TryGetValue(reference, out var option) ||
                    option.Film.MovieId != selection.MovieId)
                    return "Use references returned by get_screenings for the corresponding film in this turn.";

                film = option.Film;
                screenings.Add(option.Screening);
            }

            var reason = selection.Reason?.Trim();
            cards.Add(film! with
            {
                Reason = reason is { Length: > 240 } ? reason[..240] : reason,
                Screenings = screenings
            });
        }

        Cards = cards;
        return "The selected film cards are available. Answer in Polish based on the same films and screenings.";
    }
}
