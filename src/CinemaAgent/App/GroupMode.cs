using CinemaAgent.Users;

namespace CinemaAgent.App;

public sealed class CreateGroupMode : IMode
{
    public string Name => "Utwórz grupę";
    public bool IsAvailable(AppState state) => state.Account is not null;

    public async Task RunAsync(ModeContext ctx)
    {
        var name = ctx.Ui.Ask("Nazwa grupy (Enter = anuluj):");
        if (name.Length == 0) return;
        try
        {
            var group = await new GroupClient(ctx.State.Account!).CreateAsync(name);
            ctx.Ui.Info($"Utworzono grupę '{group.Name}'. Kod zaproszenia dla znajomych: {group.InviteCode}");
        }
        catch (HttpRequestException ex) { ctx.Ui.Error($"Błąd grupy: {ex.Message}"); }
    }
}

public sealed class JoinGroupMode : IMode
{
    public string Name => "Dołącz do grupy";
    public bool IsAvailable(AppState state) => state.Account is not null;

    public async Task RunAsync(ModeContext ctx)
    {
        var code = ctx.Ui.Ask("Kod zaproszenia (Enter = anuluj):");
        if (code.Length == 0) return;
        try
        {
            await new GroupClient(ctx.State.Account!).JoinAsync(code);
            ctx.Ui.Info("Dołączono do grupy.");
        }
        catch (HttpRequestException ex) { ctx.Ui.Error($"Błąd grupy: {ex.Message}"); }
    }
}

public sealed class ListGroupsMode : IMode
{
    public string Name => "Moje grupy i kody zaproszeń";
    public bool IsAvailable(AppState state) => state.Account is not null;

    public async Task RunAsync(ModeContext ctx)
    {
        try
        {
            var groups = await new GroupClient(ctx.State.Account!).ListAsync();
            ctx.Ui.Info(groups.Count == 0
                ? "Nie należysz do żadnej grupy."
                : string.Join("\n", groups.Select(g => $"  {g.Name}: {g.InviteCode}")));
        }
        catch (HttpRequestException ex) { ctx.Ui.Error($"Błąd grupy: {ex.Message}"); }
    }
}

public sealed class SelectContextMode : IMode
{
    public string Name => "Zmień profil rozmowy (osobisty / grupa)";
    public bool IsAvailable(AppState state) => state.Account is not null;

    public async Task RunAsync(ModeContext ctx)
    {
        try
        {
            var groups = await new GroupClient(ctx.State.Account!).ListAsync();
            var labels = groups.Select(g => $"Grupa: {g.Name}")
                .Prepend($"Mój profil ({ctx.State.Personal.Name})").ToList();

            var choice = ctx.Ui.Choose("Z jakim profilem rozmawiać?", labels);
            if (choice == 0)
                ctx.State.UsePersonal();
            else if (!await ctx.State.UseGroupAsync(groups[choice - 1]))
                ctx.Ui.Error("Żaden członek grupy nie ma jeszcze profilu.");
            else
                ctx.Ui.Info($"Teraz rozmawiasz jako: {ctx.State.ContextName}.");
        }
        catch (HttpRequestException ex) { ctx.Ui.Error($"Błąd grupy: {ex.Message}"); }
    }
}