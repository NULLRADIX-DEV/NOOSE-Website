namespace NOOSE_Website.Services;

/// <summary>Everything the bot tells an applicant: one fixed notice per step, never a name, result or reason.</summary>
public static class ApplicantDmTexts
{
    /// <summary>Notice and portal route; both from this table only, so no free text can ever reach an applicant.</summary>
    public static (string Text, string Route) For(ApplicantDmEvent applicantEvent) => applicantEvent switch
    {
        ApplicantDmEvent.Received => ("Ihre Bewerbung beim FIB ist eingegangen.", "/portal/status"),
        ApplicantDmEvent.TestAssigned => ("Für Ihre Bewerbung ist ein Test freigegeben.", "/portal/test"),
        ApplicantDmEvent.TestExpired => ("Die Bearbeitungszeit Ihres Tests ist abgelaufen.", "/portal/status"),
        ApplicantDmEvent.NewMessage => ("Sie haben eine neue Nachricht zu Ihrer Bewerbung.", "/portal/status"),
        ApplicantDmEvent.StatusChanged => ("Es gibt einen neuen Stand zu Ihrer Bewerbung.", "/portal/status"),
        _ => throw new ArgumentOutOfRangeException(nameof(applicantEvent)),
    };
}
