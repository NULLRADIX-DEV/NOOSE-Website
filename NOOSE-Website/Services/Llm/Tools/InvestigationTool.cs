using System.Text;
using System.Text.Json;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services.Llm.Tools;

/// <summary>The investigations the asking agent may open; the service checks who takes part.</summary>
public sealed class InvestigationTool(IInvestigationService investigations) : INooseiTool
{
    private const int PageSize = NooseiLimits.MaxContentResultChars - 200;

    private static readonly IReadOnlyList<string> Sections =
    [
        InvestigationTabs.Overview, InvestigationTabs.Charges, InvestigationTabs.Narrative, InvestigationTabs.People, InvestigationTabs.Evidence,
        InvestigationTabs.Interrogations, InvestigationTabs.Tasks, InvestigationTabs.Notes, InvestigationTabs.Participants,
    ];

    private static readonly string SectionsJson = JsonSerializer.Serialize(Sections);

    public string Name => "meine_ermittlungen";

    public string Description =>
        "Listet die Ermittlungen und Infiltrationen, die der fragende Agent sehen darf, mit Aktenzeichen, Titel und Status. "
        + "Mit „id\" liest es eine davon: Tatvorwurf, Tathergang, Personen, Beweismittel, Vernehmungen, Aufgaben und Notizen. "
        + "Nutze es für Fragen wie „welche Ermittlungen habe ich?\" oder „welche Beweise haben wir in der Ermittlung X?\".";

    public JsonElement ParameterSchema { get; } = NooseiLimits.Schema($$"""
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "id": { "type": "string", "description": "Id aus der Liste; ohne sie kommt die Liste." },
            "bereich": { "type": "string", "enum": {{SectionsJson}},
                         "description": "Nur dieser Abschnitt der Ermittlung; weglassen für alle." },
            "seite": { "type": "integer", "minimum": 1, "maximum": 40, "description": "Weiterblättern in einer langen Akte." },
            "max": { "type": "integer", "minimum": 1, "maximum": 40, "description": "Höchstzahl in der Liste." }
          }
        }
        """);

    public Task<NooseiToolResult> InvokeAsync(JsonElement arguments, NooseiToolContext context, CancellationToken cancellationToken = default)
        => NooseiLimits.Text(arguments, "id") is { } id
            ? ReadAsync(id, arguments, context, cancellationToken)
            : ListAsync(arguments, context, cancellationToken);

    private async Task<NooseiToolResult> ListAsync(JsonElement arguments, NooseiToolContext context, CancellationToken cancellationToken)
    {
        var max = NooseiLimits.Count(arguments, "max", 25);
        var list = await investigations.GetListAsync(context.Actor, cancellationToken: cancellationToken);
        if (list.Count == 0)
        {
            return NooseiToolResult.Empty("Ermittlungen");
        }

        var sb = new StringBuilder();
        sb.Append("Ermittlungen (").Append(Math.Min(max, list.Count)).Append(" von ").Append(list.Count).AppendLine("):");
        foreach (var item in list.Take(max))
        {
            NamedRecords.Note(nameof(Investigation), item.Id);
            sb.Append("• ").Append(InvestigationDisplay.Name(item.Kind))
                .Append(" | ").Append(item.CaseNumber)
                .Append(" | ").Append(item.Title)
                .Append(" | ").Append(InvestigationDisplay.Name(item.Status))
                .Append(" | eröffnet am ").Append(InvestigationEntries.Moment(item.OpenedAt))
                .Append(" | id=").AppendLine(item.Id);
        }
        return new NooseiToolResult(NooseiLimits.Clip(sb.ToString()));
    }

    private async Task<NooseiToolResult> ReadAsync(string id, JsonElement arguments, NooseiToolContext context, CancellationToken cancellationToken)
    {
        var section = NooseiLimits.Text(arguments, "bereich");
        if (section is not null && !Sections.Contains(section))
        {
            return new NooseiToolResult($"Diesen Bereich gibt es nicht. Möglich sind: {string.Join(", ", Sections)}.", null, true);
        }
        // tab rights included
        if (await investigations.GetAsync(id, context.Actor, cancellationToken) is not { } detail)
        {
            return NooseiToolResult.NotFound();
        }

        NamedRecords.Note(nameof(Investigation), detail.Id);
        var text = Render(detail, section);
        var pages = (text.Length + PageSize - 1) / PageSize;
        var page = Math.Min(NooseiLimits.Count(arguments, "seite", 1), pages);
        var start = (page - 1) * PageSize;
        var part = text.Substring(start, Math.Min(PageSize, text.Length - start));
        if (pages > 1)
        {
            part += page < pages ? $"\n[Seite {page} von {pages}, weiter mit seite={page + 1}]" : $"\n[Seite {page} von {pages}]";
        }
        return new NooseiToolResult(part, [new LlmContextRef(nameof(Investigation), detail.Id, $"{detail.CaseNumber} {detail.Title}")]);
    }

    private static string Render(InvestigationDetail d, string? only)
    {
        var sb = new StringBuilder();
        sb.Append(InvestigationDisplay.Name(d.Kind)).Append(' ').Append(d.CaseNumber).Append(": ").AppendLine(d.Title);
        sb.Append("Status: ").AppendLine(InvestigationDisplay.Name(d.Status));
        foreach (var slug in Sections.Where(s => only is null || s == only))
        {
            var lines = d.Access.CanRead(slug) ? Lines(d, slug).ToList() : [];
            // empty or closed alike
            if (lines.Count == 0 && only is null)
            {
                continue;
            }
            sb.AppendLine().Append("## ").AppendLine(InvestigationTabs.Label(slug));
            sb.AppendLine(lines.Count == 0 ? "Nichts eingetragen oder für dich nicht sichtbar." : string.Join('\n', lines));
        }
        return sb.ToString().TrimEnd();
    }

    private static IEnumerable<string> Lines(InvestigationDetail d, string slug) => slug switch
    {
        InvestigationTabs.Overview => Cover(d),
        InvestigationTabs.Charges => d.Charges.Select(c =>
            Line($"{c.Paragraph} {c.LawBook}".Trim(), Free(c.Description), InvestigationDisplay.Name(c.Check))),
        InvestigationTabs.Narrative => Free(HtmlCleanup.PlainText(d.NarrativeHtml)) is { Length: > 0 } story ? [story] : [],
        InvestigationTabs.People => d.People.Select(Person),
        InvestigationTabs.Evidence => d.Evidence.Select(e => Line($"Nr. {e.Number} {e.Name}", InvestigationDisplay.Name(e.Status),
            Part("Eigentümer", e.Owner), Part("gesichert von", e.Officer), Part("gesichert am", At(e.SecuredAt)), Free(e.Description),
            e.PhotoList.Count == 0 ? null : $"{e.PhotoList.Count} {(e.PhotoList.Count == 1 ? "Bild" : "Bilder")}")),
        InvestigationTabs.Interrogations => d.Interrogations.SelectMany(Interrogation),
        InvestigationTabs.Tasks => d.Tasks.Select(t => Line(t.Done ? "erledigt" : "offen", Free(t.Text), Part("zuständig", t.AssigneeName),
            Part("fällig", At(t.DueAt)))),
        InvestigationTabs.Notes => d.Notes.Select(n => Line(At(n.CreatedAt), n.AuthorName, Free(n.Text))),
        InvestigationTabs.Participants => d.Participants.Select(p => Line(p.Label, p.Detail, InvestigationDisplay.Name(p.Role))),
        _ => [],
    };

    private static IEnumerable<string> Cover(InvestigationDetail d)
        => new[]
        {
            Part("Eröffnet am", InvestigationEntries.Moment(d.OpenedAt)), Part("Taskforce", d.TaskforceName),
            Part("Staatsanwaltschaft", string.Join(", ", d.Prosecutors)), Part("Az. SID", d.SidCaseNumber),
            Part("Az. 5Net", d.FiveNetCaseNumber), Part("Anklage", Free(d.Indictment)),
        }.OfType<string>();

    private static string Person(InvestigationPersonView p)
    {
        // open files only
        if (p.PersonCaseNumber is not null)
        {
            NamedRecords.Note(nameof(Data.Entities.People.Person), p.PersonId);
        }
        return Line(p.Name, p.Role, InvestigationDisplay.Name(p.Status), Part("Personenakte", p.PersonCaseNumber),
            Part("Telefon", p.Phone), Free(p.Note));
    }

    private static IEnumerable<string> Interrogation(InvestigationInterrogationView v)
        => v.Entries.Select(e => $"  Frage: {Free(e.Question)}\n  Antwort: {Free(e.Answer)}")
            .Prepend(Line(v.Name, v.Role, At(v.HeldAt), Part("geführt von", v.Officers), Part("Staatsanwaltschaft anwesend", v.ProsecutorPresent),
                v.Usable ? null : "nicht verwertbar", Free(v.Summary)));

    private static string Line(params string?[] parts) => "• " + string.Join(" | ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string? Part(string label, string? value) => string.IsNullOrWhiteSpace(value) ? null : $"{label}: {value}";

    private static string? At(DateTime? utc) => utc is { } at ? InvestigationEntries.Moment(at) : null;

    private static string Free(string? text) => MentionParser.Strip(text).Trim();
}
