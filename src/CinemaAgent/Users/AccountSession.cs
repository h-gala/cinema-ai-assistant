using CinemaAgent.Models;

namespace CinemaAgent.Users;

public record AccountResult(AccountClient Client, UserProfile User);

/// <summary>Przebieg: rejestracja lub logowanie, profil, model dla agenta.</summary>
public static class AccountSession
{
    public static async Task<AccountResult?> StartAsync(HttpClient http, bool register, string? email)
    {
        try
        {
            var client = new AccountClient(http);
            email ??= ProfileWizard.Ask("E-mail");
            var password = ProfileWizard.AskPassword();

            if (register) await client.RegisterAsync(email, password);
            await client.LoginAsync(email, password);

            var profile = await client.GetProfileAsync();
            if (profile is null)
            {
                profile = ProfileWizard.CreateProfile();
                await client.SaveProfileAsync(profile);
            }
            return new AccountResult(client, ToUserProfile(email, profile));
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Błąd konta: {ex.Message}");
            return null;
        }
    }

    private static UserProfile ToUserProfile(string email, ProfileData p)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var age = today.Year - p.BirthDate.Year;
        if (p.BirthDate > today.AddYears(-age)) age--;

        return new UserProfile(email, p.Name, age, p.Liked, p.Excluded,
            p.Network, p.PreferredTime, p.Description, p.City);
    }
}