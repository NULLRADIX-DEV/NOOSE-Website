using System.Runtime.CompilerServices;
using NOOSE_Website.Models.Enums;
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
        // the state arrives with phase 1, so the button is final from the first paint and needs no stand-in
        var held = Regex.Matches(text, @"(?<!@if \(_header is not null\)\s*\{\s*)<FollowButton EntityType=""[^""]*"" EntityId=""[^""]*"" User=""_user""\s+Followed=""_headFollowed""\s+Preloaded=""_header""").Count;
        Assert.Equal(1, follow);
        Assert.Equal(follow, held);
        var load = Method(text, "private async Task LoadAsync()");
        Assert.Matches(@"HeaderService\.IsFollowedAsync\(nameof\(\w+\), id, _user, run\)", load);
        Assert.Matches(@"Task\.WhenAll\(opened, tabs[^)]*followed", load);
        var setAt = load.IndexOf("_headFollowed = await followed;", StringComparison.Ordinal);
        Assert.True(setAt > 0 && setAt < load.IndexOf("_load = false;", StringComparison.Ordinal));
        Assert.DoesNotContain("FollowButtonPlaceholder", text, StringComparison.Ordinal);

        // the viewer's channels are known from the first paint, so the slot is either there or never was
        var channel = Regex.Matches(text, @"<ChannelShareButton EntityType").Count;
        var channelHeld = Regex.Matches(text, @"<ChannelShareButton EntityType[^>]*?/>\s*\}\s*else if \(_hasChannels\)\s*\{\s*<MudSkeleton SkeletonType=""SkeletonType\.Circle""[^>]*Animation=""Animation\.False""[^>]*Width=""48px"" Height=""48px""").Count;
        Assert.Equal(channel, channelHeld);
        if (channel > 0)
        {
            Assert.Contains("HeaderService.HasShareChannelsAsync(", load, StringComparison.Ordinal);
            Assert.True(load.IndexOf("HasShareChannelsAsync", StringComparison.Ordinal) < load.IndexOf("_load = false;", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Follow_button_keeps_the_house_width_rule()
    {
        var button = Src("Common", "Shared", "FollowButton.razor");

        // an inline min-width would beat the icon-only rule of the unfollowed state
        Assert.DoesNotContain("min-width", button, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("MinWidth", button, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Root(), "Components", "Common", "Shared", "FollowButtonPlaceholder.razor")));
        Assert.Contains("[Parameter] public bool? Followed", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Group_progress_is_hidden_for_partners_and_loads_as_one_line()
    {
        var card = Src("Pages", "Groups", "Shared", "GroupCard.razor");
        var page = Src("Pages", "Groups", "GroupDetail.razor");

        Assert.Contains("[Parameter] public bool ShowProgress { get; set; } = true;", card, StringComparison.Ordinal);
        Assert.Matches(@"@if \(!ShowProgress\)", card);
        Assert.Matches(@"<MudSkeleton SkeletonType=""SkeletonType\.Text"" Animation=""Animation\.False"" Width=""12rem""", card);
        Assert.Contains("ShowProgress=\"@(!_isPartner)\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Drug_route_metrics_keep_their_slot_order_while_loading()
    {
        var card = Src("Pages", "DrugRoutes", "Shared", "DrugRouteCard.razor");

        Assert.Contains("private bool Loading => CountsLoading && (StationCount is null || PersonCount is null);", card, StringComparison.Ordinal);
        Assert.Matches(@"Metrics\(\)\s*\{\s*if \(Loading\)\s*\{\s*return \[\];", card);
        Assert.Matches(@"PendingMetrics\(\) => Loading \? \[""Stationen"", ""Personen""\] : \[\];", card);
    }

    [Fact]
    public void Enum_and_DateTime_parameters_count_as_unchanged()
    {
        // pins the premise of the tick fix: only a changing value reaches the badge
        var type = typeof(Microsoft.AspNetCore.Components.ComponentBase).Assembly
            .GetType("Microsoft.AspNetCore.Components.ChangeDetection");
        var method = type?.GetMethod("MayHaveChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);
        // generic over both argument types; the runtime types of the boxed values decide
        bool Changed(object? a, object? b) => (bool)method!.MakeGenericMethod(typeof(object), typeof(object)).Invoke(null, [a, b])!;

        Assert.False(Changed(LifeStatus.Dead, LifeStatus.Dead));
        Assert.False(Changed(new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)));
        Assert.True(Changed(new DateTime(2026, 1, 1), new DateTime(2026, 1, 2)));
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
        Assert.Contains("CountsLoading && (StationCount is null || PersonCount is null)", route, StringComparison.Ordinal);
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
