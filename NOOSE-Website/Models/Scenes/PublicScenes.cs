using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the public pages, made of published values only.</summary>
public static class PublicScenes
{
    /// <summary>The name of the agency out of dots.</summary>
    public static Scene Wordmark { get; } = new("statistik",
        new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = "schriftzug" });

    /// <summary>What a notice shows: its published photo, the thing itself, else the question mark.</summary>
    /// <remarks>Never a portrait from the record: how a person looks is not part of a publication.</remarks>
    public static Scene Notice(PublicWantedKind kind, string caseNumber, string name, bool hasPhoto) => kind switch
    {
        _ when hasPhoto => Scenes.Photo(PhotoPath(caseNumber), name),
        PublicWantedKind.Fahrzeug => Scenes.Figure("wagen"),
        PublicWantedKind.Waffe => Scenes.Figure("waffe"),
        _ => Scenes.Figure("frage"),
    };

    /// <summary>The one anonymous address of a published photo.</summary>
    public static string PhotoPath(string caseNumber) => $"/gesucht/{Uri.EscapeDataString(caseNumber)}/foto";

    /// <summary>The ring fills with the danger, the published name of the level stands in it.</summary>
    public static Scene Situation(PublicSituationLevel level)
    {
        var filled = (int)(level + 1) * 100 / PublicSituationLevelDisplay.All.Count;
        // "DEFCON 3" is too long for the middle, its number is not
        return Scenes.Ring(filled, [filled], 0, PublicSituationLevelDisplay.Name(level).Split(' ')[^1]);
    }

    /// <summary>A place on a hazard list: the ring fills with the published level, the rank stands in it.</summary>
    public static Scene Hazard(HazardLevel level, int rank)
        => Scenes.Ring((int)level * 25, [(int)level * 25], 0, rank.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("de-DE")));

    /// <summary>Share of closed notices, or the eye while one of the two figures is not published.</summary>
    public static Scene Closed(PublicStatistics numbers)
    {
        if (numbers is not { OpenNotices: { } open, CapturedNotices: { } captured } || open + captured == 0)
        {
            return Scenes.Figure("auge");
        }
        var share = (int)Math.Round(captured * 100d / (open + captured));
        return Scenes.Ring(share, [share], 0, $"{share} %");
    }

    /// <summary>The first page of a published text.</summary>
    public static Scene Page(string kind, string title, string? meta, string? text, string? href = null, bool turned = false)
        => Scenes.Paper(kind, title, meta, LinkPreviewText.Summary(text), turned, href);
}
