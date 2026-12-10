using CinemaAgent.Models;

namespace CinemaAgent.Users;

public record GroupOptions(string? Create, string? Join, string? Use)
{
    public bool Any => Create is not null || Join is not null || Use is not null;
}

/// <summary>Tworzenie i dołączanie do grup oraz profil grupowy dla agenta.</summary>
public static class GroupSession
{
    /// <returns>profil grupy do użycia przez agenta, user bez zmian albo null przy błędzie</returns>
    public static async Task<UserProfile?> ApplyAsync(
        AccountClient account, GroupOptions options, UserProfile user)
    {
        try
        {
            var groups = new GroupClient(account);
            var use = options.Use;

            if (options.Create is { } name)
            {
                var created = await groups.CreateAsync(name);
                Console.WriteLine($"Utworzono grupę '{created.Name}'. Kod zaproszenia: {created.InviteCode}");
                use ??= created.Name;
            }
            if (options.Join is { } code)
            {
                await groups.JoinAsync(code);
                Console.WriteLine("Dołączono do grupy.");
            }
            if (use is null)
                return user;

            var all = await groups.ListAsync();
            var group = all.FirstOrDefault(g => g.Id.ToString() == use)
                ?? all.FirstOrDefault(g => g.Name.Equals(use, StringComparison.OrdinalIgnoreCase));
            if (group is null)
            {
                Console.Error.WriteLine($"Nie znaleziono grupy '{use}'. Twoje grupy: " +
                    (all.Count == 0 ? "brak" : string.Join(", ", all.Select(g => g.Name))));
                return null;
            }

            var profile = await groups.GetProfileAsync(group.Id);
            if (profile is null)
            {
                Console.Error.WriteLine("Żaden członek grupy nie ma jeszcze profilu.");
                return null;
            }
            Console.WriteLine($"Grupa '{group.Name}': {profile.MemberCount} os., najmłodsza osoba ma {profile.MinAge} lat.");
            return ToUserProfile(group, profile);
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Błąd grupy: {ex.Message}");
            return null;
        }
    }

    // Twarde ograniczenia grupy trafiają do niechcianych gatunków, a wiek to najmłodszy członek.
    private static UserProfile ToUserProfile(GroupInfo group, GroupProfileData p) => new(
        group.Id.ToString(),
        $"Grupa {group.Name}",
        p.MinAge,
        p.GenreScores.OrderByDescending(x => x.Value).Select(x => x.Key).ToArray(),
        p.Excluded,
        null,
        "evening",
        $"Profil grupowy ({p.MemberCount} os.). Wybierz film odpowiedni dla wszystkich.",
        p.City ?? "");
}