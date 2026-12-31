using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Polymorphic comments on any record (via EntityType + EntityId); visibility follows the parent record, delete is soft-delete.</summary>
public interface ICommentService
{
    Task<List<Comment>> GetForRecordAsync(string entityType, string entityId, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Comment> CreateAsync(string entityType, string entityId, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Rewrite an own comment. Author only — leadership may delete a foreign comment but never restate it.</summary>
    Task<Comment> EditAsync(string commentId, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>All wordings of a comment, newest first, for whoever writes on the record.</summary>
    Task<IReadOnlyList<MessageWording>> GetVersionsAsync(string commentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task DeleteAsync(string commentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
