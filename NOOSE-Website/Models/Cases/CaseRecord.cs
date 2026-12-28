using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Cases;

/// <summary>What a case page has loaded beside the record itself.</summary>
public sealed class CaseRecordData : FileRecordData
{
    public IReadOnlyList<OrgAgent>? Agents { get; set; }

    /// <summary>Codenames of the case leads.</summary>
    public IReadOnlyList<string>? Leads { get; set; }
}

/// <summary>What facts, pictures and the search of a case may be made of: only what the viewer's sections show.</summary>
public sealed class CasePicture
{
    private CasePicture()
    {
    }

    public string Title { get; private init; } = string.Empty;
    public string? Type { get; private init; }
    public CaseStatus Status { get; private init; }
    public Classification Classification { get; private init; }

    /// <summary>Set with the section "stammdaten", like the texts below.</summary>
    public bool Master { get; private init; }

    public string? Description { get; private init; }
    public string? State { get; private init; }
    public string? ClosingNote { get; private init; }

    /// <summary>Linked records, with the section "inhalt"; null without it or while loading.</summary>
    public IReadOnlyList<LinkDisplay>? Content { get; private init; }

    /// <summary>The web of the linked records, else the drawing of a case.</summary>
    public Scene Image => Content is { Count: > 0 } content
        ? FileRecordEntries.Web(content, -1)
        : Scenes.Scenes.Figure(Status == CaseStatus.Completed ? "haken" : "klammer");

    /// <summary>The one sentence under the name: the current state, else the description.</summary>
    public string? Sentence => ListWording.Summary(State) ?? ListWording.Summary(Description);

    public static CasePicture For(Case record, CaseBody? body, IReadOnlyList<SectionLink> links, CaseRecordData data)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(CaseSections.Master);
        return new CasePicture
        {
            Title = record.Title,
            Type = record.Type,
            Status = record.Status,
            Classification = record.Classification,
            Master = master,
            Description = master ? body?.Description : null,
            State = master ? body?.Summary : null,
            ClosingNote = master ? body?.ClosingNote : null,
            Content = Shows(CaseSections.Content) && data.Links is { } all ? FileRecordEntries.Ordered(all) : null,
        };
    }

    /// <summary>The short values as the viewer reads them.</summary>
    public List<EntryView> MasterEntries()
    {
        var entries = new List<EntryView>();
        if (!Master)
        {
            return entries;
        }
        Add("Titel", Title);
        Add("Typ", Type);
        Add("Status", CaseStatusDisplay.Name(Status));
        Add("Sachverhalt", RecordEntries.Plain(Description));
        Add("Aktueller Stand", RecordEntries.Plain(State));
        Add("Abschlussvermerk", RecordEntries.Plain(ClosingNote));
        return entries;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                entries.Add(new EntryView(name, More: value));
            }
        }
    }
}

/// <summary>The head facts of a case.</summary>
public static class CaseFacts
{
    public static IReadOnlyList<FactView> For(Case record, CasePicture picture, CaseRecordData data, OrgFreshness? freshness,
        bool partner, DateTime nowUtc)
        => FactSelection.Take(Candidates(record, picture, data, freshness, partner, nowUtc));

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(Case record, CasePicture picture, CaseRecordData data,
        OrgFreshness? freshness, bool partner, DateTime nowUtc)
    {
        yield return new FactView("Status", CaseStatusDisplay.Name(picture.Status));
        if (picture.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(picture.Classification));
        }
        yield return new FactView("Typ", picture.Type);
        // partners never learn who leads or how much is in it
        if (!partner)
        {
            yield return new FactView("Fallführer", data.Leads is { Count: > 0 } leads ? string.Join(", ", leads) : null);
            yield return new FactView("Akten", picture.Content is { } content ? $"{content.Count}" : null);
        }
        yield return new FactView("Eröffnet", RecordEntries.Date(record.CreatedAt));
        yield return new FactView("Abgeschlossen", record.CompletedAt is { } done ? RecordEntries.Date(done) : null);
        if (freshness is { } fresh)
        {
            var value = fresh.Level == RecencyLevel.Fresh
                ? RecencyLevelDisplay.Name(fresh.Level)
                : $"{RecencyLevelDisplay.Name(fresh.Level)}, {ListWording.Since(fresh.Reference, nowUtc)}";
            yield return new FactView("Stand", value, Urgent: fresh.Level == RecencyLevel.Stale);
        }
        yield return OrgFacts.Secrecy(record.SecrecyLevel, partner);
    }
}
