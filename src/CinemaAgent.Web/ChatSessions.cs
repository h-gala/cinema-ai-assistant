using CinemaAgent.Agent;
using CinemaAgent.Models;
using CinemaAgent.Storage;
using CinemaAgent.Tools;
using CinemaAgent.Users;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

namespace CinemaAgent.Web;

internal sealed class ChatSessions(IMemoryCache cache)
{
    public Guid Create(UserProfile profile, Guid? accountId = null, GroupInfo? group = null)
    {
        var id = Guid.NewGuid();
        cache.Set(id, new ChatSession(profile, accountId, group), new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(30)
        });
        return id;
    }

    public bool TryGet(Guid id, out ChatSession session)
    {
        var found = cache.TryGetValue<ChatSession>(id, out var entry);
        session = entry!;
        return found && entry is not null;
    }
}

internal sealed record ChatReply(string Answer, IReadOnlyList<RecommendedFilm> Cards);

internal sealed class ChatSession(UserProfile profile, Guid? accountId, GroupInfo? group)
{
    private List<ChatMessage> history = [];
    public Guid? AccountId => accountId;
    public SemaphoreSlim Gate { get; } = new(1, 1);

    public Task<UserProfile?> GetProfileAsync(BrowserAccount? account) => account is null
        ? Task.FromResult<UserProfile?>(profile) : account.GetChatProfileAsync(group);

    public async Task<ChatReply> ReplyAsync(UserProfile currentProfile, string message, string? city, ICinemaStore store,
        IChatClient chat, AgentOptions options, CancellationToken ct)
    {
        var now = AgentClock.Now(options.Now);
        var activeProfile = city is null ? currentProfile : currentProfile with { City = city };
        var recommendations = new RecommendationTools();
        var tools = new CinemaTools(store, activeProfile, options.EnforceAgeRating,
            () => now.ToUniversalTime(), recommendations).CreateAll()
            .Concat(new SkillTools().CreateAll()).Append(recommendations.Create()).ToList();

        var prompt = SystemPrompt.Build(activeProfile, now, options.EnforceAgeRating) + "\n" + """
            Gdy pokazujesz użytkownikowi polecane filmy lub konkretne seanse, użyj przed końcową
            odpowiedzią show_recommendations z identyfikatorami filmów i referencjami seansów
            z get_screenings z tej tury. To pokaże kafelki w aplikacji. Jeśli jedynie dopytujesz,
            omawiasz film bez repertuaru lub nie masz seansów, wystarczy odpowiedź tekstowa.
            """;
        var turnHistory = new List<ChatMessage> { new(ChatRole.System, prompt) };
        turnHistory.AddRange(history);

        // Zapisujemy historię dopiero po zakończonej turze. Anulowanie pozwala powtórzyć pytanie.
        var loop = new AgentLoop(chat, tools, options, new HistoryTrimmer(maxChars: 24000));
        var answer = await loop.RunTurnAsync(turnHistory, message, ct);
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(answer))
            throw new InvalidOperationException("Model zwrócił pustą odpowiedź.");

        var lastMessage = turnHistory[^1];
        if (lastMessage.Role != ChatRole.Assistant || lastMessage.Contents.Any(content => content is FunctionCallContent))
            return new ChatReply(answer, []);

        history = turnHistory.GetRange(1, turnHistory.Count - 1);
        return new ChatReply(answer, recommendations.Cards);
    }
}
