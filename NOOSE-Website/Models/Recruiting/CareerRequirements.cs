namespace NOOSE_Website.Models.Recruiting;

/// <summary>One requirement of a posting; any alternative fulfils it too.</summary>
public sealed class CareerRequirement
{
    public string Text { get; set; } = string.Empty;
    public List<string> Alternatives { get; set; } = new();
}
