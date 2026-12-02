using System.Security.Claims;

namespace NOOSE_Website.Services;

/// <summary>Recruiting auto-provisioning config: whether HRB self-assignment creates a case + document, and from which template.</summary>
public interface IRecruitingAutomationService
{
    /// <summary>Current config (cached ~10 s); defaults to enabled + the seeded template.</summary>
    Task<RecruitingAutomationConfig> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Persists the toggle + template choice. HRB or leadership only.</summary>
    Task SaveAsync(RecruitingAutomationConfig input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}

/// <summary>Auto-case toggle, security check templates and the oral application switch.</summary>
public sealed record RecruitingAutomationConfig(bool AutoCaseEnabled, string TemplateId, bool OralEnabled = false,
    string? OralTemplateId = null)
{
    /// <summary>Security check template for this kind; oral falls back to the written one.</summary>
    public string TemplateFor(Models.Enums.BewerbungKind kind)
        => kind == Models.Enums.BewerbungKind.Muendlich && !string.IsNullOrWhiteSpace(OralTemplateId) ? OralTemplateId : TemplateId;
}
