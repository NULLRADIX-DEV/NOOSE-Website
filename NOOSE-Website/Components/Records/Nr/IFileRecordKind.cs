using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Records.Nr;

/// <summary>What one section of a file page gets from the frame.</summary>
public sealed record FileSectionArgs<TRecord, TData>(SectionLink Link, TRecord Record, IReadOnlyList<SectionLink> Links,
    TData Data, ClaimsPrincipal User, bool IsPartner, bool MayInline, RenderFragment Notices)
    where TRecord : class, IClassifiableRecord
    where TData : FileRecordData
{
    /// <summary>Reloads the record.</summary>
    public required Func<Task> Changed { get; init; }
}

/// <summary>What the frame of a file page asks a case or drug route page.</summary>
public interface IFileRecordKind<TRecord, TData>
    where TRecord : class, IClassifiableRecord
    where TData : FileRecordData
{
    string EntityType { get; }

    /// <summary>"Vorgang" or "Route".</summary>
    string Noun { get; }

    string ListAddress { get; }

    IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections { get; }

    /// <summary>Sections the search inside the record never reads.</summary>
    IReadOnlyList<string> NeverSearched { get; }

    /// <summary>Slug of the section that holds the linked records.</summary>
    string LinkSection { get; }

    string DeletePolicy { get; }

    string AgingPolicy { get; }

    /// <summary>What the question before archiving says.</summary>
    string ArchiveText { get; }

    /// <summary>What the question before deleting says.</summary>
    string DeleteText { get; }

    bool BodyLoaded { get; }

    TData NewData();

    /// <summary>Forgets what belongs to the record shown before.</summary>
    void Reset();

    OrgHead Head(TRecord record);

    Task<TRecord?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    /// <summary>What every section of this record type needs: its texts and what its picture is drawn from.</summary>
    IEnumerable<RecordPart> Parts(string id, ViewerScope scope, IReadOnlyList<SectionLink> links, TData data);

    /// <summary>What only the overview and the search of this record type read.</summary>
    IEnumerable<RecordPart> RecordParts(string id, ViewerScope scope, IReadOnlyList<SectionLink> links, TData data);

    FileView View(TRecord record, IReadOnlyList<SectionLink> links, TData data, bool partner);

    IReadOnlyList<FileChapter> Chapters(TRecord record, IReadOnlyList<SectionLink> links, TData data, IReadOnlyList<Tag> tags);

    /// <summary>What is done on this record type most often, as its own button.</summary>
    RenderFragment? Beside(TRecord record, IReadOnlyList<SectionLink> links, ClaimsPrincipal user, Func<Task> changed) => null;

    /// <summary>Numbers of the sections only this record type has.</summary>
    IReadOnlyDictionary<string, int?> Counts(TRecord record, IReadOnlyList<SectionLink> links, TData data);

    /// <summary>Entries of the sections only this record type has, for the search.</summary>
    IReadOnlyDictionary<string, List<EntryView>> SearchEntries(TRecord record, IReadOnlyList<SectionLink> links, TData data,
        IReadOnlyList<Tag> tags);

    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope,
        CancellationToken cancellationToken);

    Task ClassificationSetAsync(string id, Classification value, string? justification, ClaimsPrincipal actor);

    /// <summary>Asks for a new level and saves it; false when nothing changed.</summary>
    Task<bool> EditClearanceAsync(string id, DocumentClassification shown, ClaimsPrincipal actor);

    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor);

    Task UnarchiveAsync(string id, ClaimsPrincipal actor);

    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor);

    /// <summary>The record a refused action points at.</summary>
    string? AddressOf(Exception problem) => null;

    /// <summary>Sentences above the shared ones; <paramref name="archive"/> files the record away.</summary>
    RenderFragment? OwnNotices(TRecord record, EventCallback archive) => null;

    /// <summary>The section only this record type draws; null for a shared one.</summary>
    RenderFragment? Section(FileSectionArgs<TRecord, TData> args);
}
