using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services;

/// <summary>One round against Anthropic's Messages API; sole mapper of the transcript to its shape.</summary>
/// <remarks>Database-free; a raw JSON body keeps the wire shape in one method.</remarks>
public sealed partial class ClaudeTransport(IHttpClientFactory httpFactory, LlmOptions options, ILogger logger)
{
    public const string HttpClientName = "claude";

    /// <summary>Lets the API answer a refused request on its recommended fallback model.</summary>
    public const string FallbackBeta = "server-side-fallback-2026-07-01";

    public const string Refused = "FIBI kann diese Frage so nicht beantworten. Bitte anders formulieren.";

    private static readonly IReadOnlyDictionary<string, JsonElement> None = new Dictionary<string, JsonElement>();

    public async Task<LlmResult> CompleteAsync(LlmRequest request, string model, CancellationToken cancellationToken)
    {
        var o = options.Claude;
        var body = Body(request, model, o);
        var headers = new Dictionary<string, JsonElement>
        {
            ["anthropic-beta"] = JsonSerializer.SerializeToElement(new[] { FallbackBeta }),
        };
        var parameters = MessageCreateParams.FromRawUnchecked(headers, None, body);
        var client = new AnthropicClient
        {
            ApiKey = o.ApiKey,
            BaseUrl = o.BaseUrl,
            HttpClient = httpFactory.CreateClient(HttpClientName),
            MaxRetries = Math.Max(0, options.Retries),
            Timeout = TimeSpan.FromSeconds(Math.Max(1, o.AttemptTimeoutSeconds)),
        };

        var watch = Stopwatch.StartNew();
        BetaMessage message;
        try
        {
            message = await client.Beta.Messages.Create(parameters, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogError("Claude hat nicht rechtzeitig geantwortet (Modell {Model}, {Elapsed} ms)", model, watch.ElapsedMilliseconds);
            throw new InvalidOperationException("FIBI hat nicht rechtzeitig geantwortet. Bitte später erneut versuchen.");
        }
        catch (AnthropicApiException ex)
        {
            var status = (int)ex.StatusCode;
            var detail = ex.Message;
            if (Capability(status, detail, request) is { } capability)
            {
                logger.LogWarning("Claude lehnt die Anfrageform ab: HTTP {Status} {Detail}", status, detail);
                throw capability;
            }
            logger.LogError("Claude-Aufruf fehlgeschlagen: HTTP {Status} {Detail} (Modell {Model}, {Elapsed} ms)",
                status, detail, model, watch.ElapsedMilliseconds);
            throw new InvalidOperationException($"FIBI antwortete nicht (Fehler {status}). Bitte später erneut versuchen.");
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException)
        {
            logger.LogError(ex, "Claude nicht erreichbar (Modell {Model})", model);
            throw new InvalidOperationException("FIBI ist derzeit nicht erreichbar.");
        }

        var result = Parse(JsonSerializer.SerializeToElement(message.RawData), model, o, watch.ElapsedMilliseconds);
        logger.LogInformation("Claude-Antwort ok: Modell {Model}, {Elapsed} ms, Kosten {Cost}",
            result.Model, result.ElapsedMs, result.Usage.CostUsd);
        // billed anyway: answer
        if (result.FinishReason == "refusal" && string.IsNullOrWhiteSpace(result.Text) && !result.HasToolCalls)
        {
            return result with { Text = Refused };
        }
        // off-schema: discard, still billed
        if (result.FinishReason == "schema_enforcement_failed")
        {
            return result with { Text = null, ToolCalls = [], ProviderContent = null };
        }
        return result;
    }

    /// <summary>The request body as the API reads it.</summary>
    public static Dictionary<string, JsonElement> Body(LlmRequest request, string model, LlmClaudeOptions o)
    {
        var (system, messages) = Wire(request.Messages);
        var output = new JsonObject { ["effort"] = o.EffortFor(request.Context.Feature) };
        if (request.ResponseFormat is { Kind: LlmResponseFormatKind.JsonSchema } format)
        {
            output["format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["schema"] = JsonNode.Parse(format.Schema.GetRawText()),
            };
        }

        var body = new JsonObject
        {
            ["model"] = model,
            // thinking counts here
            ["max_tokens"] = Math.Max(o.MaxTokens, request.MaxTokens ?? 0),
            ["messages"] = messages,
            ["output_config"] = output,
            ["cache_control"] = new JsonObject { ["type"] = "ephemeral" },
            ["fallbacks"] = "default",
        };
        if (system.Count > 0)
        {
            body["system"] = system;
        }
        if (request.Tools is { Count: > 0 } tools)
        {
            body["tools"] = new JsonArray([.. tools.Select(t => (JsonNode)new JsonObject
            {
                ["name"] = t.Name,
                ["description"] = t.Description,
                ["input_schema"] = JsonNode.Parse(t.ParameterSchema.GetRawText()),
            })]);
            // never forced
            body["tool_choice"] = new JsonObject
            {
                ["type"] = request.ToolChoice == LlmToolChoice.None ? "none" : "auto",
            };
        }
        return body.ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value));
    }

    /// <summary>Leading system rows become the system prompt, tool rows user turns of tool results.</summary>
    /// <remarks>A later system row stays one only after a user turn; elsewhere it joins the user turn.</remarks>
    private static (JsonArray System, JsonArray Messages) Wire(IReadOnlyList<LlmMessage> source)
    {
        var system = new JsonArray();
        var index = 0;
        for (; index < source.Count && source[index].Role == LlmRole.System; index++)
        {
            if (!string.IsNullOrWhiteSpace(source[index].Content))
            {
                system.Add(Text(source[index].Content!));
            }
        }

        var turns = new List<(string Role, JsonArray Content, string? SystemText)>();
        for (; index < source.Count; index++)
        {
            var m = source[index];
            switch (m.Role)
            {
                case LlmRole.System when !string.IsNullOrWhiteSpace(m.Content):
                    var previous = turns.Count > 0 ? turns[^1].Role : null;
                    var next = NextRole(source, index + 1);
                    if (previous == "user" && next is null or LlmRole.Assistant)
                    {
                        turns.Add(("system", [], m.Content));
                    }
                    else
                    {
                        Append(turns, "user", Text("Hinweis: " + m.Content));
                    }
                    break;
                case LlmRole.User:
                    // pictures before text
                    foreach (var image in m.Images ?? [])
                    {
                        Append(turns, "user", Picture(image));
                    }
                    Append(turns, "user", Text(string.IsNullOrWhiteSpace(m.Content) ? "…" : m.Content!));
                    break;
                case LlmRole.Tool:
                    Append(turns, "user", new JsonObject
                    {
                        ["type"] = "tool_result",
                        ["tool_use_id"] = ToolId(m.ToolCallId),
                        ["content"] = string.IsNullOrEmpty(m.Content) ? "(leer)" : m.Content,
                    });
                    break;
                case LlmRole.Assistant:
                    foreach (var block in AssistantBlocks(m))
                    {
                        Append(turns, "assistant", block);
                    }
                    break;
            }
        }
        if (turns.Count == 0 || turns[0].Role != "user")
        {
            turns.Insert(0, ("user", [Text("…")], null));
        }

        var messages = new JsonArray();
        foreach (var (role, content, systemText) in turns)
        {
            messages.Add(role == "system"
                ? new JsonObject { ["role"] = "system", ["content"] = systemText }
                : new JsonObject { ["role"] = role, ["content"] = content });
        }
        return (system, messages);
    }

    private static LlmRole? NextRole(IReadOnlyList<LlmMessage> source, int from)
    {
        for (var i = from; i < source.Count; i++)
        {
            if (source[i].Role != LlmRole.System || !string.IsNullOrWhiteSpace(source[i].Content))
            {
                return source[i].Role;
            }
        }
        return null;
    }

    private static void Append(List<(string Role, JsonArray Content, string? SystemText)> turns, string role, JsonNode block)
    {
        if (turns.Count > 0 && turns[^1].Role == role)
        {
            turns[^1].Content.Add(block);
            return;
        }
        turns.Add((role, [block], null));
    }

    /// <summary>Own blocks replayed unchanged; anything else rebuilt from text and tool calls.</summary>
    private static IEnumerable<JsonNode> AssistantBlocks(LlmMessage m)
    {
        if (m.ProviderContent is { Length: > 0 } raw && JsonNode.Parse(raw) is JsonArray own)
        {
            foreach (var block in own.ToList())
            {
                own.Remove(block);
                yield return block!;
            }
            yield break;
        }
        if (!string.IsNullOrWhiteSpace(m.Content))
        {
            yield return Text(m.Content!);
        }
        foreach (var call in m.ToolCalls ?? [])
        {
            yield return new JsonObject
            {
                ["type"] = "tool_use",
                ["id"] = ToolId(call.Id),
                ["name"] = call.Name,
                ["input"] = Arguments(call.ArgumentsJson),
            };
        }
    }

    private static JsonObject Arguments(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private static JsonObject Text(string text) => new() { ["type"] = "text", ["text"] = text };

    private static JsonObject Picture(LlmImage image) => new()
    {
        ["type"] = "image",
        ["source"] = new JsonObject
        {
            ["type"] = "base64",
            ["media_type"] = image.ContentType,
            ["data"] = Convert.ToBase64String(image.Bytes),
        },
    };

    /// <summary>Ids from other upstreams may carry characters the API refuses.</summary>
    public static string ToolId(string? id)
        => string.IsNullOrEmpty(id) ? "call" : InvalidToolId().Replace(id, "_");

    [GeneratedRegex("[^a-zA-Z0-9_-]")]
    private static partial Regex InvalidToolId();

    /// <summary>Reads the raw response; content blocks are kept verbatim for the next round.</summary>
    public static LlmResult Parse(JsonElement message, string requestedModel, LlmClaudeOptions o, long elapsedMs)
    {
        var text = new List<string>();
        var calls = new List<LlmToolCall>();
        string? content = null;
        if (message.TryGetProperty("content", out var blocks) && blocks.ValueKind == JsonValueKind.Array)
        {
            content = blocks.GetRawText();
            foreach (var block in blocks.EnumerateArray())
            {
                switch (Str(block, "type"))
                {
                    case "text":
                        text.Add(Str(block, "text") ?? string.Empty);
                        break;
                    case "tool_use":
                        calls.Add(new LlmToolCall(
                            Str(block, "id") ?? "call_" + calls.Count.ToString(CultureInfo.InvariantCulture),
                            Str(block, "name") ?? string.Empty,
                            block.TryGetProperty("input", out var args) ? args.GetRawText() : "{}"));
                        break;
                }
            }
        }

        var served = Str(message, "model") ?? requestedModel;
        var usage = message.TryGetProperty("usage", out var u) ? u : default;
        var input = Num(usage, "input_tokens");
        var cacheRead = Num(usage, "cache_read_input_tokens");
        var cacheWrite = Num(usage, "cache_creation_input_tokens");
        var outputTokens = Num(usage, "output_tokens");
        var price = Price(o, served) ?? Price(o, requestedModel) ?? Dearest(o);
        var cost = price is null ? 0m : Cost(price, input, cacheRead, cacheWrite, outputTokens);

        return new LlmResult(
            Text: text.Count == 0 ? null : string.Concat(text),
            ToolCalls: calls.Where(c => c.Name.Length > 0).ToList(),
            Usage: new LlmUsage(
                (int)(input + cacheRead + cacheWrite),
                (int)outputTokens,
                (int)(input + cacheRead + cacheWrite + outputTokens),
                (int)cacheRead,
                0,
                cost),
            Provider: "Claude",
            Model: served,
            FinishReason: Str(message, "stop_reason") switch
            {
                "end_turn" or "stop_sequence" => "stop",
                "max_tokens" => "length",
                "tool_use" => "tool_calls",
                var other => other,
            },
            GenerationId: Str(message, "id"),
            Attempts: 1,
            ElapsedMs: elapsedMs,
            ProviderContent: content);
    }

    /// <summary>Real cost of one round from the list price.</summary>
    public static decimal Cost(LlmModelPrice price, long input, long cacheRead, long cacheWrite, long output)
        => (input * price.InputPerMillionUsd
            + cacheRead * (price.CacheReadPerMillionUsd ?? price.InputPerMillionUsd)
            + cacheWrite * (price.CacheWritePerMillionUsd ?? price.InputPerMillionUsd)
            + output * price.OutputPerMillionUsd) / 1_000_000m;

    /// <summary>Unknown model: highest listed price; keeps the gift budget finite.</summary>
    private static LlmModelPrice? Dearest(LlmClaudeOptions o)
        => o.PriceByModel.Values.OrderByDescending(p => p.OutputPerMillionUsd).FirstOrDefault();

    private static LlmModelPrice? Price(LlmClaudeOptions o, string model)
        => o.PriceByModel.FirstOrDefault(p => string.Equals(p.Key, model, StringComparison.OrdinalIgnoreCase)).Value;

    private static string? Str(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long Num(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;

    /// <summary>A refused schema or tool block downgrades the request instead of failing it.</summary>
    private static LlmCapabilityException? Capability(int status, string? detail, LlmRequest request)
    {
        if (status is not (400 or 422))
        {
            return null;
        }
        var text = detail ?? string.Empty;
        var schema = request.ResponseFormat is not null
            && (Mentions(text, "output_config") || Mentions(text, "schema") || Mentions(text, "format"));
        var tools = request.Tools is { Count: > 0 } && !schema && Mentions(text, "tool");
        return schema || tools ? new LlmCapabilityException(schema, tools) : null;
    }

    private static bool Mentions(string text, string needle) => text.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
