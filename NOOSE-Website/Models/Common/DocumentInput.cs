using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Common;

/// <summary>Input model for a library document.</summary>
public class DocumentInput
{
    public string Title { get; set; } = string.Empty;
    public string? Category { get; set; }

    /// <summary>WYSIWYG HTML; sanitized server-side in the service.</summary>
    public string ContentHtml { get; set; } = string.Empty;

    /// <summary>The editor showed the text locked (an imported original): keep the stored text whatever
    /// <see cref="ContentHtml"/> carries, also when the document was converted in the meantime.</summary>
    public bool KeepContent { get; set; }

    /// <summary>Clearance level; null takes the default on a new document and keeps a stored one.</summary>
    public DocumentClassification? Classification { get; set; }

    /// <summary>Why the secrecy level is loosened; required by the service when the audience widens.</summary>
    public string? SecrecyReason { get; set; }

    /// <summary>SAP list of the document; null leaves a stored list unchanged, an empty one is refused.</summary>
    public IReadOnlyList<string>? SapAgentIds { get; set; }

    /// <summary>When set, the document is taskforce-internal (created from a taskforce's sources).</summary>
    public string? OwnerTaskforceId { get; set; }
}
