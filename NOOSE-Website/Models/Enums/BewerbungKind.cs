namespace NOOSE_Website.Models.Enums;

/// <summary>Written application with cover letter and test, or oral application without either.</summary>
public enum BewerbungKind
{
    Schriftlich = 0,
    Muendlich = 1,
}

/// <summary>Display labels for the application kind.</summary>
public static class BewerbungKindDisplay
{
    public static string Name(BewerbungKind kind) => kind switch
    {
        BewerbungKind.Muendlich => "Mündlich",
        _ => "Schriftlich",
    };
}
