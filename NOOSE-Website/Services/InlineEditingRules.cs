using System.Globalization;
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

    /// <summary>An enum value by name; throws on anything unknown.</summary>
    public static T ParseEnum<T>(string? text) where T : struct, Enum
        => Enum.TryParse<T>(text, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"„{text}“ ist kein gültiger Wert.");

    /// <summary>A whole number without sign, or null; throws on anything else.</summary>
    public static int? ParseCount(string? text)
        => text is null ? null
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new ArgumentException($"„{text}“ ist keine gültige Zahl.");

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
    public static InlineEditingMode Parse(string? stored)
        => Enum.TryParse<InlineEditingMode>(stored, ignoreCase: false, out var mode) && Enum.IsDefined(mode)
            ? mode
            : InlineEditingMode.Aus;
}
