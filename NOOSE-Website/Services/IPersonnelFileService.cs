using System.Security.Claims;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Personnel file per agent: rank history (read), notes, and promotion requests. Rank changes live in the agent management service (SecurityStamp/UserManager).</summary>
public interface IPersonnelFileService
{
    Task<List<AgentRankHistory>> GetRankHistoryAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>Personnel-file entries; kind == null returns every kind (newest entry-date first).</summary>
    Task<List<AgentNote>> GetNotesAsync(string agentId, AgentNoteKind? kind = null, CancellationToken cancellationToken = default);
    /// <summary>Create a personnel-file entry - leadership only; posts a Discord embed pinging the subject.</summary>
    Task<AgentNote> NoteCreateAsync(string agentId, AgentNoteKind kind, string? artFreetext, DateTime entryDate,
        IReadOnlyCollection<string> executorAgentIds, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Delete a note - author or leadership.</summary>
    Task NoteDeleteAsync(string noteId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Service evaluations of an agent, newest first; empty for a viewer who may not read them.</summary>
    Task<List<AgentEvaluation>> GetEvaluationsAsync(string agentId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);
    /// <summary>Create a service evaluation - leadership and the Administration Division; an empty title gets the preset.</summary>
    Task<AgentEvaluation> EvaluationCreateAsync(string agentId, string? title, EvaluationGrade grade, DateTime entryDate,
        string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Delete a service evaluation - leadership and the Administration Division.</summary>
    Task EvaluationDeleteAsync(string evaluationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<List<AgentPromotionRequest>> GetPromotionRequestsAsync(string agentId, CancellationToken cancellationToken = default);
    /// <summary>Open promotion requests the actor may decide, for the inbox.</summary>
    Task<List<AgentPromotionRequest>> GetOpenPromotionRequestsAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Why the latest evaluation blocks a promotion, per agent; only for files the viewer may read.</summary>
    Task<IReadOnlyDictionary<string, string>> GetPromotionBlocksAsync(IReadOnlyCollection<string> agentIds, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);
    /// <summary>Count of <see cref="GetOpenPromotionRequestsAsync"/>; the badge and the dashboard read this, so they never disagree with the list.</summary>
    /// <summary>Asks for the evaluation a promotion waits for; refused when nothing blocks it.</summary>
    Task RequestEvaluationAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<int> CountOpenPromotionRequestsAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Request a promotion - leadership only; one open request per agent.</summary>
    Task<AgentPromotionRequest> PromotionRequestAsync(string agentId, Rank targetRank, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
