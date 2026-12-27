using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Page headers keep their secondary actions apart, and the ⋮ menu below 960px loses neither an action nor a check.</summary>
/// <remarks>
/// <c>PageHeader</c> shows <c>Actions</c> at every width, <c>MoreActions</c> only from 960px up and
/// <c>MoreActionsMenu</c> only below. A secondary button left in <c>Actions</c> pushes a phone page wider than the
/// screen; an entry in the menu without the <c>AuthorizeView</c> its button sits in shows a partner or a reading agent
/// an action they do not have today.
/// </remarks>
public sealed class PageHeaderScanTests
{
    /// <summary>Buttons that are never the main action of a page and belong in MoreActions.</summary>
    private static readonly string[] SecondaryButtons =
    [
        "SavedViewButton", "ListExportButton", "FollowButton", "PartnerShareButton", "ChannelShareButton",
        "DossierExportButton", "JobCreateButton",
    ];

    /// <summary>Header buttons with an <c>AsMenuItem</c> form; in the menu each needs that form.</summary>
    private static readonly string[] MenuCapableButtons =
    [
        .. SecondaryButtons, "HandbookHelpButton", "FirearmUseButton", "DetaineeRightsButton",
    ];

    /// <summary>Headers still to be split, by Task 6 of the phone plan; the list may only shrink.</summary>
    private static readonly HashSet<string> NotYetSplit = new(StringComparer.Ordinal)
    {
    };

    /// <summary>Files that may set a title with Typo.h4 themselves, each with the reason.</summary>
    private static readonly Dictionary<string, string> OwnTitles = new(StringComparer.Ordinal)
    {
        ["Components/Common/Shared/PageHeader.razor"] = "der Seitenkopf selbst",
        ["Components/Common/Shared/StatTile.razor"] = "Kennzahl einer Kachel, keine Überschrift",
        ["Components/Pages/Public/"] = "statisch gerenderte öffentliche Seiten mit eigenem Hero (Bauplan Task 17)",
        ["Components/Pages/Portal/"] = "Bürger- und Bewerberportal mit eigenem Layout (Bauplan Task 17)",
        ["Components/Pages/Legal/"] = "Rechtstexte im LegalLayout, Überschrift des Dokuments",
        ["Components/Pages/Home.razor"] = "Begrüßung des Dashboards, keine Seitenüberschrift mit Aktionen",
        ["Components/Pages/Board/SchwarzesBoard.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
        ["Components/Pages/Board/AnnouncementEditor.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
        ["Components/Pages/Documents/DocumentView.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
        ["Components/Pages/Documents/DocumentEditor.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
        ["Components/Pages/Laws/LawView.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
        ["Components/Pages/Recruiting/BewerbungDetail.razor"] = "Name des Bewerbers mit Untertitel und Statusaktionen, umbrechende Zeile",
        ["Components/Pages/Recruiting/BewerbungVorlagenEditor.razor"] = "Kopfzeile von Hand, damit der Desktop-Abstand bleibt; auf dem Handy umbrechend und ohne großes Symbol",
    };

    private static readonly Regex Policy = new(@"<AuthorizeView\b[^>]*?\b(Policy|Roles)=""([^""]+)""", RegexOptions.Compiled);
    private static readonly Regex OwnH4 = new(@"Typo=""(@?Typo\.)?h4""", RegexOptions.Compiled);

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IEnumerable<(string Path, string Text)> RazorFiles()
    {
        var root = SourceRoot();
        Assert.True(Directory.Exists(root), $"Quellordner nicht gefunden: {root}");
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal)
                        && !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal))
            .Select(f => (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f)))
            .OrderBy(f => f.Item1, StringComparer.Ordinal);
    }

    /// <summary>The child content of each <c>&lt;PageHeader&gt;…&lt;/PageHeader&gt;</c>; a self-closing header has none.</summary>
    private static IEnumerable<string> Headers(string razor)
    {
        var at = 0;
        while ((at = razor.IndexOf("<PageHeader", at, StringComparison.Ordinal)) >= 0)
        {
            var next = razor.IndexOf("<PageHeader", at + 1, StringComparison.Ordinal);
            var close = razor.IndexOf("</PageHeader>", at, StringComparison.Ordinal);
            if (close >= 0 && (next < 0 || close < next))
            {
                yield return razor[at..close];
            }
            at = next < 0 ? razor.Length : next;
        }
    }

    /// <summary>The content of a header's parameter block, e.g. <c>&lt;Actions&gt;…&lt;/Actions&gt;</c>; null when absent.</summary>
    private static string? Section(string header, string name)
    {
        var open = $"<{name}>";
        var start = header.IndexOf(open, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }
        var end = header.IndexOf($"</{name}>", start, StringComparison.Ordinal);
        return end < 0 ? header[(start + open.Length)..] : header[(start + open.Length)..end];
    }

    private static int Count(string text, string pattern) => Regex.Matches(text, pattern).Count;

    private static string Policies(string text)
        => string.Join(", ", Policy.Matches(text).Select(m => m.Groups[2].Value).Order(StringComparer.Ordinal));

    [Fact]
    public void Header_actions_are_split()
    {
        var offenders = new List<string>();
        var stillListed = new List<string>();
        foreach (var (path, text) in RazorFiles())
        {
            var hits = Headers(text)
                .Select(h => Section(h, "Actions"))
                .OfType<string>()
                .SelectMany(actions => SecondaryButtons.Where(b => Regex.IsMatch(actions, $@"<{b}\b"))
                    .Concat(actions.Contains("papierkorb", StringComparison.OrdinalIgnoreCase) ? ["Papierkorb"] : []))
                .Distinct()
                .ToList();

            if (hits.Count > 0 && !NotYetSplit.Contains(path))
            {
                offenders.Add($"{path}: {string.Join(", ", hits)} gehört in MoreActions");
            }
            else if (hits.Count == 0 && NotYetSplit.Contains(path))
            {
                stillListed.Add($"{path} ist umgestellt – aus {nameof(NotYetSplit)} streichen");
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
        Assert.True(stillListed.Count == 0, string.Join(Environment.NewLine, stillListed));
    }

    [Fact]
    public void Menu_items_keep_their_AuthorizeView()
    {
        var offenders = new List<string>();
        foreach (var (path, text) in RazorFiles())
        {
            foreach (var header in Headers(text))
            {
                var buttons = Section(header, "MoreActions");
                var menu = Section(header, "MoreActionsMenu");
                if (buttons is null && menu is null)
                {
                    continue;
                }
                if (buttons is null || menu is null)
                {
                    offenders.Add($"{path}: MoreActions und MoreActionsMenu gibt es nur zusammen");
                    continue;
                }

                var inButtons = Policies(buttons);
                var inMenu = Policies(menu);
                if (inButtons != inMenu)
                {
                    offenders.Add($"{path}: Knöpfe hinter [{inButtons}], Menüeinträge hinter [{inMenu}]");
                }
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Every_secondary_action_is_in_the_menu()
    {
        var offenders = new List<string>();
        foreach (var (path, text) in RazorFiles())
        {
            foreach (var header in Headers(text))
            {
                var buttons = Section(header, "MoreActions");
                var menu = Section(header, "MoreActionsMenu");
                if (buttons is null || menu is null)
                {
                    continue; // a missing half is Menu_items_keep_their_AuthorizeView's finding
                }

                foreach (var component in MenuCapableButtons)
                {
                    var wide = Count(buttons, $@"<{component}\b");
                    var narrow = Count(menu, $@"<{component}\b[^>]*\bAsMenuItem=""true""");
                    if (wide != narrow)
                    {
                        offenders.Add($"{path}: {component} {wide}× als Knopf, {narrow}× mit AsMenuItem im Menü");
                    }
                }

                // plain buttons (and the entries of a menu among them) each come back as one menu entry
                var plain = Count(buttons, @"<(MudButton|MudIconButton|MudMenuItem)\b");
                var entries = Count(menu, @"<MudMenuItem\b");
                if (plain != entries)
                {
                    offenders.Add($"{path}: {plain} Knöpfe in MoreActions, {entries} MudMenuItem in MoreActionsMenu");
                }
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>Checks each moved action had before, outermost first.</summary>
    private static readonly Dictionary<string, string[]> FormerGuards = new(StringComparer.Ordinal)
    {
        // pinned to lists
        ["Components/Common/Shared/QuickCreateButton.razor"] =
        [
            "CreateNewFolder | if (_show) > Policy @Policies.WriteAccess",
            "GroupAdd | if (_show) > Policy @Policies.WriteAccess",
            "PersonAdd | if (_show) > Policy @Policies.WriteAccess",
            "Radar | if (_show) > Policy @Policies.WriteAccess",
        ],
        ["Components/Pages/Administration/DisciplinaryDetail.razor"] =
        [
            "Delete | else von else von if (_load), if (_view is null) > if (_view.MayHandle)",
            "PlayArrow | else von else von if (_load), if (_view is null) > if (_view.MayHandle && DisciplinaryRules.IsPending(row.Status))",
            "Print | else von else von if (_load), if (_view is null) > if (DisciplinaryRules.IsClosed(row.Status))",
        ],
        ["Components/Pages/Cases/CaseDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_case is null) > Policy @Policies.WriteAccess > if (!_case.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_case is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_case is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_case is null)",
            "FollowButton | else von else von if (_load), if (_case is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_case is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_case is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_case is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_case is null)",
        ],
        ["Components/Pages/Cases/CasesList.razor"] =
        [
            "Delete | Policy @Policies.Leadership",
            "ListExportButton | ",
            "SavedViewButton | ",
        ],
        ["Components/Pages/Documents/DocumentView.razor"] =
        [
            "Delete | else von else von if (_load), if (_document is null) > if (_mayDelete)",
            "PartnerShareButton | else von else von if (_load), if (_document is null) > Policy @Policies.WriteAccess",
            "Print | else von else von if (_load), if (_document is null)",
            "PushPin | else von else von if (_load), if (_document is null) > if (_isLeadership)",
        ],
        ["Components/Pages/DrugRoutes/DrugRouteDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_route is null) > Policy @Policies.WriteAccess > if (!_route.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_route is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_route is null) > Policy @Policies.LeadershipWrite",
            "DossierExportButton | else von else von if (_load), if (_route is null)",
            "FollowButton | else von else von if (_load), if (_route is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_route is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_route is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_route is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_route is null)",
        ],
        ["Components/Pages/Factions/FactionDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_faction is null) > Policy @Policies.WriteAccess > if (!_faction.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_faction is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_faction is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_faction is null)",
            "FollowButton | else von else von if (_load), if (_faction is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_faction is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_faction is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_faction is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_faction is null)",
        ],
        ["Components/Pages/Factions/FactionsList.razor"] =
        [
            "Delete | Policy @Policies.Leadership",
            "ListExportButton | ",
            "SavedViewButton | ",
        ],
        ["Components/Pages/Financing/FinancingRequestDetail.razor"] =
        [
            "Close | else von else von if (_load), if (_request is null) > if (_mayDecide && _request.Status == FinancingStatus.Requested)",
            "Delete | else von else von if (_load), if (_request is null) > if (_mayDelete)",
            "Undo | else von else von if (_load), if (_request is null) > if (_mayActAsOwner && _request.Status == FinancingStatus.Requested)",
            "Undo | else von else von if (_load), if (_request is null) > if (_mayDecide && _request.Status == FinancingStatus.Approved)",
        ],
        ["Components/Pages/Food/FoodRequestDetail.razor"] =
        [
            "Close | else von else von if (_load), if (_request is null) > if (_mayDecide && _request.Status == FoodRequestStatus.Requested)",
            "Delete | else von else von if (_load), if (_request is null) > if (_mayDelete)",
            "Undo | else von else von if (_load), if (_request is null) > if (_mayActAsOwner && _request.Status == FoodRequestStatus.Requested)",
            "Undo | else von else von if (_load), if (_request is null) > if (_mayDecide && _request.Status == FoodRequestStatus.Approved)",
        ],
        ["Components/Pages/Graph/RelationGraph.razor"] =
        [
            "CenterFocusStrong | ",
            "Download | ",
            "Fullscreen | ",
            "MyLocation | if (_focus is not null)",
            "PanTool | ",
        ],
        ["Components/Pages/Groups/GroupDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_group is null) > Policy @Policies.WriteAccess > if (!_group.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_group is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_group is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_group is null)",
            "FollowButton | else von else von if (_load), if (_group is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_group is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_group is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_group is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_group is null)",
        ],
        ["Components/Pages/Notifications/NotificationInbox.razor"] =
        [
            "DoneAll | ",
            "SavedViewButton | ",
            "Tune | ",
        ],
        ["Components/Pages/Operations/OperationDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_operation is null) > Policy @Policies.WriteAccess > if (!_operation.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_operation is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_operation is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_operation is null)",
            "FollowButton | else von else von if (_load), if (_operation is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_operation is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_operation is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_operation is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_operation is null)",
        ],
        ["Components/Pages/Operations/OperationsList.razor"] =
        [
            "Delete | Policy @Policies.Leadership",
            "ListExportButton | ",
            "SavedViewButton | ",
        ],
        ["Components/Pages/Parties/PartyDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_party is null) > Policy @Policies.WriteAccess > if (!_party.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_party is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_party is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_party is null)",
            "FollowButton | else von else von if (_load), if (_party is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_party is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_party is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_party is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_party is null)",
        ],
        ["Components/Pages/People/PeopleList.razor"] =
        [
            "CallMerge | Policy @Policies.Leadership",
            "Delete | Policy @Policies.Leadership",
            "ListExportButton | ",
            "SavedViewButton | ",
        ],
        ["Components/Pages/People/PersonDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_person is null) > Policy @Policies.WriteAccess > if (!_person.IsArchived)",
            "ChannelShareButton | else von else von if (_load), if (_person is null) > if (!_isPartner) > if (_header is not null)",
            "Delete | else von else von if (_load), if (_person is null) > Policy @Policies.Leadership",
            "DossierExportButton | else von else von if (_load), if (_person is null)",
            "FollowButton | else von else von if (_load), if (_person is null) > if (!_isPartner)",
            "JobCreateButton | else von else von if (_load), if (_person is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_person is null) > Policy @Policies.WriteAccess",
            "Platzhalter | else von else von if (_load), if (_person is null) > if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
            "Print | else von else von if (_load), if (_person is null)",
        ],
        ["Components/Pages/Personnel/PersonnelFileDetail.razor"] =
        [
            "Badge | else von else von if (_load), if (_agent is null) > if (MayServiceId)",
            "FollowButton | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead)",
            "HideImage | else von else von if (_load), if (_agent is null) > if (MayAvatarRemove)",
            "JobCreateButton | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead)",
            "MoveDown | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead) > if (_mayHandOver)",
            "PersonOutline | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead) > else von if (_agent.Status == AgentStatus.Terminated && _mayPersonnelWrite), if (_mayTerminate) > if (_mayEndPartnerAccess)",
            "PersonRemove | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead) > else von if (_agent.Status == AgentStatus.Terminated && _mayPersonnelWrite), if (_mayTerminate)",
            "Print | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead)",
            "RestoreFromTrash | else von else von if (_load), if (_agent is null) > if (_mayPersonnelRead) > if (_agent.Status == AgentStatus.Terminated && _mayPersonnelWrite)",
        ],
        ["Components/Pages/Presentations/PresentationDetail.razor"] =
        [
            "Delete | else von else von if (_loading), if (_view is null) > if (_view.MayManage)",
            "Edit | else von else von if (_loading), if (_view is null) > if (_view.MayManage)",
            "Print | else von else von if (_loading), if (_view is null)",
        ],
        ["Components/Pages/Taskforces/TaskforceDetail.razor"] =
        [
            "Archive | else von else von if (_load), if (_taskforce is null) > Policy @Policies.WriteAccess > if (!_taskforce.IsArchived)",
            "Delete | else von else von if (_load), if (_taskforce is null) > Policy @Policies.Leadership",
            "FollowButton | else von else von if (_load), if (_taskforce is null) > if (!_isPartner)",
            "Gavel | else von else von if (_load), if (_taskforce is null) > Policy @Policies.Leadership",
            "JobCreateButton | else von else von if (_load), if (_taskforce is null) > if (!_isPartner)",
            "PartnerShareButton | else von else von if (_load), if (_taskforce is null) > Policy @Policies.WriteAccess",
            "Print | else von else von if (_load), if (_taskforce is null)",
        ],
        ["Components/Pages/Tickets/TicketsDetail.razor"] =
        [
            "Category | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
            "Delete | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
            "Flag | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
            "FolderSpecial | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
            "LowPriority | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
            "PersonSearch | else von else von if (_load), if (_ticket is null) > else von if (!_canWrite) > if (_canWrite)",
        ],
    };

    private static readonly Regex Tag = new(@"<(?<name>[A-Za-z][\w.]*)\b(?<attrs>(?:""[^""]*""|[^>""])*)>", RegexOptions.Compiled);
    private static readonly Regex Code = new(@"@?\belse\s+if\s*\(|@?\bif\s*\(|@?\belse\b|[{}]", RegexOptions.Compiled);

    /// <summary>Drop blocks of a file: tag start, content start and content end.</summary>
    private static IEnumerable<(int Start, int Inner, int End)> DropRegions(string razor)
    {
        foreach (var name in new[] { "Drops", "ActionDrops" })
        {
            // attributes allowed
            foreach (Match open in Regex.Matches(razor, $@"<{name}(?:\s(?:""[^""]*""|[^>""])*)?>"))
            {
                var end = razor.IndexOf($"</{name}>", open.Index, StringComparison.Ordinal);
                Assert.True(end > open.Index, $"<{name}> ohne Ende");
                yield return (open.Index, open.Index + open.Length, end);
            }
        }
    }

    /// <summary>Every drop of a file with all checks around it.</summary>
    private static List<string> DropGuards(string razor)
    {
        var result = new List<string>();
        foreach (var (start, inner, end) in DropRegions(razor))
        {
            var outer = Walk(razor[..start], drops: false).Open;
            result.AddRange(Walk(razor[inner..end], drops: true, outer).Actions);
        }
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    /// <summary>Drop tags outside every drop block; button components exempt.</summary>
    private static List<string> StrayDrops(string razor)
    {
        if (razor.Contains("public bool AsDrop", StringComparison.Ordinal))
        {
            return [];
        }
        var masked = razor.ToCharArray();
        foreach (var (start, _, end) in DropRegions(razor))
        {
            for (var i = start; i < end; i++)
            {
                masked[i] = ' ';
            }
        }
        return Regex.Matches(new string(masked), @"<ActionDrop\b|\bAsDrop=""true""").Select(m => m.Value).ToList();
    }

    private static string? ShortIcon(string attrs, string attribute)
    {
        var value = Regex.Match(attrs, $@"\b{attribute}=""(?<v>@\((?:[^()]|\([^()]*\))*\)|[^""]*)""");
        if (!value.Success)
        {
            return null;
        }
        // ternary: first icon
        var icon = Regex.Match(value.Groups["v"].Value, @"Icons\.Material\.\w+\.(?<icon>\w+)");
        return icon.Success ? icon.Groups["icon"].Value : value.Groups["v"].Value;
    }

    /// <summary>The key of an action tag, or null when the tag is no action.</summary>
    private static string? ActionKey(string name, string attrs, bool drops)
    {
        if (name == "MudSkeleton" || (drops && name == "ActionDrop" && attrs.Contains("Disabled=\"true\"", StringComparison.Ordinal)
            && attrs.Contains("Icons.Material.Filled.Send", StringComparison.Ordinal)))
        {
            return "Platzhalter";
        }
        if (MenuCapableButtons.Contains(name))
        {
            var asDrop = attrs.Contains("AsDrop=\"true\"", StringComparison.Ordinal);
            return drops == asDrop ? name : null;
        }
        if (drops)
        {
            return name == "ActionDrop" ? ShortIcon(attrs, "Icon") : null;
        }
        return name is "MudButton" ? ShortIcon(attrs, "StartIcon") : name is "MudIconButton" or "MudMenu" ? ShortIcon(attrs, "Icon") ?? ShortIcon(attrs, "StartIcon") : null;
    }

    private static string Condition(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
            if (depth == 0)
            {
                return Regex.Replace(text[(open + 1)..i], @"\s+", " ").Trim();
            }
        }
        return text[(open + 1)..];
    }

    /// <summary>Every action in a text with its checks, plus checks open at the end.</summary>
    private static (List<string> Actions, List<string> Open) Walk(string region, bool drops, IEnumerable<string>? outer = null)
    {
        region = Regex.Replace(region, @"@\*.*?\*@", m => new string(' ', m.Length), RegexOptions.Singleline);
        var masked = region.ToCharArray();
        var events = new List<(int At, string Kind, string Value)>();
        foreach (Match tag in Tag.Matches(region))
        {
            for (var i = tag.Index; i < tag.Index + tag.Length; i++)
            {
                masked[i] = ' ';
            }
            var name = tag.Groups["name"].Value;
            var attrs = tag.Groups["attrs"].Value;
            if (name == "AuthorizeView")
            {
                var policy = Policy.Match(tag.Value);
                events.Add((tag.Index, "auth", policy.Success ? policy.Groups[2].Value : "AuthorizeView"));
            }
            else if (name == "NotAuthorized" && !tag.Value.EndsWith("/>", StringComparison.Ordinal))
            {
                events.Add((tag.Index, "not", ""));
            }
            else if (ActionKey(name, attrs, drops) is { } key)
            {
                events.Add((tag.Index, "action", key));
            }
        }
        foreach (Match close in Regex.Matches(region, @"</AuthorizeView>|</NotAuthorized>"))
        {
            events.Add((close.Index, close.Value == "</AuthorizeView>" ? "unauth" : "endnot", ""));
        }
        var code = new string(masked);
        foreach (Match m in Code.Matches(code))
        {
            var word = m.Value.TrimStart('@');
            if (word.StartsWith("if", StringComparison.Ordinal) || word.StartsWith("else if", StringComparison.Ordinal)
                || Regex.IsMatch(word, @"^else\s+if"))
            {
                var cond = Condition(code, m.Index + m.Length - 1);
                events.Add((m.Index, word.StartsWith("if", StringComparison.Ordinal) ? "if" : "elseif", cond));
            }
            else
            {
                events.Add((m.Index, word, ""));
            }
        }

        var result = new List<string>();
        var stack = new List<string>(outer ?? []);
        string? pending = null;
        var lastClosed = "";
        foreach (var (_, kind, value) in events.OrderBy(e => e.At))
        {
            switch (kind)
            {
                case "auth":
                    stack.Add("Policy " + value);
                    break;
                case "unauth":
                    stack.RemoveAt(stack.FindLastIndex(s => s.StartsWith("Policy ", StringComparison.Ordinal)));
                    break;
                case "not":
                    var granted = stack.FindLastIndex(s => s.StartsWith("Policy ", StringComparison.Ordinal));
                    stack[granted] = "nicht " + stack[granted];
                    break;
                case "endnot":
                    var denied = stack.FindLastIndex(s => s.StartsWith("nicht Policy ", StringComparison.Ordinal));
                    stack[denied] = stack[denied]["nicht ".Length..];
                    break;
                case "if":
                    pending = $"if ({value})";
                    break;
                case "elseif":
                    pending = $"else von {lastClosed}, if ({value})";
                    break;
                case "else":
                    pending = $"else von {lastClosed}";
                    break;
                case "{":
                    stack.Add(pending ?? "{");
                    pending = null;
                    break;
                case "}":
                    lastClosed = stack[^1];
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case "action":
                    result.Add($"{value} | {string.Join(" > ", stack.Where(s => s != "{"))}");
                    break;
            }
        }
        result.Sort(StringComparer.Ordinal);
        return (result, stack.Where(x => x != "{").ToList());
    }

    [Fact]
    public void Drops_keep_their_AuthorizeView()
    {
        var offenders = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, text) in RazorFiles())
        {
            offenders.AddRange(StrayDrops(text).Select(t => $"{path}: {t} außerhalb von <Drops>/<ActionDrops>"));
            var regions = DropRegions(text).ToList();
            if (regions.Count == 0 || path == "Components/Common/Shared/PageHeader.razor")
            {
                continue;
            }
            seen.Add(path);
            if (!FormerGuards.TryGetValue(path, out var former))
            {
                offenders.Add($"{path}: Tropfen ohne Eintrag in {nameof(FormerGuards)}");
                continue;
            }
            var now = DropGuards(text).ToArray();
            if (!now.SequenceEqual(former.Order(StringComparer.Ordinal)))
            {
                offenders.Add($"{path}:{Environment.NewLine}  jetzt: {string.Join(Environment.NewLine + "         ", now)}{Environment.NewLine}  vorher: {string.Join(Environment.NewLine + "         ", former)}");
            }
            if (text.Contains("<HeaderMenu", StringComparison.Ordinal) || text.Contains("<MoreActions", StringComparison.Ordinal))
            {
                offenders.Add($"{path}: Tropfen und ⋮-Menü zugleich");
            }
        }
        offenders.AddRange(FormerGuards.Keys.Where(k => !seen.Contains(k)).Select(k => $"{k}: in {nameof(FormerGuards)}, aber ohne Tropfen"));

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Quick_create_keeps_the_list_gates()
    {
        const string quickPath = "Components/Common/Shared/QuickCreateButton.razor";
        var files = RazorFiles().ToDictionary(f => f.Path, f => f.Text, StringComparer.Ordinal);
        var quick = files[quickPath];
        var region = Assert.Single(DropRegions(quick));
        var outer = Walk(quick[..region.Start], drops: false).Open;
        Assert.Equal(["if (_show)"], outer);
        Assert.Matches(@"_show = user is not null && QuickCreateRules\.Shows\(Path\) && user\.IsInternalAgent\(\) && user\.MayWrite\(\);", quick);
        Assert.Equal(QuickCreateRules.Types.Count, Regex.Matches(quick, @"<ActionDrop\b").Count);

        foreach (var type in QuickCreateRules.Types)
        {
            var href = $"Href=\"/{type}/neu\"";
            var list = Assert.Single(files, f => Regex.IsMatch(f.Value, $"@page \"/{type}\"\\r?\\n"));
            var listAt = list.Value.IndexOf(href, StringComparison.Ordinal);
            Assert.True(listAt > 0, $"{list.Key}: kein Neu-Knopf");
            var label = Regex.Match(list.Value[listAt..], @">(?<t>[^<]+)</MudButton>").Groups["t"].Value.Trim();

            var at = quick.IndexOf(href, StringComparison.Ordinal);
            Assert.True(at > 0 && at == quick.LastIndexOf(href, StringComparison.Ordinal), $"{type}: Eintrag fehlt oder doppelt");
            Assert.Equal([.. outer, .. Walk(list.Value[..listAt], drops: false).Open], Walk(quick[..at], drops: false).Open);
            var tag = quick[quick.LastIndexOf("<ActionDrop", at, StringComparison.Ordinal)..at];
            Assert.Contains($"Label=\"{label}\"", tag);
        }

        // the shell offers quick capture instead, outside the page's boundary and behind the same right
        var layout = files["Components/Layout/MainLayout.razor"];
        var tools = layout.IndexOf("<ShellTools", StringComparison.Ordinal);
        var boundaryEnd = layout.IndexOf("</PageErrorBoundary>", StringComparison.Ordinal);
        Assert.True(boundaryEnd >= 0, "MainLayout: keine PageErrorBoundary um die Seite");
        Assert.True(tools > boundaryEnd, "Werkzeugleiste in der ErrorBoundary der Seite");
        Assert.DoesNotContain("<QuickCreateButton", layout, StringComparison.Ordinal);
        Assert.Matches(@"<AuthorizeView Policy=""@Policies\.WriteAccess""[^>]*>\s*<button [^>]*data-werk=""erfassen""",
            files["Components/Layout/Shell/ShellTools.razor"]);
    }

    [Fact]
    public void Guard_reader_sees_every_check()
    {
        const string wide = """
            <MudIconButton Icon="@Icons.Material.Filled.Print" Href="/x" OnClick="@(() => { Go(); })" />
            @if (!_isPartner)
            {
                <FollowButton EntityType="x" />
                @if (_header is not null)
                {
                    <ChannelShareButton EntityType="x" />
                }
                else if (_hasChannels)
                {
                    <MudSkeleton Width="48px" />
                }
            }
            <AuthorizeView Policy="@Policies.Leadership">
                @* a { brace *@
                <MudButton StartIcon="@Icons.Material.Filled.Delete">Löschen</MudButton>
            </AuthorizeView>
            """;

        Assert.Equal(
            [
                "ChannelShareButton | if (!_isPartner) > if (_header is not null)",
                "Delete | Policy @Policies.Leadership",
                "FollowButton | if (!_isPartner)",
                "Platzhalter | if (!_isPartner) > else von if (_header is not null), if (_hasChannels)",
                "Print | ",
            ],
            Walk(wide, drops: false).Actions);

        const string denied = """
            <AuthorizeView Policy="@Policies.Leadership">
                <Authorized>
                    <ActionDrop Icon="@Icons.Material.Filled.Delete" Label="Löschen" />
                </Authorized>
                <NotAuthorized>
                    <ActionDrop Icon="@Icons.Material.Filled.Info" Label="Hinweis" />
                </NotAuthorized>
            </AuthorizeView>
            """;
        Assert.Equal(["Delete | Policy @Policies.Leadership", "Info | nicht Policy @Policies.Leadership"], Walk(denied, drops: true).Actions);

        const string wrapped = """
            <MudStack Class="noose-kopf-umbruch">
                @if (_mayPrint)
                {
                    <ActionDrops>
                        <ActionDrop Icon="@Icons.Material.Filled.Print" Label="Drucken" />
                    </ActionDrops>
                }
            </MudStack>
            """;
        Assert.Equal(["Print | if (_mayPrint)"], DropGuards(wrapped));

        const string stray = """
            <ActionDrops>
                <ActionDrop Icon="@Icons.Material.Filled.Print" Label="Drucken" />
            </ActionDrops>
            <ActionDrop Icon="@Icons.Material.Filled.Delete" Label="Löschen" />
            <FollowButton AsDrop="true" />
            """;
        Assert.Equal(2, StrayDrops(stray).Count);
    }

    [Fact]
    public void No_hand_built_page_titles()
    {
        var offenders = RazorFiles()
            .Where(f => !OwnTitles.Keys.Any(k => k.EndsWith('/') ? f.Path.StartsWith(k, StringComparison.Ordinal) : f.Path == k))
            .Where(f => OwnH4.IsMatch(f.Text))
            .Select(f => $"{f.Path}: Titel mit Typo.h4 von Hand gebaut – PageHeader nutzen oder mit Grund in {nameof(OwnTitles)} eintragen")
            .ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }
}
