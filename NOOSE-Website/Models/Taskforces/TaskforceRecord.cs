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

    /// <summary>The line under the name: what the head always said about the record.</summary>
    public static string Alias(Taskforce record)
    {
        var parts = new List<string> { "Taskforce", record.CaseNumber };
        var agencies = Agencies(record);
        if (record.Scope == TaskforceScope.CrossAgency)
        {
            var scope = TaskforceScopeDisplay.Name(record.Scope);
            parts.Add(agencies.Length == 0 ? scope : $"{scope} mit {agencies}");
        }
        if (record.IsClassified)
        {
            parts.Add("Verschlusssache");
        }
        return string.Join(", ", parts);
    }

    /// <summary>The three key figures; a partner gets no lead.</summary>
    public static IReadOnlyList<FactView> Facts(Taskforce record, IReadOnlyList<(NamedAgent Agent, TaskforceRole Role)> leads,
        bool partner)
        => FactSelection.Take(
        [
            new FactView("Status", TaskforceStatusDisplay.Name(record.Status)),
            partner ? null : FactView.Of("Leitung", leads.Select(l => l.Agent).ToList()),
            new FactView("Eröffnet", RecordEntries.Date(record.CreatedAt)),
        ]);

    /// <summary>Everything else about the record, for the section "stammdaten"; a partner gets no lead and no agent count.</summary>
    public static IReadOnlyList<FactView> DetailFacts(Taskforce record, IReadOnlyList<(NamedAgent Agent, TaskforceRole Role)> leads,
        int? agents, OrgFreshness? freshness, bool partner, DateTime nowUtc)
        => FactSelection.Take(Details(record, leads, agents, freshness, partner, nowUtc));

    private static IEnumerable<FactView?> Details(Taskforce record, IReadOnlyList<(NamedAgent Agent, TaskforceRole Role)> leads,
        int? agents, OrgFreshness? freshness, bool partner, DateTime nowUtc)
    {
        yield return new FactView("Geltungsbereich", TaskforceScopeDisplay.Name(record.Scope));
        yield return new FactView("Status", TaskforceStatusDisplay.Name(record.Status));
        if (!partner)
        {
            yield return new FactView("Leitung", string.Join(", ", leads.Select(l => LeadName(l.Agent.Name ?? "?", l.Role)))) { Agents = leads.Select(l => l.Agent).ToList() };
        }
        yield return new FactView("Partnerbehörden", Agencies(record));
        yield return new FactView("Freigabe", record.IsClassified ? "Verschlusssache" : partner ? null : "Offen");
        if (!partner)
        {
            yield return new FactView("Agenten", agents is { } count ? $"{count}" : null);
        }
        if (freshness is { } fresh)
        {
            yield return new FactView("Stand", RecencyLevelDisplay.Name(fresh.Level), Urgent: fresh.Level == RecencyLevel.Stale);
        }
        var changed = record.ModifiedAt ?? record.CreatedAt;
        yield return new FactView("Zuletzt geändert", changed.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
    }

    /// <summary>A stale file as a line under "Jetzt wichtig"; null otherwise.</summary>
    public static UrgentView? StaleLine(OrgFreshness? freshness, DateTime nowUtc)
        => freshness is { Level: RecencyLevel.Stale } stale
            ? new UrgentView("Die Akte ist veraltet", $"Zuletzt geändert {ListWording.Since(stale.Reference, nowUtc)}", null, false)
            : null;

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
