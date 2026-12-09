using CinemaAgent.Models;
using CinemaAgent.Users;

namespace CinemaAgent.App;

/// <summary>Stan zalogowanej sesji: kto, w jakim kontekście i z jaką rozmową.</summary>
public sealed class AppState
{
    public AccountClient? Account { get; init; }          // null w trybie demo
    public required UserProfile Personal { get; init; }
    public GroupInfo? Group { get; private set; }
    public UserProfile? GroupUser { get; private set; }
    public IChatSession? Chat { get; set; }

    public UserProfile Active => GroupUser ?? Personal;
    public string ContextName => Group is null ? Personal.Name : $"grupa {Group.Name}";

    public void UsePersonal()
    {
        Group = null; GroupUser = null; Chat = null;
    }

    /// <returns>false, gdy żaden członek grupy nie ma jeszcze profilu</returns>
    public async Task<bool> UseGroupAsync(GroupInfo group)
    {
        var data = await new GroupClient(Account!).GetProfileAsync(group.Id);
        if (data is null) return false;
        Group = group;
        GroupUser = ProfileMapper.ToUserProfile(group, data);
        Chat = null;
        return true;
    }

    public async Task RefreshGroupAsync()
    {
        if (Group is { } group) await UseGroupAsync(group);
    }
}