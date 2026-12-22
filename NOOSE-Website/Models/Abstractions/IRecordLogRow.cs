namespace NOOSE_Website.Models.Abstractions;

/// <summary>A log row that names the record it is about by type and id.</summary>
public interface IRecordLogRow
{
    string EntityType { get; }

    string EntityId { get; }
}
