using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>One topic of a record's overview; null entries are still loading.</summary>
/// <param name="Way">The section holding all of it.</param>
/// <param name="Latest">Shows its first entry on the stage before one is pointed at.</param>
/// <param name="Pressing">Number behind the name.</param>
/// <param name="Lead">Sentence above the rows.</param>
public sealed record OverviewTopic(string Key, string Name, IReadOnlyList<EntryView>? Entries, string Empty, Scene Scene,
    SectionLink? Way = null, bool Latest = false, int Pressing = 0, string? Lead = null);

/// <summary>One line of a topic: what it is, its name, a short word at the end and what the stage tells about it.</summary>
/// <param name="Wordy">The end is a whole sentence.</param>
public sealed record OverviewRow(string? Side, string Title, string? End, PreviewView Preview, bool Wordy = false);

/// <summary>Builds the topics every record's overview has.</summary>
public static class OverviewTopics
{
    public const string Course = "passiert";
    public const string ToDo = "tun";
    public const string Around = "umfeld";
    public const string Papers = "unterlagen";
    public const string Profile = "steckbrief";

    /// <summary>Facts beside each other under the sentence.</summary>
    public const int FactLimit = 3;

    /// <summary>Lines a topic shows before the rest is only named.</summary>
    public const int RowLimit = 5;

    /// <summary>The profile also takes the facts that no longer stand on top.</summary>
    public const int ProfileLimit = 7;

    // longer words at the end of a line are repeated on the stage
    private const int EndLimit = 26;
    private const int PreviewLimit = 280;
    // a sentence at the end of a line is for phones only, the stage has it on a wide screen
    private const int WordyLimit = 40;

    // longer names are set smaller
    private const int NameLimit = 20;

    // a longer word needs the wider column
    private const int SideLimit = 11;

    public static bool Long(string name) => name.Length > NameLimit;

    /// <summary>True when a word in front of a line does not fit the usual column.</summary>
    public static bool Wide(IEnumerable<string?> sides)
        => sides.Any(side => side?.Split(' ', '-').Any(word => word.Length > SideLimit) == true);

    public static int Limit(string key) => key == Profile ? ProfileLimit : RowLimit;

    /// <summary>The facts on top and the rest; <paramref name="first"/> names the labels that lead.</summary>
    public static (IReadOnlyList<FactView> Head, IReadOnlyList<FactView> Others) Split(IReadOnlyList<FactView> facts, params string[] first)
    {
        var filled = facts.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToList();
        var ordered = first.Select(label => filled.FirstOrDefault(f => f.Label == label))
            .OfType<FactView>()
            .Concat(filled.Where(f => !first.Contains(f.Label)))
            .ToList();
        return (ordered.Take(FactLimit).ToList(), ordered.Skip(FactLimit).ToList());
    }

    /// <summary>Facts as lines of the profile.</summary>
    public static IEnumerable<EntryView> Lines(IEnumerable<FactView> facts)
        => facts.Select(f => new EntryView(f.Value!, f.Label, Href: f.Href, Urgent: f.Urgent) { Agents = f.Agents });

    /// <summary>"Zuletzt passiert"; <paramref name="scene"/> stands on the stage before an entry is pointed at.</summary>
    public static OverviewTopic Happened(IReadOnlyList<EntryView>? entries, string empty, Scene scene, SectionLink? way)
        => new(Course, "Zuletzt passiert", entries, empty, scene, way, Latest: true);

    /// <summary>"Zu tun": what waits, urgent facts that lost their place on top and open <paramref name="tasks"/>.</summary>
    public static OverviewTopic Waiting(IReadOnlyList<UrgentView>? lines, IEnumerable<FactView> rest, SectionLink? way,
        IEnumerable<EntryView>? tasks = null)
    {
        List<EntryView>? entries = null;
        if (lines is not null)
        {
            entries = lines.OrderByDescending(l => l.Pressing)
                .Select(l => new EntryView(l.Title, Word(l), l.Sub, Href: l.Href))
                .Concat(rest.Where(f => f.Urgent).Select(f => new EntryView($"{f.Label}: {f.Value}", "Offen", Href: f.Href) { Agents = f.Agents }))
                .Concat(tasks ?? [])
                .ToList();
            var count = Math.Min(entries.Count, RowLimit);
            entries = entries.Select((e, i) => e with { Scene = Scenes.Scenes.Lines(Math.Max(4, count), Math.Min(i, count - 1), true) })
                .ToList();
        }
        return new OverviewTopic(ToDo, "Zu tun", entries, "Nichts offen.", Scenes.Scenes.Lines(4, -1, true), way,
            Pressing: lines?.Count(l => l.Pressing) ?? 0);
    }

    private static string Word(UrgentView line)
        => line.Pressing ? "Dringend" : line.Href?.EndsWith("tab=historie", StringComparison.Ordinal) == true ? "Neu" : "Offen";

    /// <summary>An entry as one line; a heading with nothing but a text becomes label and value.</summary>
    public static OverviewRow Row(EntryView entry)
    {
        if (entry is { Meta: null, Sub: null, More: { } text })
        {
            return new OverviewRow(entry.Title, text, null, new PreviewView(entry.Title, null, [], Short(text)) { Agents = entry.Agents });
        }
        var repeated = entry.Sub is { Length: > EndLimit } ? entry.Sub : null;
        return new OverviewRow(entry.Meta, entry.Title, entry.Sub,
            new PreviewView(entry.Title, null, [], Short(Sentences(repeated, entry.More))) { Agents = entry.Agents }, entry.Sub is { Length: > WordyLimit });
    }

    /// <summary>Two texts as sentences behind each other.</summary>
    public static string? Sentences(string? first, string? second)
    {
        if (string.IsNullOrWhiteSpace(first))
        {
            return string.IsNullOrWhiteSpace(second) ? null : second;
        }
        if (string.IsNullOrWhiteSpace(second))
        {
            return first;
        }
        var text = first.TrimEnd();
        return text[^1] is '.' or '!' or '?' or '…' ? $"{text} {second}" : $"{text}. {second}";
    }

    private static string? Short(string? text)
        => text is null ? null : PageText.Cut(text, PreviewLimit, " …");

    /// <summary>The words of a link to all entries.</summary>
    public static string WayWords(SectionLink way)
        => way.Name.StartsWith("Alle ", StringComparison.Ordinal) || way.Name.StartsWith("Ganze", StringComparison.Ordinal)
            ? way.Name
            : $"{way.Name} öffnen";
}
