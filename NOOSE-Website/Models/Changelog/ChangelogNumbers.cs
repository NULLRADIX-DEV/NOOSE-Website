namespace NOOSE_Website.Models.Changelog;

/// <summary>The number of a line, and the number the site stands at with it.</summary>
public static class ChangelogNumbers
{
    /// <summary>"4.0.12" of "4.0.12-antwortfeld"; null for a line written by hand.</summary>
    public static string? Of(string? seedKey)
    {
        var number = seedKey?.Split('-')[0];
        return Version.TryParse(number, out var parsed) && parsed.Build >= 0 ? number : null;
    }

    /// <summary>The highest number among the lines of a release; its own where none has one.</summary>
    public static string Of(ChangelogReleaseView release)
        => Latest(release.Entries.Select(e => e.Number ?? release.Version).DefaultIfEmpty(release.Version));

    /// <summary>The highest of several numbers; on a tie the first.</summary>
    public static string Latest(IEnumerable<string> numbers)
        => numbers.MaxBy(n => Version.TryParse(n, out var parsed) ? parsed : new Version(0, 0)) ?? string.Empty;
}
