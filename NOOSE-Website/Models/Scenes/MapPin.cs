namespace NOOSE_Website.Models.Scenes;

/// <summary>A named place on the stage map, both axes from 0 to 1.</summary>
public sealed record MapPin(string Name, double X, double Y);
