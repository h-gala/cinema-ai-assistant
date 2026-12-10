using CinemaAgent.Agent;
using CinemaAgent.Models;
using CinemaAgent.Storage;
using CinemaAgent.Tools;
using Microsoft.Extensions.AI;

namespace CinemaAgent.App;

/// <summary>Rozmowa z asystentem. Webowe UI użyje tego samego interfejsu.</summary>
public interface IChatSession
{
    Task<string> AskAsync(string question);
}

public interface IChatSessionFactory
{
    IChatSession Create(UserProfile user);
}

public sealed class AgentChatSessionFactory(
    ICinemaStore store, IChatClient chat, AgentOptions options, int numCtx,
    Func<DateTimeOffset> clock, Action<string>? log) : IChatSessionFactory
{
    public IChatSession Create(UserProfile user)
    {
        var cinemaTools = new CinemaTools(store, user, options.EnforceAgeRating,
            utcNow: options.Now is not null ? () => clock().ToUniversalTime() : null);
        var tools = cinemaTools.CreateAll().Concat(new SkillTools().CreateAll()).ToList();

        var trimmer = new HistoryTrimmer(maxChars: numCtx * 3 / 2, log: options.Debug ? log : null);
        var agent = new AgentLoop(chat, tools, options, trimmer);
        var history = new List<ChatMessage>
        {
            new(ChatRole.System, SystemPrompt.Build(user, clock(), options.EnforceAgeRating))
        };
        return new Session(agent, history);
    }

    private sealed class Session(AgentLoop agent, List<ChatMessage> history) : IChatSession
    {
        public Task<string> AskAsync(string question) => agent.RunTurnAsync(history, question);
    }
}