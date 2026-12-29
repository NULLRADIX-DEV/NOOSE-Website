using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the overview of a record says at once and what it keeps for its topics.</summary>
public sealed class OverviewTopicsTests
{
    private static readonly Scene Picture = Scenes.Figure("schrift");

    private static SectionLink Link(string slug, string name = "Name") => new(slug, name, "Gruppe", "Frage?", $"/x?tab={slug}");

    [Fact]
    public void Three_facts_stand_on_top_and_none_gets_lost()
    {
        IReadOnlyList<FactView> facts =
            [new("Status", "Läuft"), new("Beginn", "Heute"), new("Ende", "Offen"), new("Ort", " "), new("Leitung", "Keller")];

        var (head, rest) = OverviewTopics.Split(facts, "Status", "Beginn", "Leitung", "Fehlt");
        Assert.Equal(["Status", "Beginn", "Leitung"], head.Select(f => f.Label));
        Assert.Equal(["Ende"], rest.Select(f => f.Label));

        Assert.Equal(["Status", "Beginn", "Ende"], OverviewTopics.Split(facts).Head.Select(f => f.Label));
        Assert.Equal(["Leitung"], OverviewTopics.Lines(OverviewTopics.Split(facts).Others).Select(e => e.Meta));
    }

    [Fact]
    public void What_presses_is_counted_and_stands_first()
    {
        IReadOnlyList<UrgentView> lines =
        [
            new("Drei neue Einträge", "Zuletzt: Hafen", "/x?tab=historie", false),
            new("Haftbefehl läuft ab", "Noch nicht vollstreckt", "/x?tab=anordnungen", true),
            new("Ausschreibung beantragt", "Wartet", null, false),
        ];

        var topic = OverviewTopics.Waiting(lines, [new FactView("Stand", "Veraltet", Urgent: true), new FactView("Funk", "7")], null,
            [new EntryView("Halter ermitteln")]);

        Assert.Equal(1, topic.Pressing);
        Assert.Equal(["Haftbefehl läuft ab", "Drei neue Einträge", "Ausschreibung beantragt", "Stand: Veraltet", "Halter ermitteln"],
            topic.Entries!.Select(e => e.Title));
        Assert.Equal(["Dringend", "Neu", "Offen", "Offen", null], topic.Entries!.Select(e => e.Meta));
        // what it is about stands in the line itself
        Assert.Equal("Noch nicht vollstreckt", OverviewTopics.Row(topic.Entries![0]).End);
        Assert.All(topic.Entries!, e => Assert.NotNull(e.Scene));
        Assert.Null(OverviewTopics.Waiting(null, [], null).Entries);
        Assert.Empty(OverviewTopics.Waiting([], [], null).Entries!);
    }

    [Fact]
    public void A_line_keeps_its_long_words_for_the_stage()
    {
        var plain = OverviewTopics.Row(new EntryView("Gesehen", "26.12.", "Beobachtung", "Kam zu Fuß."));
        Assert.Equal(("26.12.", "Gesehen", "Beobachtung"), (plain.Side, plain.Title, plain.End));
        Assert.Equal("Kam zu Fuß.", plain.Preview.More);

        var note = new string('n', 60);
        Assert.Equal($"{note}. Mehr", OverviewTopics.Row(new EntryView("Okafor", "Verbündeter", note, "Mehr")).Preview.More);

        // a whole sentence is not cut off at the end of a line
        Assert.True(OverviewTopics.Row(new EntryView("Okafor", Sub: note, More: "Mehr")).Wordy);
        Assert.False(plain.Wordy);

        var label = OverviewTopics.Row(new EntryView("Ergebnis", More: new string('e', 600)));
        Assert.Equal("Ergebnis", label.Side);
        Assert.Equal("Ergebnis", label.Preview.Summary);
        Assert.True(label.Preview.More!.Length < 300);
    }

    [Theory]
    [InlineData("Ermittlungsleitung", true)]
    [InlineData("Spitzenkandidat", true)]
    [InlineData("fällig 03.01.2027", false)]
    [InlineData("Dringend", false)]
    [InlineData(null, false)]
    public void Only_a_long_word_widens_the_column_in_front(string? side, bool wide)
        => Assert.Equal(wide, OverviewTopics.Wide(["26.12.", side]));

    [Fact]
    public void The_stage_gets_the_text_under_the_name()
    {
        Assert.Equal("""{"summary":"A","more":"B","facts":[]}""", new PreviewView("A", null, [], "B").ToAttribute());
        Assert.Equal("""{"summary":"A","facts":[]}""", new PreviewView("A", null, []).ToAttribute());
    }

    [Fact]
    public void Chapters_become_topics_in_the_order_of_use()
    {
        var view = new FileView(Picture, "Vorgang, V-1", null, [new("Status", "Offen"), new("Typ", "Raub"), new("Akten", "2"), new("Eröffnet", "01.12.")]);
        IReadOnlyList<FileChapter> chapters =
        [
            new("inhalt", "Inhalt", "Was?", Picture, [new EntryView("Akte")], "Leer", [Link("inhalt", "Alle 9 Akten")]),
            new("stand", "Stand", "Wie?", Picture, [new EntryView("Bemerkungen", More: "Text")], "Leer", [Link("stammdaten", "Stammdaten")]),
            new("verlauf", "Verlauf", "Was?", Picture, null, "Nichts", [Link("historie", "Zeitstrahl"), Link("wiedervorlagen", "Reminder")]),
        ];

        var topics = FileTopics.For(view, chapters, [], true);

        Assert.Equal(["Zuletzt passiert", "Zu tun", "Inhalt", "Eckdaten"], topics.Select(t => t.Name));
        Assert.Null(topics[0].Entries);
        Assert.Equal("Ganzer Zeitstrahl", OverviewTopics.WayWords(topics[0].Way!));
        Assert.Equal("Alle Reminder", OverviewTopics.WayWords(topics[1].Way!));
        Assert.Equal("Alle 9 Akten", OverviewTopics.WayWords(topics[2].Way!));
        Assert.Equal("Stammdaten öffnen", OverviewTopics.WayWords(topics[3].Way!));
        // the fourth fact, the file and the description
        Assert.Equal(["01.12.", "Vorgang, V-1", "Bemerkungen"], topics[3].Entries!.Select(e => e.Title));
        // a file without such lines has no empty topic once it stands
        Assert.DoesNotContain(FileTopics.For(view, chapters, null, true), t => t.Key == OverviewTopics.ToDo);
        Assert.Contains(FileTopics.For(view, chapters, null, false), t => t.Key == OverviewTopics.ToDo);
    }

    [Fact]
    public void Open_tasks_stand_once_under_what_waits()
    {
        var view = new FileView(Picture, "Ermittlung, E-1", null, []);
        IReadOnlyList<FileChapter> chapters =
        [
            new("aufgaben", "To-Do", "Was?", Picture, [new EntryView("Überfällig", Urgent: true), new EntryView("Später")], "Leer", [Link("aufgaben")]),
        ];

        var topics = FileTopics.For(view, chapters, [new UrgentView("Seit gestern fällig", "Überfällig", null, true)], true);

        Assert.Equal(["Zu tun", "Eckdaten"], topics.Select(t => t.Name));
        Assert.Equal(["Seit gestern fällig", "Später"], topics[0].Entries!.Select(e => e.Title));
        Assert.Equal("aufgaben", topics[0].Way!.Slug);
    }

    [Fact]
    public void The_course_of_an_investigation_needs_the_history_section()
    {
        IReadOnlyList<InvestigationHistoryEntry> rows =
            Enumerable.Range(0, 9).Select(i => new InvestigationHistoryEntry(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc), null, "Notizen", $"Angelegt {i}", null)).ToList();

        Assert.Null(InvestigationRecord.Course(rows, [Link(InvestigationTabs.Tasks)]));

        IReadOnlyList<SectionLink> links = [Link(InvestigationTabs.History)];
        var course = InvestigationRecord.Course(rows, links)!;
        Assert.Equal(OverviewTopics.RowLimit, course.Entries!.Count);
        Assert.Equal(("Notizen", "System"), (course.Entries[0].Sub, course.Entries[0].More));
        Assert.Null(InvestigationRecord.Course(null, links)!.Entries);
    }
}
