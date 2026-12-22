using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Tests for <see cref="VisibilityProof"/> on SQLite.</summary>
public sealed class VisibilityProofTests : IDisposable
{
    private static readonly ViewerScope Leader = new(true, true, "agent-1", null);
    private static readonly ViewerScope Plain = new(false, false, "agent-1", null);
    private static readonly ViewerScope Partner = new(false, false, "agent-1", PartnerAgency.LSPD);

    private readonly SqliteTestContext _ctx = new();
    private readonly QueryCounter _counter = new();

    public VisibilityProofTests()
    {
        using var db = _ctx.NewContext();
        db.People.AddRange(
            Infrastructure.Seed.Person("p-vs", configure: p => p.SecrecyLevel = DocumentClassification.Leadership),
            Infrastructure.Seed.Person("p-open"));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private async Task<VisibilityProof> ProofAsync(string id, ViewerScope scope, TimeSpan? lifetime = null)
    {
        await using var db = _ctx.NewContext();
        var proof = await VisibilityProof.CheckAsync(db, nameof(Person), id, scope, lifetime ?? VisibilityProof.Lifetime, default);
        return Assert.IsType<VisibilityProof>(proof);
    }

    private async Task<(bool Visible, int Queries)> CheckAsync(string type, string id, ViewerScope scope)
    {
        _counter.Reset();
        await using var db = await _counter.FactoryFor(_ctx).CreateDbContextAsync();
        var visible = await Visibility.IsRecordVisibleAsync(db, type, id, scope);
        return (visible, _counter.Commands);
    }

    [Fact]
    public async Task Same_record_and_viewer_pass_without_a_query()
    {
        var proof = await ProofAsync("p-vs", Leader);

        using (proof.Enter())
        {
            Assert.Equal((true, 0), await CheckAsync(nameof(Person), "p-vs", Leader));
        }
    }

    [Fact]
    public async Task Proof_does_not_open_a_classified_record_to_another_viewer()
    {
        var proof = await ProofAsync("p-vs", Leader);

        using (proof.Enter())
        {
            var (visible, queries) = await CheckAsync(nameof(Person), "p-vs", Plain);
            Assert.False(visible);
            Assert.True(queries > 0);
        }
    }

    [Theory]
    [InlineData("Person", "p-open")]
    [InlineData("Faction", "p-vs")]
    public async Task Other_records_still_query(string type, string id)
    {
        var proof = await ProofAsync("p-vs", Leader);

        using (proof.Enter())
        {
            Assert.True((await CheckAsync(type, id, Leader)).Queries > 0);
        }
    }

    [Theory]
    [InlineData("p-vs", "plain")]
    [InlineData("p-open", "partner")]
    [InlineData("p-missing", "leader")]
    public async Task Hidden_record_gets_no_proof(string id, string viewer)
    {
        var scope = viewer switch { "plain" => Plain, "partner" => Partner, _ => Leader };
        await using var db = _ctx.NewContext();

        Assert.Null(await VisibilityProof.CheckAsync(db, nameof(Person), id, scope));
    }

    [Fact]
    public async Task Without_enter_nothing_is_skipped()
    {
        await ProofAsync("p-vs", Leader);

        Assert.True((await CheckAsync(nameof(Person), "p-vs", Leader)).Queries > 0);
    }

    [Fact]
    public async Task Expired_proof_queries_again()
    {
        var proof = await ProofAsync("p-vs", Leader, TimeSpan.Zero);

        using (proof.Enter())
        {
            Assert.True((await CheckAsync(nameof(Person), "p-vs", Leader)).Queries > 0);
        }
    }

    [Fact]
    public async Task Work_started_inside_queries_again_once_the_proof_ends()
    {
        var proof = await ProofAsync("p-vs", Leader);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<(bool Visible, int Queries)> late;
        using (proof.Enter())
        {
            late = LateAsync();
        }
        await using (var db = _ctx.NewContext())
        {
            await db.People.Where(p => p.Id == "p-vs").ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDeleted, true));
        }
        release.SetResult();

        var (visible, queries) = await late;
        Assert.False(visible);
        Assert.True(queries > 0);

        async Task<(bool, int)> LateAsync()
        {
            await release.Task;
            return await CheckAsync(nameof(Person), "p-vs", Leader);
        }
    }

    [Fact]
    public async Task Open_hands_out_a_proof_only_for_a_visible_record()
    {
        var service = new RecordOpenService(Substitute.For<IAccessLogService>(), _ctx.Factory, new RecordOpenOptions(1));

        var shown = await service.OpenAsync(nameof(Person), "p-vs", Leader, _ => Task.FromResult<string?>("head"));
        var hidden = await service.OpenAsync(nameof(Person), "p-vs", Plain, _ => Task.FromResult<string?>("head"));

        Assert.NotNull(shown.Proof);
        Assert.Null(hidden.Proof);
        using (shown.Proof!.Enter())
        {
            Assert.Equal((true, 0), await CheckAsync(nameof(Person), "p-vs", Leader));
        }
    }
}
