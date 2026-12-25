namespace NOOSE_Website.Models.Enums;

/// <summary>Where the items of an evidence protocol were found.</summary>
public enum EvidenceOrigin
{
    /// <summary>In a vehicle.</summary>
    Vehicle = 0,
    /// <summary>On a person.</summary>
    Person = 1,
}

/// <summary>Display labels.</summary>
public static class EvidenceOriginDisplay
{
    public static string Name(EvidenceOrigin origin) => origin switch
    {
        EvidenceOrigin.Vehicle => "Fahrzeug",
        EvidenceOrigin.Person => "Person",
        _ => "—",
    };
}
