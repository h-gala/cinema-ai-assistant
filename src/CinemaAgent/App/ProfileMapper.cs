using CinemaAgent.Models;
using CinemaAgent.Users;
using CinemaAgent.Agent;

namespace CinemaAgent.App;

/// <summary>Dane z API na profil rozumiany przez agenta. Bez UI.</summary>
public static class ProfileMapper
{
    public static UserProfile ToUserProfile(string email, ProfileData p)
    {
        var today = DateOnly.FromDateTime(AgentClock.Now(null).DateTime);
        var age = today.Year - p.BirthDate.Year;
        if (p.BirthDate > today.AddYears(-age)) age--;

        return new UserProfile(email, p.Name, age, p.Liked, p.Excluded,
            p.Network, p.PreferredTime, p.Description, p.City, p.SubtitlesOnly);
    }

    // Wykluczenia grupy to niechciane gatunki, a wiek to najmłodsza osoba.
    public static UserProfile ToUserProfile(GroupInfo group, GroupProfileData p) => new(
        group.Id.ToString(),
        $"Grupa {group.Name}",
        p.MinAge,
        p.GenreScores.OrderByDescending(x => x.Value).Select(x => x.Key).ToArray(),
        p.Excluded,
        null,
        "evening",
        $"Profil grupowy ({p.MemberCount} os.). Wybierz film odpowiedni dla wszystkich.",
        p.City ?? "", p.SubtitlesOnly, IsGroup: true);
}
