using CinemaAgent.Users;

namespace CinemaAgent.App;

/// <summary>Przebieg aplikacji: logowanie, potem menu trybów. Nie zna konsoli, tylko IAppUi.</summary>
public sealed class AppRunner(
    IAppUi ui, IChatSessionFactory chats, IReadOnlyList<IMode> modes, HttpClient? api)
{
    private sealed record MenuItem(string Label, Func<Task<AppState?>>? Action);

    public async Task RunAsync()
    {
        ui.Info("CinemaAgent: asystent wyboru seansu.");
        while (await SignInAsync() is { } state)
            await MainMenuAsync(state);
    }

    /// <returns>null = zakończ program</returns>
    private async Task<AppState?> SignInAsync()
    {
        while (true)
        {
            var items = new List<MenuItem>();
            if (api is not null)
            {
                items.Add(new("Zaloguj się", () => AuthenticateAsync(register: false)));
                items.Add(new("Zarejestruj się", () => AuthenticateAsync(register: true)));
            }
            items.Add(new("Tryb demo (profile testowe, bez konta)", DemoAsync));
            items.Add(new("Zakończ", null));

            var item = items[ui.Choose("Co chcesz zrobić?", items.Select(i => i.Label).ToList())];
            if (item.Action is null) return null;
            if (await item.Action() is { } state) return state;
        }
    }

    private async Task MainMenuAsync(AppState state)
    {
        var ctx = new ModeContext(ui, state, chats);
        while (true)
        {
            var available = modes.Where(m => m.IsAvailable(state)).ToList();
            var labels = available.Select(m => m.Name).Append("Wyloguj").ToList();
            var choice = ui.Choose($"[{state.ContextName}] Wybierz tryb:", labels);
            if (choice == available.Count) return;
            await available[choice].RunAsync(ctx);
        }
    }

    private async Task<AppState?> AuthenticateAsync(bool register)
    {
        try
        {
            var client = new AccountClient(api!);
            var email = ui.Ask("E-mail:");
            var password = ui.AskSecret("Hasło (min. 8 znaków):");

            if (register) await client.RegisterAsync(email, password);
            await client.LoginAsync(email, password);

            var profile = await client.GetProfileAsync();
            if (profile is null)
            {
                ui.Info("Uzupełnij profil:");
                profile = ProfileForm.Fill(ui);
                await client.SaveProfileAsync(profile);
            }
            return new AppState { Account = client, Personal = ProfileMapper.ToUserProfile(email, profile) };
        }
        catch (HttpRequestException ex)
        {
            ui.Error($"Błąd konta: {ex.Message}");
            return null;
        }
    }

    private Task<AppState?> DemoAsync()
    {
        var users = UserProfiles.All.Values.ToList();
        var choice = ui.Choose("Wybierz profil testowy:",
            users.Select(u => $"{u.Name}, {u.Age} lat, {u.City}").ToList());
        return Task.FromResult<AppState?>(new AppState { Personal = users[choice] });
    }
}