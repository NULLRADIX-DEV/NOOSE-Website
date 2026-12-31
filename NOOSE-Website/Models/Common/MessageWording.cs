namespace NOOSE_Website.Models.Common;

/// <summary>One wording of a message, as a reader of its history sees it.</summary>
/// <param name="IsHtml">Sanitized rich text instead of plain text.</param>
/// <param name="WrittenAt">UTC time from which it stood.</param>
/// <param name="ReplacedAt">UTC time at which the next one took its place; null for the present one.</param>
public sealed record MessageWording(string Text, bool IsHtml, DateTime WrittenAt, DateTime? ReplacedAt);
