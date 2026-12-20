using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Maps a clearance level onto the three legacy secrecy flags and back.</summary>
/// <remarks>
/// The flags stay in the schema so a rollback build can still read them: it sees SAP and the department levels as
/// leadership-only and FAP as open. Records and documents read the same three columns differently, so each has its
/// own pair of functions.
/// </remarks>
public static class SecrecyMirror
{
    /// <summary>Legacy flags of a record (classified, TRU, HRB); TRU and HRB imply classified.</summary>
    public static (bool Classified, bool Tru, bool Hrb) ForRecord(DocumentClassification level) => level switch
    {
        DocumentClassification.Tru => (true, true, false),
        DocumentClassification.Hrb => (true, false, true),
        DocumentClassification.None or DocumentClassification.Fap => (false, false, false),
        _ => (true, false, false),
    };

    /// <summary>Legacy flags of a document or library file; there the three flags exclude each other.</summary>
    public static (bool Classified, bool Tru, bool Hrb) ForDocument(DocumentClassification level) => level switch
    {
        DocumentClassification.Tru => (false, true, false),
        DocumentClassification.Hrb => (false, false, true),
        DocumentClassification.None or DocumentClassification.Fap => (false, false, false),
        _ => (true, false, false),
    };

    /// <summary>Level the old build read from a record's flags; same order as the old record gate.</summary>
    public static DocumentClassification FromLegacyRecord(bool classified, bool tru, bool hrb)
        => !classified && !tru && !hrb ? DocumentClassification.None
            : tru ? DocumentClassification.Tru
            : hrb ? DocumentClassification.Hrb
            : DocumentClassification.Leadership;

    /// <summary>Level the old build read from a document's flags; same order as the old document gate.</summary>
    public static DocumentClassification FromLegacyDocument(bool classified, bool tru, bool hrb)
        => classified ? DocumentClassification.Leadership
            : tru ? DocumentClassification.Tru
            : hrb ? DocumentClassification.Hrb
            : DocumentClassification.None;

#pragma warning disable CS0618 // legacy mirror
    private static readonly HashSet<string> LegacyFlags = new(StringComparer.Ordinal)
    {
        nameof(Person.IsClassified), nameof(Person.IsTRUClassified), nameof(Person.IsHRBClassified),
    };
#pragma warning restore CS0618

    /// <summary>A legacy flag of one of the nine record types; the change log records the level instead.</summary>
    /// <remarks>Taskforce, radio channel and alarm keep their own <c>IsClassified</c>, which is still logged.</remarks>
    public static bool IsLegacyFlag(object entity, string property)
        => (entity is IClassifiableRecord or Document or LibraryFile) && LegacyFlags.Contains(property);
}
