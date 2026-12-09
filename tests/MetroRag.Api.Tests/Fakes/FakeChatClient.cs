using Microsoft.Extensions.AI;

namespace MetroRag.Api.Tests.Fakes;

// Svarer med den JSON, testen har bestemt, og husker, hvad den blev spurgt om.
public sealed class FakeChatClient : IChatClient
{
    public string NextResponse { get; set; } = """{ "answered": false, "answer": "", "sources": [] }""";
    public int CallCount { get; private set; }
    public IReadOnlyList<ChatMessage> LastMessages { get; private set; } = [];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastMessages = messages.ToList();
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, NextResponse)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}