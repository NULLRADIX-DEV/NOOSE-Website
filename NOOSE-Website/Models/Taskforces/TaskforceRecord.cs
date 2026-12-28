using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Taskforces;

/// <summary>What a taskforce page has loaded beside the record itself.</summary>
public sealed class TaskforceRecordData : FileRecordData
{
    /// <summary>Assigned agents; never asked for a partner.</summary>
    public IReadOnlyList<OrgAgent>? Agents { get; set; }

    /// <summary>Investigations of the taskforce the viewer takes part in.</summary>
    public IReadOnlyList<InvestigationListItem>? Cases { get; set; }
}

/// <summary>Facts, sentence, entries and urgency of a taskforce record; only from what was returned to the viewer.</summary>
public static class TaskforceRecord
{
    /// <summary>One lead with the role, as the head names it.</summary>
    public static string LeadName(string codename, TaskforceRole role) => $"{codename} ({TaskforceRoleDisplay.Name(role)})";

    public static string Sentence(TaskforceStatus status) => status switch
    {
        TaskforceStatus.Requested => "Die Taskforce wartet auf die Genehmigung.",
        TaskforceStatus.Approved => "Die Taskforce ist genehmigt und arbeitet.",
        TaskforceStatus.Rejected => "Die Taskforce wurde abgelehnt.",
        _ => "Die Taskforce ist aufgelöst.",
    };

    public static string Agencies(Taskforce record)
        => string.Join(", ", record.PartnerAgencies.Select(p => PartnerAgencyDisplay.Name(p.Agency)).Order(StringComparer.Ordinal));

    /// <summary>The head facts; a partner gets no lead and no agent count.</summary>
    public static IReadOnlyList<FactView> Facts(Taskforce record, IReadOnlyList<string> leads, int? agents, OrgFreshness? freshness,
        bool partner, DateTime nowUtc)
        => FactSelection.Take(Candidates(record, leads, agents, freshness, partner, nowUtc));

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(Taskforce record, IReadOnlyList<string> leads, int? agents,
        OrgFreshness? freshness, bool partner, DateTime nowUtc)
    {
        yield return new FactView("Status", TaskforceStatusDisplay.Name(record.Status));
        yield return new FactView("Geltungsbereich", TaskforceScopeDisplay.Name(record.Scope));
        if (!partner)
        {
            yield return new FactView("Leitung", leads.Count == 0 ? null : string.Join(", ", leads));
        }
        yield return new FactView("Partnerbehörden", Agencies(record));
        yield return new FactView("Freigabe", record.IsClassified ? "Verschlusssache" : partner ? null : "Offen");
        if (!partner)
        {
            yield return new FactView("Agenten", agents is { } count ? $"{count}" : null);
        }
        yield return new FactView("Eröffnet", RecordEntries.Date(record.CreatedAt));
        if (freshness is { } fresh)
        {
            var value = fresh.Level == RecencyLevel.Fresh
                ? RecencyLevelDisplay.Name(fresh.Level)
                : $"{RecencyLevelDisplay.Name(fresh.Level)}, {ListWording.Since(fresh.Reference, nowUtc)}";
            yield return new FactView("Stand", value, Urgent: fresh.Level == RecencyLevel.Stale);
            yield return new FactView("Geändert", ListWording.Day(fresh.Reference, nowUtc));
        }
    }

    /// <summary>The unread messages as a line under "Jetzt wichtig"; null without any.</summary>
    public static UrgentView? UnreadLine(string id, int unread)
        => unread <= 0
            ? null
            : new UrgentView(TaskforceListRules.UnreadWords(unread), "Im Chat seit deinem letzten Besuch",
                $"{TaskforceSections.ListAddress}/{Uri.EscapeDataString(id)}?tab={TaskforceSections.Chat}", false);

    /// <summary>The short values and long texts, as the section "stammdaten" shows them.</summary>
    public static List<EntryView> MasterEntries(Taskforce record, TaskforceBody? body)
    {
        var entries = new List<EntryView>
        {
            new("Name", More: record.Name),
            new("Geltungsbereich", More: TaskforceScopeDisplay.Name(record.Scope)),
            new("Status", More: TaskforceStatusDisplay.Name(record.Status)),
        };
        if (RecordEntries.Plain(body?.Purpose) is { } purpose)
        {
            entries.Add(new EntryView("Sinn / Zweck", More: purpose));
        }
        if (RecordEntries.Plain(body?.Remarks) is { } remarks)
        {
            entries.Add(new EntryView("Bemerkungen", More: remarks));
        }
        return entries;
    }

    /// <summary>The investigations as the investigation list names them.</summary>
    public static List<EntryView> Investigations(IReadOnlyList<InvestigationListItem> rows, int take = int.MaxValue)
        => rows.Take(take)
            .Select(r => new EntryView(r.Title, InvestigationDisplay.Name(r.Status),
                string.Join(", ", new[]
                {
                    r.CaseNumber,
                    string.IsNullOrWhiteSpace(r.SidCaseNumber) ? null : $"Az. SID {r.SidCaseNumber}",
                    r.Prosecutors.Count == 0 ? null : $"Staatsanwalt {string.Join(", ", r.Prosecutors)}",
                }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: InvestigationSections.Address(r.Id),
                Scene: Scenes.Scenes.Figure(r.Status == InvestigationStatus.Closed ? "haken" : InvestigationRecord.Figure(r.Kind))))
            .ToList();

    public static Scene Picture => Scenes.Scenes.Figure("gruppe");
}
