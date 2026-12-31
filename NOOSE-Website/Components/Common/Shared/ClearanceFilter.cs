using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>The clearance level as a filter of the lists.</summary>
public static class ClearanceFilter
{
    /// <summary>A level from the address, dropped when this viewer cannot read it; unknown viewers keep it.</summary>
    public static DocumentClassification? Readable(DocumentClassification? level, ClaimsPrincipal? user)
        => level is { } wanted && user is not null && !ClearanceScope.From(user).ReadableOptions().Contains(wanted) ? null : level;
}
