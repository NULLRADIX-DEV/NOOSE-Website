namespace NOOSE_Website.Authorization;

/// <summary>Custom claim types written into the cookie at login, so policies and UI decide from claims without per-request DB hits.</summary>
public static class AgentClaimTypes
{
    public const string Rank = "noose:dienstgrad";
    public const string Status = "noose:status";
    public const string IsTRU = "noose:tru";
    public const string Division = "noose:abteilung";
    public const string Department = "noose:department";
    public const string IsHRB = "noose:hrb";
    public const string IsAdmin = "noose:admin";
    public const string IsBootstrap = "noose:bootstrap";
    public const string IsAiOwner = "noose:kiowner";
    public const string IsTeamLead = "noose:teamleitung";
    public const string IsDemo = "noose:demo";
    public const string Codename = "noose:codename";
    public const string BadgeNumber = "noose:dienstnummer";
    public const string PartnerAgency = "noose:partnerbehoerde";
    public const string PartnerRank = "noose:partnerrang";
    public const string PartnerUnit = "noose:partnereinheit";
    public const string IsPartnerUnitLead = "noose:einheitsleitung";
    public const string Clearance = "noose:freigabe";

    /// <summary>Never in a cookie; marks a principal the bot built for an answer in a server channel.</summary>
    public const string ReadsForChannel = "noose:kanal";
}
