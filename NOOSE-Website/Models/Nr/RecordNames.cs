namespace NOOSE_Website.Models.Nr;

/// <summary>Names of records as a line shows them.</summary>
public static class RecordNames
{
    /// <summary>"Dante Okafor (FIB-P-2026-0002)" without its case number; other brackets stay.</summary>
    public static string Short(string name)
        => name.EndsWith(')') && name.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var at
            && name[at..].Contains('-') && !name[(at + 2)..].Contains(' ')
            ? name[..at]
            : name;
}
