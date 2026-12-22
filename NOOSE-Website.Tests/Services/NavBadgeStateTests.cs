using System.Security.Claims;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NOOSE_Website.Infrastructure.Announcements;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Financing;
using NOOSE_Website.Infrastructure.Food;
using NOOSE_Website.Infrastructure.Shares;
using NOOSE_Website.Models;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Administration;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Per-circuit navigation counts: who loads what, in parallel, and when a repaint is due.</summary>
public sealed class NavBadgeStateTests : IAsyncDisposable
{
    private readonly IAgentManagementService _agents = Substitute.For<IAgentManagementService>();
    private readonly ITaskforceService _taskforces = Substitute.For<ITaskforceService>();
    private readonly IPersonnelFileService _personnel = Substitute.For<IPersonnelFileService>();
    private readonly IRequestService _requests = Substitute.For<IRequestService>();
    private readonly IPublicWantedService _wanted = Substitute.For<IPublicWantedService>();
    private readonly IBountyService _bounty = Substitute.For<IBountyService>();
    private readonly IAnnouncementService _board = Substitute.For<IAnnouncementService>();
    private readonly IRegulationService _regulation = Substitute.For<IRegulationService>();
    private readonly IWarrantService _warrants = Substitute.For<IWarrantService>();
    private readonly IAdministrationChatService _chat = Substitute.For<IAdministrationChatService>();
    private readonly IBewerbungService _applications = Substitute.For<IBewerbungService>();
    private readonly ITicketService _tickets = Substitute.For<ITicketService>();
    private readonly BewerbungBroadcaster _applicationBroadcaster = new();
    private readonly TicketBroadcaster _ticketBroadcaster = new();
    private readonly INavBadgeCounts _counts = Substitute.For<INavBadgeCounts>();
    private readonly SharesBroadcaster _shares = new();
    private readonly AcknowledgmentBroadcaster _acknowledgments = new();
    private readonly AdministrationChatBroadcaster _chatBroadcaster = new();
    private readonly FinancingBroadcaster _financing = new();
    private readonly FoodBroadcaster _food = new();
    private readonly TipsBroadcaster _tips = new();
    private readonly NavBadgeHub _hub;
    private readonly NavBadgeState _state;
    private readonly List<NavBadgeState> _more = [];

    public NavBadgeStateTests()
    {
        _agents.GetPendingAsync(Arg.Any<CancellationToken>()).Returns([]);
        _agents.GetPendingNameChangesAsync(Arg.Any<CancellationToken>()).Returns([]);
        _agents.GetPendingAvatarsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _taskforces.GetRequestedAsync(Arg.Any<CancellationToken>()).Returns([]);
        _chat.GetReadStateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new AdministrationChatState(null, 0));
        _counts.CountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(2);
        _hub = new NavBadgeHub(_counts, _financing, _food, _tips, NullLogger<NavBadgeHub>.Instance,
            TimeSpan.FromMilliseconds(40));
        _hub.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        _state = NewState();
    }

    private NavBadgeState NewState() => new(_agents, _taskforces, _personnel, _requests, _wanted, _bounty, _board,
        _regulation, _warrants, _chat, _applications, _tickets, _shares, _acknowledgments, _hub, _chatBroadcaster,
        _applicationBroadcaster, _ticketBroadcaster,
        NullLogger<NavBadgeState>.Instance);

    public async ValueTask DisposeAsync()
    {
        _state.Dispose();
        _more.ForEach(s => s.Dispose());
        await _hub.StopAsync(CancellationToken.None);
        _hub.Dispose();
    }

    private static ClaimsPrincipal Leader(string id = "lead")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Trainee(string id = "trainee")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee).Build();

    private static Task Settle() => Task.Delay(300);

    private int CountsOf(string key)
        => _counts.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(INavBadgeCounts.CountAsync)
            && (string)c.GetArguments()[0]! == key);

    [Fact]
    public async Task Initial_load_runs_in_parallel()
    {
        // loaders meet here
        var arrived = 0;
        var all = new TaskCompletionSource();
        async Task<int> Meet(int value)
        {
            if (Interlocked.Increment(ref arrived) == 4)
            {
                all.TrySetResult();
            }
            await all.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return value;
        }
        _board.GetOpenAcknowledgmentsCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(_ => Meet(1));
        _regulation.GetOpenCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(_ => Meet(1));
        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(_ => Meet(1));
        _counts.CountAsync(NavBadgeHub.Financing, Arg.Any<CancellationToken>()).Returns(_ => Meet(2));

        await _state.InitializeAsync(Leader(), live: true);

        Assert.Equal(4, arrived);
        Assert.Equal(1, _state.Count("acknowledgments"));
        Assert.Equal(1, _state.Count("regulation"));
    }

    [Fact]
    public async Task Trainee_loads_no_privileged_counters()
    {
        await _state.InitializeAsync(Trainee(), live: true);

        Assert.Equal(0, CountsOf(NavBadgeHub.Financing));
        Assert.Equal(0, CountsOf(NavBadgeHub.Food));
        await _agents.DidNotReceiveWithAnyArgs().GetPendingAsync();
        await _requests.DidNotReceiveWithAnyArgs().GetOpenCountAsync(default);
        await _chat.DidNotReceiveWithAnyArgs().GetReadStateAsync(default!);
        Assert.Equal(0, _state.Count("financing"));
        Assert.Equal(0, _state.Count("food"));
        Assert.Equal(0, _state.Count("shares"));
        Assert.Equal(2, _state.Count("tips"));
    }

    [Fact]
    public async Task Leadership_loads_all()
    {
        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(1);
        _wanted.GetPendingRequestCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(2);
        _bounty.GetPendingRequestCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(3);
        _personnel.CountOpenPromotionRequestsAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(4);
        _warrants.GetOpenCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(5);
        _board.GetOpenAcknowledgmentsCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(6);
        _regulation.GetOpenCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(7);

        await _state.InitializeAsync(Leader(), live: true);

        Assert.Equal(15, _state.Count("shares"));
        Assert.Equal(6, _state.Count("acknowledgments"));
        Assert.Equal(7, _state.Count("regulation"));
        Assert.Equal(2, _state.Count("financing"));
        Assert.Equal(2, _state.Count("food"));
        Assert.Equal(2, _state.Count("tips"));
    }

    [Fact]
    public async Task A_bundle_sums_only_pages_the_viewer_may_open()
    {
        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(1);
        _applications.GetNewCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(3);
        _tickets.GetNewCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(5);
        var inbox = NavCatalog.ByKey("eingang")!;

        await _state.InitializeAsync(Leader(), live: true);

        Assert.Equal(9, _state.Count(inbox, _ => true));
        Assert.Equal("shares", _state.KeyOf(inbox, _ => true));
        Assert.Equal(5, _state.Count(inbox, e => e.Key == "tickets"));
        Assert.Equal(NavBadgeState.Tickets, _state.KeyOf(inbox, e => e.Key == "tickets"));
    }

    [Fact]
    public async Task New_applications_and_tickets_recount_live_and_only_for_their_desk()
    {
        await _state.InitializeAsync(Leader(), live: true);
        var trainee = NewState();
        _more.Add(trainee);
        await trainee.InitializeAsync(Trainee(), live: true);
        _applications.ClearReceivedCalls();
        _tickets.ClearReceivedCalls();
        _applications.GetNewCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(1);
        _tickets.GetNewCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(2);

        _applicationBroadcaster.Report("b1");
        _ticketBroadcaster.Report("t1", "FIB-T-1");
        await Settle();

        Assert.Equal(1, _state.Count(NavBadgeState.Applications));
        Assert.Equal(2, _state.Count(NavBadgeState.Tickets));
        Assert.Equal(0, trainee.Count(NavBadgeState.Applications));
        Assert.Single(_applications.ReceivedCalls());
        Assert.Single(_tickets.ReceivedCalls());
    }

    [Fact]
    public async Task Same_values_raise_no_Changed()
    {
        await _state.InitializeAsync(Leader(), live: true);
        var raised = 0;
        _state.Changed += () => Interlocked.Increment(ref raised);

        _shares.Report();
        _acknowledgments.Report("lead");
        await Settle();
        Assert.Equal(0, raised);

        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(1);
        _shares.Report();
        await Settle();
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Prerender_initialization_loads_nothing_and_subscribes_nothing()
    {
        await _state.InitializeAsync(Leader(), live: false);
        _shares.Report();
        _acknowledgments.Report("lead");
        _chatBroadcaster.Report("room");
        await Settle();

        Assert.Empty(_counts.ReceivedCalls());
        Assert.Empty(_requests.ReceivedCalls());
        Assert.Empty(_agents.ReceivedCalls());
        Assert.Empty(_board.ReceivedCalls());
        Assert.Empty(_regulation.ReceivedCalls());
        Assert.Empty(_chat.ReceivedCalls());
        Assert.Equal(0, _state.Count("financing"));
    }

    [Fact]
    public async Task Partner_gets_no_badges()
    {
        var partner = ClaimsPrincipalBuilder.Agent("p").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

        await _state.InitializeAsync(partner, live: true);
        _shares.Report();
        await Settle();

        Assert.Empty(_counts.ReceivedCalls());
        Assert.Empty(_requests.ReceivedCalls());
        Assert.Empty(_board.ReceivedCalls());
        Assert.Equal(0, _state.Count("tips"));
    }

    [Fact]
    public async Task Own_acknowledgment_signal_reloads_only_acknowledgments_and_regulation()
    {
        await _state.InitializeAsync(Leader(), live: true);
        _board.ClearReceivedCalls();
        _regulation.ClearReceivedCalls();
        _requests.ClearReceivedCalls();
        _counts.ClearReceivedCalls();

        _acknowledgments.Report("someone-else");
        await Settle();
        Assert.Empty(_board.ReceivedCalls());

        _acknowledgments.Report("lead");
        await Settle();

        Assert.Single(_board.ReceivedCalls());
        Assert.Single(_regulation.ReceivedCalls());
        Assert.Empty(_requests.ReceivedCalls());
        Assert.Empty(_counts.ReceivedCalls());
    }

    [Fact]
    public async Task Ten_circuits_one_event_one_count()
    {
        var states = Enumerable.Range(0, 10).Select(_ => NewState()).ToList();
        _more.AddRange(states);
        var raised = 0;
        foreach (var state in states)
        {
            await state.InitializeAsync(Leader(), live: true);
            state.Changed += () => Interlocked.Increment(ref raised);
        }
        Assert.Equal(1, CountsOf(NavBadgeHub.Financing));

        _counts.CountAsync(NavBadgeHub.Financing, Arg.Any<CancellationToken>()).Returns(5);
        _financing.Report();
        await Settle();

        Assert.Equal(2, CountsOf(NavBadgeHub.Financing));
        Assert.Equal(10, raised);
        Assert.All(states, s => Assert.Equal(5, s.Count("financing")));
    }

    [Fact]
    public async Task Older_overlapping_load_never_overwrites_the_newer_one()
    {
        await _state.InitializeAsync(Leader(), live: true);
        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
            async _ => { await Task.Delay(400); return 1; },
            _ => Task.FromResult(2));

        _shares.Report();
        await Task.Delay(50);
        _shares.Report();
        await Task.Delay(800);

        Assert.Equal(2, _state.Count("shares"));
    }

    [Fact]
    public async Task Throwing_Changed_handler_does_not_skip_the_others()
    {
        await _state.InitializeAsync(Leader(), live: true);
        var raised = 0;
        _state.Changed += () => throw new InvalidOperationException("broken");
        _state.Changed += () => Interlocked.Increment(ref raised);

        _requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(3);
        _shares.Report();
        await Settle();

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Failing_loader_keeps_the_other_counters()
    {
        _board.GetOpenAcknowledgmentsCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("db"));
        _regulation.GetOpenCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(7);

        await _state.InitializeAsync(Leader(), live: true);

        Assert.Equal(0, _state.Count("acknowledgments"));
        Assert.Equal(7, _state.Count("regulation"));
        Assert.Equal(2, _state.Count("financing"));
    }

    [Fact]
    public async Task Lost_right_hides_the_shared_counter_and_its_event()
    {
        await _state.InitializeAsync(Leader(), live: true);
        Assert.Equal(2, _state.Count("financing"));
        await _state.InitializeAsync(Trainee("lead"), live: true);
        var raised = 0;
        _state.Changed += () => Interlocked.Increment(ref raised);

        _counts.CountAsync(NavBadgeHub.Financing, Arg.Any<CancellationToken>()).Returns(9);
        _financing.Report();
        await Settle();

        Assert.Equal(0, _state.Count("financing"));
        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task Hub_change_repaints_a_leader()
    {
        await _state.InitializeAsync(Leader(), live: true);
        var raised = 0;
        _state.Changed += () => Interlocked.Increment(ref raised);

        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns(6);
        _food.Report();
        await Settle();

        Assert.Equal(1, raised);
        Assert.Equal(6, _state.Count("food"));
    }

    [Fact]
    public async Task Dispose_removes_the_subscriptions()
    {
        await _state.InitializeAsync(Leader(), live: true);
        _state.Dispose();
        _requests.ClearReceivedCalls();

        _shares.Report();
        await Settle();

        Assert.Empty(_requests.ReceivedCalls());
    }
}
