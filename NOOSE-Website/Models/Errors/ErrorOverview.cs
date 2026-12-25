using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Errors;

/// <summary>One collected error as the list shows it.</summary>
public sealed record ErrorRow(string Number, string Type, string Place, string? Page, long LastSevenDays,
    DateTime LastSeenUtc, ErrorStatus Status, bool Returned);

/// <summary>Everything stored about one error.</summary>
public sealed record ErrorDetail(ErrorRow Row, string Text, string Trace, DateTime FirstSeenUtc, string FirstBuild,
    string LastBuild, IReadOnlyList<(DateOnly Day, long Count)> Days);
