using System.Text.Json;
using System.Text.Json.Serialization;
using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

/// <summary>The stored sources of one answer: the chips under it and every record its evidence named.</summary>
/// <param name="Read">What this turn itself read; only this is handed on to a follow-up.</param>
/// <param name="Complete">False for an answer from before the list existed.</param>
/// <param name="Inherited">What the earlier turns had read that were sent along with this question.</param>
/// <param name="InheritedComplete">False when one of those turns had no complete list of its own.</param>
public sealed record NooseiSources(IReadOnlyList<NooseiSource> Chips, IReadOnlyList<RecordRef> Read, bool Complete,
    IReadOnlyList<RecordRef>? Inherited = null, bool InheritedComplete = true)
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

    /// <summary>What the turn itself read.</summary>
    public IEnumerable<(string Type, string Id)> Own()
        => Read.Select(r => (r.Type, r.Id)).Concat(Chips.Select(c => (c.Type, c.Id)));

    /// <summary>Everything known to be behind the answer, the turns sent along included.</summary>
    public IEnumerable<(string Type, string Id)> Records()
        => Own().Concat((Inherited ?? []).Select(r => (r.Type, r.Id)));

    /// <summary>True if the list covers everything the answer could draw on.</summary>
    [JsonIgnore]
    public bool Covers => Complete && InheritedComplete;
}

/// <summary>Decides which stored answers their owner may still read.</summary>
/// <remarks>Records purged for good count as hidden.</remarks>
internal sealed class StoredAnswerGate
{
    private readonly HashSet<(string Type, string Id)> _hidden;
    private readonly HiddenNames? _names;

    private StoredAnswerGate(HashSet<(string Type, string Id)> hidden, HiddenNames? names) => (_hidden, _names) = (hidden, names);

    /// <summary>Loads both signals once for all these answers; nothing for a viewer who reads every level.</summary>
    public static async Task<StoredAnswerGate> LoadAsync(AppDbContext db, ViewerScope scope,
        IReadOnlyCollection<NooseiSources> answers, CancellationToken cancellationToken = default)
    {
        var records = answers.SelectMany(a => a.Records()).Distinct().ToList();
        // participation, not clearance
        var hidden = await InvestigationAccess.ClosedRefsAsync(db, records, scope, cancellationToken);
        if (scope.Clearance.SeesAll || answers.Count == 0)
        {
            return new StoredAnswerGate(hidden, null);
        }
        hidden.UnionWith(await RecordVisibility.HiddenRefsAsync(db, records, scope, cancellationToken));
        var names = answers.All(a => a.Covers) ? null : await HiddenNames.LoadAsync(db, scope, cancellationToken);
        return new StoredAnswerGate(hidden, names);
    }

    /// <summary>True if the answer rests on a hidden record; the texts count only without a complete list.</summary>
    public bool Closed(NooseiSources sources, IEnumerable<string?> texts)
        => sources.Records().Any(_hidden.Contains) || (!sources.Covers && _names is { } names && texts.Any(names.In));
}
