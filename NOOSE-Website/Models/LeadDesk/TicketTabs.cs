namespace NOOSE_Website.Models.LeadDesk;

/// <summary>Values of <c>?tab=</c> on the ticket pages.</summary>
public static class TicketTabs
{
    /// <summary>Everything still running, whoever waits for us first.</summary>
    public const string Waiting = "antwort";
    public const string Open = "offen";
    public const string Working = "bearbeitung";
    public const string Citizen = "wartet";
    public const string Closed = "geschlossen";
    public const string Attached = "beteiligt";
}
