using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Conservative filter for list reloads: Intern also tags status, priority and creation changes.</summary>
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
