using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Gamification;
using NOOSE_Website.Models.OrgChart;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sentences, rows, next step, order, tree and race of the personnel area.</summary>
public sealed class StaffPageModelTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly StaffRights NoRights = new(false, false, false, false, false, false, false, false, false, false, false, false, false);

    private static Agent Row(string id, string codename, Rank? rank = Rank.SpecialAgent, Division? division = Division.Id,
        Department? department = Department.Giu, Action<Agent>? configure = null)
        => Seed.Agent(id, configure: a =>
        {
            a.Codename = codename;
            a.Rank = rank;
            a.Division = division;
            a.IsTRU = DivisionRules.IsTru(rank, division);
            a.Department = department;
            configure?.Invoke(a);
        });

    // ---------- words ----------

    [Theory]
    [InlineData(0, "seit heute dabei")]
    [InlineData(1, "seit gestern dabei")]
    [InlineData(5, "seit fünf Tagen dabei")]
    [InlineData(21, "seit drei Wochen dabei")]
    [InlineData(92, "seit drei Monaten dabei")]
    public void Time_in_service_is_told_in_words(int days, string expected)
        => Assert.Equal(expected, StaffWords.Since(Now.AddDays(-days), Now));

    [Fact]
    public void The_sentence_says_who_it_is()
    {
        var released = new DateTime(2025, 10, 10, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal("Special Agent in der Investigation Division, seit 14 Monaten dabei.",
            StaffRecord.Sentence(Row("a", "Eule", configure: a => a.ReleasedAt = released), Now));
        Assert.Equal("Operator im Hostage Rescue Team.", StaffRecord.Sentence(Row("a", "Dachs", division: Division.Hrt), Now));
        Assert.Equal("Director im Board of Directors.", StaffRecord.Sentence(Row("a", "Falke", Rank.Director), Now));
        Assert.EndsWith("das Konto ist gesperrt.", StaffRecord.Sentence(Row("a", "Eule", configure: a => a.Status = AgentStatus.Blocked), Now));
        Assert.EndsWith("nicht mehr dabei.", StaffRecord.Sentence(Row("a", "Möwe", configure: a =>
        {
            a.Status = AgentStatus.Terminated;
            a.TerminatedAt = Now.AddDays(-38);
        }), Now));
    }

    [Fact]
    public void The_board_says_how_many_belong()
    {
        Assert.Equal("Zwölf Agenten gehören dazu.", StaffRows.Sentence(12, 12, 0));
        Assert.Equal("Zwölf Agenten gehören dazu, bei einem fehlt das Department.", StaffRows.Sentence(12, 12, 1));
        Assert.Equal("Dazu gibt es keinen Agenten.", StaffRows.Sentence(0, 12, 0));
        Assert.Equal("Zwei von zwölf Agenten passen dazu.", StaffRows.Sentence(2, 12, 0));
    }

    [Fact]
    public void A_drawn_head_stays_the_same_and_says_nothing_about_the_agent()
    {
        var look = StaffWords.Look("agent-7");

        Assert.Equal(look.Hair, StaffWords.Look("agent-7").Hair);
        Assert.True(look.Drawable);
        Assert.Null(look.Beard);
        Assert.Null(look.Glasses);
        Assert.Empty(look.Marks);
    }

    [Fact]
    public void A_chosen_look_replaces_the_drawn_head()
    {
        var agent = new Agent { Id = "agent-7", Look = PersonLook.Stored(new PersonLook { Hair = HairStyle.Braid }) };

        Assert.Equal(HairStyle.Braid, StaffWords.Look(agent).Hair);
        Assert.Contains("geflochten", StaffWords.Picture(agent).ToAttribute(), StringComparison.Ordinal);

        // nothing drawable chosen
        agent.Look = PersonLook.Stored(new PersonLook { Glasses = Eyewear.Glasses });
        Assert.Equal(StaffWords.Look("agent-7").Hair, StaffWords.Look(agent).Hair);
    }

    // ---------- rows ----------

    [Fact]
    public void The_list_orders_by_rank_and_by_what_is_asked()
    {
        Agent[] rows =
        [
            Row("a", "Eule", configure: a => a.BadgeNumber = "10"), Row("b", "Adler", Rank.SectionChief, department: null, configure: a => a.BadgeNumber = "9"),
            Row("c", "Bär", Rank.Trainee, department: null),
        ];

        Assert.Equal(["b", "a", "c"], StaffRows.Ordered(rows, StaffRows.ByRank, default).Select(r => r.Id));
        Assert.Equal(["b", "c", "a"], StaffRows.Ordered(rows, StaffRows.ByName, default).Select(r => r.Id));
        Assert.Equal(["b", "a", "c"], StaffRows.Ordered(rows, StaffRows.ByBadge, default).Select(r => r.Id));
    }

    [Fact]
    public void Only_who_sees_real_names_may_order_by_them()
    {
        Assert.Contains(StaffRows.Orders(realNames: true), o => o.Key == StaffRows.ByRealName);
        Assert.DoesNotContain(StaffRows.Orders(realNames: false), o => o.Key == StaffRows.ByRealName);
    }

    [Fact]
    public void Every_account_stands_in_one_list()
    {
        Agent[] rows =
        [
            Row("a", "Eule"), Row("b", "Elster", null, configure: a => a.PartnerAgency = PartnerAgency.DoJ),
            Row("c", "Möwe", configure: a => a.Status = AgentStatus.Terminated),
            Row("d", "Rabe", null, configure: a => (a.PartnerAgency, a.Status) = (PartnerAgency.LSPD, AgentStatus.Terminated)),
        ];

        Assert.All(rows, r => Assert.Single(new[] { StaffRows.InHouse(r), StaffRows.IsPartner(r), StaffRows.IsDismissed(r) }, on => on));
    }

    [Fact]
    public void The_board_shows_seats_and_while_searching_the_hits()
    {
        var full = new PersonnelBoardColumn("abt-Hrt", "HRT", 10, 9);

        Assert.Equal("10 von 9", StaffRows.Count(full, 10, searching: false).Text);
        Assert.True(StaffRows.Count(full, 10, searching: false).Alarm);
        Assert.Equal("1 von 10", StaffRows.Count(full, 1, searching: true).Text);
        Assert.False(StaffRows.Count(full, 1, searching: true).Alarm);
        Assert.Equal("4", StaffRows.Count(full with { Count = 4, Limit = null }, 4, searching: false).Text);
    }

    [Fact]
    public void A_search_leaves_the_empty_columns_out()
    {
        Agent[] rows = [Row("a", "Eule"), Row("b", "Adler", Rank.SectionChief, department: null)];
        var viewer = ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.Trainee).Build();
        var seats = PersonnelBoard.Columns(rows, PersonnelBoardGrouping.Rank, viewer);

        Assert.Equal(2, StaffRows.Columns(seats, rows, PersonnelBoardGrouping.Rank, searching: false).Count);
        Assert.Equal("a", Assert.Single(Assert.Single(StaffRows.Columns(seats, [rows[0]], PersonnelBoardGrouping.Rank, searching: true)).Cards).Id);
    }

    [Fact]
    public void A_card_says_what_its_column_does_not()
    {
        var agent = Row("a", "Fuchs", Rank.SeniorSpecialAgent, configure: a => (a.BadgeNumber, a.IsHRB) = ("8", true));

        Assert.DoesNotContain(StaffRows.Card(agent, PersonnelBoardGrouping.Rank, default, true, null).Lines, l => l.Contains("Senior", StringComparison.Ordinal));
        var card = StaffRows.Card(agent, PersonnelBoardGrouping.Division, default, true, null);
        Assert.Equal("Nr. 8", card.Lines[0]);
        Assert.StartsWith("Senior Special Agent, ", card.Lines[1]);
        Assert.EndsWith("Administration", card.Lines[1]);
        Assert.Equal(DepartmentRules.PendingLabel, StaffRows.Card(Row("b", "Eule", department: null), PersonnelBoardGrouping.Rank, default, true, null).Alarm);
    }

    // ---------- silence ----------

    private static InactivityRow Silent(int days, InactivityTier tier, DateOnly? absentUntil = null, bool provisional = false)
        => new("a", "Marder", null, "12", Rank.SpecialAgent, Now.AddDays(-days), InactivityTraceKind.Write, Now.AddDays(-days), null, null,
            days, 0, days, tier, absentUntil, null, null, null, provisional);

    [Fact]
    public void The_radar_lists_the_stillest_first_and_explains_itself()
    {
        InactivityRow[] rows = [Silent(19, InactivityTier.FollowUp), Silent(70, InactivityTier.Termination)];

        Assert.Equal([70, 19], SilentRows.Ordered(rows, SilentRows.ByDays).Select(r => r.InactiveDays));
        Assert.Equal("Seit 19 Tagen still", SilentRows.Silence(rows[0]));
        Assert.True(SilentRows.View(rows[1], SilentRows.ByDays).StatusUrgent);
        Assert.StartsWith("Abgemeldet bis 20.12.2026", SilentRows.Standing(Silent(19, InactivityTier.FollowUp, new DateOnly(2026, 12, 20))));
        Assert.False(SilentRows.Matches(rows[0], new SilentFilter(InactivityTier.Termination), null));
        Assert.True(SilentRows.Matches(rows[0], new SilentFilter(), "mard"));

        var radar = new InactivityRadar(InactivityThresholds.Default, rows, Now.AddDays(-3));
        Assert.Null(SilentRows.Provisional(rows[0], radar));
        Assert.StartsWith("Vorläufig", SilentRows.Provisional(Silent(19, InactivityTier.FollowUp, provisional: true), radar));
    }

    private static readonly StaffAccess Reader = new(true, false, true, false, false, true, false, true, true, true);

    private static StaffRecordData Data(int evaluatedDaysAgo = 3, string? block = null, ProbationView? probation = null, PromotionStatus? request = null) => new()
    {
        Loaded = true,
        Evaluations = [new AgentEvaluation { AgentId = "a", Grade = EvaluationGrade.Good, EntryDate = Now.AddDays(-evaluatedDaysAgo) }],
        Block = block,
        Probation = probation,
        Requests = request is { } status ? [new AgentPromotionRequest { AgentId = "a", TargetRank = Rank.SeniorSpecialAgent, Status = status, CreatedAt = Now.AddDays(-2) }] : [],
    };

    private static ProbationView Probation(int endsInDays)
        => new("p", null, null, Now.AddDays(-10), Now.AddDays(endsInDays), null, null, null, 1, 3, ["Funk"], ProbationLight.Yellow);

    private static StaffStep Next(StaffRights rights, StaffRecordData data, bool decides = false, StaffAccess? access = null, Action<Agent>? configure = null)
        => StaffRecord.Next(Row("a", "Eule", configure: configure), access ?? Reader, rights, data, _ => decides, Now);

    [Fact]
    public void The_main_action_is_what_is_due()
    {
        var all = NoRights with { Personnel = true, Evaluate = true, Promote = true, CloseProbation = true, Award = true, Propose = true, HandOver = true };

        Assert.Equal(StaffStep.Decide, Next(all, Data(request: PromotionStatus.Requested), decides: true));
        Assert.Equal(StaffStep.CloseProbation, Next(all, Data(probation: Probation(2))));
        Assert.Equal(StaffStep.Evaluate, Next(all, Data(evaluatedDaysAgo: 40)));
        Assert.Equal(StaffStep.Promote, Next(all, Data()));
        Assert.Equal(StaffStep.Propose, Next(all, Data(block: "Die letzte Beurteilung ist mangelhaft.")));
        Assert.Equal(StaffStep.Propose, Next(all, Data(probation: Probation(20))));
        // somebody else decides
        Assert.Equal(StaffStep.Propose, Next(all, Data(request: PromotionStatus.Requested)));
        Assert.Equal(StaffStep.HandOver, Next(all, Data(), configure: a => a.Status = AgentStatus.Terminated));
        Assert.Equal(StaffStep.None, Next(NoRights, Data()));
    }

    [Fact]
    public void Who_reads_no_evaluation_is_offered_nothing_that_gives_it_away()
    {
        var writer = NoRights with { Promote = true, Evaluate = true, Propose = true };

        Assert.Equal(StaffStep.Propose, Next(writer, Data(evaluatedDaysAgo: 40), access: Reader with { Evaluations = false }));
        Assert.Equal(StaffStep.Propose, Next(writer, Data(), access: Reader with { Evaluations = false }));
    }

    [Fact]
    public void Ones_own_file_leads_to_the_service_id()
        => Assert.Equal(StaffStep.ServiceId, Next(NoRights with { ServiceId = true }, Data(evaluatedDaysAgo: 40), access: Reader with { Own = true }));

    [Fact]
    public void What_waits_is_told_with_its_section()
    {
        var lines = StaffRecord.Urgent(Row("a", "Eule"), Reader, Data(evaluatedDaysAgo: 40, probation: Probation(-1), request: PromotionStatus.Requested), Now);

        Assert.Equal(["Beförderung zum Senior Special Agent beantragt", "Die Probezeit ist abgelaufen", "Eine Beurteilung ist fällig"], lines.Select(l => l.Title));
        Assert.Equal("/personal/a?tab=module", lines[1].Href);
        Assert.True(lines[1].Pressing);
    }

    [Fact]
    public void A_change_of_rank_is_told_by_its_direction()
    {
        Assert.Equal("Eingestellt als Trainee", StaffRecord.RankWords(new AgentRankHistory { New = Rank.Trainee }));
        Assert.Equal("Befördert zum Special Agent", StaffRecord.RankWords(new AgentRankHistory { Alt = Rank.Trainee, New = Rank.SpecialAgent }));
        Assert.Equal("Zurückgestuft zum Trainee", StaffRecord.RankWords(new AgentRankHistory { Alt = Rank.SpecialAgent, New = Rank.Trainee }));
    }

    private static OrgChartData House()
    {
        var falke = Row("falke", "Falke", Rank.Director, configure: a => a.RealName = "Vera Muster");
        var kranich = Row("kranich", "Kranich", Rank.SectionChief, department: null, configure: a => a.IsHRB = true);
        var habicht = Row("habicht", "Habicht", Rank.SpecialAgentInCharge);
        var eule = Row("eule", "Eule");
        var specht = Row("specht", "Specht", Rank.Trainee, department: null);
        var wolf = Row("wolf", "Wolf", Rank.SectionChief, Division.Hrt, null);
        var dachs = Row("dachs", "Dachs", Rank.SpecialAgent, Division.Hrt);

        var division = new OrgChartColumn(Division.Id, 4, 27,
        [
            new RankGroup(Rank.SectionChief, [kranich]), new RankGroup(Rank.SpecialAgentInCharge, [habicht]), new RankGroup(Rank.SpecialAgent, [eule]),
            new RankGroup(Rank.Trainee, [specht]),
        ])
        {
            Split = new OrgChartSplit([new RankGroup(Rank.SectionChief, [kranich])],
                [new DepartmentGroup(Department.Giu, [new RankGroup(Rank.SpecialAgentInCharge, [habicht]), new RankGroup(Rank.SpecialAgent, [eule])])],
                [new RankGroup(Rank.Trainee, [specht])]),
        };
        return new OrgChartData(new OrgChartColumn(null, 1, 4, [new RankGroup(Rank.Director, [falke])]),
            [division, new OrgChartColumn(Division.Hrt, 2, 9, [new RankGroup(Rank.SectionChief, [wolf]), new RankGroup(Rank.SpecialAgent, [dachs])])],
            [kranich], []);
    }

    [Fact]
    public void The_line_runs_up_to_the_top()
    {
        var tree = OrgTree.Of(House());

        string[] Way(string id) => tree.Way(tree.At(id)).Select(step => string.Join('+', step.Select(p => tree.Spots[p].Agent.Codename))).ToArray();

        Assert.Equal(["Habicht", "Kranich", "Falke"], Way("eule"));
        Assert.Equal(["Kranich", "Falke"], Way("specht"));
        Assert.Equal(["Wolf", "Falke"], Way("dachs"));
        Assert.Empty(Way("falke"));
        Assert.Equal(7, tree.Spots.Count);
    }

    [Fact]
    public void The_drawing_never_gets_a_real_name()
    {
        var stock = StaffScenes.Stock(OrgTree.Of(House()));

        Assert.Contains("Falke", stock, StringComparison.Ordinal);
        Assert.DoesNotContain("Muster", stock, StringComparison.Ordinal);
        Assert.Contains("[\"Board\",-1,\"1 von 4\"]", stock, StringComparison.Ordinal);
    }

    [Fact]
    public void The_chart_is_a_list_as_well()
    {
        var data = House();
        var plaques = new Dictionary<string, IReadOnlyList<NOOSE_Website.Models.Decorations.DecorationPlaqueView>>();
        var looks = OrgLooks.Of(data, OrgTree.Of(data), default, plaques, leadership: false);

        Assert.Equal(["Ganzes Haus", "Board", "ID", DepartmentDisplay.Short(Department.Giu), "Ohne Department", "HRT", "Administration", "Taskforces"], looks.Select(l => l.Name));
        Assert.Equal(["Habicht", "Eule"], looks[3].Lines.Select(l => l.Entry.Title));
        Assert.Equal("Darüber: Habicht.", looks[3].Lines[1].Preview!.Summary);
        Assert.Contains("1 von 4 Plätzen", looks[1].Sentence, StringComparison.Ordinal);
        Assert.All(looks.Where(l => l.Unit >= 0).SelectMany(l => l.Lines), l => Assert.StartsWith("/personal/", l.Entry.Href, StringComparison.Ordinal));
        Assert.Equal(7, looks.Where(l => l.Unit >= 0).Sum(l => l.Lines.Count));
        Assert.Equal(["Administration", "Taskforces"], looks.Where(l => l.Across).Select(l => l.Name));
        Assert.Equal("Dir sind keine genehmigten Taskforces zugeteilt.", looks[^1].Sentence);
        Assert.Equal(OrgLooks.Whole, OrgLooks.Find(looks, "gibt-es-nicht").Key);
        Assert.Equal("geführt von Habicht", OrgLooks.Find(looks, "giu").Led);
        Assert.Contains("\"offen\":2", OrgLooks.Find(looks, "giu").Scene.ToAttribute(), StringComparison.Ordinal);
        Assert.DoesNotContain(looks.SelectMany(l => l.Lines), l => l.Preview?.Facts.Any(f => f.Label == "Klarname") == true);
    }

    private static LeaderboardEntry Runner(int place, string name, int points, int records = 0)
        => new(place, name.ToLowerInvariant(), name, points, 4, records, 0, 0, 0, 0, 0, 0, 0, 2);

    private static readonly Dictionary<string, IReadOnlyList<NOOSE_Website.Models.Decorations.DecorationPlaqueView>> NoPlaques = [];

    [Fact]
    public void The_race_keeps_places_and_figures()
    {
        var board = new LeaderboardView([Runner(1, "Habicht", 40, records: 3), Runner(2, "Eule", 31)], [Runner(0, "Falke", 90)]);

        var view = RankingWords.View(board, "Gesamt", "akten", NoPlaques);

        Assert.Equal("Gesamt: Habicht führt mit 9 Punkten Vorsprung.", view.Topics[0].Sentence);
        Assert.Equal(["1. Habicht", "2. Eule"], view.Topics[0].Rows.Select(r => r.Name));
        Assert.Equal("40", view.Topics[0].Rows[0].Figure);
        Assert.Equal("3 Akten", view.Topics[0].Rows[0].End);
        Assert.Equal("3 Akten und 2 Fotos.", view.Topics[0].Rows[0].Preview!.More);
        Assert.Equal("/personal/habicht", view.Topics[0].Rows[0].Href);
    }

    [Fact]
    public void Leadership_never_gets_a_place()
    {
        var view = RankingWords.View(new LeaderboardView([Runner(1, "Habicht", 40)], [Runner(0, "Falke", 90)]), "Gesamt", "", NoPlaques);

        var beside = view.Topics.Single(t => t.Key == RankingWords.Beside);
        var row = Assert.Single(beside.Rows);
        Assert.Equal("Falke", row.Name);
        Assert.StartsWith("Außer Wertung mit 90 Punkten", row.Preview!.Summary);
        Assert.DoesNotContain(view.Topics[0].Rows, r => r.Name.Contains("Falke", StringComparison.Ordinal));
        Assert.Equal("Gesamt: Habicht läuft allein.", view.Topics[0].Sentence);
    }

    [Fact]
    public void An_empty_ranking_says_why()
    {
        Assert.EndsWith("keine zählbare Ermittlungsarbeit erfasst.", RankingWords.Sentence(LeaderboardView.Empty, "Gesamt"));
        Assert.EndsWith("die steht außer Wertung.", RankingWords.Sentence(new LeaderboardView([], [Runner(0, "Falke", 9)]), "Gesamt"));
        Assert.Empty(RankingWords.View(LeaderboardView.Empty, "Gesamt", "", NoPlaques).Topics[0].Rows);
    }

    // ---------- supervision ----------

    [Fact]
    public void Counter_intelligence_shows_only_where_the_service_sent_it()
    {
        var one = new SupervisionFigure(3, 2.5);
        var sheet = new SupervisionSheet("a", 90, Now.AddDays(-90), new SupervisionActivity(Now.AddDays(-2), InactivityTraceKind.Write, 2, 0),
            one, one, one, one, one, one, one, one, one, one, one, one, null);

        var looks = SupervisionWords.Looks(sheet);
        Assert.DoesNotContain(looks, l => l.Key == SupervisionWords.CounterIntel);
        Assert.Equal("Team 2,5", looks.Single(l => l.Key == "akte").Rows[0].Team);
        Assert.StartsWith("Zuletzt geschrieben am ", SupervisionWords.Sentence(sheet));

        var full = SupervisionWords.Looks(sheet with { CounterIntel = new SupervisionCounterIntel(one, 4, 1, [], []) });
        Assert.Contains(full, l => l.Key == SupervisionWords.CounterIntel);
    }
}
