using System.Globalization;

namespace NOOSE_Website.E2E;

/// <summary>Computed style and box of one element, as the browser shows it.</summary>
public sealed record ShownElement(string Font, double SizePx, string Weight, string Color, double Left, double Top, double Height);

/// <summary>Expected look of one element at 1440×900; a null field is not checked.</summary>
public sealed record MockupValue(
    string Page, string Selector, string? Font = null, double? SizePx = null, string? Weight = null, string? Color = null,
    double? Left = null, double? Top = null, double? Height = null)
{
    private const double PositionTolerance = 1;
    private const double SizeTolerance = 0.1;

    /// <summary>Pages without this element.</summary>
    public string[] NotOn { get; init; } = [];

    /// <summary>One line per field that is off, or one line naming the missing selector.</summary>
    public IEnumerable<string> Differences(ShownElement? shown)
    {
        if (shown is null)
        {
            yield return $"{Selector}: missing";
            yield break;
        }
        if (Font is not null && !string.Equals(Font, shown.Font, StringComparison.OrdinalIgnoreCase))
            yield return Line("font", Font, shown.Font);
        if (SizePx is { } size && Math.Abs(size - shown.SizePx) > SizeTolerance)
            yield return Line("size", size, shown.SizePx);
        if (Weight is not null && Weight != shown.Weight)
            yield return Line("weight", Weight, shown.Weight);
        if (Color is not null && Color != shown.Color)
            yield return Line("colour", Color, shown.Color);
        if (Left is { } left && Math.Abs(left - shown.Left) > PositionTolerance)
            yield return Line("left", left, shown.Left);
        if (Top is { } top && Math.Abs(top - shown.Top) > PositionTolerance)
            yield return Line("top", top, shown.Top);
        if (Height is { } height && Math.Abs(height - shown.Height) > PositionTolerance)
            yield return Line("height", height, shown.Height);
    }

    private string Line(string field, object expected, object actual)
        => string.Create(CultureInfo.InvariantCulture, $"{Selector}: {field} is {actual}, expected {expected}");
}

/// <summary>The measured values each rebuilt page has to show.</summary>
public static class MockupValues
{
    /// <summary>Rows with this page are checked everywhere.</summary>
    private const string Everywhere = "all";

    private const string Flex = "Roboto Flex";
    private const string Inter = "Inter";
    private const string Grotesk = "Space Grotesk";
    private const string Near = "rgb(250, 250, 251)";
    private const string Mid = "rgb(132, 132, 139)";

    public static IReadOnlyList<MockupValue> All { get; } =
    [
        new(Everywhere, "#kopf", Left: 0, Top: 0, Height: 100),
        new(Everywhere, ".marke", Flex, 28, "800", Near, Left: 32, Top: 12, Height: 40),
        new(Everywhere, "#zeile-1 .an", Flex, 17, "740", Near, Top: 12, Height: 40) { NotOn = ["/suche"] },
        new(Everywhere, "#zeile-1 button:not(.an)", Flex, 17, "500", Mid, Top: 12, Height: 40),
        new(Everywhere, "#zeile-2 .an", Flex, 15, "740", Near, Top: 52, Height: 34) { NotOn = ["/aktivitaeten", "/aktivitaeten/{id}", "/dashboard", "/meine-schicht", "/schusswaffengebrauch", "/suche"] },
        new(Everywhere, "#register > :first-child", Left: 32, Top: 124),
        new(Everywhere, "#register li a", Inter, 15, "400", Left: 32, Height: 24) { NotOn = ["/operationen", "/einsatzalarme", "/informanten", "/schusswaffengebrauch", "/vorgaenge", "/taskforces", "/anordnungen", "/drogenrouten", "/aufgaben", "/aktivitaeten", "/ermittlungshinweise", "/graph", "/suche", "/funk", "/watchlist"] },
        new(Everywhere, "#register h2", Grotesk, 11.2, "600", Mid, Left: 32) { NotOn = ["/dashboard", "/bewerbungen/{id}", "/kasse", "/finanzierungen", "/verpflegung", "/abmeldungen", "/tests"] },
        new(Everywhere, "main", Left: 296),
        new(Everywhere, ".leiste", Left: 0, Top: 848, Height: 52),

        new("/personen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/personen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/personen", ".zeile .stufe", Inter, 15, "400"),
        new("/personen", ".zeile .wo", Inter, 15, "400"),
        new("/personen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/operationen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/operationen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/operationen", ".zeile .stufe", Inter, 15, "400"),
        new("/operationen", ".zeile .wo", Inter, 15, "400"),
        new("/operationen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/einsatzalarme", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/einsatzalarme", ".zeile .name", Flex, 33.44, Left: 296),
        new("/einsatzalarme", ".zeile .stufe", Inter, 15, "400"),
        new("/einsatzalarme", ".zeile .wo", Inter, 15, "400"),
        new("/einsatzalarme", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/bewerbungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/bewerbungen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/bewerbungen", ".zeile .stufe", Inter, 15, "400"),
        new("/bewerbungen", ".zeile .wo", Inter, 15, "400"),
        // the status line stands above the search
        new("/bewerbungen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/fraktionen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/fraktionen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/fraktionen", ".zeile .stufe", Inter, 15, "400"),
        new("/fraktionen", ".zeile .wo", Inter, 15, "400"),
        new("/fraktionen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/fraktionen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/fraktionen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/fraktionen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/fraktionen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/personengruppen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/personengruppen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/personengruppen", ".zeile .stufe", Inter, 15, "400"),
        new("/personengruppen", ".zeile .wo", Inter, 15, "400"),
        new("/personengruppen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/personengruppen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/personengruppen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/personengruppen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/personengruppen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/parteien", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/parteien", ".zeile .name", Flex, 33.44, Left: 296),
        new("/parteien", ".zeile .stufe", Inter, 15, "400"),
        new("/parteien", ".zeile .wo", Inter, 15, "400"),
        new("/parteien", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/parteien/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/parteien/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/parteien/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/parteien/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/drogenrouten", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/drogenrouten", ".zeile .name", Flex, 33.44, Left: 296),
        new("/drogenrouten", ".zeile .stufe", Inter, 15, "400"),
        new("/drogenrouten", ".zeile .wo", Inter, 15, "400"),
        new("/drogenrouten", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/drogenrouten/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/drogenrouten/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/drogenrouten/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/drogenrouten/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/vorgaenge", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/vorgaenge", ".zeile .name", Flex, 33.44, Left: 296),
        new("/vorgaenge", ".zeile .stufe", Inter, 15, "400"),
        new("/vorgaenge", ".zeile .wo", Inter, 15, "400"),
        new("/vorgaenge", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/vorgaenge/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/vorgaenge/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/vorgaenge/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/vorgaenge/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/ermittlungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/ermittlungen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/ermittlungen", ".zeile .stufe", Inter, 15, "400"),
        new("/ermittlungen", ".zeile .wo", Inter, 15, "400"),
        new("/ermittlungen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/ermittlungen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/ermittlungen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/ermittlungen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/ermittlungen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/taskforces", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/taskforces", ".zeile .name", Flex, 33.44, Left: 296),
        new("/taskforces", ".zeile .stufe", Inter, 15, "400"),
        new("/taskforces", ".zeile .wo", Inter, 15, "400"),
        new("/taskforces", ".suche .feld", Inter, 16, "400", Near, Left: 296, Top: 197, Height: 48),

        new("/taskforces/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/taskforces/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/taskforces/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/taskforces/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/asservatenkammer?ansicht=liste", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/asservatenkammer?ansicht=liste", ".zeile .name", Flex, 33.44, Left: 296),
        new("/asservatenkammer?ansicht=liste", ".zeile .stufe", Inter, 15, "400"),
        new("/asservatenkammer?ansicht=liste", ".zeile .wo", Inter, 15, "400"),
        // the question may take two lines
        new("/asservatenkammer?ansicht=liste", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/anordnungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/anordnungen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/anordnungen", ".zeile .stufe", Inter, 15, "400"),
        new("/anordnungen", ".zeile .wo", Inter, 15, "400"),
        // the question may take two lines
        new("/anordnungen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/anordnungen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/anordnungen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/anordnungen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/anordnungen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/fahndung", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/fahndung", ".zeile .name", Flex, 33.44, Left: 296),
        new("/fahndung", ".zeile .stufe", Inter, 15, "400"),
        new("/fahndung", ".zeile .wo", Inter, 15, "400"),
        new("/fahndung", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/hinweise", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/hinweise", ".zeile .name", Flex, 33.44, Left: 296),
        new("/hinweise", ".zeile .stufe", Inter, 15, "400"),
        new("/hinweise", ".zeile .wo", Inter, 15, "400"),
        new("/hinweise", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/informanten", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/informanten", ".zeile .name", Flex, 33.44, Left: 296),
        new("/informanten", ".zeile .stufe", Inter, 15, "400"),
        new("/informanten", ".zeile .wo", Inter, 15, "400"),
        new("/informanten", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/informanten/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/informanten/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/informanten/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/informanten/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/entfuehrungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/entfuehrungen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/entfuehrungen", ".zeile .stufe", Inter, 15, "400"),
        new("/entfuehrungen", ".zeile .wo", Inter, 15, "400"),
        new("/entfuehrungen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/entfuehrungen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/entfuehrungen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/entfuehrungen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/entfuehrungen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/schusswaffengebrauch", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/schusswaffengebrauch", ".zeile .name", Flex, 33.44, Left: 296),
        new("/schusswaffengebrauch", ".zeile .wo", Inter, 15, "400"),
        new("/schusswaffengebrauch", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/brett", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/brett", ".zeile .name", Flex, 33.44, Left: 296),
        new("/brett", ".zeile .wo", Inter, 15, "400"),
        new("/brett", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/aktivitaeten", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/aktivitaeten", ".zeile .name", Flex, 33.44, Left: 296),
        new("/aktivitaeten", ".zeile .wo", Inter, 15, "400"),
        new("/aktivitaeten", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/meine-schicht", "main h1", Flex, 64, Color: Near, Left: 296),
        new("/meine-schicht", ".kern", Flex, 21, "500", Near, Left: 296),

        new("/aufgaben", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/aufgaben", ".brett h2", Flex, 18, "640", Near, Left: 296),

        new("/aufgaben/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/aufgaben/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/aufgaben/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/tests", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/funk", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/funk", ".zeile .name", Flex, 33.44, Left: 296),
        new("/funk", ".zeile .wo", Inter, 15, "400"),
        new("/funk", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),
        new("/wiedervorlagen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/wiedervorlagen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/wiedervorlagen", ".zeile .wo", Inter, 15, "400"),
        new("/wiedervorlagen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),
        new("/watchlist", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/watchlist", ".zeile .name", Flex, 33.44, Left: 296),
        new("/watchlist", ".zeile .wo", Inter, 15, "400"),
        new("/watchlist", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),
        new("/personal", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/personal", ".brett h2", Flex, 18, "640", Near, Left: 296),

        new("/personal/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/personal/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/personal/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/brett/{id}", "main h1", Flex, 49.28, "500", Near, Left: 296),

        new("/aktivitaeten/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/aktivitaeten/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/aktivitaeten/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/kasse", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/kasse", ".tageswert b", Flex, 72, "640", Near, Left: 296),

        new("/kasse/buchung/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/kasse/buchung/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/kasse/buchung/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/finanzierungen", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/finanzierungen", ".tageswert b", Flex, 72, "640", Near, Left: 296),

        new("/finanzierungen/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/finanzierungen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/finanzierungen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/verpflegung", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/verpflegung", ".kern", Flex, 21, "500", Near, Left: 296),

        new("/verpflegung/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/verpflegung/{id}", ".kern", Flex, 21, "500", Near, Left: 296),

        new("/abmeldungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/abmeldungen", ".kern", Flex, 21, "500", Near, Left: 296),

        // the question is small here, the one who waits stands large below it
        new("/admin/freigaben", "main h1", Flex, 32, "500", Left: 296),
        new("/admin/freigaben", ".gesuch", Flex, Weight: "640", Color: Near, Left: 296),
        new("/admin/freigaben", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/admin/freigaben", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/admin/agenten", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/admin/agenten", ".zeile .name", Flex, 33.44, Left: 296),
        new("/admin/agenten", ".zeile .wo", Inter, 15, "400"),
        new("/admin/agenten", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/tickets", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/tickets", ".zeile .name", Flex, 33.44, Left: 296),
        new("/tickets", ".zeile .wo", Inter, 15, "400"),
        new("/tickets", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/papierkorb", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/papierkorb", ".zeile .name", Flex, 33.44, Left: 296),
        new("/papierkorb", ".zeile .wo", Inter, 15, "400"),
        new("/papierkorb", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/tickets/{id}", "main h1", Flex, Color: Near, Left: 296),
        new("/tickets/{id}", ".ticket-lage .kern", Flex, Weight: "500", Color: Near),
        new("/tickets/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/statistik", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/statistik", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/statistik", ".zahlen .eintrag .d", Flex, 20, "620", Near, Left: 296),

        new("/nachweis", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/nachweis", ".zeile .name", Flex, 33.44, Left: 296),
        new("/nachweis", ".zeile .wo", Inter, 15, "400"),
        new("/nachweis", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/ermittlungshinweise", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/ermittlungshinweise", ".kern", Flex, 21, "500", Near, Left: 296),

        new("/kalender", "main h1", Flex, 49.28, "500", Near, Left: 296),
        new("/kalender", ".monat h2", Grotesk, 11.2, "600", Mid, Left: 296),
        new("/kalender", ".tag.heute > b", Flex, 17, "700", "rgb(12, 12, 13)", Height: 28),

        new("/kalender/{id}", "main h1", Flex, Color: Near, Left: 296, Top: 128),
        new("/kalender/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/kalender/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/besprechungen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/besprechungen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/besprechungen", ".zeile .wo", Inter, 15, "400"),
        new("/besprechungen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        // the first one of the list is running and opens on its agenda
        new("/besprechungen/{id}", "main h1", Flex, 48, "640", Near, Left: 296),
        new("/besprechungen/{id}", ".folge [aria-current] span", Inter, 16, "640", Near),

        new("/praesentationen", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 124),
        new("/praesentationen", ".zeile .name", Flex, 33.44, Left: 296),
        new("/praesentationen", ".zeile .wo", Inter, 15, "400"),
        new("/praesentationen", ".suche .feld", Inter, 16, "400", Near, Left: 296, Height: 48),

        new("/praesentationen/{id}", "main h1", Flex, 36, "500", Near, Left: 296),
        new("/praesentationen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/praesentationen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),

        new("/graph", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/graph", ".kern", Flex, 18, "500", Near, Left: 296),
        new("/graph", ".netzseite .eintrag .t", Flex, 17, Color: Near, Left: 296),
        new("/graph", ".netz-griffe button", Inter, 16, "400", Left: 600),

        new("/suche", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/suche", ".suche .feld", Flex, 26, "500", Near, Left: 296, Height: 68),
        new("/suche", "h2.klein", Flex, 18, "640", Near, Left: 296),
        new("/suche", ".eintrag .t", Flex, 17, Color: Near, Left: 296),

        // the demo account may read what was asked, never ask
        new("/ki-assistent", "main h1", Flex, 49.28, "500", Near, Left: 296, Top: 128),
        new("/ki-assistent", ".frageleiste .kern", Flex, 21, "500", Near, Left: 296),

        new("/bewerbungen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/bewerbungen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/bewerbungen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/bewerbungen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/personen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/personen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/personen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/personen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/operationen/{id}", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/operationen/{id}", ".kern", Flex, 21, "500", Near, Left: 296),
        new("/operationen/{id}", ".fakten dt", Grotesk, 11.2, "600", Mid),
        new("/operationen/{id}", ".fakten dd", Inter, 16, "560", Near),

        new("/dashboard", "main h1", Flex, 82.24, Color: Near, Left: 296, Top: 128),
        new("/dashboard", ".wichtig h2", Flex, 18, "640", Near, Left: 296),
        new("/dashboard", ".wichtig i", Left: 296, Height: 8),
        new("/dashboard", ".werte b", Flex, 36, Color: Near),
        new("/dashboard", ".eintrag .t", Flex, 17, Color: Near),
    ];

    /// <summary>The shared rows plus the rows of this page.</summary>
    public static IReadOnlyList<MockupValue> For(string page)
        => All.Where(v => (v.Page == Everywhere || v.Page == page) && !v.NotOn.Contains(page)).ToList();
}
