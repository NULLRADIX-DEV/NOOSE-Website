namespace NOOSE_Website.Models.Enums;

/// <summary>Clearance level of a record; the numbers 0–3 were stored before the rework.</summary>
public enum DocumentClassification
{
    /// <summary>Open, visible to all agents.</summary>
    None = 0,

    /// <summary>EAP, the Board only.</summary>
    Leadership = 1,

    /// <summary>RAP, the HRT and single grants (stored as the legacy TRU unit).</summary>
    Tru = 2,

    /// <summary>AAP, the Administration Division and single grants (stored as the legacy HRB unit).</summary>
    Hrb = 3,

    /// <summary>FAP, every agent of the FIB, never a partner.</summary>
    Fap = 4,

    /// <summary>SAP, only the agents on the record's own list.</summary>
    Sap = 5,

    /// <summary>Members of the DOA department.</summary>
    DepartmentDoa = 6,

    /// <summary>Members of the GIU department.</summary>
    DepartmentGiu = 7,

    /// <summary>Members of the CIU department.</summary>
    DepartmentCiu = 8,
}

/// <summary>Display labels.</summary>
public static class DocumentClassificationDisplay
{
    /// <summary>Warning shown wherever a restricted level is picked or read.</summary>
    public const string ViolationHint =
        "Jede Freigabestufe ist der Sicherheitsfreigabe 5 („Top Secret“) gleichgestellt. "
        + "Verstöße können disziplinarrechtliche Maßnahmen nach § 24 Landesbeamtengesetz "
        + "und strafrechtliche Folgen nach § 86 StGB nach sich ziehen.";

    /// <summary>Full classification label.</summary>
    public static string Label(DocumentClassification classification) => classification switch
    {
        DocumentClassification.Leadership => "EAP – Executive Access Program (Board)",
        DocumentClassification.Tru => "RAP – Rescue Access Program (HRT)",
        DocumentClassification.Hrb => "AAP – Administrative Access Program (Administration)",
        DocumentClassification.Fap => "FAP – Federal Access Program (alle im FIB)",
        DocumentClassification.Sap => "SAP – Special Access Program (ausgewählte Agenten)",
        DocumentClassification.DepartmentDoa => "DOA intern",
        DocumentClassification.DepartmentGiu => "GIU intern",
        DocumentClassification.DepartmentCiu => "CIU intern",
        _ => "Offen",
    };

    /// <summary>Short chip label, empty for an open record.</summary>
    public static string ChipLabel(DocumentClassification classification) => classification switch
    {
        DocumentClassification.Leadership => "EAP",
        DocumentClassification.Tru => "RAP",
        DocumentClassification.Hrb => "AAP",
        DocumentClassification.Fap => "FAP",
        DocumentClassification.Sap => "SAP",
        DocumentClassification.DepartmentDoa => "DOA intern",
        DocumentClassification.DepartmentGiu => "GIU intern",
        DocumentClassification.DepartmentCiu => "CIU intern",
        _ => string.Empty,
    };
}

/// <summary>Facts about the levels that do not depend on a viewer.</summary>
public static class DocumentClassificationRules
{
    /// <summary>Department a department level belongs to, null for every other level.</summary>
    public static Department? DepartmentOf(DocumentClassification level) => level switch
    {
        DocumentClassification.DepartmentDoa => Department.Doa,
        DocumentClassification.DepartmentGiu => Department.Giu,
        DocumentClassification.DepartmentCiu => Department.Ciu,
        _ => null,
    };

    /// <summary>Department level of a department.</summary>
    public static DocumentClassification ForDepartment(Department department) => department switch
    {
        Department.Doa => DocumentClassification.DepartmentDoa,
        Department.Giu => DocumentClassification.DepartmentGiu,
        Department.Ciu => DocumentClassification.DepartmentCiu,
        _ => throw new ArgumentOutOfRangeException(nameof(department), department, "Unknown department."),
    };

    /// <summary>Every level but Open and FAP.</summary>
    public static bool IsRestricted(DocumentClassification level) => level is not (DocumentClassification.None or DocumentClassification.Fap);

    /// <summary>Level of two merged records: Open below FAP below the rest, two different restricted levels give EAP.</summary>
    /// <remarks>The restricted levels are siblings, so only the Board surely may read both sources.</remarks>
    public static DocumentClassification Stricter(DocumentClassification a, DocumentClassification b)
    {
        if (a == b)
        {
            return a;
        }
        var (stepA, stepB) = (Step(a), Step(b));
        return stepA > stepB ? a : stepB > stepA ? b : DocumentClassification.Leadership;

        static int Step(DocumentClassification level) => level switch
        {
            DocumentClassification.None => 0,
            DocumentClassification.Fap => 1,
            _ => 2,
        };
    }

    /// <summary>May appear in a Discord channel: only Open and FAP.</summary>
    public static bool IsChannelSafe(DocumentClassification level) => level is DocumentClassification.None or DocumentClassification.Fap;
}
