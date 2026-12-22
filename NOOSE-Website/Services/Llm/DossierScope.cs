using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>The scope a cached dossier brief is generated at.</summary>
public static class DossierScope
{
    /// <summary>Exactly the audience of the root record, nothing wider.</summary>
    /// <remarks>
    /// A brief is cached once per record, so it cannot be assembled at the reader's own scope without either
    /// leaking to the narrowest reader or exploding into one row per viewer. Generating at minimum privilege
    /// keeps a single row safe for everyone who may open the record. Accepted trade-off: a cleared reader's
    /// brief may omit a link they personally could see — the record page still shows it. A SAP list says nothing about
    /// the other lists its members are on, so such a brief knows only what every agent reads. A type without a level
    /// takes <see cref="DocumentClassification.None"/>: its readers share no clearance.
    /// </remarks>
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
