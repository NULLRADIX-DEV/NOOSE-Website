namespace NOOSE_Website.Models.Records;

/// <summary>The long-text part of a case record, loaded after the head.</summary>
public sealed record CaseBody(string? Description, string? Summary, string? ClosingNote);

/// <summary>The long-text part of an operation record, loaded after the head.</summary>
public sealed record OperationBody(string? Expiry, string? Result, string? Remarks, string? Legitimation,
    string? InvolvedAgencies, string? Evidence);

/// <summary>The long-text part of a drug route record, loaded after the head.</summary>
public sealed record DrugRouteBody(string? Description, string? Findings, string? Remarks);

/// <summary>The long-text part of a taskforce record, loaded after the head.</summary>
public sealed record TaskforceBody(string? Purpose, string? Remarks);
