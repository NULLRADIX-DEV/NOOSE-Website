using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>What the list frame asks a faction, person group or party list.</summary>
public interface IOrgListKind<TRow, TFilter> : IRecordListKind<TRow, TFilter, OrgRowExtras>
    where TFilter : class, IEquatable<TFilter>
{
    /// <summary>"Fraktion" and the like.</summary>
    string Noun { get; }

    IOrgListInsightService Insights { get; }

    string IRecordListKind<TRow, TFilter, OrgRowExtras>.NoneFound => $"Dazu gibt es keine {Noun}";

    string IRecordListKind<TRow, TFilter, OrgRowExtras>.NoneReleased
        => $"Für Ihre Behörde wurde noch keine {Noun} freigegeben.";

    Task<IReadOnlyDictionary<string, OrgRowExtras>> IRecordListKind<TRow, TFilter, OrgRowExtras>.GetExtrasAsync(
        IReadOnlyList<string> ids, ViewerScope scope, CancellationToken cancellationToken)
        => Insights.GetExtrasAsync(EntityType, ids, scope, cancellationToken);

    Task<IReadOnlyDictionary<string, int>> IRecordListKind<TRow, TFilter, OrgRowExtras>.GetPresetCountsAsync(ViewerScope scope)
        => Insights.GetPresetCountsAsync(EntityType, scope);
}
