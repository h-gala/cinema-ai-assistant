using System.Text.RegularExpressions;
using System.Net;
using CinemaAgent.Agent;
using CinemaAgent.Storage;
using CinemaAgent.Tools;
using CinemaAgent.Users;
using CinemaAgent.Web;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models.Exceptions;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("websettings.json", optional: false);
if (builder.Environment.IsDevelopment())
    builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables().AddCommandLine(args);

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ChatSessions>();
builder.Services.AddSingleton<WebAccounts>();
builder.Services.AddSingleton(builder.Configuration.GetSection("Agent").Get<AgentOptions>() ?? new AgentOptions());
builder.Services.AddSingleton<IChatClient>(_ =>
{
    var config = builder.Configuration;
    var ollama = config.GetSection("Ollama").Get<OllamaOptions>() ?? new OllamaOptions();
    return new NumCtxClient(new OllamaApiClient(new Uri(ollama.Endpoint), ollama.Model),
        config.GetValue("Ollama:NumCtx", 16384));
});
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(
    builder.Configuration["Redis:ConnectionString"] ?? builder.Configuration["Data:ConnectionString"] ?? "127.0.0.1:6379"));
builder.Services.AddHttpClient("CinemaAccounts", client =>
{
    var apiUrl = builder.Configuration["CinemaApi:BaseUrl"];
    if (string.IsNullOrWhiteSpace(apiUrl)) throw new InvalidOperationException("Ustaw CinemaApi:BaseUrl.");
    client.BaseAddress = new Uri(apiUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(15);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
builder.Services.AddHttpClient("CinemaData", client =>
{
    var apiUrl = builder.Configuration["CinemaApi:BaseUrl"];
    var apiKey = builder.Configuration["CinemaApi:Key"];
    if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(apiKey))
        throw new InvalidOperationException("Ustaw CinemaApi:BaseUrl i CinemaApi:Key.");
    client.BaseAddress = new Uri(apiUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
});
builder.Services.AddSingleton<ICinemaStore>(services =>
{
    var config = builder.Configuration;
    return config["Data:Mode"]?.Trim().ToLowerInvariant() switch
    {
        "local" => LocalCinemaStore.Load(Path.GetFullPath(config["Data:LocalPath"] ?? "../data/kinowo",
            builder.Environment.ContentRootPath)),
        "redis" => new RedisCinemaStore(services.GetRequiredService<IConnectionMultiplexer>()),
        "api" => new HttpCinemaStore(services.GetRequiredService<IHttpClientFactory>().CreateClient("CinemaData")),
        _ => throw new InvalidOperationException("Data:Mode akceptuje Local, Redis lub Api.")
    };
});

var app = builder.Build();
app.UseStaticFiles();
app.MapWebAccounts();

app.MapGet("/api/profiles", () => UserProfiles.All.Values.Select(profile => new
{
    profile.Id, profile.Name, profile.City, profile.FavoriteGenres
}));

app.MapPost("/api/sessions", IResult (StartSession request, ChatSessions sessions) =>
{
    if (request.ProfileId is null || !UserProfiles.All.TryGetValue(request.ProfileId, out var profile))
        return Results.Problem("Wybierz dostępny profil demonstracyjny.", statusCode: 400);
    return Results.Ok(new { sessionId = sessions.Create(profile) });
});

app.MapGet("/api/cities", async Task<IResult> (HttpContext http, AgentOptions options, CancellationToken ct) =>
{
    try
    {
        var store = http.RequestServices.GetRequiredService<ICinemaStore>();
        var today = DateOnly.FromDateTime(AgentClock.Now(options.Now).DateTime);
        return Results.Ok(await CinemaTools.ListCitiesAsync(store, today, ct));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        app.Logger.LogWarning(ex, "Nie udało się odczytać miast z repertuaru.");
        return Results.Problem("Lista miast jest chwilowo niedostępna.", statusCode: 503);
    }
});

app.MapPost("/api/chat", async Task<IResult> (SendMessage request, ChatSessions sessions, WebAccounts accounts, HttpContext http,
    AgentOptions options, CancellationToken ct) =>
{
    var message = request.Message?.Trim();
    if (string.IsNullOrEmpty(message) || message.Length > 1500)
        return Results.Problem("Wpisz wiadomość o długości do 1500 znaków.", statusCode: 400);

    if (request.City is not null &&
        (request.City.Length > 80 || !Regex.IsMatch(request.City, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z")))
        return Results.Problem("Wybierz miasto z listy.", statusCode: 400);

    if (!sessions.TryGet(request.SessionId, out var session))
        return Results.Problem("Sesja wygasła. Wybierz profil ponownie.", statusCode: 410);

    var account = session.AccountId is null ? null : accounts.Find(http);
    if (session.AccountId is { } owner && account?.Id != owner)
        return Results.Problem("Sesja konta wygasła. Zaloguj się ponownie.", statusCode: 401);

    if (!await session.Gate.WaitAsync(0, ct))
        return Results.Problem("Agent nadal odpowiada na poprzednie pytanie.", statusCode: 409);

    try
    {
        var profile = await session.GetProfileAsync(account);
        if (profile is null)
            return Results.Problem("Profil rozmowy jest niedostępny. Wybierz inny profil.", statusCode: 410);
        var store = http.RequestServices.GetRequiredService<ICinemaStore>();
        var chat = http.RequestServices.GetRequiredService<IChatClient>();
        return Results.Ok(await session.ReplyAsync(profile, message, request.City, store, chat, options, ct));
    }
    catch (HttpRequestException ex) when (account is not null && ex.StatusCode == HttpStatusCode.Unauthorized)
    {
        accounts.SignOut(http);
        return Results.Problem("Sesja konta wygasła. Zaloguj się ponownie.", statusCode: 401);
    }
    catch (HttpRequestException ex) when (session.AccountId is not null && ex.StatusCode == HttpStatusCode.NotFound)
    {
        return Results.Problem("Profil rozmowy jest niedostępny. Wybierz inny profil.", statusCode: 410);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
        return Results.Problem("Agent potrzebował więcej czasu. Spróbuj ponownie.", statusCode: 504);
    }
    catch (Exception ex) when (ex is IOException or InvalidOperationException or FormatException or RedisException
        or HttpRequestException or System.Text.Json.JsonException or OllamaException
        or ModelDoesNotSupportToolsException or ResponseError)
    {
        app.Logger.LogWarning(ex, "Tura agenta zakończyła się błędem.");
        var detail = ex is DirectoryNotFoundException or FileNotFoundException or InvalidDataException
            ? "Brakuje danych repertuaru. Pobierz repertuar i spróbuj ponownie."
            : "Agent lub repertuar jest chwilowo niedostępny. Sprawdź Ollamę, model i konfigurację danych.";
        return Results.Problem(detail, statusCode: 503);
    }
    finally
    {
        session.Gate.Release();
    }
});

app.MapGet("/", IResult () =>
{
    var index = Path.Combine(app.Environment.WebRootPath ??
        Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
    return File.Exists(index)
        ? Results.File(index, "text/html; charset=utf-8")
        : Results.Text("Uruchom npm run build w CinemaAgent.Frontend albo otwórz serwer Vite.", statusCode: 404);
});

app.Run();

record StartSession(string? ProfileId);
record SendMessage(Guid SessionId, string? Message, string? City);
