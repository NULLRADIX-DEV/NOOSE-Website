using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Clearance level and SAP list of one record while an editor changes them.</summary>
/// <remarks>The chosen level lives in the form's own input; every decision about it takes it as an argument.</remarks>
public sealed class ClearanceDraft
{
    private readonly ClearanceScope _scope;
    private DocumentClassification _badFactionLevel;
    private bool _isBadFaction;

    private ClearanceDraft(ClearanceScope scope, DocumentClassification stored, IReadOnlyList<SapMemberView>? members)
    {
        _scope = scope;
        Stored = stored;
        Members = members;
        AgentIds = StoredIds ?? [];
    }

    /// <summary>Nothing is stored yet, so no change of level needs a reason.</summary>
    public bool IsNew { get; private init; }

    /// <summary>Level the record holds in the database; the starting level for a new one.</summary>
    public DocumentClassification Stored { get; private set; }

    /// <summary>Stored SAP list; null when it could not be loaded, then it stays untouched.</summary>
    public IReadOnlyList<SapMemberView>? Members { get; private set; }

    /// <summary>Agent ids of the stored list, null when it could not be loaded.</summary>
    public IReadOnlyList<string>? StoredIds => Members?.Select(m => m.AgentId).ToList();

    /// <summary>Agents picked in the form.</summary>
    public IReadOnlyList<string> AgentIds { get; set; }

    /// <summary>Set by the agent picker.</summary>
    public bool EditorSelectable { get; set; }

    /// <summary>Levels the picker offers: what the editor may assign, plus the stored one.</summary>
    public IReadOnlyList<DocumentClassification> Options
        => ClearanceScope.WithStored(_scope.AssignableOptions(), Stored);

    /// <summary>A single option is no choice; partners never see the picker.</summary>
    public bool HasChoice => Options.Count > 1;

    /// <summary>Draft of a record that does not exist yet.</summary>
    public static ClearanceDraft ForNew(ClaimsPrincipal user, DocumentClassification level = DocumentClassification.None,
        DocumentClassification? badFactionLevel = null)
        => new(ClearanceScope.From(user), level, []) { IsNew = true, _badFactionLevel = badFactionLevel ?? level };

    /// <summary>A bad faction may start on another level; swaps the two for a new record.</summary>
    public void SetBadFaction(bool isBadFaction)
    {
        if (IsNew && isBadFaction != _isBadFaction)
        {
            (Stored, _badFactionLevel) = (_badFactionLevel, Stored);
            _isBadFaction = isBadFaction;
        }
    }

    /// <summary>Draft of a stored record; loads its SAP list only on SAP.</summary>
    public static async Task<ClearanceDraft> ForRecordAsync(ISapGrantService grants, string entityType, string entityId,
        DocumentClassification stored, ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SapMemberView>? members = [];
        if (stored == DocumentClassification.Sap)
        {
            try
            {
                members = await grants.GetAsync(entityType, entityId, user, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // form still opens
                members = null;
            }
        }
        return new ClearanceDraft(ClearanceScope.From(user), stored, members);
    }

    /// <summary>SAP list for the service: null leaves the stored one alone, never an empty list.</summary>
    /// <remarks>A new list names the editor too: if the record became SAP meanwhile, the service would not add them.</remarks>
    public IReadOnlyList<string>? ListToSend(DocumentClassification? chosen)
    {
        var level = chosen ?? Stored;
        if (level != DocumentClassification.Sap || AgentIds.Count == 0)
        {
            return null;
        }
        if (Stored == DocumentClassification.Sap)
        {
            return ListChanged ? AgentIds : null;
        }
        return EditorSelectable && _scope.MeId is { } me && !AgentIds.Contains(me, StringComparer.Ordinal)
            ? [.. AgentIds, me]
            : AgentIds;
    }

    /// <summary>What keeps this level and list from being saved, null when nothing does.</summary>
    public string? Problem(DocumentClassification? chosen)
    {
        var level = chosen ?? Stored;
        if (level != DocumentClassification.Sap || Stored != DocumentClassification.Sap || !ListChanged)
        {
            return null;
        }
        var gone = Members!.Where(m => !m.Selectable).Select(m => m.AgentId).ToHashSet(StringComparer.Ordinal);
        return AgentIds.All(gone.Contains) ? SapGrantService.EmptyList : null;
    }

    /// <summary>The editor takes their own access away with this save.</summary>
    public bool LosesAccess(DocumentClassification? chosen)
    {
        var level = chosen ?? Stored;
        if (level != DocumentClassification.Sap)
        {
            return level != Stored && !_scope.CanSee(level);
        }
        // joins new lists
        var listed = Stored != DocumentClassification.Sap || !ListChanged
            || (_scope.MeId is { } me && AgentIds.Contains(me, StringComparer.Ordinal));
        return !_scope.CanSee(level, listed);
    }

    /// <summary>The editor could not put the stored level back after leaving it.</summary>
    public bool IsOneWay(DocumentClassification level)
        => !IsNew && level != Stored && Stored != DocumentClassification.None && !_scope.AssignableOptions().Contains(Stored);

    /// <summary>Takes over a newer state of the record; own picks stay.</summary>
    public void Rebase(ClearanceDraft fresh)
    {
        var touched = Stored == DocumentClassification.Sap ? ListChanged : AgentIds.Count > 0;
        Stored = fresh.Stored;
        Members = fresh.Members;
        if (!touched)
        {
            AgentIds = StoredIds ?? [];
        }
    }

    // unknown means unchanged
    private bool ListChanged => StoredIds is { } stored && !AgentIds.ToHashSet(StringComparer.Ordinal).SetEquals(stored);
}
