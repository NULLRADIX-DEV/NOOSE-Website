namespace NOOSE_Website.Models.Enums;

/// <summary>Rank ladder persisted as int, renumbered only by migration.</summary>
public enum Rank
{
    Trainee = 1,
    SpecialAgent = 2,
    SeniorSpecialAgent = 3,
    AssistantSpecialAgentInCharge = 4,
    SpecialAgentInCharge = 5,
    DeputySectionChief = 6, // leadership starts here
    SectionChief = 7,
    AssistantDirector = 8, // Board starts here
    DeputyDirector = 9,
    Director = 10,
}
