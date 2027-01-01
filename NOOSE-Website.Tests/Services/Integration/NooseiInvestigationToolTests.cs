using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Llm.Tools;
using NSubstitute;
using W = NOOSE_Website.Tests.Services.Integration.InvestigationReferenceWorld;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>FIBI reads an investigation exactly as far as the asking agent does.</summary>
public sealed class NooseiInvestigationToolTests : IDisposable
{
    private readonly W _world = new();

    public void Dispose() => _world.Dispose();

    private async Task<NooseiToolResult> Ask(string viewer, object arguments)
    {
        var service = new InvestigationService(_world.Ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<INotificationService>(), Substitute.For<IInvestigationPhotoStorageService>());
        return await new InvestigationTool(service).InvokeAsync(JsonSerializer.SerializeToElement(arguments),
            NooseiToolContext.From(W.Viewer(viewer)));
    }

    [Fact]
    public async Task The_list_holds_only_what_the_agent_may_open()
    {
        var mine = await Ask("inv", new { });
        Assert.Contains("Akte Messer", mine.Text);
        Assert.Contains($"id={W.Inv}", mine.Text);
        Assert.DoesNotContain("Akte Hafen", mine.Text);

        var both = await Ask("lead", new { });
        Assert.Contains("Akte Messer", both.Text);
        Assert.Contains("Akte Hafen", both.Text);

        Assert.DoesNotContain("Akte", (await Ask("member", new { })).Text);
    }

    [Fact]
    public async Task A_foreign_investigation_reads_like_a_missing_one()
    {
        var foreign = await Ask("outsider", new { id = W.Inv });
        var missing = await Ask("outsider", new { id = W.Missing });

        Assert.True(foreign.IsError);
        Assert.Equal(missing.Text, foreign.Text);
    }

    [Fact]
    public async Task A_participant_gets_the_content()
    {
        var text = (await Ask("lead", new { id = W.Inv })).Text;

        Assert.Contains(W.CaseNumber, text);
        Assert.Contains("§ 12 StGB", text);
        Assert.Contains("Max Mustermann", text);
        Assert.Contains("Nr. 3 Messer", text);
        Assert.Contains("Antwort: Dort.", text);
        Assert.Contains(W.NoteText, text);
        // raw tokens stay out
        Assert.DoesNotContain(W.FilePerson, text);
    }

    [Fact]
    public async Task Closed_tabs_and_limited_entries_stay_out()
    {
        Assert.DoesNotContain("Messer |", (await Ask("noevid", new { id = W.Inv })).Text);
        Assert.Contains("nicht sichtbar", (await Ask("noevid", new { id = W.Inv, bereich = "beweismittel" })).Text);
        Assert.DoesNotContain("Pistole", (await Ask("inv", new { id = W.Inv })).Text);
        Assert.Contains("Pistole", (await Ask("obs", new { id = W.Inv, bereich = "beweismittel" })).Text);
    }

    [Fact]
    public async Task A_long_file_is_read_page_by_page()
    {
        await using (var db = _world.Ctx.NewContext())
        {
            await db.Investigations.Where(i => i.Id == W.Inv)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.NarrativeHtml, $"<p>{new string('a', 9_000)} Schluss</p>"));
        }

        var first = await Ask("lead", new { id = W.Inv, bereich = "tathergang" });
        var second = await Ask("lead", new { id = W.Inv, bereich = "tathergang", seite = 2 });

        Assert.Contains("weiter mit seite=2", first.Text);
        Assert.DoesNotContain("Schluss", first.Text);
        Assert.Contains("Schluss", second.Text);
        Assert.True(first.Text.Length <= NooseiLimits.MaxContentResultChars);
    }

    [Fact]
    public async Task A_stored_answer_closes_when_the_agent_leaves_the_investigation()
    {
        using var named = NamedRecords.Collect();
        await Ask("inv", new { id = W.Inv });
        var sources = new NooseiSources([], named.ToList(), true);
        Assert.Contains(sources.Read, r => r.Type == nameof(Investigation) && r.Id == W.Inv);

        await using var db = _world.Ctx.NewContext();
        Assert.False((await StoredAnswerGate.LoadAsync(db, W.Scope("inv"), [sources])).Closed(sources, []));

        await db.InvestigationParticipants.Where(p => p.InvestigationId == W.Inv && p.AgentId == "inv").ExecuteDeleteAsync();
        Assert.True((await StoredAnswerGate.LoadAsync(db, W.Scope("inv"), [sources])).Closed(sources, []));
    }
}
