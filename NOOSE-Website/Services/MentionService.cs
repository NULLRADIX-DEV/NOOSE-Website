using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IMentionService" />
public class MentionService(IDbContextFactory<AppDbContext> dbFactory, ISearchService search,
    DbFanOutGate? gate = null) : IMentionService
{
    private readonly DbFanOutGate _gate = gate ?? DbFanOutGate.Unbounded;

    private const int CandidatesPerGroup = 5;

    /// <summary>Stands in for a target the viewer may not see; never the record's name.</summary>
    internal const string ClassifiedLabel = "Verschlusssache";

    /// <summary>Stands in for a target that is gone, trashed or outside the viewer's taskforces.</summary>
    internal const string MissingLabel = "(nicht verfügbar)";

    // releasable record types whose name a partner mention may reveal once released; all other types are hidden from partners
    private static readonly string[] PartnerReleasableMentionTypes =
    {
        nameof(Person), nameof(Faction), nameof(PersonGroup), nameof(Party), nameof(DrugRoute),
        nameof(Operation), nameof(Case), nameof(Taskforce), nameof(Document),
    };

    public async Task<IReadOnlyList<MentionSegment>> ResolveAsync(string? text, bool isLeadership, string? meId, CancellationToken cancellationToken = default, PartnerAgency? partnerAgency = null, bool investigations = true)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<MentionSegment>();
        }
        var tokens = MentionParser.Parse(text);
        if (tokens.Count == 0)
        {
            return new[] { new MentionSegment(false, text) };
        }

        var refs = tokens.Select(t => (t.Type, t.Id)).Distinct().ToList();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var map = await ResolveMapAsync(db, refs, isLeadership, meId, partnerAgency, investigations, cancellationToken);
        return Segment(text, tokens, map, isLeadership);
    }

    public async Task<IReadOnlyList<IReadOnlyList<MentionSegment>>> ResolveManyAsync(IReadOnlyList<string?> texts, bool isLeadership, string? meId, CancellationToken cancellationToken = default, PartnerAgency? partnerAgency = null, bool investigations = true)
    {
        // collect all tokens from all texts and resolve in one query
        var tokenPerText = texts.Select(MentionParser.Parse).ToList();
        var refs = tokenPerText.SelectMany(ts => ts).Select(t => (t.Type, t.Id)).Distinct().ToList();

        Dictionary<(string, string), RecordsReference.Resolution> map;
        if (refs.Count == 0)
        {
            map = new();
        }
        else
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            map = await ResolveMapAsync(db, refs, isLeadership, meId, partnerAgency, investigations, cancellationToken);
        }

        var result = new List<IReadOnlyList<MentionSegment>>(texts.Count);
        for (var i = 0; i < texts.Count; i++)
        {
            result.Add(Segment(texts[i] ?? string.Empty, tokenPerText[i], map, isLeadership));
        }
        return result;
    }

    public async Task<string> ResolveHtmlAsync(string? html, bool isLeadership, string? meId, CancellationToken cancellationToken = default, PartnerAgency? partnerAgency = null, bool plain = false, bool investigations = true)
    {
        var refs = MentionHtml.Refs(html);
        if (refs.Count == 0)
        {
            return html ?? string.Empty;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var map = await ResolveMapAsync(db, refs, isLeadership, meId, partnerAgency, investigations, cancellationToken);
        return MentionHtml.Rewrite(html, map, isLeadership, plain);
    }

    public async Task<IReadOnlyDictionary<string, string>> HtmlLabelsAsync(string? html, bool isLeadership, string? meId, CancellationToken cancellationToken = default, PartnerAgency? partnerAgency = null, bool investigations = true)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var refs = MentionHtml.Refs(html);
        if (refs.Count == 0)
        {
            return labels;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var map = await ResolveMapAsync(db, refs, isLeadership, meId, partnerAgency, investigations, cancellationToken);
        foreach (var (type, id) in refs)
        {
            // every ref gets a chip: an unlabelled token would sit in the editor as loose text the writer can break
            labels[$"{type}:{id}"] = map.TryGetValue((type, id), out var a)
                ? (a.Classified && !isLeadership ? ClassifiedLabel : a.Display)
                : MissingLabel;
        }
        return labels;
    }

    /// <summary>The one resolution behind every entry point: records, then the partner filter, then investigations.</summary>
    /// <remarks>Investigation references come last on purpose: the partner filter drops every type it does not know,
    /// and investigations decide their own audience through participation, read from the account row.</remarks>
    private static async Task<Dictionary<(string, string), RecordsReference.Resolution>> ResolveMapAsync(
        AppDbContext db, IReadOnlyCollection<(string Type, string Id)> refs, bool isLeadership, string? meId,
        PartnerAgency? partnerAgency, bool investigations, CancellationToken cancellationToken)
    {
        // foreign taskforces stay unresolved -> shown as unavailable chip
        var map = await RecordsReference.ResolveAsync(db, refs, cancellationToken, mayAllTaskforces: isLeadership, meId: meId);
        if (partnerAgency is { } agency)
        {
            await ApplyPartnerScopeAsync(db, map, agency, meId, cancellationToken);
        }
        if (investigations && refs.Any(r => InvestigationReferences.IsType(r.Type)))
        {
            var scope = new ViewerScope(isLeadership, isLeadership, meId, partnerAgency);
            foreach (var (key, value) in await InvestigationReferences.ResolveAsync(db, refs, scope, cancellationToken))
            {
                map[key] = value;
            }
        }
        return map;
    }

    /// <summary>Drops resolved mentions a partner may not see (unreleased, classified, or a non-releasable type) so they render as a neutral unavailable chip — no name, Aktenzeichen or link.</summary>
    private static async Task ApplyPartnerScopeAsync(
        AppDbContext db, Dictionary<(string, string), RecordsReference.Resolution> map,
        PartnerAgency agency, string? meId, CancellationToken cancellationToken)
    {
        if (map.Count == 0)
        {
            return;
        }
        var keep = new HashSet<(string, string)>();
        foreach (var type in PartnerReleasableMentionTypes)
        {
            // classified targets are never partner-visible, so don't even consider them
            var ids = map.Where(kv => kv.Key.Item1 == type && !kv.Value.Classified)
                .Select(kv => kv.Key.Item2).Distinct().ToList();
            if (ids.Count == 0)
            {
                continue;
            }
            foreach (var id in await PartnerVisibility.ReleasedParentIdsAsync(db, type, ids, agency, meId, cancellationToken))
            {
                keep.Add((type, id));
            }
            // a partner also sees a document they authored themselves, even without a share
            if (type == nameof(Document) && meId is not null)
            {
                foreach (var id in await db.Documents.Where(d => ids.Contains(d.Id) && d.CreatedById == meId)
                    .Select(d => d.Id).ToListAsync(cancellationToken))
                {
                    keep.Add((type, id));
                }
            }
        }
        foreach (var key in map.Keys.Where(k => !keep.Contains(k)).ToList())
        {
            map.Remove(key);
        }
    }

    /// <summary>The one place that decides how a resolved, classified or missing target reads; shared with <see cref="MentionHtml"/>.</summary>
    internal static List<MentionSegment> Segment(string text, IReadOnlyList<MentionToken> tokens,
        Dictionary<(string, string), RecordsReference.Resolution> map, bool isLeadership)
    {
        if (tokens.Count == 0)
        {
            return new() { new MentionSegment(false, text) };
        }
        var segments = new List<MentionSegment>();
        var pos = 0;
        foreach (var tok in tokens)
        {
            if (tok.Start > pos)
            {
                segments.Add(new MentionSegment(false, text.Substring(pos, tok.Start - pos)));
            }
            if (map.TryGetValue((tok.Type, tok.Id), out var a))
            {
                // classified the viewer can't see -> neutral chip without name/link
                segments.Add(a.Classified && !isLeadership
                    ? new MentionSegment(true, ClassifiedLabel, tok.Type, null, Hidden: true)
                    : new MentionSegment(true, a.Display, tok.Type, a.Href, false));
            }
            else
            {
                // target deleted/unknown; an investigation type alone would already say an item of one is meant
                segments.Add(new MentionSegment(true, MissingLabel,
                    InvestigationReferences.IsType(tok.Type) ? null : tok.Type, null, false));
            }
            pos = tok.Start + tok.Length;
        }
        if (pos < text.Length)
        {
            segments.Add(new MentionSegment(false, text.Substring(pos)));
        }
        return segments;
    }

    public async Task<List<MentionHit>> CandidatesAsync(string? text, ClaimsPrincipal actor, MentionSource source = MentionSource.Default,
        string? contextInvestigationId = null, CancellationToken cancellationToken = default)
    {
        var s = text?.Trim();
        if (string.IsNullOrEmpty(s))
        {
            return new();
        }

        var investigations = source != MentionSource.Assistant;
        // a partner gets files and entries only, whatever the caller says: the other groups are not partner-scoped
        if (actor.IsPartner())
        {
            if (!investigations)
            {
                return new();
            }
            await using var partnerDb = await dbFactory.CreateDbContextAsync(cancellationToken);
            return await InvestigationReferences.CandidatesAsync(partnerDb, s, ViewerScope.From(actor), contextInvestigationId, cancellationToken);
        }

        var scope = ViewerScope.From(actor);
        var investigationTask = investigations
            ? _gate.RunAsync(() => InvestigationHitsAsync(s, scope, contextInvestigationId, cancellationToken), cancellationToken)
            : Task.FromResult(new List<MentionHit>());
        // search gates itself
        var recordTask = RecordHitsAsync(s, actor, cancellationToken);
        var agentTask = source != MentionSource.InvestigationField
            ? _gate.RunAsync(() => AgentHitsAsync(s, RealNameScope.For(actor), cancellationToken), cancellationToken)
            : Task.FromResult(new List<MentionHit>());
        var sourceTask = _gate.RunAsync(
            () => SourceHitsAsync(s, actor.MayClassifiedRead(), actor.GetAgentId(), cancellationToken), cancellationToken);
        await Task.WhenAll(investigationTask, recordTask, agentTask, sourceTask);

        var investigationHits = investigationTask.Result;
        var hit = new List<MentionHit>();
        // inside a file its own references matter most
        if (source == MentionSource.InvestigationField)
        {
            hit.AddRange(investigationHits);
        }
        hit.AddRange(recordTask.Result);
        hit.AddRange(agentTask.Result);
        hit.AddRange(sourceTask.Result);
        if (source != MentionSource.InvestigationField)
        {
            hit.AddRange(investigationHits);
        }
        return hit;
    }

    private async Task<List<MentionHit>> InvestigationHitsAsync(string s, ViewerScope scope, string? contextInvestigationId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await InvestigationReferences.CandidatesAsync(db, s, scope, contextInvestigationId, cancellationToken);
    }

    private async Task<List<MentionHit>> RecordHitsAsync(string s, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        // records via quick search, classification- and taskforce-membership-filtered
        var records = await search.QuickSearchAsync(s, actor, 8, cancellationToken);
        return records
            // not everything the palette offers can carry a mention: the token is @{Typ:GUID}, and an offer the
            // parser cannot match again would be stored raw in the comment and rendered literally. ReferenceTypes
            // names the types that resolve to a reference at all - necessary, but not sufficient: the demo
            // agent's row id is "demo-agent", which is in a reference type and still not a GUID. The second test is
            // the parser's own acceptance condition, so it can only drop offers that were already broken.
            .Where(a => LinkService.ReferenceTypes.Contains(a.Category, StringComparer.Ordinal)
                && Guid.TryParse(a.TargetId, out _))
            .Select(a => new MentionHit(a.Category, a.TargetId, a.Name, a.CaseNumber))
            .ToList();
    }

    private async Task<List<MentionHit>> AgentHitsAsync(string s, RealNameScope realNames, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // real name gated by RealNameScope, kept separate from the classified-read flag.
        // Deliberately NOT AgentSelection.OnlySelectable: partners stay mentionable here.
        var mayRealName = realNames.Regular;
        var agents = (await db.Users
            .Where(u => u.Status == AgentStatus.Active && !u.IsTeamLead
                && (u.Codename.Contains(s) || (mayRealName && u.RealName != null && u.RealName.Contains(s))))
            .OrderBy(u => u.Codename).Take(CandidatesPerGroup * 2)
            .Select(u => new { u.Id, u.Codename, u.RealName, u.Rank, u.Division, u.IsTRU, u.PartnerAgency })
            .ToListAsync(cancellationToken))
            .Select(u => new
            {
                u.Id, u.Codename,
                RealName = realNames.Of(u.Id, u.RealName, u.Rank, u.Division, u.IsTRU, u.PartnerAgency is not null),
            })
            // a hidden real name must not match either, or the hit would confirm it
            .Where(u => u.Codename.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (u.RealName?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(CandidatesPerGroup)
            .ToList();
        return agents.Select(a => new MentionHit(nameof(Agent), a.Id,
            string.IsNullOrWhiteSpace(a.Codename) ? "(unbenannter Agent)" : a.Codename,
            a.RealName)).ToList();
    }

    private async Task<List<MentionHit>> SourceHitsAsync(string s, bool mayClassifiedRead, string? meId, CancellationToken cancellationToken)
    {
        var hit = new List<MentionHit>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // sources by title; visibility derived from the parent record
        var sourcesRaw = await db.Sources.Where(q => q.Title.Contains(s))
            .OrderByDescending(q => q.ModifiedAt ?? q.CreatedAt).Take(20)
            .Select(q => new { q.Id, q.Title, q.EntityType, q.EntityId }).ToListAsync(cancellationToken);
        if (sourcesRaw.Count > 0)
        {
            var parentsRefs = sourcesRaw.Select(q => (q.EntityType, q.EntityId)).Distinct().ToList();
            // taskforce parents must respect membership, not just classification
            var parentsMap = await RecordsReference.ResolveAsync(db, parentsRefs, cancellationToken,
                mayAllTaskforces: mayClassifiedRead, meId: meId);
            var count = 0;
            foreach (var q in sourcesRaw)
            {
                if (!parentsMap.TryGetValue((q.EntityType, q.EntityId), out var e) || (e.Classified && !mayClassifiedRead))
                {
                    continue; // parent missing/trashed or classified without access
                }
                hit.Add(new MentionHit(nameof(Source), q.Id, string.IsNullOrWhiteSpace(q.Title) ? "Quelle" : q.Title, e.Display));
                if (++count >= CandidatesPerGroup)
                {
                    break;
                }
            }
        }
        return hit;
    }
}
