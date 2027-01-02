using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Account.Pages;
using NOOSE_Website.Components.Layout.Shell;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Account.Shared;
using NOOSE_Website.Components.Pages.Portal;
using NOOSE_Website.Components.Pages.Portal.Shared;
using NOOSE_Website.Components.Pages.Public;
using NOOSE_Website.Components.Pages.Recruiting.Shared;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The citizen's and applicant's own pages: what each viewer reads, and what never reaches the markup.</summary>
public sealed class CitizenPagesTests
{
    private const string Codename = "Specht";

    private static ClaimsPrincipal Viewer(string who) => who switch
    {
        "citizen" => ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Civilian).Build(),
        "applicant" => ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Applicant).Build(),
        "agent" => ClaimsPrincipalBuilder.Agent("c1").WithRank(Rank.SpecialAgent).WithCodename(Codename).Build(),
        "partner" => ClaimsPrincipalBuilder.Agent("c1").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).WithCodename(Codename).Build(),
        "reader" => ClaimsPrincipalBuilder.Agent("c1").WithRank(Rank.SpecialAgent).AsTeamLead().WithCodename(Codename).Build(),
        "demo" => ClaimsPrincipalBuilder.Agent("c1").WithRank(Rank.Director).AsDemo().WithCodename(Codename).Build(),
        _ => ClaimsPrincipalBuilder.Anonymous(),
    };

    private static BuergerProfil Profile(bool blocked = false) => new()
    {
        FirstName = "Mara", LastName = "Kern", IsBlocked = blocked, BlockedReason = blocked ? "Falschmeldungen" : null,
    };

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IBuergerService Buerger { get; } = Substitute.For<IBuergerService>();
        public ITipService Tips { get; } = Substitute.For<ITipService>();
        public ITicketService Tickets { get; } = Substitute.For<ITicketService>();
        public IObjectionService Objections { get; } = Substitute.For<IObjectionService>();
        public IBewerbungService Applications { get; } = Substitute.For<IBewerbungService>();
        public IBewerbungTestService ApplicantTests { get; } = Substitute.For<IBewerbungTestService>();
        public INotificationService Notifications { get; } = Substitute.For<INotificationService>();
        public NotificationBroadcaster Broadcaster { get; } = new();

        public Stage(BuergerProfil? profile = null)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Buerger.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(profile);
            Rows([], [], []);
            Notifications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Notification>());
            ApplicantTests.GetTestStatusesForApplicantAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<TestStatusView>());
            var modules = Substitute.For<IPublicModuleService>();
            modules.GetAsync(Arg.Any<CancellationToken>()).Returns(new PublicModuleSnapshot(false, PublicModules.All.Select(m =>
                new PublicModuleState(m.Key, m.Label, m.Description, m.Icon, m.NavRoute, m.Group, m.SortOrder, true, m.DefaultOfflineText, m.Available)).ToList()));
            var services = Context.Services;
            services.AddSingleton(modules);
            services.AddSingleton(Buerger);
            services.AddSingleton(Tips);
            services.AddSingleton(Tickets);
            services.AddSingleton(Objections);
            services.AddSingleton(Applications);
            services.AddSingleton(ApplicantTests);
            services.AddSingleton(Notifications);
            services.AddSingleton(Broadcaster);
            services.AddSingleton(Substitute.For<IBewerbungssperreService>());
            var rewards = Substitute.For<IRewardService>();
            rewards.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<CitizenRewardRow>());
            services.AddSingleton(rewards);
            services.AddSingleton(Substitute.For<IPublicWantedService>());
            services.AddSingleton(Substitute.For<ITipAttachmentStorageService>());
            services.AddSingleton(Substitute.For<ICitizenDmService>());
            services.AddSingleton(Substitute.For<ISnackbar>());
            services.AddSingleton(Substitute.For<IDialogService>());
            services.AddSingleton(new TipsBroadcaster());
        }

        public void Rows(IReadOnlyList<CitizenTipRow> tips, IReadOnlyList<CitizenTicketRow> tickets, IReadOnlyList<CitizenObjectionRow> objections)
        {
            Tips.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(tips);
            Tickets.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(tickets);
            Objections.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(objections);
        }

        public IRenderedComponent<T> Open<T>(ClaimsPrincipal user, Action<ComponentParameterCollectionBuilder<T>>? more = null)
            where T : IComponent
            => Context.Render<T>(p =>
            {
                p.AddCascadingValue(Task.FromResult(new AuthenticationState(user)));
                more?.Invoke(p);
            });

        public string Address => Context.Services.GetRequiredService<NavigationManager>().Uri;

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static string Read<T>(IRenderedComponent<T> page) where T : IComponent
        => string.Concat(page.Nodes.Select(n => n.TextContent));

    [Theory]
    [InlineData("citizen", false)]
    [InlineData("applicant", true)]
    [InlineData("agent", true)]
    [InlineData("partner", true)]
    [InlineData("reader", false)]
    [InlineData("demo", false)]
    public async Task The_overview_offers_the_application_only_to_who_may_apply(string who, bool applies)
    {
        await using var stage = new Stage(Profile());

        var page = stage.Open<BuergerPortal>(Viewer(who));
        var text = Read(page);

        Assert.Contains("Guten Tag, Mara Kern", text);
        Assert.Contains("Meine Hinweise", text);
        Assert.Contains("Meine Tickets", text);
        Assert.Equal(applies, text.Contains("Meine Bewerbung", StringComparison.Ordinal));
        Assert.DoesNotContain("gesperrt", text);
        Assert.DoesNotContain(Codename, page.Markup);
    }

    [Theory]
    [InlineData(BewerbungStatus.ImTest, false, true)]
    [InlineData(BewerbungStatus.ImTest, true, false)]
    [InlineData(BewerbungStatus.InSicherheitspruefung, false, false)]
    public async Task A_waiting_test_stands_on_the_overview(BewerbungStatus status, bool completed, bool waits)
    {
        await using var stage = new Stage(Profile());
        stage.Applications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new Bewerbung { CaseNumber = "B-1", Name = "Mara Kern", Status = status });
        stage.ApplicantTests.GetTestStatusesForApplicantAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new List<TestStatusView> { new("z1", "Wissenstest", null, completed, null, null, false, null) });

        var text = Read(stage.Open<BuergerPortal>(Viewer("applicant")));

        Assert.Equal(waits, text.Contains("Test offen", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(2, 5, "Alle Meldungen (3 weitere ungelesen)")]
    [InlineData(0, 4, "Alle Meldungen (4 ungelesen)")]
    [InlineData(1, 1, "Alle Meldungen")]
    public async Task The_news_count_what_is_unread_beyond_the_shown(int shown, int unread, string button)
    {
        await using var stage = new Stage(Profile());
        var notices = Enumerable.Range(0, shown).Select(i => new Notification { Title = $"Meldung {i}" }).ToList();
        // keeps the list
        notices.Add(new Notification { Title = "Alt", ReadAt = DateTime.UtcNow });
        stage.Notifications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(notices);
        stage.Notifications.GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(unread);

        var page = stage.Open<BuergerPortal>(Viewer("citizen"));

        Assert.Equal(button, page.Find(".weiter button[aria-expanded]").TextContent);
        Assert.Contains("Alle gelesen", Read(page));
    }

    [Fact]
    public async Task An_unread_notice_says_so_and_is_marked_on_the_way()
    {
        await using var stage = new Stage();
        var fresh = new Notification { Title = "Neue Antwort", Href = "/buerger/tickets", CreatedAt = DateTime.UtcNow };
        var old = new Notification { Title = "Alt", CreatedAt = DateTime.UtcNow, ReadAt = DateTime.UtcNow };
        stage.Notifications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<Notification> { fresh, old });
        stage.Notifications.GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(1);

        var news = stage.Context.Render<CitizenNews>(p => p.Add(x => x.User, Viewer("citizen")));

        var line = Assert.Single(news.FindAll("section[aria-labelledby='neues-titel'] li"));
        Assert.Contains("Ungelesen Neue Antwort", line.TextContent);

        news.Find("section[aria-labelledby='neues-titel'] a").Click();

        await stage.Notifications.Received(1).AsReadMarkAsync(fresh.Id, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        Assert.Equal("http://localhost/buerger/tickets", stage.Address);
    }

    [Fact]
    public async Task A_blocked_citizen_reads_why()
    {
        await using var stage = new Stage(Profile(blocked: true));

        var text = Read(stage.Open<BuergerPortal>(Viewer("citizen")));

        Assert.Contains("Dieses Konto ist für Einreichungen gesperrt.", text);
        Assert.Contains("Falschmeldungen", text);
    }

    [Fact]
    public async Task Without_a_name_the_overview_asks_for_one()
    {
        await using var stage = new Stage();

        var text = Read(stage.Open<BuergerPortal>(Viewer("citizen")));

        Assert.Contains("Willkommen", text);
        Assert.Contains("Name fehlt", text);
    }

    [Fact]
    public async Task An_anonymous_visitor_is_sent_home_and_nothing_is_read()
    {
        await using var stage = new Stage();

        // leave the root
        stage.Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/buerger");

        stage.Open<BuergerPortal>(Viewer("anonymous"));

        Assert.Equal("http://localhost/", stage.Address);
        await stage.Tips.DidNotReceive().GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_area_that_fails_to_load_says_so_and_costs_nothing_else()
    {
        await using var stage = new Stage(Profile());
        stage.Tickets.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<CitizenTicketRow>>(new InvalidOperationException("Datenbank")));

        var text = Read(stage.Open<BuergerPortal>(Viewer("citizen")));

        Assert.Contains(CitizenRows.Unreadable, text);
        Assert.Contains("Sie haben noch keinen gegeben.", text);
        Assert.DoesNotContain("Datenbank", text);
    }

    [Theory]
    [InlineData("hinweise", "Was wurde aus Ihren Hinweisen?")]
    [InlineData("tickets", "Was hat die Führung geantwortet?")]
    [InlineData("einspruch", "Suchen wir Sie zu Unrecht?")]
    public async Task A_visitor_gets_the_citizen_login_and_no_rows(string page, string title)
    {
        await using var stage = new Stage();
        stage.Context.Services.AddSingleton(Substitute.For<ITicketAttachmentStorageService>());
        stage.Context.Services.AddSingleton(new TicketBroadcaster());

        var (text, form) = page switch
        {
            "hinweise" => Door(stage.Open<MeineHinweise>(Viewer("anonymous"))),
            "tickets" => Door(stage.Open<MeineTickets>(Viewer("anonymous"))),
            _ => Door(stage.Open<MeinEinspruch>(Viewer("anonymous"))),
        };

        Assert.Contains(title, text);
        Assert.Equal("buerger", form);
        await stage.Tips.DidNotReceive().GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        await stage.Tickets.DidNotReceive().GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        await stage.Objections.DidNotReceive().GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    private static (string Text, string? Source) Door<T>(IRenderedComponent<T> page) where T : IComponent
        => (Read(page), page.Find("form[action='/Account/PerformExternalLogin'] input[name='source']").GetAttribute("value"));

    [Fact]
    public async Task An_opened_tip_answers_as_the_agency_in_the_citizens_words()
    {
        await using var stage = new Stage(Profile());
        stage.Tips.GetOwnDetailAsync("H-1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new CitizenTipDetail(
            "H-1", TipStatus.Verworfen, DateTime.UtcNow, "Am Hafen gesehen", false, false, null, null, false, null, false, false,
            [new CitizenTipMessage(DateTime.UtcNow, "Danke", false, null)], TipKind.Beobachtung, null, null));

        var page = stage.Open<MeineHinweise>(Viewer("agent"), p => p.Add(x => x.CaseNumber, "H-1"));
        var text = Read(page);

        Assert.Contains(TipStatusDisplay.CitizenName(TipStatus.Verworfen), text);
        Assert.DoesNotContain(TipStatusDisplay.Name(TipStatus.Verworfen), text);
        Assert.Contains("FIB", text);
        Assert.Contains("Dieser Hinweis ist abgeschlossen.", text);
        Assert.DoesNotContain(Codename, page.Markup);
        Assert.Empty(page.FindAll("textarea"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_citizen_opens_the_history_of_the_own_lines_and_only_sees_the_mark_on_the_others(bool open)
    {
        await using var stage = new Stage(Profile());
        stage.Context.Services.AddSingleton(Substitute.For<ITicketAttachmentStorageService>());
        stage.Context.Services.AddSingleton(new TicketBroadcaster());
        stage.Context.ComponentFactories.AddStub<ImageAttachmentPicker>();
        var now = DateTime.UtcNow;
        stage.Tickets.GetOwnDetailAsync("T-1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new CitizenTicketDetail(
            "T-1", "Mein Fahrzeug", open ? TicketStatus.InBearbeitung : TicketStatus.Geschlossen, now, open, false,
            [new CitizenTicketMessage(now, "Es ist verkauft.", true, now, false, null), new CitizenTicketMessage(now, "Wir prüfen das.", false, now, false, null)]));

        var page = stage.Open<MeineTickets>(Viewer("citizen"), p => p.Add(x => x.CaseNumber, "T-1"));

        Assert.StartsWith("bearbeitet", page.Find(".rede.eigen .tun button").TextContent);
        Assert.Equal(open ? 2 : 1, page.FindAll(".rede.eigen .tun button").Count);
        Assert.StartsWith("bearbeitet", page.Find(".rede.fremd .tun span").TextContent);
        Assert.Empty(page.FindAll(".rede.fremd .tun button"));
        if (open)
        {
            page.FindAll(".rede.eigen .tun button")[1].Click();
            page.Find(".aendern textarea").Input("Es ist seit Mai verkauft.");
            page.Find(".aendern .knopf").Click();
            await stage.Tickets.Received(1).EditOwnMessageAsync("T-1", 0, "Es ist seit Mai verkauft.", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        }
    }

    [Theory]
    [InlineData("citizen", false)]
    [InlineData("agent", true)]
    [InlineData("partner", false)]
    [InlineData("reader", true)]
    public async Task Only_an_account_of_the_house_opens_an_internal_ticket(string who, bool internalTicket)
    {
        await using var stage = new Stage(Profile());
        stage.Context.Services.AddSingleton(Substitute.For<ITicketAttachmentStorageService>());
        stage.Context.Services.AddSingleton(new TicketBroadcaster());
        stage.Buerger.HasCompleteProfileAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(true);
        stage.Rows([], [new CitizenTicketRow("T-1", "Frage zum Ausweis", TicketStatus.Offen, DateTime.UtcNow, DateTime.UtcNow, 0)], []);

        var page = stage.Open<MeineTickets>(Viewer(who));
        var text = Read(page);

        Assert.Contains("Frage zum Ausweis", text);
        Assert.Contains(TicketStatusDisplay.CitizenName(TicketStatus.Offen), text);
        Assert.Equal(internalTicket, text.Contains("Internes Ticket", StringComparison.Ordinal));
        Assert.DoesNotContain(Codename, page.Markup);
    }

    [Theory]
    [InlineData("citizen", true)]
    [InlineData("agent", true)]
    [InlineData("demo", false)]
    public async Task A_name_is_set_only_by_who_may_submit(string who, bool may)
    {
        await using var stage = new Stage();

        var page = stage.Open<MeinKonto>(Viewer(who));

        Assert.Equal(!may, page.Find("#vorname").HasAttribute("disabled"));
        Assert.True(page.Find("button[type='submit']").HasAttribute("disabled"));
        Assert.Equal(!may, Read(page).Contains("In dieser Rolle können Sie die Seite nur ansehen.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_fixed_name_is_shown_and_not_editable()
    {
        await using var stage = new Stage(Profile());
        stage.Context.ComponentFactories.AddStub<PushDevicePanel>();

        var page = stage.Open<MeinKonto>(Viewer("citizen"));

        Assert.Contains("Mara", Read(page));
        Assert.Contains(BuergerNameRules.LockedMessage, Read(page));
        Assert.Empty(page.FindAll("input"));
    }

    [Theory]
    [InlineData("citizen")]
    [InlineData("reader")]
    [InlineData("demo")]
    public async Task The_application_status_is_closed_to_who_may_not_apply(string who)
    {
        await using var stage = new Stage();

        stage.Open<Status>(Viewer(who));

        Assert.EndsWith("/karriere", stage.Address);
        await stage.Applications.DidNotReceive().GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(BewerbungStatus.ImVorstellungsgespraech)]
    [InlineData(BewerbungStatus.Abgelehnt)]
    public async Task The_application_status_shows_nothing_internal(BewerbungStatus status)
    {
        await using var stage = new Stage();
        stage.Context.ComponentFactories.AddStub<BewerbungMessagePanel>();
        stage.Context.ComponentFactories.AddStub<PushDevicePanel>();
        stage.Applications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new Bewerbung
        {
            CaseNumber = "B-1", Name = "Mara Kern", Status = status, DecisionNote = "Vermerk-intern",
            DecidedByName = "Entscheider-intern", AssignedAgentName = "Bearbeiter-intern",
        });

        var page = stage.Open<Status>(Viewer("applicant"));

        Assert.Contains("B-1", Read(page));
        Assert.DoesNotContain("-intern", page.Markup);
        Assert.DoesNotContain(BewerbungStatusDisplay.Name(BewerbungStatus.ImVorstellungsgespraech), Read(page));
    }

    [Fact]
    public async Task The_conversation_stands_above_the_way()
    {
        await using var stage = new Stage();
        stage.Context.ComponentFactories.AddStub<BewerbungMessagePanel>();
        stage.Context.ComponentFactories.AddStub<PushDevicePanel>();
        stage.Applications.GetOwnAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new Bewerbung { CaseNumber = "B-1", Name = "Mara Kern", Status = BewerbungStatus.ImTest });

        var page = stage.Open<Status>(Viewer("applicant"));

        Assert.Equal(["Kommunikation mit dem FIB", "Ihr Weg"], page.FindAll("h2.klein").Select(h => h.TextContent));
    }

    [Fact]
    public async Task The_frame_counts_again_only_on_this_accounts_signal_and_lets_go()
    {
        await using var stage = new Stage();
        var unread = 2;
        stage.Notifications.GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(unread));
        RenderFragment body = b => b.AddMarkupContent(0, "<h1>Seite</h1>");
        var frame = stage.Open<PublicFrame>(Viewer("citizen"), p => p.Add(f => f.ChildContent, body));
        Assert.Contains("Meldungen 2", Read(frame));

        unread = 5;
        stage.Broadcaster.Report("c2");
        Assert.Contains("Meldungen 2", Read(frame));
        stage.Broadcaster.Report("c1");
        frame.WaitForAssertion(() => Assert.Contains("Meldungen 5", Read(frame)));

        await stage.Context.DisposeComponentsAsync();
        stage.Notifications.ClearReceivedCalls();
        stage.Broadcaster.Report("c1");
        await stage.Notifications.DidNotReceive().GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("agent", true)]
    [InlineData("partner", true)]
    [InlineData("citizen", false)]
    [InlineData("applicant", false)]
    [InlineData("anonym", false)]
    public async Task Every_public_page_leads_an_agent_back_to_the_dashboard(string who, bool shown)
    {
        RenderFragment body = b => b.AddMarkupContent(0, "<h1>Seite</h1>");
        foreach (var bare in new[] { false, true })
        {
            await using var stage = new Stage();
            var frame = stage.Open<PublicFrame>(Viewer(who), p => p.Add(f => f.ChildContent, body).Add(f => f.Bare, bare));

            Assert.Equal(shown ? 1 : 0, frame.FindAll("#kopf .kopf-rechts > a[href='/dashboard']").Count);
        }
    }

    [Fact]
    public async Task The_login_on_the_tip_form_is_the_citizens_and_carries_one_token()
    {
        await using var stage = new Stage();
        stage.Context.AddAuthorization();
        stage.Context.Services.AddSingleton<AntiforgeryStateProvider>(new Token());
        stage.Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/hinweis");

        var page = stage.Context.Render<TipForm>();

        var form = page.Find("form");
        Assert.Equal("/Account/PerformExternalLogin", form.GetAttribute("action"));
        Assert.Equal("post", form.GetAttribute("method"));
        Assert.Single(form.QuerySelectorAll("input[name='__RequestVerificationToken']"));
        Assert.Equal("buerger", form.QuerySelector("input[name='source']")!.GetAttribute("value"));
        Assert.Equal("/hinweis", form.QuerySelector("input[name='returnUrl']")!.GetAttribute("value"));
    }

    [Fact]
    public async Task The_staff_login_names_no_source()
    {
        await using var stage = new Stage();

        var form = stage.Context.Render<Login>().Find("form");

        Assert.Equal("/Account/PerformExternalLogin", form.GetAttribute("action"));
        Assert.Null(form.QuerySelector("input[name='source']"));
        Assert.Null(form.QuerySelector("input[name='inviteToken']"));
    }

    [Fact]
    public async Task A_second_login_keeps_what_the_first_one_was_for()
    {
        await using var stage = new Stage();
        stage.Context.Services.GetRequiredService<NavigationManager>()
            .NavigateTo("/Account/Login?fehler=Nochmal&returnUrl=%2Fhinweis&source=invite&inviteToken=t1");

        var page = stage.Context.Render<Login>();

        Assert.Contains("Nochmal", page.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Equal("/hinweis", page.Find("input[name='returnUrl']").GetAttribute("value"));
        Assert.Equal("invite", page.Find("input[name='source']").GetAttribute("value"));
        Assert.Equal("t1", page.Find("input[name='inviteToken']").GetAttribute("value"));
    }

    [Fact]
    public async Task A_blocked_login_addresses_a_citizen_formally()
    {
        await using var stage = new Stage();

        var text = Read(stage.Context.Render<Blocked>());

        Assert.Contains("Konto gesperrt", text);
        Assert.DoesNotContain(" du ", text);
    }

    private sealed class Token : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => new("probe", "__RequestVerificationToken");
    }
}
