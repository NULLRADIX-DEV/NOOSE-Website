namespace NOOSE_Website.Models.Enums;

/// <summary>Who may see a presentation: every internal agent, one group, or the invited agents.</summary>
public enum PresentationAccess
{
    Public = 0,
    Closed = 1,
    Private = 2,
}

/// <summary>How one slide is laid out; a PDF page comes from an imported Google Slides file.</summary>
public enum SlideLayout
{
    Title = 0,
    TitleText = 1,
    TextImageLeft = 2,
    TextImageRight = 3,
    Image = 4,
    Section = 5,
    PdfPage = 6,
    Number = 7,
    Quote = 8,
    End = 9,
}

/// <summary>Whether viewers stay on the presenter's slide or may page through on their own.</summary>
public enum PresentationFollowMode
{
    Strict = 0,
    Free = 1,
}

/// <summary>The colours of a slide.</summary>
public enum SlideTone
{
    Black = 0,
    Light = 1,
    Blue = 2,
    Red = 3,
    Green = 4,
    Sand = 5,
}

/// <summary>The letters of the headings.</summary>
public enum SlideTypeface
{
    Strong = 0,
    Wide = 1,
    Narrow = 2,
    Technical = 3,
}

/// <summary>How a slide takes the place of the one before.</summary>
public enum SlideTransition
{
    Dots = 0,
    Impact = 1,
    Glitch = 2,
    Curtain = 3,
    Stripes = 4,
    Push = 5,
    Zoom = 6,
    Fade = 7,
    Cut = 8,
}

/// <summary>How fast the slides move.</summary>
public enum SlideTempo
{
    Normal = 0,
    Calm = 1,
    Fast = 2,
}

/// <summary>Where the words of a slide stand; as the layout has it unless chosen.</summary>
public enum SlideAlignment
{
    Layout = 0,
    Left = 1,
    Center = 2,
    Right = 3,
}

/// <summary>Whether the points of a slide come at once or one after the other.</summary>
public enum SlideBuild
{
    AtOnce = 0,
    Steps = 1,
}

/// <summary>Display labels.</summary>
public static class PresentationDisplay
{
    public static string Name(PresentationAccess access) => access switch
    {
        PresentationAccess.Public => "Öffentlich (alle Agenten)",
        PresentationAccess.Closed => "Geschlossen (eine Gruppe)",
        PresentationAccess.Private => "Privat (nur Eingeladene)",
        _ => "—",
    };

    public static string Name(SlideLayout layout) => layout switch
    {
        SlideLayout.Title => "Titelfolie",
        SlideLayout.TitleText => "Titel und Text",
        SlideLayout.TextImageLeft => "Bild links, Text rechts",
        SlideLayout.TextImageRight => "Text links, Bild rechts",
        SlideLayout.Image => "Nur Bild",
        SlideLayout.Section => "Kapitel",
        SlideLayout.PdfPage => "Google-Folie",
        SlideLayout.Number => "Große Zahl",
        SlideLayout.Quote => "Zitat",
        SlideLayout.End => "Schlussfolie",
        _ => "—",
    };

    public static string Name(SlideTone tone) => tone switch
    {
        SlideTone.Black => "Schwarz",
        SlideTone.Light => "Hell",
        SlideTone.Blue => "Nachtblau",
        SlideTone.Red => "Dunkelrot",
        SlideTone.Green => "Tannengrün",
        SlideTone.Sand => "Sand",
        _ => "—",
    };

    public static string Name(SlideTypeface typeface) => typeface switch
    {
        SlideTypeface.Strong => "Kräftig",
        SlideTypeface.Wide => "Breit",
        SlideTypeface.Narrow => "Schmal",
        SlideTypeface.Technical => "Technisch",
        _ => "—",
    };

    public static string Name(SlideTransition transition) => transition switch
    {
        SlideTransition.Dots => "Punkteflug",
        SlideTransition.Impact => "Einschlag",
        SlideTransition.Glitch => "Bildstörung",
        SlideTransition.Curtain => "Vorhang",
        SlideTransition.Stripes => "Streifen",
        SlideTransition.Push => "Schieben",
        SlideTransition.Zoom => "Durchflug",
        SlideTransition.Fade => "Überblenden",
        SlideTransition.Cut => "Harter Schnitt",
        _ => "—",
    };

    public static string Name(SlideTempo tempo) => tempo switch
    {
        SlideTempo.Normal => "Normal",
        SlideTempo.Calm => "Ruhig",
        SlideTempo.Fast => "Schnell",
        _ => "—",
    };

    public static string Name(SlideAlignment alignment) => alignment switch
    {
        SlideAlignment.Layout => "Wie im Aufbau",
        SlideAlignment.Left => "Links",
        SlideAlignment.Center => "Mitte",
        SlideAlignment.Right => "Rechts",
        _ => "—",
    };

    public static string Name(SlideBuild build) => build switch
    {
        SlideBuild.AtOnce => "Alles auf einmal",
        SlideBuild.Steps => "Punkt für Punkt",
        _ => "—",
    };

    public static readonly IReadOnlyList<PresentationAccess> AllAccess =
        [PresentationAccess.Public, PresentationAccess.Closed, PresentationAccess.Private];

    /// <summary>Layouts an author picks by hand; PDF pages only come from an import.</summary>
    public static readonly IReadOnlyList<SlideLayout> EditableLayouts =
        [SlideLayout.Title, SlideLayout.Section, SlideLayout.TitleText, SlideLayout.TextImageLeft, SlideLayout.TextImageRight,
         SlideLayout.Image, SlideLayout.Number, SlideLayout.Quote, SlideLayout.End];

    /// <summary>Audiences a closed presentation may target; "all" is what public means.</summary>
    public static readonly IReadOnlyList<AnnouncementAudience> ClosedAudiences =
        [AnnouncementAudience.TruUnit, AnnouncementAudience.HrbUnit, AnnouncementAudience.Taskforce,
         AnnouncementAudience.FromRank];

    public static bool HasText(SlideLayout layout) => layout is not (SlideLayout.Image or SlideLayout.PdfPage);

    /// <summary>What the two fields of the editor hold on this layout.</summary>
    public static (string Title, string Text) Fields(SlideLayout layout) => layout switch
    {
        SlideLayout.Image => ("Bildunterschrift", string.Empty),
        SlideLayout.Title or SlideLayout.Section or SlideLayout.End => ("Titel", "Untertitel"),
        SlideLayout.Number => ("Zahl", "Was sie bedeutet"),
        SlideLayout.Quote => ("Von wem", "Zitat"),
        _ => ("Titel", "Text"),
    };

    public static bool HasImage(SlideLayout layout)
        => layout is SlideLayout.TextImageLeft or SlideLayout.TextImageRight or SlideLayout.Image;

    /// <summary>Layouts of words alone, where a picture may stand behind them.</summary>
    public static bool HasBackdrop(SlideLayout layout) => HasText(layout) && !HasImage(layout);

    public static bool HasAlignment(SlideLayout layout)
        => HasText(layout) && layout is not (SlideLayout.Section or SlideLayout.Quote);

    /// <summary>Layouts whose text may come point by point.</summary>
    public static bool HasSteps(SlideLayout layout)
        => layout is SlideLayout.TitleText or SlideLayout.TextImageLeft or SlideLayout.TextImageRight;
}
