namespace NOOSE_Website.Models.Abstractions;

/// <summary>A text its author may change later; every wording before is kept.</summary>
public interface IEditableMessage : IAuditable
{
    string Id { get; }

    string Text { get; set; }

    /// <summary>Sanitized rich text instead of plain text.</summary>
    bool IsHtml => false;
}
