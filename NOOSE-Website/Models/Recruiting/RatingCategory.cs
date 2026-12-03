namespace NOOSE_Website.Models.Recruiting;

/// <summary>One category of the oral application rating sheet.</summary>
public sealed record RatingCategory(string Id, string Name, int Order, bool Archived);

/// <summary>Average of one category across all sheets that rated it.</summary>
public sealed record RatingCategoryScore(string CategoryId, string Name, bool Archived, double Average, int Count);

/// <summary>Category averages, the total over active categories and the number of raters.</summary>
public sealed record RatingSummary(IReadOnlyList<RatingCategoryScore> Categories, double? Total, int RaterCount);
