namespace NOOSE_Website.Services;

/// <summary>Where a step of a procedure bar stands.</summary>
public enum ProcedureStepState
{
    Done,
    Current,
    Open,
    Stopped,
}

/// <summary>One step of a procedure bar.</summary>
public record ProcedureStep(string Label, ProcedureStepState State);
