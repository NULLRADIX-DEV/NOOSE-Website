using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Radio;

/// <summary>One line of the plan: a channel, or a frequency read from a faction's record.</summary>
public sealed record RadioLine(string Id, string Frequency, string Label, RadioChannelRow? Channel, RadioFactionRow? Faction)
{
    /// <summary>The block it belongs to.</summary>
    public RadioBlock Block => Channel is null ? RadioBlock.Factions : Channel.Scope switch
    {
        RadioScope.Noose => RadioBlock.House,
        RadioScope.Partner => RadioBlock.Partners,
        _ => RadioBlock.Others,
    };
}

/// <summary>The blocks of the plan in their order.</summary>
public enum RadioBlock
{
    House,
    Partners,
    Others,
    Factions,
}

/// <summary>Which block is shown; null is the whole plan.</summary>
public sealed record RadioListFilter(RadioBlock? Block = null);

/// <summary>Rows, orders and sentences of the radio plan.</summary>
public static class RadioRows
{
    public const string DefaultOrder = "plan";
    private const string ByFrequency = "frequenz";
    private const string ByName = "name";

    public static IReadOnlyList<FilterPreset<RadioListFilter>> Presets { get; } =
    [
        new("alle", "Ganzer Plan", new()),
        new("eigene", RadioScopeDisplay.Heading(RadioScope.Noose), new(RadioBlock.House)),
        new("partner", RadioScopeDisplay.Heading(RadioScope.Partner), new(RadioBlock.Partners)),
        new("sonstige", RadioScopeDisplay.Heading(RadioScope.Other), new(RadioBlock.Others)),
        new("fraktionen", "Fraktionen", new(RadioBlock.Factions)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(DefaultOrder, "Wie im Plan"), new(ByFrequency, "Nach Frequenz"), new(ByName, "Von A bis Z")];

    public static string? KeyOf(RadioListFilter filter)
        => filter.Block is null ? null : Presets.FirstOrDefault(p => p.Filter == filter)?.Key;

    public static RadioListFilter Read(string? key) => Presets.FirstOrDefault(p => p.Key == key)?.Filter ?? Presets[0].Filter;

    /// <summary>Every line this viewer got, the house first, factions last.</summary>
    public static IReadOnlyList<RadioLine> Lines(RadioPlan plan)
        => plan.Channels.Select(c => new RadioLine(c.Id, c.Frequency, c.Label, c, null))
            .Concat(plan.Factions.Select(f => new RadioLine($"f-{f.FactionId}", f.Frequency, f.Name, null, f)))
            .OrderBy(l => l.Block)
            .ToList();

    // one rule for page, search and test
    public static bool Matches(RadioLine line, RadioListFilter filter, string? search)
        => (filter.Block is not { } block || line.Block == block)
            && (line.Channel is { } channel ? RadioFilter.Matches(channel, search) : RadioFilter.Matches(line.Faction!, search));

    /// <summary>In the order of the plan the line a search hit points at stands first.</summary>
    public static IReadOnlyList<RadioLine> Ordered(IEnumerable<RadioLine> lines, string order, string? pointed) => order switch
    {
        ByFrequency => lines.OrderBy(l => ExamScenes.Number(l.Frequency) ?? double.MaxValue).ThenBy(l => l.Frequency, StringComparer.Ordinal).ToList(),
        ByName => lines.OrderBy(l => l.Label, StringComparer.CurrentCultureIgnoreCase).ToList(),
        _ => lines.OrderByDescending(l => l.Id == pointed).ToList(),
    };

    /// <summary>How many channels there are and where the rest comes from.</summary>
    public static string Sentence(IReadOnlyList<RadioLine> lines)
    {
        var channels = lines.Count(l => l.Channel is not null);
        var factions = lines.Count - channels;
        if (lines.Count == 0)
        {
            return "Der Plan ist noch leer.";
        }
        var first = channels == 0 ? "Noch kein eigener Kanal" : NumberWords.Start(NumberWords.Count(channels, "ein Kanal", "Kanäle"));
        return factions switch
        {
            0 => $"{first} im Plan.",
            1 => $"{first}, dazu die Frequenz einer Fraktion.",
            _ => $"{first}, dazu die Frequenzen von {NumberWords.Of(factions)} Fraktionen.",
        };
    }

    /// <param name="all">The whole plan, for the marks on the dial.</param>
    public static RowView View(RadioLine line, string order, string? pointed, IReadOnlyList<RadioLine> all)
    {
        var places = ExamScenes.Places(all.Select(l => ExamScenes.Number(l.Frequency)).ToList());
        var at = all.ToList().FindIndex(l => l.Id == line.Id);
        var (place, secret, href) = line.Channel is { } channel
            ? (Assignment(channel), channel.IsClassified ? "Nur für die Führung" : null, channel.TaskforceId is { } id ? $"/taskforces/{id}" : string.Empty)
            : (string.Empty, DocumentClassificationRules.IsRestricted(line.Faction!.SecrecyLevel) ? DocumentClassificationDisplay.Label(line.Faction.SecrecyLevel) : null,
                line.Faction.Linkable ? $"/fraktionen/{line.Faction.FactionId}" : string.Empty);
        return new RowView(line.Id, href, line.Frequency, line.Label, place, null, secret, false,
            order != DefaultOrder ? null : line.Id == pointed ? "Gesucht" : Heading(line.Block),
            ExamScenes.Dial(places, at < 0 ? null : places[at], line.Frequency, line.Label),
            new PreviewView(line.Label, line.Faction is null ? null : "Geändert wird diese Frequenz in der Akte der Fraktion.",
            [
                ("Bereich", Heading(line.Block)),
                ("Taskforce", line.Channel?.TaskforceName ?? string.Empty),
                ("Behörde", line.Channel?.Agency is { } agency ? PartnerAgencyDisplay.LongName(agency) : string.Empty),
            ], line.Channel?.Note))
        {
            Short = line.Channel?.Note ?? string.Empty,
        };
    }

    private static string Assignment(RadioChannelRow channel)
        => channel.TaskforceId is not null ? channel.TaskforceName ?? "Taskforce"
            : channel.Agency is { } agency ? PartnerAgencyDisplay.Name(agency)
            : string.Empty;

    private static string Heading(RadioBlock block) => Presets.First(p => p.Filter.Block == block).Label;
}
