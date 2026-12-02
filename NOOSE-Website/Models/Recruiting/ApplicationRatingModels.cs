namespace NOOSE_Website.Models.Recruiting;

/// <summary>One stored rating sheet as shown on the application.</summary>
public sealed record RatingSheetView(string RaterId, string RaterName, IReadOnlyDictionary<string, int> Scores, DateTime? ModifiedAt);

/// <summary>What the viewer may see of an application's ratings; results stay hidden until they rated.</summary>
public sealed record ApplicationRatingView(
    IReadOnlyList<RatingCategory> Categories,
    int RaterCount,
    bool Revealed,
    bool MayRate,
    RatingSheetView? MySheet,
    RatingSummary? Summary,
    IReadOnlyList<RatingSheetView>? Sheets);

/// <summary>Rating count and, once revealed to the viewer, the total for the application list.</summary>
public sealed record ApplicationScoreCell(int RaterCount, double? Total);
