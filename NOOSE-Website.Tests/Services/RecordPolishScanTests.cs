using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Placeholders and the death tick on the record heads (polish batch 2).</summary>
public sealed class RecordPolishScanTests
{
    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Src(params string[] parts)
        => File.ReadAllText(Path.Combine([Root(), "Components", .. parts])).ReplaceLineEndings("\n");

    [Fact]
    public void Head_badge_takes_the_tick_time()
    {
        var countdown = Src("Common", "Shared", "DeathCountdown.razor");
        var badge = Src("Pages", "People", "Shared", "LifeStatusBadge.razor");
        var card = Src("Pages", "People", "Shared", "IdentityCard.razor");

        // enum and DateTime parameters count as unchanged, so the tick must arrive as a changing value
        Assert.Contains("RenderFragment<DateTime>? ChildContent", countdown, StringComparison.Ordinal);
        Assert.Contains("@ChildContent(DateTime.UtcNow)", countdown, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public DateTime? Now", badge, StringComparison.Ordinal);
        Assert.Contains("var now = Now ?? DateTime.UtcNow;", badge, StringComparison.Ordinal);
        Assert.Matches(@"<DeathCountdown [^>]*Context=""now""[^>]*>\s*<LifeStatusBadge [^>]*Now=""now""", card);
    }

    private static readonly string[] RecordPages =
    [
        "People/PersonDetail", "Factions/FactionDetail", "Groups/GroupDetail", "Parties/PartyDetail",
        "Cases/CaseDetail", "Operations/OperationDetail", "DrugRoutes/DrugRouteDetail", "Taskforces/TaskforceDetail",
    ];

    public static TheoryData<string> Pages()
    {
        var data = new TheoryData<string>();
        foreach (var p in RecordPages)
        {
            data.Add(p);
        }
        return data;
    }

    private static string Page(string page) => Src("Pages", page.Split('/')[0], page.Split('/')[1] + ".razor");

    private static string Method(string text, string signature)
    {
        var start = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{signature} not found");
        return text[start..text.IndexOf("\n    }\n", start, StringComparison.Ordinal)];
    }

    [Fact]
    public void Skeleton_head_carries_the_card_classes()
    {
        var skeleton = Src("Common", "Shared", "RecordHeadSkeleton.razor");

        Assert.Contains("Class=\"noose-karte noose-aktenkopf\"", skeleton, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Since_bar_loads_with_the_head(string page)
    {
        var text = Page(page);
        var load = Method(text, "private async Task LoadAsync()");

        // the bar's alert would otherwise appear between head and rail after the page showed
        var preload = Regex.Match(load, @"RecordVisits\.PreloadNewAsync\(");
        Assert.True(preload.Success, "bar data not loaded with the head");
        Assert.True(preload.Index < load.IndexOf("_load = false;", StringComparison.Ordinal), "bar data loaded after _load = false");
        Assert.Contains("Preloaded=\"_sinceEntries\"", text, StringComparison.Ordinal);
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;", text);
    }

    [Fact]
    public void Since_bar_skips_its_own_load_when_preloaded()
    {
        var bar = Src("Common", "Shared", "SinceLastVisitBar.razor");

        Assert.Contains("IReadOnlyList<TimelineEntry>? Preloaded", bar, StringComparison.Ordinal);
        Assert.Matches(@"if \(Preloaded is not null\)\s*\{\s*_summary = RecordVisits\.Summarise\(Preloaded\);\s*return;", bar);
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Header_buttons_hold_their_place_while_loading(string page)
    {
        var text = Page(page);
        var follow = Regex.Matches(text, @"<FollowButton EntityType").Count;
        var held = Regex.Matches(text, @"<FollowButton EntityType[^>]*?/>\s*\}\s*else if \(_user\.MayWrite\(\)\)\s*\{\s*<MudSkeleton[^>]*Animation=""Animation\.False""").Count;
        Assert.Equal(1, follow);
        Assert.Equal(follow, held);

        var channel = Regex.Matches(text, @"<ChannelShareButton EntityType").Count;
        var channelHeld = Regex.Matches(text, @"<ChannelShareButton EntityType[^>]*?/>\s*\}\s*else if \(_user\.MayWrite\(\)\)\s*\{\s*<MudSkeleton[^>]*Animation=""Animation\.False""").Count;
        Assert.Equal(channel, channelHeld);
    }

    [Fact]
    public void Card_metrics_hold_their_place_while_loading()
    {
        var head = Src("Common", "Shared", "RecordHead.razor");
        Assert.Contains("IReadOnlyList<string> PendingMetrics", head, StringComparison.Ordinal);
        Assert.Matches(@"@foreach \(var label in PendingMetrics\)[\s\S]*?<MudSkeleton[^>]*Animation=""Animation\.False""[^>]*Width=""2rem"" Height=""1\.5rem""", head);

        var faction = Src("Pages", "Factions", "Shared", "FactionCard.razor");
        var party = Src("Pages", "Parties", "Shared", "PartyCard.razor");
        var route = Src("Pages", "DrugRoutes", "Shared", "DrugRouteCard.razor");
        var group = Src("Pages", "Groups", "Shared", "GroupCard.razor");
        Assert.Contains("PendingMetrics=\"PendingMetrics()\"", faction, StringComparison.Ordinal);
        Assert.Matches(@"PendingMetrics\(\) => Settled \? \[\] : \[""Mitglieder"", ""Ränge"", ""Bestände""\]", faction);
        Assert.Matches(@"PendingMetrics\(\) => Settled \? \[\] : \[""Mitglieder""\]", party);
        Assert.Matches(@"CountsLoading && StationCount is null", route);
        Assert.Matches(@"CountsLoading && PersonCount is null", route);
        // the progress fact keeps its row
        Assert.Matches(@"else\s*\{[^{}]*<RecordFact Label=""Erfassungsfortschritt""[^{}]*<MudSkeleton[^>]*Animation=""Animation\.False""", group);

        var routePage = Src("Pages", "DrugRoutes", "DrugRouteDetail.razor");
        Assert.Contains("CountsLoading=\"@(!_isPartner)\"", routePage, StringComparison.Ordinal);
    }

    [Fact]
    public void Food_evidence_link_holds_its_place()
    {
        var text = Src("Pages", "Food", "FoodRequestDetail.razor");

        Assert.Matches(@"zur Herausnahme[\s\S]*?</MudLink>\s*\}\s*else if \(_mayOpenEvidence && !string\.IsNullOrEmpty\(_request\.EvidenceEntryId\)\)\s*\{\s*<MudSkeleton SkeletonType=""SkeletonType\.Text"" Animation=""Animation\.False"" Width=""7rem""", text);
    }

    [Fact]
    public void Faction_stock_waits_only_for_body_and_routes()
    {
        var text = Src("Pages", "Factions", "FactionDetail.razor");
        var start = text.IndexOf("Slug=\"bestaende\"", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var section = text[start..text.IndexOf("</RecordSection>", start, StringComparison.Ordinal)];

        // members are not rendered in Bestände
        Assert.Contains("@if (!(_bodyLoaded && _routesLoaded))", section, StringComparison.Ordinal);
        Assert.DoesNotContain("Settled", section, StringComparison.Ordinal);
    }

    [Fact]
    public void Party_partner_sees_no_member_count()
    {
        var page = Src("Pages", "Parties", "PartyDetail.razor");
        var card = Src("Pages", "Parties", "Shared", "PartyCard.razor");

        Assert.Contains("MemberCount=\"@(_isPartner ? null : _members.Count)\"", page, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public int? MemberCount", card, StringComparison.Ordinal);
        Assert.Contains("Settled && MemberCount is { } members", card, StringComparison.Ordinal);
    }
}
