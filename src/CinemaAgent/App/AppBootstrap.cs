using System.Globalization;
using System.Text.Json;
using CinemaAgent.Agent;
using CinemaAgent.Storage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OllamaSharp;
using StackExchange.Redis;

namespace CinemaAgent.App;

public sealed class AppHost(AppRunner runner, IEnumerable<IDisposable> resources) : IDisposable
{
    public Task RunAsync() => runner.RunAsync();
    public void Dispose() { foreach (var resource in resources) resource.Dispose(); }
}

/// <summary>Składa aplikację z konfiguracji. Webowe UI może użyć tych samych klocków.</summary>
public static class AppBootstrap
{
    public static async Task<AppHost?> BuildAsync(IConfiguration cfg, IAppUi ui)
    {
        var ollama = cfg.GetSection("Ollama").Get<OllamaOptions>() ?? new();
        var agentOptions = cfg.GetSection("Agent").Get<AgentOptions>() ?? new();
        var numCtx = int.TryParse(cfg["Ollama:NumCtx"], out var configured) ? configured : 16384;

        if (!await OllamaReadyAsync(ollama, ui)) return null;

        var resources = new List<IDisposable>();
        var api = CreateApiClient(cfg);
        if (api is not null) resources.Add(api);

        var store = await CreateStoreAsync(cfg, api, resources, ui);
        if (store is null) return null;

        // Zegar liczony przy każdej rozmowie, żeby długa sesja nie zatrzymała czasu.
        var warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        DateTimeOffset Clock() => TimeZoneInfo.ConvertTime(
            agentOptions.Now is { } fixedNow ? ParseNow(fixedNow, warsaw) : DateTimeOffset.UtcNow, warsaw);

        IChatClient chat = new NumCtxClient(new OllamaApiClient(new Uri(ollama.Endpoint), ollama.Model), numCtx);
        var chats = new AgentChatSessionFactory(store, chat, agentOptions, numCtx, Clock, ui.Info);

        IMode[] modes =
        [
            new ChatMode(), new SelectContextMode(),
            new CreateGroupMode(), new JoinGroupMode(), new ListGroupsMode()
        ];
        ui.Info($"Model: {ollama.Model} | num_ctx: {numCtx} | teraz: {Clock():yyyy-MM-dd HH:mm}");
        return new AppHost(new AppRunner(ui, chats, modes, api), resources);
    }

    private static HttpClient? CreateApiClient(IConfiguration cfg)
    {
        var baseUrl = cfg["CinemaApi:BaseUrl"];
        var key = cfg["CinemaApi:Key"];
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(key)) return null;

        // Końcowy "/" jest ważny: bez niego ścieżki względne gubią segment bazowy.
        var http = new HttpClient { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.Add("X-Api-Key", key);
        return http;
    }

    // Kolejność: pliki lokalne (Data:LocalPath), potem API, na końcu Redis bezpośrednio.
    private static async Task<ICinemaStore?> CreateStoreAsync(
        IConfiguration cfg, HttpClient? api, List<IDisposable> resources, IAppUi ui)
    {
        var local = cfg["Data:LocalPath"];
        if (!string.IsNullOrWhiteSpace(local))
        {
            try
            {
                var store = LocalCinemaStore.Load(local);
                ui.Info(store.Summary);
                return store;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
            {
                ui.Error($"Nie można wczytać danych lokalnych ({local}): {ex.Message}");
                return null;
            }
        }

        if (api is not null)
        {
            ui.Info($"Źródło danych: API ({api.BaseAddress})");
            return new HttpCinemaStore(api);
        }

        var connection = cfg["Redis:ConnectionString"] ?? "127.0.0.1:6379";
        try
        {
            var redis = await ConnectionMultiplexer.ConnectAsync(connection);
            resources.Add(redis);
            ui.Info($"Źródło danych: Redis ({connection})");
            return new RedisCinemaStore(redis);
        }
        catch (Exception ex)
        {
            ui.Error($"Nie można połączyć się z Redisem ({connection}): {ex.Message}");
            return null;
        }
    }

    private static async Task<bool> OllamaReadyAsync(OllamaOptions ollama, IAppUi ui)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var json = JsonDocument.Parse(
                await http.GetStringAsync($"{ollama.Endpoint.TrimEnd('/')}/api/tags"));
            var installed = json.RootElement.GetProperty("models").EnumerateArray()
                .Select(m => m.GetProperty("name").GetString() ?? "");

            if (installed.Any(name => string.Equals(
                    Normalize(name), Normalize(ollama.Model), StringComparison.OrdinalIgnoreCase)))
                return true;
            ui.Error($"Brak modelu Ollama '{ollama.Model}'. Pobierz go poleceniem: ollama pull {ollama.Model}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            ui.Error($"Nie można sprawdzić modelu Ollama ({ollama.Endpoint}): {ex.Message}");
        }
        return false;
    }

    private static string Normalize(string name) =>
        name.EndsWith(":latest", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;

    // Sztuczny czas z konfiguracji: wartość bez strefy traktujemy jako czas warszawski.
    private static DateTimeOffset ParseNow(string value, TimeZoneInfo zone)
    {
        var parsed = DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return parsed.Kind == DateTimeKind.Unspecified
            ? new DateTimeOffset(parsed, zone.GetUtcOffset(parsed))
            : new DateTimeOffset(parsed);
    }
}