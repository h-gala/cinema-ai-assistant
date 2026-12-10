using System.Net;
using CinemaAgent.Agent;
using CinemaAgent.App;
using CinemaAgent.Models;
using CinemaAgent.Users;
using Microsoft.Extensions.Caching.Memory;

namespace CinemaAgent.Web;

internal sealed record BrowserAccount(Guid Id, string Email, AccountClient Client)
{
    public GroupClient Groups => new(Client);

    public async Task<UserProfile?> GetChatProfileAsync(GroupInfo? group)
    {
        if (group is null)
            return await Client.GetProfileAsync() is { } own ? ProfileMapper.ToUserProfile(Email, own) : null;

        return await Groups.GetProfileAsync(group.Id) is { } profile
            ? ProfileMapper.ToUserProfile(group, profile) : null;
    }
}

internal sealed class WebAccounts(IMemoryCache cache)
{
    private const string Cookie = "cinema_account";
    private static readonly TimeSpan SessionDuration = TimeSpan.FromMinutes(55);

    public BrowserAccount? Find(HttpContext http) =>
        Guid.TryParse(http.Request.Cookies[Cookie], out var id)
            ? cache.Get<BrowserAccount>((Cookie, id)) : null;

    public void SignIn(HttpContext http, string email, AccountClient client)
    {
        SignOut(http);
        var id = Guid.NewGuid();
        cache.Set((Cookie, id), new BrowserAccount(id, email, client), SessionDuration);
        var options = Options(http);
        options.MaxAge = SessionDuration;
        http.Response.Cookies.Append(Cookie, id.ToString(), options);
    }

    public void SignOut(HttpContext http)
    {
        if (!http.Request.Cookies.TryGetValue(Cookie, out var value)) return;
        if (Guid.TryParse(value, out var id)) cache.Remove((Cookie, id));
        http.Response.Cookies.Delete(Cookie, Options(http));
    }

    private static CookieOptions Options(HttpContext http) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = http.Request.IsHttps,
        Path = "/api"
    };
}

internal static class AccountEndpoints
{
    private sealed record Credentials(string? Email, string? Password);
    private sealed record GroupName(string? Name);
    private sealed record Invite(string? InviteCode);
    private sealed record ChatContext(Guid? GroupId);

    public static void MapWebAccounts(this WebApplication app)
    {
        var routes = app.MapGroup("/api/account").AddEndpointFilter(async (invocation, next) =>
        {
            invocation.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(invocation);
        });

        routes.MapPost("/login", (Credentials input, HttpContext http, WebAccounts accounts, IHttpClientFactory clients) =>
            Authenticate(input, http, accounts, clients, register: false));
        routes.MapPost("/register", (Credentials input, HttpContext http, WebAccounts accounts, IHttpClientFactory clients) =>
            Authenticate(input, http, accounts, clients, register: true));

        routes.MapDelete("/", (HttpContext http, WebAccounts accounts) =>
        {
            accounts.SignOut(http);
            return Results.NoContent();
        });

        routes.MapGet("/", (HttpContext http, WebAccounts accounts) => WithAccount(http, accounts,
            async account => Results.Ok(new { account.Email, Profile = await account.Client.GetProfileAsync() })));

        routes.MapPut("/profile", (ProfileData input, HttpContext http, WebAccounts accounts) => WithAccount(http, accounts,
            async account =>
            {
                var name = input.Name?.Trim();
                var today = DateOnly.FromDateTime(AgentClock.Now(null).DateTime);
                if (string.IsNullOrEmpty(name) || name.Length > 80 || input.BirthDate == default || input.BirthDate > today)
                    return Results.Problem("Podaj imię i prawidłową datę urodzenia.", statusCode: 400);

                var profile = input with
                {
                    Name = name, City = input.City?.Trim() ?? "",
                    Liked = Genres(input.Liked), Excluded = Genres(input.Excluded),
                    PreferredTime = input.PreferredTime ?? "evening", Description = input.Description?.Trim() ?? ""
                };
                await account.Client.SaveProfileAsync(profile);
                return Results.Ok(profile);
            }));

        routes.MapGet("/groups", (HttpContext http, WebAccounts accounts) => WithAccount(http, accounts,
            async account => Results.Ok(await account.Groups.ListAsync())));

        routes.MapPost("/groups", (GroupName input, HttpContext http, WebAccounts accounts) => WithAccount(http, accounts,
            async account =>
            {
                var name = input.Name?.Trim();
                if (string.IsNullOrEmpty(name) || name.Length > 100)
                    return Results.Problem("Podaj nazwę grupy o długości do 100 znaków.", statusCode: 400);
                return Results.Ok(await account.Groups.CreateAsync(name));
            }));

        routes.MapPost("/groups/join", (Invite input, HttpContext http, WebAccounts accounts) => WithAccount(http, accounts,
            async account =>
            {
                var code = input.InviteCode?.Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(code) || code.Length > 128)
                    return Results.Problem("Podaj kod zaproszenia.", statusCode: 400);
                await account.Groups.JoinAsync(code);
                return Results.NoContent();
            }, "Nie ma grupy z takim kodem zaproszenia."));

        routes.MapGet("/groups/{id:guid}/profile", (Guid id, HttpContext http, WebAccounts accounts) =>
            WithAccount(http, accounts, async account => Results.Ok(new { Profile = await account.Groups.GetProfileAsync(id) })));

        routes.MapPost("/chat", (ChatContext input, HttpContext http, WebAccounts accounts, ChatSessions sessions) =>
            WithAccount(http, accounts, async account =>
            {
                GroupInfo? group = null;
                if (input.GroupId is { } id)
                {
                    group = (await account.Groups.ListAsync()).Find(candidate => candidate.Id == id);
                    if (group is null) return Error(404, "Grupa jest niedostępna.");
                }

                var profile = await account.GetChatProfileAsync(group);
                if (profile is null) return Error(409, group is null
                    ? "Uzupełnij swój profil, aby zacząć rozmowę."
                    : "Grupa potrzebuje przynajmniej jednego uzupełnionego profilu.");

                return Results.Ok(new
                {
                    sessionId = sessions.Create(profile, account.Id, group),
                    Profile = new { profile.Name, profile.City, profile.FavoriteGenres, Id = group?.Id.ToString() ?? "personal" }
                });
            }));
    }

    private static async Task<IResult> Authenticate(Credentials input, HttpContext http, WebAccounts accounts,
        IHttpClientFactory clients, bool register)
    {
        var email = input.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || email.Length > 254 || !email.Contains('@') ||
            input.Password is not { Length: > 0 and <= 256 } || (register && input.Password.Length < 8))
            return Error(400, register ? "Podaj e-mail i hasło mające co najmniej 8 znaków." : "Podaj e-mail i hasło.");

        try
        {
            var client = new AccountClient(clients.CreateClient("CinemaAccounts"));
            if (register) await client.RegisterAsync(email, input.Password);
            await client.LoginAsync(email, input.Password);
            var profile = await client.GetProfileAsync();
            accounts.SignIn(http, email, client);
            return Results.Ok(new { Email = email, Profile = profile });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Error(401, "E-mail lub hasło są nieprawidłowe.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            return Error(409, "Konto już istnieje. Zaloguj się.");
        }
        catch (Exception ex) when (IsServiceFailure(ex))
        {
            return Failure(ex, "Konto jest niedostępne.");
        }
    }

    private static async Task<IResult> WithAccount(HttpContext http, WebAccounts accounts,
        Func<BrowserAccount, Task<IResult>> action, string notFound = "Grupa lub profil są niedostępne.")
    {
        if (accounts.Find(http) is not { } account) return Error(401, "Zaloguj się, aby kontynuować.");
        try { return await action(account); }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            accounts.SignOut(http);
            return Error(401, "Sesja konta wygasła. Zaloguj się ponownie.");
        }
        catch (Exception ex) when (IsServiceFailure(ex)) { return Failure(ex, notFound); }
    }

    private static bool IsServiceFailure(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException;

    private static IResult Failure(Exception ex, string notFound) => (ex as HttpRequestException)?.StatusCode switch
    {
        HttpStatusCode.BadRequest => Error(400, "Sprawdź dane w formularzu."),
        HttpStatusCode.NotFound => Error(404, notFound),
        HttpStatusCode.TooManyRequests => Error(429, "Za dużo prób. Odczekaj chwilę i spróbuj ponownie."),
        _ => Error(503, "Nie można połączyć się z API kont. Sprawdź, czy CinemaAgent.Api działa.")
    };

    private static IResult Error(int status, string message) => Results.Problem(message, statusCode: status);

    private static string[] Genres(string[]? values) => (values ?? [])
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}
