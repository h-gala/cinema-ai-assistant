using CinemaAgent.Models;
using CinemaAgent.App;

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
            return new AccountResult(client, ProfileMapper.ToUserProfile(email, profile));
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Błąd konta: {ex.Message}");
            return null;
        }
    }

}
