using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Who may edit a record in place, and how field values compare.</summary>
public static class InlineEditingRules
{
    /// <summary>Same normalisation the save paths apply.</summary>
    public static string? Normalize(string? value) => value.TrimToNull();

    /// <summary>Mirrors the write and clearance guards, gated by the switch; SAP needs the list membership.</summary>
    public static bool MayInline(InlineEditingMode mode, ClaimsPrincipal user, DocumentClassification secrecy,
        bool onSapList = false)
        => mode switch
        {
            InlineEditingMode.Alle => true,
            InlineEditingMode.NurAdmins => user.IsAdmin(),
            _ => false,
        }
        && user.MayWrite()
        && ClearanceScope.From(user).CanSee(secrecy, onSapList);

    /// <summary>Stored switch value; anything unknown means off.</summary>
    /// <summary>Secrecy the agent saw; falls back when unreadable.</summary>
    public static DocumentClassification SecrecyBefore(string? expected, DocumentClassification fallback)
        => Enum.TryParse<DocumentClassification>(expected, out var level) ? level : fallback;

    public static InlineEditingMode Parse(string? stored)
        => Enum.TryParse<InlineEditingMode>(stored, ignoreCase: false, out var mode) && Enum.IsDefined(mode)
            ? mode
            : InlineEditingMode.Aus;
}
