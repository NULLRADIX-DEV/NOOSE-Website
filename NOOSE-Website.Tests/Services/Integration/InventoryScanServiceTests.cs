using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>One read is one metered call, and only what the pictures show comes back.</summary>
public sealed class InventoryScanServiceTests
{
    private const string Unusable = "Screenshot konnte nicht gelesen werden, bitte von Hand eintragen.";

    private const string Trunk = """
        { "inventare": [ { "titel": "KOFFERRAUM (TRNS PRT)", "gesamtzahl": 17, "gesamtgewicht_kg": null,
          "bargeld": 0, "schwarzgeld": 0,
          "kacheln": [ { "name": "Dango", "katalogname": "Dango", "menge": 17, "gewicht_kg": 5.1 } ] } ] }
        """;

    private readonly INooseiGateway _gateway = Substitute.For<INooseiGateway>();
    private readonly IInventoryScanBudget _budget = Substitute.For<IInventoryScanBudget>();

    private static ClaimsPrincipalBuilder Builder() => ClaimsPrincipalBuilder.Agent("agent-scan").WithRank(Rank.SpecialAgent);

    private static ClaimsPrincipal Agent() => Builder().Build();

    private static ClaimsPrincipal Outsider(string role) => role switch
    {
        "partner" => Builder().AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(),
        "supervision" => Builder().AsTeamLead().Build(),
        _ => Builder().AsDemo().Build(),
    };

    private static List<LlmImage> Pictures(int count)
        => Enumerable.Range(0, count).Select(i => new LlmImage([(byte)i], "image/png")).ToList();

    private static NooseiAnswer Answer(string? text, bool truncated = false)
        => new(text, LlmUsage.Empty, new LlmQuotaCharge(0, 0.02m, LlmQuotaStatus.Empty, null, true), 1, [], false, truncated);

    private readonly ListLogger _logger = new();

    private InventoryScanService Service(SqliteTestContext ctx) => new(_gateway, _budget, ctx.Factory, _logger);

    private sealed class ListLogger : ILogger<InventoryScanService>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, exception));
    }

    private void Answers(NooseiAnswer answer)
        => _gateway.AskAsync(Arg.Any<NooseiCall>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(answer);

    private void Fails(Func<Exception> error)
        => _gateway.AskAsync(Arg.Any<NooseiCall>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns<NooseiAnswer>(_ => throw error());

    [Theory]
    [InlineData("partner")]
    [InlineData("supervision")]
    [InlineData("demo")]
    public async Task Read_IsRefusedBeforeTheGateway_ForRolesThatMayNot(string role)
    {
        using var ctx = new SqliteTestContext();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service(ctx).ReadAsync(Pictures(1), Outsider(role)));

        await _gateway.DidNotReceiveWithAnyArgs().AskAsync(default!, default!, default);
    }

    [Theory]
    [InlineData("partner")]
    [InlineData("supervision")]
    [InlineData("demo")]
    public async Task State_IsClosedWithAReason_ForRolesThatMayNot(string role)
    {
        using var ctx = new SqliteTestContext();
        _budget.GetStateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new InventoryScanState(true, null));

        var state = await Service(ctx).GetStateAsync(Outsider(role));

        Assert.False(state.Available);
        Assert.False(string.IsNullOrWhiteSpace(state.Reason));
    }

    [Fact]
    public async Task State_ComesFromTheBudget()
    {
        using var ctx = new SqliteTestContext();
        var closed = new InventoryScanState(false, "aufgebraucht");
        _budget.GetStateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(closed);

        Assert.Equal(closed, await Service(ctx).GetStateAsync(Agent()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Read_TakesOneToFivePictures(int count)
    {
        using var ctx = new SqliteTestContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(count), Agent()));

        await _gateway.DidNotReceiveWithAnyArgs().AskAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(1, "1 Bild")]
    [InlineData(2, "2 Bilder")]
    public async Task Read_SendsOnlyPicturesAndTheLiveCatalog(int count, string logged)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.EvidenceItems.AddRange(
                new EvidenceItem { Id = "ramune", Name = "Ramune" },
                new EvidenceItem { Id = "dango", Name = "Dango" },
                new EvidenceItem { Id = "gone", Name = "Altes Messer", IsDeleted = true });
            await db.SaveChangesAsync();
        }
        NooseiCall? sent = null;
        _gateway.AskAsync(Arg.Do<NooseiCall>(c => sent = c), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Answer(Trunk));
        var pictures = Pictures(count);

        var result = await Service(ctx).ReadAsync(pictures, Agent());

        Assert.NotNull(sent);
        Assert.Equal(LlmFeature.InventoryScan, sent.Feature);
        Assert.Equal(LlmResponseFormatKind.JsonSchema, sent.ResponseFormat?.Kind);
        Assert.Equal("noose_inventar", sent.ResponseFormat?.Name);
        Assert.Null(sent.Tools);
        Assert.Null(sent.ToolExecutor);
        Assert.False(sent.LogAnswer);
        Assert.Equal(logged, sent.LoggedPrompt);
        Assert.Equal(120, sent.TurnTimeoutSeconds);
        Assert.Null(sent.EntityId);
        Assert.Equal(2, sent.Messages.Count);
        Assert.Equal(LlmMessage.System(NooseiPrompts.InventoryScan), sent.Messages[0]);
        Assert.Equal(LlmRole.User, sent.Messages[1].Role);
        Assert.Equal($"Katalog:\nDango\nRamune\n\nAnzahl der Bilder: {count}", sent.Messages[1].Content);
        Assert.Same(pictures, sent.Messages[1].Images);
        var trunk = Assert.Single(result.Inventories);
        Assert.Equal(new ScannedItem("Dango", "dango", 17), Assert.Single(trunk.Items));
        Assert.True(trunk.Verified);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("  ", false)]
    [InlineData(ClaudeTransport.Refused, false)]
    [InlineData("{ \"inventare\": [ ", false)]
    [InlineData(Trunk, true)]
    public async Task UnusableAnswer_AsksToEnterByHand(string? text, bool truncated)
    {
        using var ctx = new SqliteTestContext();
        Answers(Answer(text, truncated));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(1), Agent()));

        Assert.Equal(Unusable, error.Message);
    }

    [Fact]
    public async Task OwnTimeoutAndRefusedShape_AskToEnterByHand()
    {
        using var ctx = new SqliteTestContext();
        foreach (var error in new Exception[] { new OperationCanceledException(), new LlmCapabilityException(true, false) })
        {
            Fails(() => error);

            var shown = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(1), Agent()));

            Assert.Equal(Unusable, shown.Message);
        }
    }

    [Fact]
    public async Task UnreadableCatalog_GivesAGermanReason_AndLogsTheError()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"Asservate\"");
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(1), Agent()));

        Assert.Equal("Das Auslesen ist gerade nicht verfügbar. Bitte trag die Gegenstände von Hand ein.", error.Message);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.NotNull(entry.Exception);
        await _gateway.DidNotReceiveWithAnyArgs().AskAsync(default!, default!, default);
    }

    [Fact]
    public async Task CancelledBeforeTheCatalog_StaysACancellation()
    {
        using var ctx = new SqliteTestContext();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Service(ctx).ReadAsync(Pictures(1), Agent(), new CancellationToken(true)));
    }

    [Fact]
    public async Task Cancelling_StaysACancellation()
    {
        using var ctx = new SqliteTestContext();
        using var cts = new CancellationTokenSource();
        Fails(() =>
        {
            cts.Cancel();
            return new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(ctx).ReadAsync(Pictures(1), Agent(), cts.Token));
    }

    [Fact]
    public async Task ReasonsFromTheGateway_PassThrough()
    {
        using var ctx = new SqliteTestContext();
        Fails(() => new InvalidOperationException("Das Auslesen ist für diesen Monat aufgebraucht."));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(1), Agent()));

        Assert.Equal("Das Auslesen ist für diesen Monat aufgebraucht.", error.Message);
    }

    [Fact]
    public async Task PictureWithoutAnInventory_SaysSo()
    {
        using var ctx = new SqliteTestContext();
        Answers(Answer("""{ "inventare": [] }"""));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(ctx).ReadAsync(Pictures(1), Agent()));

        Assert.Equal("Auf dem Bild war kein Inventar zu erkennen.", error.Message);
    }

    [Fact]
    public void Schema_ClosesEveryObject_AndUsesNoRefusedKeyword()
    {
        var objects = 0;
        Walk(NooseiSchemas.Inventar);
        Assert.Equal(3, objects);

        void Walk(JsonElement node)
        {
            Assert.All(node.EnumerateObject(), p => Assert.DoesNotContain(p.Name, new[] { "nullable", "minimum", "maximum", "oneOf" }));
            if (node.TryGetProperty("items", out var items))
            {
                Walk(items);
            }
            if (!node.TryGetProperty("properties", out var properties))
            {
                return;
            }
            objects++;
            Assert.False(node.GetProperty("additionalProperties").GetBoolean());
            Assert.Equal(properties.EnumerateObject().Select(p => p.Name),
                node.GetProperty("required").EnumerateArray().Select(r => r.GetString()!));
            foreach (var property in properties.EnumerateObject())
            {
                Walk(property.Value);
            }
        }
    }
}
