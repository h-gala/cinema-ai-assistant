using Microsoft.Extensions.AI;
using OllamaChatRequest = OllamaSharp.Models.Chat.ChatRequest;
using OllamaRequestOptions = OllamaSharp.Models.RequestOptions;

namespace CinemaAgent.Agent;

// Nakłada num_ctx na każde żądanie do Ollamy.
public sealed class NumCtxClient(IChatClient inner, int numCtx) : DelegatingChatClient(inner)
{
    private ChatOptions Patch(ChatOptions? options)
    {
        options = options?.Clone() ?? new ChatOptions();
        options.RawRepresentationFactory = _ => new OllamaChatRequest
        {
            Options = new OllamaRequestOptions { NumCtx = numCtx }
        };
        return options;
    }

    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => base.GetResponseAsync(messages, Patch(options), cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => base.GetStreamingResponseAsync(messages, Patch(options), cancellationToken);
}
