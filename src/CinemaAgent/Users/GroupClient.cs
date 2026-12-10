using System.Net;
using System.Net.Http.Json;

namespace CinemaAgent.Users;

public record GroupInfo(Guid Id, string Name, string InviteCode);

public record GroupProfileData(
    Dictionary<string, double> GenreScores, string[] Excluded, bool SubtitlesOnly,
    int MinAge, string? City, int MemberCount);

/// <summary>Tylko komunikacja z API grup. Bez Console.</summary>
public sealed class GroupClient(AccountClient account)
{
    public async Task<List<GroupInfo>> ListAsync()
    {
        using var response = await account.SendAsync(HttpMethod.Get, "groups");
        await AccountClient.EnsureAsync(response);
        return await response.Content.ReadFromJsonAsync<List<GroupInfo>>() ?? [];
    }

    public async Task<GroupInfo> CreateAsync(string name)
    {
        using var response = await account.SendAsync(
            HttpMethod.Post, "groups", JsonContent.Create(new { name }));
        await AccountClient.EnsureAsync(response);
        return (await response.Content.ReadFromJsonAsync<GroupInfo>())!;
    }

    public async Task JoinAsync(string inviteCode)
    {
        using var response = await account.SendAsync(
            HttpMethod.Post, "groups/join", JsonContent.Create(new { inviteCode }));
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new HttpRequestException("Nie ma grupy z takim kodem.", null, HttpStatusCode.NotFound);
        await AccountClient.EnsureAsync(response);
    }

    /// <returns>null, gdy żaden członek nie ma jeszcze profilu</returns>
    public async Task<GroupProfileData?> GetProfileAsync(Guid groupId)
    {
        using var response = await account.SendAsync(HttpMethod.Get, $"groups/{groupId}/profile");
        if (response.StatusCode == HttpStatusCode.NoContent) return null;
        await AccountClient.EnsureAsync(response);
        return await response.Content.ReadFromJsonAsync<GroupProfileData>();
    }
}
