namespace NOOSE_Website.Models.Llm;

public enum LlmRole
{
    System = 0,
    User = 1,
    Assistant = 2,
    Tool = 3,
}

/// <summary>One tool invocation the model asked for.</summary>
public sealed record LlmToolCall(string Id, string Name, string ArgumentsJson);

/// <summary>A picture sent along with a user turn.</summary>
public sealed record LlmImage(byte[] Bytes, string ContentType);

/// <summary>One entry of the wire conversation; Tool rows carry the result of a prior tool call.</summary>
public sealed record LlmMessage(
    LlmRole Role,
    string? Content,
    IReadOnlyList<LlmToolCall>? ToolCalls = null,
    string? ToolCallId = null,
    string? Name = null,
    string? ProviderContent = null,
    IReadOnlyList<LlmImage>? Images = null)
{
    public static LlmMessage System(string text) => new(LlmRole.System, text);

    public static LlmMessage User(string text) => new(LlmRole.User, text);

    /// <summary>User turn with pictures; only the Claude transport carries them.</summary>
    public static LlmMessage User(string text, IReadOnlyList<LlmImage> images)
        => new(LlmRole.User, text, Images: images);

    /// <param name="providerContent">Upstream content blocks as JSON, replayed unchanged within a turn; never stored.</param>
    public static LlmMessage Assistant(string? text, IReadOnlyList<LlmToolCall>? calls = null, string? providerContent = null)
        => new(LlmRole.Assistant, text, calls, ProviderContent: providerContent);

    /// <summary>Result handed back to the model for one of its tool calls.</summary>
    public static LlmMessage Tool(string callId, string name, string result)
        => new(LlmRole.Tool, result, null, callId, name);
}
