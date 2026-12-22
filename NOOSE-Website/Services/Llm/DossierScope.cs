using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>The scope a cached dossier brief is generated at.</summary>
public static class DossierScope
{
    /// <summary>Exactly the audience of the root record, nothing wider.</summary>
    /// <remarks>Cached once; built at minimum privilege.</remarks>
    public static ViewerScope ForRecord(DocumentClassification rootLevel)
        => new(
            MayClassifiedRead: rootLevel == DocumentClassification.Leadership,
            MayAllTaskforces: false,
            MeId: null,
            PartnerAgency: null,
            IsTru: rootLevel == DocumentClassification.Tru,
            IsHrb: rootLevel == DocumentClassification.Hrb,
            Clearance: ClearanceScope.Everyone with
            {
                SeesAll = rootLevel == DocumentClassification.Leadership,
                HasRap = rootLevel == DocumentClassification.Tru,
                HasAap = rootLevel == DocumentClassification.Hrb,
                Department = DocumentClassificationRules.DepartmentOf(rootLevel),
            });
}
