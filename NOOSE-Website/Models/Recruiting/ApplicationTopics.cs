using System.Globalization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>One message as the overview shows it: plain text, mentions already named.</summary>
public sealed record ApplicationMessageLine(DateTime At, string? Text, bool Internal, bool FromApplicant, string? AuthorId, string? AuthorName);

/// <summary>What the topics of an application are made of.</summary>
/// <param name="Sources">Null when they failed to load.</param>
/// <param name="Messages">Newest first; null when they failed to load.</param>
public sealed record ApplicationTopicData(IReadOnlyList<BewerbungTestAssignment> Attempts, ApplicationRatingView? Rating,
    IReadOnlyList<Source>? Sources, IReadOnlyList<ApplicationMessageLine>? Messages, string? DecisionNote,
    IReadOnlyList<ApplicationHint> Hints);

/// <summary>The topics under the course of an application, a few lines each.</summary>
public static class ApplicationTopics
{
    /// <param name="letter">Lies on the stage while nothing is pointed at.</param>
    public static IReadOnlyList<OverviewTopic> For(Bewerbung b, ApplicationTopicData data, IReadOnlyList<SectionLink> links, Scene letter,
        DateTime now)
    {
        var topics = new List<OverviewTopic>
        {
            new("angaben", "Angaben", Details(b), "Keine Angaben gemacht.", letter, Way(ApplicationSections.Details)),
            new("sicherheit", "Sicherheit", Check(b, data.Sources), string.Empty, letter, Way(ApplicationSections.Check),
                Pressing: Pressing(ApplicationSections.Check)),
        };
        if (b.Kind == BewerbungKind.Schriftlich)
        {
            topics.Add(new("test", "Test", Tests(data.Attempts, now), "Noch kein Test zugewiesen.", letter, Way(ApplicationSections.Test),
                Pressing: Pressing(ApplicationSections.Test)));
        }
        topics.Add(new("gespraeche", "Gespräche", Talks(data), data.Messages is null ? "Die Nachrichten ließen sich nicht laden." : "Noch keine Nachricht.",
            letter, Way(ApplicationSections.Messages), Pressing: Pressing(ApplicationSections.Messages)));
        topics.Add(new("verlauf", "Verlauf", Course(b, data), string.Empty, letter, Way(ApplicationSections.Decision)));
        return topics;

        SectionLink? Way(string slug) => links.FirstOrDefault(l => l.Slug == slug);
        int Pressing(string slug) => data.Hints.Count(h => h.Section == slug);
    }

    private static List<EntryView> Details(Bewerbung b)
    {
        var references = ApplicationReferences.Parse(b.ReferencesJson).Select(r => r.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
        var lines = new List<EntryView>();
        Add("Stelle", b.PostingTitle);
        Add("Geboren", b.BirthDate?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
        Add("Arbeitgeber", b.Employer);
        Add("Referenzen", references.Count == 0 ? null : string.Join(", ", references));
        Add("Stream", b.StreamConsent switch { true => "Darf gestreamt werden", false => "Nicht streamen", null => null }, b.StreamConsent == false);
        Add("Anhang", b.AttachmentFileNameSaved is null ? null : b.AttachmentOriginalName ?? "Datei");
        Add("Abschluss", b.AcademicDegree);
        return lines;

        void Add(string label, string? value, bool urgent = false)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add(new EntryView(value.Trim(), label, Urgent: urgent));
            }
        }
    }

    private static List<EntryView> Check(Bewerbung b, IReadOnlyList<Source>? sources)
    {
        var answers = ReliabilityQuestions.Parse(b.ReliabilityJson);
        var flagged = answers.Where(a => a.Answer == true).Select(a => ReliabilityQuestions.Find(a.Key)?.Label ?? a.Key).ToList();
        return
        [
            new(b.SecurityCheckPassed switch { true => "Bestanden", false => "Nicht bestanden", null => "Noch offen" }, "Ergebnis",
                Urgent: b.SecurityCheckPassed == false, Scene: Scenes.Scenes.Figure(b.SecurityCheckPassed == true ? "haken" : "lupe")),
            new(answers.Count == 0 ? "Keine Angaben" : flagged.Count == 0 ? "Alles mit Nein beantwortet" : $"{flagged.Count} mal Ja", "Auskünfte",
                More: flagged.Count == 0 ? null : string.Join(". ", flagged), Urgent: flagged.Count > 0),
            new(string.IsNullOrEmpty(b.LinkedPersonId) ? "Nicht verknüpft" : "Verknüpft", "Personenakte"),
            new(sources is null ? "Ließen sich nicht laden" : sources.Count switch
            {
                0 => "Noch keine",
                1 => "1 Unterlage",
                _ => $"{sources.Count} Unterlagen",
            }, "Unterlagen", Href: ApplicationSections.Address(b.Id, ApplicationSections.Sources)),
        ];
    }

    private static List<EntryView> Tests(IReadOnlyList<BewerbungTestAssignment> attempts, DateTime now)
        => attempts.OrderByDescending(a => a.CreatedAt)
            .Select(a => new EntryView(a.Test?.Title ?? "Test", RecordEntries.Moment(a.GradedAt ?? a.CompletedAt ?? a.CreatedAt),
                ApplicationOverview.TestLabel(a, now),
                Scene: a is { GradedAt: not null, FinalMaxPoints: > 0 }
                    ? Ring((int)Math.Round(100.0 * (a.FinalPoints ?? 0) / a.FinalMaxPoints.Value))
                    : Scenes.Scenes.Figure("frage")))
            .ToList();

    private static Scene Ring(int percent) => Scenes.Scenes.Ring(percent, [percent], -1);

    private static List<EntryView>? Talks(ApplicationTopicData data)
    {
        var lines = (data.Messages ?? []).Take(OverviewTopics.RowLimit - 1)
            .Select(m => new EntryView(m.Text ?? "Nachricht", RecordEntries.Moment(m.At),
                m.FromApplicant ? "Bewerber" : m.Internal ? "Intern" : "An Bewerber", m.FromApplicant ? null : m.AuthorName,
                Scene: Scenes.Scenes.Figure(m.Internal ? "schrift" : "umschlag"))
            {
                Agents = m.FromApplicant ? [] : NamedAgent.Of(m.AuthorId, m.AuthorName),
            })
            .ToList();
        if (data.Rating is { RaterCount: > 0 })
        {
            lines.Insert(0, new EntryView(ApplicationPicture.RatingWord(data.Rating), "Bewertung"));
        }
        return lines;
    }

    // newest first
    private static List<EntryView> Course(Bewerbung b, ApplicationTopicData data)
    {
        var steps = new List<(DateTime At, string Title, string? By, string? More)> { (b.SubmittedAt, "Bewerbung eingegangen", null, null) };
        foreach (var a in data.Attempts)
        {
            var title = a.Test?.Title ?? "Test";
            steps.Add((a.CreatedAt, "Test zugewiesen", a.AssignedByName, title));
            if (a.CompletedAt is { } done)
            {
                steps.Add((done, "Test abgegeben", null, title));
            }
            if (a.GradedAt is { } graded)
            {
                steps.Add((graded, "Test korrigiert", a.GradedByName, title));
            }
        }
        if (BewerbungStatusDisplay.IsTerminal(b.Status) && b.DecidedAt is { } decided)
        {
            steps.Add((decided, $"Bewerbung {BewerbungStatusDisplay.Name(b.Status).ToLowerInvariant()}", b.DecidedByName, data.DecisionNote));
        }
        return steps.OrderByDescending(s => s.At)
            .Select(s => new EntryView(s.Title, RecordEntries.Moment(s.At), s.By, s.More))
            .ToList();
    }
}
