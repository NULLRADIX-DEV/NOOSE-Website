using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Placeholder: always true until note-only events carry their own signal.</summary>
public static class LiveReloadRules
{
    /// <summary>True when a tip event may change the list.</summary>
    public static bool Affects(IReadOnlySet<string> listedIds, string rowId, bool listShowsThread,
        TipMessageAudience? audience)
        => true;

    /// <summary>True when a ticket event may change the list.</summary>
    public static bool Affects(IReadOnlySet<string> listedIds, string rowId, bool listShowsThread,
        TicketMessageAudience? audience)
        => true;
}
