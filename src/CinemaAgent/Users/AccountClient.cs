using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace CinemaAgent.Users;

public record ProfileData(
    string Name, DateOnly BirthDate, string City, string[] Liked, string[] Excluded,
    bool SubtitlesOnly, string? Network, string PreferredTime, string Description);

/// <summary>Tylko komunikacja z API kont. Bez Console.</summary>
public sealed class AccountClient(HttpClient http)
{
    private record Login(string AccessToken);
    private string? token;

    public async Task RegisterAsync(string email, string password)
    {
        using var response = await http.PostAsJsonAsync("auth/register", new { email, password });
        await EnsureAsync(response);
    }

    public async Task LoginAsync(string email, string password)
    {
        using var response = await http.PostAsJsonAsync("auth/login", new { email, password });
        await EnsureAsync(response);
        token = (await response.Content.ReadFromJsonAsync<Login>())!.AccessToken;
    }

    /// <returns>null, gdy konto nie ma jeszcze profilu</returns>
    public async Task<ProfileData?> GetProfileAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "me/profile");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureAsync(response);
        return await response.Content.ReadFromJsonAsync<ProfileData>();
    }

    public async Task SaveProfileAsync(ProfileData profile)
    {
        using var response = await SendAsync(HttpMethod.Put, "me/profile", JsonContent.Create(profile));
        await EnsureAsync(response);
    }

    /// <summary>Zapytanie z tokenem zalogowanego użytkownika.</summary>
    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http.SendAsync(request);
    }

    public static async Task EnsureAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var details = await response.Content.ReadAsStringAsync();
        throw new HttpRequestException($"{(int)response.StatusCode} {details}", null, response.StatusCode);
    }
}
