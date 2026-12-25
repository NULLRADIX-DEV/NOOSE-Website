using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>The wire shape Opus 5.6 accepts, and the cost read back from its usage.</summary>
public sealed class ClaudeTransportTests
{
    private static readonly LlmClaudeOptions O = new() { ApiKey = "c" };

    private static LlmRequest Request(IReadOnlyList<LlmMessage> messages, bool tools = false,
        LlmToolChoice choice = LlmToolChoice.Auto)
        => new(messages, new LlmCallContext(LlmFeature.Chat, null, null, null, Provider: LlmProvider.Claude),
            tools ? [new LlmToolDefinition("suche_akten", "Sucht.", JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone())] : null,
            ToolChoice: choice);

    private static JsonElement Json(Dictionary<string, JsonElement> body) => JsonSerializer.SerializeToElement(body);

    [Fact]
    public void Body_SetsEffortAndFallback_WithoutSamplingOrForcedTools()
    {
        var body = Json(ClaudeTransport.Body(
            Request([LlmMessage.System("sys"), LlmMessage.User("Frage")], tools: true, LlmToolChoice.Required),
            "claude-opus-5-6", O));

        Assert.Equal("xhigh", body.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("default", body.GetProperty("fallbacks").GetString());
        Assert.Equal("auto", body.GetProperty("tool_choice").GetProperty("type").GetString());
        Assert.False(body.TryGetProperty("temperature", out _));
        Assert.False(body.TryGetProperty("thinking", out _));
        Assert.Equal("sys", body.GetProperty("system")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void Body_LaterSystemRow_AfterAUserTurn_StaysASystemMessage()
    {
        var body = Json(ClaudeTransport.Body(
            Request([LlmMessage.System("sys"), LlmMessage.User("Frage"), LlmMessage.System("Werkzeuge aus")]),
            "claude-opus-5-6", O));

        var messages = body.GetProperty("messages");
        Assert.Equal("system", messages[1].GetProperty("role").GetString());
        Assert.Equal("Werkzeuge aus", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public void Body_SystemRowAfterAnAssistant_JoinsAUserTurn()
    {
        var body = Json(ClaudeTransport.Body(
            Request([LlmMessage.User("Frage"), LlmMessage.Assistant("Teil"), LlmMessage.System("Weiter")]),
            "claude-opus-5-6", O));

        var last = body.GetProperty("messages")[2];
        Assert.Equal("user", last.GetProperty("role").GetString());
        Assert.Contains("Weiter", last.GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void Body_ToolResults_FollowTheirCall_AsOneUserTurn()
    {
        var call = new LlmToolCall("call:1", "suche_akten", """{"q":"Ballas"}""");
        var body = Json(ClaudeTransport.Body(Request(
            [LlmMessage.User("Frage"), LlmMessage.Assistant(null, [call]), LlmMessage.Tool("call:1", "suche_akten", "Treffer")],
            tools: true), "claude-opus-5-6", O));

        var messages = body.GetProperty("messages");
        var use = messages[1].GetProperty("content")[0];
        Assert.Equal("tool_use", use.GetProperty("type").GetString());
        Assert.Equal("call_1", use.GetProperty("id").GetString());
        Assert.Equal("Ballas", use.GetProperty("input").GetProperty("q").GetString());
        var result = messages[2].GetProperty("content")[0];
        Assert.Equal("tool_result", result.GetProperty("type").GetString());
        Assert.Equal("call_1", result.GetProperty("tool_use_id").GetString());
    }

    [Fact]
    public void Body_OwnBlocks_AreReplayedVerbatim()
    {
        const string blocks = """[{"type":"thinking","thinking":"","signature":"sig"},{"type":"tool_use","id":"t1","name":"suche_akten","input":{}}]""";
        var body = Json(ClaudeTransport.Body(Request(
            [LlmMessage.User("Frage"), LlmMessage.Assistant(null, [new LlmToolCall("t1", "suche_akten", "{}")], blocks),
                LlmMessage.Tool("t1", "suche_akten", "Treffer")], tools: true), "claude-opus-5-6", O));

        var content = body.GetProperty("messages")[1].GetProperty("content");
        Assert.Equal("thinking", content[0].GetProperty("type").GetString());
        Assert.Equal("sig", content[0].GetProperty("signature").GetString());
    }

    [Fact]
    public void Parse_ReadsTextToolsAndCost()
    {
        var message = JsonDocument.Parse("""
            {"id":"msg_1","model":"claude-opus-5-6","stop_reason":"tool_use",
             "content":[{"type":"thinking","thinking":"","signature":"s"},{"type":"text","text":"Ich suche."},
                        {"type":"tool_use","id":"t1","name":"suche_akten","input":{"q":"x"}}],
             "usage":{"input_tokens":1000,"cache_read_input_tokens":2000,"cache_creation_input_tokens":0,"output_tokens":500}}
            """).RootElement;

        var result = ClaudeTransport.Parse(message, "claude-opus-5-6", O, 10);

        Assert.Equal("Ich suche.", result.Text);
        Assert.Equal("tool_calls", result.FinishReason);
        var call = Assert.Single(result.ToolCalls);
        Assert.Equal("""{"q":"x"}""", call.ArgumentsJson);
        // list prices
        Assert.Equal(0.0144m, result.Usage.CostUsd);
        Assert.Equal("Claude", result.Provider);
        Assert.Contains("signature", result.ProviderContent);
    }

    [Fact]
    public void Parse_UnknownModel_CostsTheDearestListedPrice()
    {
        var message = JsonDocument.Parse("""
            {"model":"claude-neu","stop_reason":"end_turn","content":[{"type":"text","text":"x"}],
             "usage":{"input_tokens":1000000,"output_tokens":0}}
            """).RootElement;

        var result = ClaudeTransport.Parse(message, "claude-neu", O, 1);

        Assert.Equal(5m, result.Usage.CostUsd);
    }

    [Fact]
    public void Body_PutsPicturesBeforeTheText()
    {
        byte[] bytes = [1, 2, 3];
        var body = Json(ClaudeTransport.Body(
            Request([LlmMessage.System("sys"), LlmMessage.User("Was ist das?", [new LlmImage(bytes, "image/png")])]),
            "claude-sonnet-5-6", O));

        var content = body.GetProperty("messages")[0].GetProperty("content");
        Assert.Equal("image", content[0].GetProperty("type").GetString());
        var source = content[0].GetProperty("source");
        Assert.Equal("base64", source.GetProperty("type").GetString());
        Assert.Equal("image/png", source.GetProperty("media_type").GetString());
        Assert.Equal("AQID", source.GetProperty("data").GetString());
        Assert.Equal("text", content[1].GetProperty("type").GetString());
        Assert.Equal("Was ist das?", content[1].GetProperty("text").GetString());
    }

    [Fact]
    public void InventoryScan_RunsOnSonnet_WithMediumEffort()
    {
        var model = new LlmOptions().ModelFor(LlmProvider.Claude, LlmFeature.InventoryScan);
        var request = new LlmRequest([LlmMessage.User("Frage")],
            new LlmCallContext(LlmFeature.InventoryScan, Provider: LlmProvider.Claude));

        var body = Json(ClaudeTransport.Body(request, model, O));

        Assert.Equal("claude-sonnet-5-6", body.GetProperty("model").GetString());
        Assert.Equal("medium", body.GetProperty("output_config").GetProperty("effort").GetString());
    }

    [Fact]
    public void Chat_StaysOnOpus()
    {
        var model = new LlmOptions().ModelFor(LlmProvider.Claude, LlmFeature.Chat);

        var body = Json(ClaudeTransport.Body(Request([LlmMessage.User("Frage")]), model, O));

        Assert.Equal("claude-opus-5-6", body.GetProperty("model").GetString());
        Assert.Equal("xhigh", body.GetProperty("output_config").GetProperty("effort").GetString());
    }

    [Fact]
    public void SonnetPrice_IsListed()
    {
        var price = new LlmOptions().PriceFor("claude-sonnet-5-6");

        Assert.NotNull(price);
        Assert.Equal(2m, price.InputPerMillionUsd);
        Assert.Equal(10m, price.OutputPerMillionUsd);
        Assert.Equal(0.10m, price.CacheReadPerMillionUsd);
        Assert.Equal(2.50m, price.CacheWritePerMillionUsd);
    }

    [Fact]
    public async Task Complete_SendsTheBetaHeader_AndTheBuiltBody()
    {
        var handler = new Capture("""
            {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-6","stop_reason":"end_turn",
             "stop_sequence":null,"content":[{"type":"text","text":"Hallo"}],
             "usage":{"input_tokens":10,"output_tokens":5}}
            """);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler));
        var transport = new ClaudeTransport(factory, new LlmOptions { Claude = O, Retries = 0 }, NullLogger.Instance);

        var result = await transport.CompleteAsync(Request([LlmMessage.User("Frage")]), "claude-opus-5-6", CancellationToken.None);

        Assert.Equal("Hallo", result.Text);
        Assert.Contains(ClaudeTransport.FallbackBeta, handler.Headers["anthropic-beta"]);
        Assert.Equal("Bearer c", Assert.Single(handler.Headers["Authorization"]));
        using var sent = JsonDocument.Parse(handler.Body!);
        Assert.Equal("xhigh", sent.RootElement.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("claude-opus-5-6", sent.RootElement.GetProperty("model").GetString());
        Assert.EndsWith("/v1/messages", handler.Uri!.AbsolutePath);
    }

    [Fact]
    public async Task Complete_ARefusalIsAnswered_SoItsCostIsBooked()
    {
        var handler = new Capture("""
            {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-6","stop_reason":"refusal",
             "stop_sequence":null,"content":[],"usage":{"input_tokens":1000,"output_tokens":100}}
            """);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler));
        var transport = new ClaudeTransport(factory, new LlmOptions { Claude = O, Retries = 0 }, NullLogger.Instance);

        var result = await transport.CompleteAsync(Request([LlmMessage.User("Frage")]), "claude-opus-5-6", CancellationToken.None);

        Assert.Equal(ClaudeTransport.Refused, result.Text);
        Assert.True(result.Usage.CostUsd > 0m);
    }

    [Fact]
    public async Task Complete_OffSchemaOutput_IsDiscardedButBilled()
    {
        var handler = new Capture("""
            {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-6","stop_reason":"schema_enforcement_failed",
             "stop_sequence":null,"content":[{"type":"text","text":"{\"tldr\":\"halb\"}"}],
             "usage":{"input_tokens":1000,"output_tokens":100}}
            """);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler));
        var transport = new ClaudeTransport(factory, new LlmOptions { Claude = O, Retries = 0 }, NullLogger.Instance);

        var result = await transport.CompleteAsync(Request([LlmMessage.User("Frage")]), "claude-opus-5-6", CancellationToken.None);

        Assert.Null(result.Text);
        Assert.False(result.HasToolCalls);
        Assert.True(result.Usage.CostUsd > 0m);
    }

    private sealed class Capture(string response) : HttpMessageHandler
    {
        public Dictionary<string, List<string>> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string? Body { get; private set; }
        public Uri? Uri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            foreach (var (key, values) in request.Headers)
            {
                Headers[key] = [.. values];
            }
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json"),
            };
        }
    }
}
