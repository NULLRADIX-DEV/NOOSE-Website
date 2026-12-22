using System.Text.Json;
using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

/// <summary>The stored sources of one answer: the chips under it and every record its evidence named.</summary>
/// <param name="Complete">False for an answer from before the list existed, or one built on such an answer.</param>
public sealed record NooseiSources(IReadOnlyList<NooseiSource> Chips, IReadOnlyList<RecordRef> Read, bool Complete)
{
    private static readonly NooseiSources None = new([], [], false);

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Reads both shapes; older rows hold the chips alone, and a broken row holds nothing.</summary>
    public static NooseiSources Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return None;
        }
        try
        {
            if (json.TrimStart().StartsWith('['))
            {
                return None with { Chips = JsonSerializer.Deserialize<List<NooseiSource>>(json) ?? [] };
            }
            return JsonSerializer.Deserialize<NooseiSources>(json) is { Chips: not null, Read: not null } stored ? stored : None;
        }
        catch (JsonException)
        {
            return None;
        }
    }

    /// <summary>Everything known to be behind the answer.</summary>
    public IEnumerable<(string Type, string Id)> Records()
        => Read.Select(r => (r.Type, r.Id)).Concat(Chips.Select(c => (c.Type, c.Id)));
}

/// <summary>Decides which stored answers their owner may still read.</summary>
/// <remarks>
/// The source list is the exact signal. Names are searched only in an answer without a complete one. A record that is
/// gone for good counts as hidden, because nobody can tell its level any more.
/// </remarks>
internal sealed class StoredAnswerGate
{
    private readonly HashSet<(string Type, string Id)> _hidden;
    private readonly HiddenNames? _names;

    private StoredAnswerGate(HashSet<(string Type, string Id)> hidden, HiddenNames? names) => (_hidden, _names) = (hidden, names);

    /// <summary>Loads both signals once for all these answers; nothing for a viewer who reads every level.</summary>
    public static async Task<StoredAnswerGate> LoadAsync(AppDbContext db, ViewerScope scope,
        IReadOnlyCollection<NooseiSources> answers, CancellationToken cancellationToken = default)
    {
        if (scope.Clearance.SeesAll || answers.Count == 0)
        {
            return new StoredAnswerGate([], null);
        }
        var hidden = await RecordVisibility.HiddenRefsAsync(db,
            answers.SelectMany(a => a.Records()).Distinct().ToList(), scope, cancellationToken);
        var names = answers.All(a => a.Complete) ? null : await HiddenNames.LoadAsync(db, scope, cancellationToken);
        return new StoredAnswerGate(hidden, names);
    }

    /// <summary>True if the answer rests on a hidden record; the texts count only without a complete list.</summary>
    public bool Closed(NooseiSources sources, IEnumerable<string?> texts)
        => sources.Records().Any(_hidden.Contains) || (!sources.Complete && _names is { } names && texts.Any(names.In));
}
