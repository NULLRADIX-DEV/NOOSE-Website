using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services;

/// <summary>Who may read the text of a logged request later on: the same answer as the chat gives.</summary>
/// <remarks>For own rows below the Board. Foreign text is closed before it comes here.</remarks>
internal static class RequestLogText
{
    /// <summary>Marks a row whose reference list covers everything the answer could draw on.</summary>
    private const string CompleteKind = "vollstaendig";

    /// <summary>The references for the log, with the records FIBI only read about.</summary>
    public static IReadOnlyList<LlmContextRef> WithEvidence(IReadOnlyList<LlmContextRef> refs, NooseiSources? evidence)
    {
        if (evidence is null)
        {
            return refs;
        }
        var known = refs.Where(r => r.Id is not null).Select(r => (r.Kind, r.Id!)).ToHashSet();
        var all = new List<LlmContextRef>(refs);
        all.AddRange(evidence.Records().Distinct().Where(r => !known.Contains(r)).Select(r => new LlmContextRef(r.Type, r.Id, null, Noted: true)));
        if (evidence.Covers)
        {
            all.Add(new LlmContextRef(CompleteKind, null, null, Noted: true));
        }
        return all;
    }

    /// <summary>The stored reference list; a broken one holds nothing.</summary>
    public static IReadOnlyList<LlmContextRef> Refs(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<List<LlmContextRef>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static NooseiSources Sources(string? json)
    {
        var refs = Refs(json);
        return new NooseiSources([], refs.Where(r => r.Id is { Length: > 0 }).Select(r => new RecordRef(r.Kind, r.Id!)).ToList(),
            refs.Any(r => r.Kind == CompleteKind));
    }

    /// <summary>True if the answer rests on a record this reader may no longer open.</summary>
    public static async Task<bool> ClosedAsync(AppDbContext db, ViewerScope scope, LlmFeature feature, string? answer,
        string? contextRefsJson, CancellationToken cancellationToken = default)
    {
        // the law chat never read a record
        if (feature == LlmFeature.LegalChat)
        {
            return false;
        }
        var sources = Sources(contextRefsJson);
        return (await StoredAnswerGate.LoadAsync(db, scope, [sources], cancellationToken)).Closed(sources, [answer]);
    }

    /// <summary>True if the logged prompt is the asker's own words; a brief is logged under the name of its record.</summary>
    public static bool OwnWords(LlmFeature feature) => feature != LlmFeature.Brief;

    /// <summary>Most hits one search weighs; the answers behind them are loaded in full.</summary>
    internal const int MaxMatches = 300;

    /// <summary>Ids of the newest rows whose readable text contains this one, <see cref="MaxMatches"/> at most.</summary>
    /// <remarks>A closed answer does not count: the hit would confirm the word just as well as the text.</remarks>
    public static async Task<List<string>> MatchesAsync(AppDbContext db, IQueryable<LlmRequestLog> ownRows, string text,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var rows = await ownRows
            .Where(x => (x.Prompt != null && x.Prompt.Contains(text)) || (x.Answer != null && x.Answer.Contains(text)))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Take(MaxMatches)
            .Select(x => new { x.Id, x.Feature, InPrompt = x.Prompt != null && x.Prompt.Contains(text), x.Answer, x.ContextRefsJson })
            .ToListAsync(cancellationToken);
        var gated = rows.Where(r => r.Feature != LlmFeature.LegalChat).Select(r => (Row: r, Sources: Sources(r.ContextRefsJson))).ToList();
        var gate = await StoredAnswerGate.LoadAsync(db, scope, gated.Select(g => g.Sources).ToList(), cancellationToken);
        var unreadable = gated.Where(g => !(g.Row.InPrompt && OwnWords(g.Row.Feature)) && gate.Closed(g.Sources, [g.Row.Answer]))
            .Select(g => g.Row.Id).ToHashSet(StringComparer.Ordinal);
        return rows.Select(r => r.Id).Where(id => !unreadable.Contains(id)).ToList();
    }
}
