using MudBlazor;

namespace NOOSE_Website.Models.Enums;

/// <summary>Department of an internal agent from Special Agent up, persisted as int.</summary>
public enum Department
{
    /// <summary>Drug Observation Administration.</summary>
    Doa = 1,
    /// <summary>Gang Investigation Unit.</summary>
    Giu = 2,
    /// <summary>Criminal Investigation Unit.</summary>
    Ciu = 3,
}

/// <summary>Display names, icons and colours of the departments.</summary>
public static class DepartmentDisplay
{
    public static string Name(Department department) => department switch
    {
        Department.Doa => "Drug Observation Administration (DOA)",
        Department.Giu => "Gang Investigation Unit (GIU)",
        Department.Ciu => "Criminal Investigation Unit (CIU)",
        _ => "—",
    };

    public static string Short(Department department) => department switch
    {
        Department.Doa => "DOA",
        Department.Giu => "GIU",
        Department.Ciu => "CIU",
        _ => "—",
    };

    /// <summary>Name with its German article.</summary>
    public static string WithArticle(Department department) => department switch
    {
        Department.Doa => "die " + Name(department),
        Department.Giu => "die " + Name(department),
        Department.Ciu => "die " + Name(department),
        _ => "—",
    };

    public static string Icon(Department department) => department switch
    {
        Department.Doa => Icons.Material.Filled.Medication,
        Department.Giu => Icons.Material.Filled.Groups,
        Department.Ciu => Icons.Material.Filled.FindInPage,
        _ => Icons.Material.Filled.HelpOutline,
    };

    public static Color Colour(Department department) => department switch
    {
        Department.Doa => Color.Success,
        Department.Giu => Color.Error,
        Department.Ciu => Color.Info,
        _ => Color.Default,
    };

    /// <summary>All departments in display order.</summary>
    public static readonly IReadOnlyList<Department> All = new[]
    {
        Department.Doa,
        Department.Giu,
        Department.Ciu,
    };
}
