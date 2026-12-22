using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.WebPush;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for PersonnelFileService against in-memory SQLite.</summary>
public sealed class PersonnelFileServiceTests
{
    private static PersonnelFileService NewService(SqliteTestContext ctx, IDiscordWebhookService? discord = null,
        INotificationService? notifications = null)
        => new(ctx.Factory, discord ?? Substitute.For<IDiscordWebhookService>(),
            Substitute.For<IWebPushQueue>(), notifications ?? Substitute.For<INotificationService>());

    private static ClaimsPrincipal Leadership(string id = "lead-1", string codename = "Falcon")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SectionChief).WithCodename(codename).Build();

    private static ClaimsPrincipal Admin(string id = "admin-1")
        => ClaimsPrincipalBuilder.Agent(id).AsAdmin().WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Rank1(string id = "rookie-1")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee).Build();

    private static DateTime Utc(int day) => new(2026, 3, day, 12, 0, 0, DateTimeKind.Utc);

    // ---- GetRankHistoryAsync ----

    [Fact]
    public async Task GetRankHistoryAsync_ReturnsOnlyAgentEntries_NewestFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentRankHistories.Add(new AgentRankHistory { AgentId = "a1", New = Rank.Trainee, Timestamp = Utc(1) });
            db.AgentRankHistories.Add(new AgentRankHistory { AgentId = "a1", Alt = Rank.Trainee, New = Rank.SpecialAgent, Timestamp = Utc(3) });
            db.AgentRankHistories.Add(new AgentRankHistory { AgentId = "a1", Alt = Rank.SpecialAgent, New = Rank.SeniorSpecialAgent, Timestamp = Utc(2) });
            db.AgentRankHistories.Add(new AgentRankHistory { AgentId = "other", New = Rank.Trainee, Timestamp = Utc(5) });
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetRankHistoryAsync("a1");

        Assert.Equal(3, result.Count);
        Assert.All(result, r => Assert.Equal("a1", r.AgentId));
        Assert.Equal(Utc(3), result[0].Timestamp);
        Assert.Equal(Utc(2), result[1].Timestamp);
        Assert.Equal(Utc(1), result[2].Timestamp);
    }

    // ---- GetNotesAsync ----

    [Fact]
    public async Task GetNotesAsync_FiltersByAgentAndKind_NewestFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentNotes.Add(new AgentNote { AgentId = "a1", Kind = AgentNoteKind.Commendation, Text = "old", CreatedAt = Utc(1) });
            db.AgentNotes.Add(new AgentNote { AgentId = "a1", Kind = AgentNoteKind.Commendation, Text = "new", CreatedAt = Utc(4) });
            db.AgentNotes.Add(new AgentNote { AgentId = "a1", Kind = AgentNoteKind.Disciplinary, Text = "other-kind", CreatedAt = Utc(5) });
            db.AgentNotes.Add(new AgentNote { AgentId = "a2", Kind = AgentNoteKind.Commendation, Text = "other-agent", CreatedAt = Utc(6) });
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetNotesAsync("a1", AgentNoteKind.Commendation);

        Assert.Equal(2, result.Count);
        Assert.All(result, n => Assert.Equal(AgentNoteKind.Commendation, n.Kind));
        Assert.All(result, n => Assert.Equal("a1", n.AgentId));
        Assert.Equal("new", result[0].Text);
        Assert.Equal("old", result[1].Text);
    }

    // ---- NoteCreateAsync ----

    [Fact]
    public async Task NoteCreateAsync_PersistsNote_WithAuthorCodename()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        var note = await NewService(ctx).NoteCreateAsync(
            "target-1", AgentNoteKind.Disciplinary, null, Utc(1), Array.Empty<string>(),
            "<p>Zu spät erschienen</p>", Leadership(codename: "Falcon"));

        Assert.Equal("target-1", note.AgentId);
        Assert.Equal(AgentNoteKind.Disciplinary, note.Kind);
        Assert.Equal("Falcon", note.AuthorName);
        Assert.Equal(Utc(1), note.EntryDate);
        Assert.Contains("Zu spät erschienen", note.Text);

        using var verify = ctx.NewContext();
        var stored = verify.AgentNotes.Single();
        Assert.Equal(note.Id, stored.Id);
        Assert.Equal("target-1", stored.AgentId);
    }

    [Fact]
    public async Task NoteCreateAsync_NonLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            NewService(ctx).NoteCreateAsync("target-1", AgentNoteKind.Commendation, null, Utc(1), Array.Empty<string>(), "<p>Lob</p>", Rank1()));

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentNotes.Count());
    }

    [Fact]
    public async Task NoteCreateAsync_EmptyContent_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        // Quill's empty editor collapses to whitespace after tag-stripping.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            NewService(ctx).NoteCreateAsync("target-1", AgentNoteKind.Commendation, null, Utc(1), Array.Empty<string>(), "<p><br></p>", Leadership()));

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentNotes.Count());
    }

    [Fact]
    public async Task NoteCreateAsync_UnknownAgent_Throws()
    {
        using var ctx = new SqliteTestContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            NewService(ctx).NoteCreateAsync("ghost", AgentNoteKind.Commendation, null, Utc(1), Array.Empty<string>(), "<p>Lob</p>", Leadership()));

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentNotes.Count());
    }

    // ---- NoteDeleteAsync ----

    [Fact]
    public async Task NoteDeleteAsync_Leadership_RemovesNote()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentNotes.Add(new AgentNote { Id = "n1", AgentId = "a1", Kind = AgentNoteKind.Disciplinary, Text = "x", CreatedById = "someone-else" });
            db.SaveChanges();
        }

        await NewService(ctx).NoteDeleteAsync("n1", Leadership());

        using var verify = ctx.NewContext();
        Assert.False(verify.AgentNotes.Any(n => n.Id == "n1"));
    }

    [Fact]
    public async Task NoteDeleteAsync_Author_RemovesOwnNote()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentNotes.Add(new AgentNote { Id = "n1", AgentId = "a1", Kind = AgentNoteKind.Commendation, Text = "x", CreatedById = "author-1" });
            db.SaveChanges();
        }

        // Non-leadership, but the author of the note.
        var author = ClaimsPrincipalBuilder.Agent("author-1").WithRank(Rank.Trainee).Build();
        await NewService(ctx).NoteDeleteAsync("n1", author);

        using var verify = ctx.NewContext();
        Assert.False(verify.AgentNotes.Any(n => n.Id == "n1"));
    }

    [Fact]
    public async Task NoteDeleteAsync_NonAuthorNonLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentNotes.Add(new AgentNote { Id = "n1", AgentId = "a1", Kind = AgentNoteKind.Commendation, Text = "x", CreatedById = "author-1" });
            db.SaveChanges();
        }

        var stranger = ClaimsPrincipalBuilder.Agent("stranger-1").WithRank(Rank.Trainee).Build();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => NewService(ctx).NoteDeleteAsync("n1", stranger));

        using var verify = ctx.NewContext();
        Assert.True(verify.AgentNotes.Any(n => n.Id == "n1"));
    }

    [Fact]
    public async Task NoteDeleteAsync_MissingNote_NoOp()
    {
        using var ctx = new SqliteTestContext();

        // Missing note returns silently, even for a non-leadership actor.
        await NewService(ctx).NoteDeleteAsync("nope", Rank1());

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentNotes.Count());
    }

    // ---- GetPromotionRequestsAsync ----

    [Fact]
    public async Task GetPromotionRequestsAsync_FiltersByAgent_NewestFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a1", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested, CreatedAt = Utc(1) });
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a1", TargetRank = Rank.SeniorSpecialAgent, Status = PromotionStatus.Approved, CreatedAt = Utc(4) });
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a2", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested, CreatedAt = Utc(5) });
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetPromotionRequestsAsync("a1");

        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.Equal("a1", r.AgentId));
        Assert.Equal(Utc(4), result[0].CreatedAt);
        Assert.Equal(Utc(1), result[1].CreatedAt);
    }

    // ---- GetOpenPromotionRequestsAsync ----

    [Fact]
    public async Task GetOpenPromotionRequestsAsync_ReturnsOnlyRequested_OldestFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a1", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested, CreatedAt = Utc(3) });
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a2", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested, CreatedAt = Utc(1) });
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a3", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Approved, CreatedAt = Utc(2) });
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "a4", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Rejected, CreatedAt = Utc(4) });
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetOpenPromotionRequestsAsync(Admin());

        Assert.Equal(2, result.Count);
        Assert.All(result, r => Assert.Equal(PromotionStatus.Requested, r.Status));
        Assert.Equal(Utc(1), result[0].CreatedAt);
        Assert.Equal(Utc(3), result[1].CreatedAt);
    }

    // ---- the open list and its counter: cut to what the actor may decide ----

    /// <summary>Open requests for one agent per home division, one already decided, one for an agent without a stored home.</summary>
    private static void SeedOpenRequests(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("id-1", Rank.SpecialAgent, configure: a => a.Division = Division.Id),
            Seed.Agent("hrt-1", Rank.SpecialAgent, configure: a => { a.Division = Division.Hrt; a.IsTRU = true; }),
            // no stored home
            Seed.Agent("legacy-1", Rank.Trainee),
            // the Board: whatever its stored home, no Section Chief sees or decides it
            Seed.Agent("board-1", Rank.AssistantDirector, configure: a => a.Division = Division.Id));
        db.AgentPromotionRequests.AddRange(
            Open("id-1", Rank.SeniorSpecialAgent, 1),
            Open("hrt-1", Rank.SeniorSpecialAgent, 3),
            Open("legacy-1", Rank.SpecialAgent, 4),
            Open("board-1", Rank.DeputyDirector, 5),
            new AgentPromotionRequest { AgentId = "id-1", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Approved, CreatedAt = Utc(6) });
        db.SaveChanges();
    }

    private static AgentPromotionRequest Open(string agentId, Rank target, int day)
        => new() { AgentId = agentId, TargetRank = target, Status = PromotionStatus.Requested, CreatedAt = Utc(day) };

    /// <summary>The standing of an actor is read from the row: the claims only say who is asking.</summary>
    private static void SeedActor(SqliteTestContext ctx, string id, Rank rank, Division? home = null)
    {
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent(id, rank, configure: a =>
        {
            a.Division = home;
            a.IsTRU = home == Division.Hrt;
        }));
        db.SaveChanges();
    }

    private static ClaimsPrincipal Claims(string id, Rank rank)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(rank).Build();

    private static async Task<List<string>> OpenAgentsAsync(SqliteTestContext ctx, ClaimsPrincipal actor)
        => (await NewService(ctx).GetOpenPromotionRequestsAsync(actor)).Select(r => r.AgentId).ToList();

    [Fact]
    public async Task The_open_list_gives_the_board_and_admins_everything_oldest_first()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "ad-1", Rank.AssistantDirector);
        SeedActor(ctx, "dir-1", Rank.Director);

        var all = new[] { "id-1", "hrt-1", "legacy-1", "board-1" };
        Assert.Equal(all, await OpenAgentsAsync(ctx, Claims("ad-1", Rank.AssistantDirector)));
        Assert.Equal(all, await OpenAgentsAsync(ctx, Claims("dir-1", Rank.Director)));
        Assert.Equal(all, await OpenAgentsAsync(ctx, Admin()));
    }

    [Fact]
    public async Task The_open_list_gives_a_section_chief_only_their_own_division()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "sc-id", Rank.SectionChief, Division.Id);
        SeedActor(ctx, "sc-hrt", Rank.SectionChief, Division.Hrt);
        SeedActor(ctx, "sc-legacy", Rank.SectionChief);

        Assert.Equal(["id-1", "legacy-1"], await OpenAgentsAsync(ctx, Claims("sc-id", Rank.SectionChief)));
        Assert.Equal(["hrt-1"], await OpenAgentsAsync(ctx, Claims("sc-hrt", Rank.SectionChief)));
        // no stored home
        Assert.Equal(["id-1", "legacy-1"], await OpenAgentsAsync(ctx, Claims("sc-legacy", Rank.SectionChief)));
    }

    [Fact]
    public async Task The_open_list_gives_a_deputy_section_chief_exactly_what_a_section_chief_gets()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "dsc-id", Rank.DeputySectionChief, Division.Id);
        SeedActor(ctx, "dsc-hrt", Rank.DeputySectionChief, Division.Hrt);

        Assert.Equal(["id-1", "legacy-1"], await OpenAgentsAsync(ctx, Claims("dsc-id", Rank.DeputySectionChief)));
        Assert.Equal(["hrt-1"], await OpenAgentsAsync(ctx, Claims("dsc-hrt", Rank.DeputySectionChief)));
        Assert.Equal(2, await NewService(ctx).CountOpenPromotionRequestsAsync(Claims("dsc-id", Rank.DeputySectionChief)));
    }

    [Fact]
    public async Task The_open_list_and_counter_hold_back_requests_a_section_chief_may_not_decide()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "sc-id", Rank.SectionChief, Division.Id);
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("peer-1", Rank.SectionChief, configure: a => a.Division = Division.Id));
            db.Users.Add(Seed.Agent("up-1", Rank.SpecialAgentInCharge, configure: a => a.Division = Division.Id));
            db.AgentPromotionRequests.AddRange(Open("peer-1", Rank.AssistantDirector, 7), Open("up-1", Rank.SectionChief, 8));
            db.SaveChanges();
        }
        var actor = Claims("sc-id", Rank.SectionChief);

        Assert.Equal(["id-1", "legacy-1"], await OpenAgentsAsync(ctx, actor));
        Assert.Equal(2, await NewService(ctx).CountOpenPromotionRequestsAsync(actor));
        Assert.Equal(6, await NewService(ctx).CountOpenPromotionRequestsAsync(Admin()));
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task The_open_list_is_empty_below_deputy_section_chief(Rank rank)
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "low-1", rank);

        Assert.Empty(await OpenAgentsAsync(ctx, Claims("low-1", rank)));
        Assert.Equal(0, await NewService(ctx).CountOpenPromotionRequestsAsync(Claims("low-1", rank)));
    }

    [Fact]
    public async Task The_open_list_reads_the_actor_fresh_and_fails_closed()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        // the claim says Board, the row says an agent who was demoted since the cookie was issued
        SeedActor(ctx, "demoted", Rank.SeniorSpecialAgent);
        // stale claim
        SeedActor(ctx, "moved", Rank.SectionChief, Division.Id);

        Assert.Empty(await OpenAgentsAsync(ctx, Claims("demoted", Rank.Director)));
        Assert.Equal(["id-1", "legacy-1"],
            await OpenAgentsAsync(ctx, ClaimsPrincipalBuilder.Agent("moved").WithRank(Rank.SectionChief)
                .AsDivision(Division.Hrt).AsTru().Build()));
        // a row that is gone, terminated or external stands for no rank at all
        Assert.Empty(await OpenAgentsAsync(ctx, Claims("ghost", Rank.Director)));
        SeedActor(ctx, "left", Rank.AssistantDirector);
        using (var db = ctx.NewContext())
        {
            db.Users.Single(u => u.Id == "left").Status = AgentStatus.Terminated;
            db.SaveChanges();
        }
        Assert.Empty(await OpenAgentsAsync(ctx, Claims("left", Rank.AssistantDirector)));
    }

    [Fact]
    public async Task The_counter_is_the_list_for_every_actor()
    {
        using var ctx = new SqliteTestContext();
        SeedOpenRequests(ctx);
        SeedActor(ctx, "ad-1", Rank.AssistantDirector);
        SeedActor(ctx, "sc-id", Rank.SectionChief, Division.Id);
        SeedActor(ctx, "sc-hrt", Rank.SectionChief, Division.Hrt);
        SeedActor(ctx, "sac-1", Rank.SpecialAgentInCharge);
        var service = NewService(ctx);

        foreach (var actor in new[]
        {
            Claims("ad-1", Rank.AssistantDirector), Claims("sc-id", Rank.SectionChief),
            Claims("sc-hrt", Rank.SectionChief), Claims("sac-1", Rank.SpecialAgentInCharge),
            Admin(), Claims("ghost", Rank.Director),
        })
        {
            Assert.Equal((await service.GetOpenPromotionRequestsAsync(actor)).Count,
                await service.CountOpenPromotionRequestsAsync(actor));
        }
        Assert.Equal(4, await service.CountOpenPromotionRequestsAsync(Claims("ad-1", Rank.AssistantDirector)));
        Assert.Equal(2, await service.CountOpenPromotionRequestsAsync(Claims("sc-id", Rank.SectionChief)));
        Assert.Equal(1, await service.CountOpenPromotionRequestsAsync(Claims("sc-hrt", Rank.SectionChief)));
    }

    // ---- RequestEvaluationAsync ----

    private static SqliteTestContext EvaluationRoster(EvaluationGrade? grade = null, int daysAgo = 0)
    {
        var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("target", Rank.SpecialAgent, configure: a => a.Division = Division.Id),
            Seed.Agent("lead-1", Rank.SectionChief, configure: a => a.Division = Division.Id),
            Seed.Agent("dsc-id", Rank.DeputySectionChief, configure: a => a.Division = Division.Id),
            Seed.Agent("sc-hrt", Rank.SectionChief, configure: a => a.Division = Division.Hrt),
            Seed.Agent("hrb", Rank.Trainee, configure: a => a.IsHRB = true),
            Seed.Agent("hrb-gone", Rank.Trainee, AgentStatus.Terminated, a => a.IsHRB = true),
            Seed.Agent("related", Rank.SpecialAgent, configure: a => a.IsHRB = true),
            Seed.Agent("supervision", Rank.Director, configure: a => a.IsTeamLead = true),
            Seed.Agent("board", Rank.Director));
        db.AgentRelationships.Add(new NOOSE_Website.Data.Entities.Administration.AgentRelationship { AgentAId = "related", AgentBId = "target" });
        if (grade is { } g)
        {
            db.AgentEvaluations.Add(new AgentEvaluation
            {
                AgentId = "target", Title = "B", Text = "T", Grade = g, EntryDate = DateTime.Now.AddDays(-daysAgo),
            });
        }
        db.SaveChanges();
        return ctx;
    }

    private static (List<string> Ids, string Title)? Rung(INotificationService notifications)
    {
        var call = notifications.ReceivedCalls().SingleOrDefault();
        if (call is null)
        {
            return null;
        }
        Assert.Equal(nameof(INotificationService.NotifyManyOnceInAppAsync), call.GetMethodInfo().Name);
        var args = call.GetArguments();
        Assert.Equal(NotificationType.EvaluationRequested, args[1]);
        Assert.Equal("/personal/target?tab=beurteilungen", args[3]);
        return (((IReadOnlyCollection<string>)args[0]!).Order().ToList(), (string)args[2]!);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(EvaluationGrade.Poor, 1)]
    [InlineData(EvaluationGrade.Good, 20)]
    public async Task RequestEvaluationAsync_AsksAdministrationAndOwnDivision(EvaluationGrade? grade, int daysAgo)
    {
        using var ctx = EvaluationRoster(grade, daysAgo);
        var bell = Substitute.For<INotificationService>();

        await NewService(ctx, notifications: bell).RequestEvaluationAsync("target", Leadership());

        var (ids, title) = Rung(bell)!.Value;
        Assert.Equal(["dsc-id", "hrb"], ids);
        Assert.Equal("Beurteilung für Codename-target angefordert", title);
    }

    [Fact]
    public async Task RequestEvaluationAsync_FallsBackToTheBoard()
    {
        using var ctx = EvaluationRoster();
        using (var db = ctx.NewContext())
        {
            db.Users.Where(u => u.Id == "dsc-id" || u.Id == "hrb").ExecuteDelete();
        }
        var bell = Substitute.For<INotificationService>();

        await NewService(ctx, notifications: bell).RequestEvaluationAsync("target", Leadership());

        Assert.Equal(["board"], Rung(bell)!.Value.Ids);
    }

    [Fact]
    public async Task RequestEvaluationAsync_Refuses_WhenNothingBlocks()
    {
        using var ctx = EvaluationRoster(EvaluationGrade.Good, 3);
        var bell = Substitute.For<INotificationService>();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewService(ctx, notifications: bell).RequestEvaluationAsync("target", Leadership()));

        Assert.Null(Rung(bell));
    }

    [Fact]
    public async Task RequestEvaluationAsync_Refuses_WithoutTheRight()
    {
        using var ctx = EvaluationRoster();
        var bell = Substitute.For<INotificationService>();
        var service = NewService(ctx, notifications: bell);
        var related = ClaimsPrincipalBuilder.Agent("related").WithRank(Rank.SpecialAgent).AsHrb().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RequestEvaluationAsync("target", Rank1()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RequestEvaluationAsync("target", related));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RequestEvaluationAsync("hrb-gone", Leadership()));

        Assert.Null(Rung(bell));
    }

    // ---- PromotionRequestAsync ----

    [Fact]
    public async Task PromotionRequestAsync_PersistsRequest_WithRequesterCodename()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        var request = await NewService(ctx).PromotionRequestAsync(
            "target-1", Rank.SeniorSpecialAgent, "<p>Verdient</p>", Leadership(codename: "Owl"));

        Assert.Equal("target-1", request.AgentId);
        Assert.Equal(Rank.SeniorSpecialAgent, request.TargetRank);
        Assert.Equal(PromotionStatus.Requested, request.Status);
        Assert.Equal("Owl", request.RequesterName);
        Assert.NotNull(request.Justification);
        Assert.Contains("Verdient", request.Justification!);

        using var verify = ctx.NewContext();
        Assert.Equal(1, verify.AgentPromotionRequests.Count(r => r.AgentId == "target-1"));
    }

    [Theory]
    [InlineData("teamlead")]
    [InlineData("teamlead-admin")]
    [InlineData("partner")]
    [InlineData("terminated")]
    public async Task PromotionRequestAsync_Throws_WhenAgentNotSelectable(string id)
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(id switch
            {
                "teamlead" => Seed.Agent(id, configure: a => a.IsTeamLead = true),
                "teamlead-admin" => Seed.Agent(id, configure: a => { a.IsTeamLead = true; a.IsAdmin = true; }),
                "partner" => Seed.Agent(id, configure: a => a.PartnerAgency = PartnerAgency.LSPD),
                _ => Seed.Agent(id, status: AgentStatus.Terminated),
            });
            db.SaveChanges();
        }

        // TargetRank is a NOOSE Rank; it must never land on a partner or departed account
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            NewService(ctx).PromotionRequestAsync(id, Rank.SpecialAgent, null, Leadership()));

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentPromotionRequests.Count(r => r.AgentId == id));
    }

    [Fact]
    public async Task PromotionRequestAsync_EmptyJustification_StoredAsNull()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        var request = await NewService(ctx).PromotionRequestAsync(
            "target-1", Rank.SpecialAgent, "   ", Leadership());

        Assert.Null(request.Justification);
    }

    [Fact]
    public async Task PromotionRequestAsync_NonLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            NewService(ctx).PromotionRequestAsync("target-1", Rank.SpecialAgent, null, Rank1()));

        using var verify = ctx.NewContext();
        Assert.Equal(0, verify.AgentPromotionRequests.Count());
    }

    [Fact]
    public async Task PromotionRequestAsync_UnknownAgent_Throws()
    {
        using var ctx = new SqliteTestContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            NewService(ctx).PromotionRequestAsync("ghost", Rank.SpecialAgent, null, Leadership()));
    }

    [Fact]
    public async Task PromotionRequestAsync_ExistingOpenRequest_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.AgentPromotionRequests.Add(new AgentPromotionRequest { AgentId = "target-1", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested, CreatedAt = Utc(1) });
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            NewService(ctx).PromotionRequestAsync("target-1", Rank.SeniorSpecialAgent, null, Leadership()));

        using var verify = ctx.NewContext();
        Assert.Equal(1, verify.AgentPromotionRequests.Count(r => r.AgentId == "target-1"));
    }

    // ---- evaluations ----

    private static ClaimsPrincipal Administration(string id = "hrb-1")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).AsHrb().WithCodename("Owl").Build();

    [Fact]
    public async Task EvaluationCreateAsync_LeadershipAndAdministration_Persist()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }
        var service = NewService(ctx);

        var first = await service.EvaluationCreateAsync("target-1", "Quartal", EvaluationGrade.Good, Utc(1),
            "<p>Zuverlässig</p>", Leadership(codename: "Falcon"));
        await service.EvaluationCreateAsync("target-1", null, EvaluationGrade.Satisfactory, Utc(2),
            "<p>Ordentlich</p>", Administration());

        using var verify = ctx.NewContext();
        var rows = verify.AgentEvaluations.Where(e => e.AgentId == "target-1").OrderBy(e => e.EntryDate).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal("Quartal", rows[0].Title);
        Assert.Equal(EvaluationGrade.Good, rows[0].Grade);
        Assert.Equal("Falcon", rows[0].AuthorName);
        Assert.Equal(first.Id, rows[0].Id);
        Assert.Equal("Beurteilung vom 02.03.2026", rows[1].Title);
        Assert.Equal("Owl", rows[1].AuthorName);
    }

    [Fact]
    public async Task EvaluationCreateAsync_OutsideThePersonnelSide_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }
        var service = NewService(ctx);
        var supervision = ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().WithRank(Rank.Director).Build();
        var partner = ClaimsPrincipalBuilder.Agent("p1").WithRank(Rank.Director)
            .AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

        foreach (var actor in new[] { Rank1(), supervision, partner })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EvaluationCreateAsync(
                "target-1", null, EvaluationGrade.Good, Utc(1), "<p>x</p>", actor));
        }

        using var verify = ctx.NewContext();
        Assert.Empty(verify.AgentEvaluations);
    }

    [Fact]
    public async Task EvaluationCreateAsync_InvalidGradeOrEmptyText_Throws()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            db.SaveChanges();
        }
        var service = NewService(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.EvaluationCreateAsync(
            "target-1", null, (EvaluationGrade)6, Utc(1), "<p>x</p>", Leadership()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.EvaluationCreateAsync(
            "target-1", null, EvaluationGrade.Good, Utc(1), "<p> </p>", Leadership()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.EvaluationCreateAsync(
            "ghost", null, EvaluationGrade.Good, Utc(1), "<p>x</p>", Leadership()));
    }

    [Fact]
    public async Task GetEvaluationsAsync_OwnFileAndPersonnelSideOnly_NewestFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentEvaluations.Add(new AgentEvaluation { AgentId = "a1", Title = "alt", Grade = EvaluationGrade.Poor, EntryDate = Utc(1), Text = "x" });
            db.AgentEvaluations.Add(new AgentEvaluation { AgentId = "a1", Title = "neu", Grade = EvaluationGrade.Good, EntryDate = Utc(3), Text = "x" });
            db.AgentEvaluations.Add(new AgentEvaluation { AgentId = "a2", Title = "fremd", Grade = EvaluationGrade.Good, EntryDate = Utc(5), Text = "x" });
            db.SaveChanges();
        }
        var service = NewService(ctx);

        var own = await service.GetEvaluationsAsync("a1", Rank1("a1"));
        Assert.Equal(["neu", "alt"], own.Select(e => e.Title));
        Assert.Empty(await service.GetEvaluationsAsync("a1", Rank1("a3")));
        Assert.Equal(2, (await service.GetEvaluationsAsync("a1", Administration())).Count);
    }

    [Fact]
    public async Task EvaluationDeleteAsync_Removes_AndRefusesAnOrdinaryAgent()
    {
        using var ctx = new SqliteTestContext();
        string id;
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("target-1"));
            var e = new AgentEvaluation { AgentId = "target-1", Title = "t", Grade = EvaluationGrade.Good, EntryDate = Utc(1), Text = "x" };
            db.AgentEvaluations.Add(e);
            db.SaveChanges();
            id = e.Id;
        }
        var service = NewService(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EvaluationDeleteAsync(id, Rank1()));
        await service.EvaluationDeleteAsync(id, Administration());

        using var verify = ctx.NewContext();
        Assert.Empty(verify.AgentEvaluations);
    }
}
