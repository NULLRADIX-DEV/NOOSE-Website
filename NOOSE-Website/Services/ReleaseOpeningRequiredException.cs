namespace NOOSE_Website.Services;

/// <summary>A FAP record would go outside; the caller confirms the lower level and tries again.</summary>
public sealed class ReleaseOpeningRequiredException(int records = 1) : InvalidOperationException(records == 1
    ? "Diese Akte steht auf FAP. Mit der Freigabe wird sie auf „Offen“ gestuft."
    : $"{records} Akten stehen auf FAP. Mit der Freigabe werden sie auf „Offen“ gestuft.");
