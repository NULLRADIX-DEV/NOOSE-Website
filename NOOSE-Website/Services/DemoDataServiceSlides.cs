using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;
using SkiaSharp;

namespace NOOSE_Website.Services;

public partial class DemoDataService
{
    private const string TemplateDeck = "So sehen Folien aus";

    /// <summary>One presentation with a slide per layout, its picture drawn here.</summary>
    private async Task<int> SeedTemplateDeckAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        if (await db.Presentations.IgnoreQueryFilters().AnyAsync(p => p.Title == TemplateDeck, ct))
        {
            return 0;
        }
        var deck = new Presentation
        {
            Title = TemplateDeck,
            Description = "Jede Art von Folie einmal, mit erfundenem Inhalt.",
            Access = PresentationAccess.Public,
            OwnerId = Kranich,
        };
        (SlideLayout Layout, string? Title, string? Body)[] slides =
        [
            (SlideLayout.Title, "Nachtschicht am Hafen", "<p>Ein erfundener Einsatz in zehn Folien</p>"),
            (SlideLayout.Section, "Die Lage", "<p>Was wir vorher wussten</p>"),
            (SlideLayout.TitleText, "Drei Spuren führen zum Kai",
                "<ul><li>Zwei Lieferungen in einer Woche</li><li>Ein Wagen ohne Kennzeichen</li><li>Licht in einer Halle, die leer sein soll</li></ul>"),
            (SlideLayout.TextImageLeft, "Der Weg der Ware", "<ol><li>Ankunft per Schiff</li><li>Umladen in Halle 4</li><li>Abholung vor Sonnenaufgang</li></ol>"),
            (SlideLayout.TextImageRight, "Die Zufahrt", "<p>Nur eine Straße führt hinein. Wer sie sperrt, sperrt den ganzen Kai.</p>"),
            (SlideLayout.Image, "Plan des Hafens, von Hand gezeichnet", null),
            (SlideLayout.Number, "14", "<p>Kisten standen in der Halle, keine davon in den Papieren.</p>"),
            (SlideLayout.Quote, "Einsatzleitung, kurz vor dem Zugriff", "<p>Niemand geht allein durch Tor 2, auch wenn es offen steht.</p>"),
            (SlideLayout.TitleText, "Was eine sehr volle Folie macht", string.Concat(Enumerable.Range(1, 8).Select(n =>
                $"<p>Absatz {n} zeigt, dass kein Text verloren geht: Die Schrift wird kleiner, und bevor sie zu klein wird, teilt sich der Text in zwei Spalten.</p>"))),
            (SlideLayout.End, "Fragen?", "<p>Danke fürs Zuhören</p>"),
        ];
        db.Presentations.Add(deck);
        restamps.Add(new Restamp(typeof(Presentation), deck.Id, DateTime.UtcNow.AddDays(-20), Kranich));
        var added = 1;
        for (var i = 0; i < slides.Length; i++)
        {
            var (layout, title, body) = slides[i];
            var slide = new PresentationSlide { PresentationId = deck.Id, Sorting = i, Layout = layout, Title = title, BodyHtml = body };
            if (PresentationDisplay.HasImage(layout))
            {
                slide.ImageId = await DrawPlanAsync(db, slide.Id, ct);
            }
            db.PresentationSlides.Add(slide);
            added++;
        }
        return added;
    }

    // without a place for files the slide says that it has no picture
    private async Task<string?> DrawPlanAsync(AppDbContext db, string slideId, CancellationToken ct)
    {
        if (textImages is null)
        {
            return null;
        }
        using var surface = SKSurface.Create(new SKImageInfo(1200, 800));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(0x26, 0x2c, 0x34));
        using var fill = new SKPaint { IsAntialias = true, Color = new SKColor(0x5b, 0x66, 0x72) };
        using var line = new SKPaint { IsAntialias = true, IsStroke = true, StrokeWidth = 14, StrokeCap = SKStrokeCap.Round, Color = new SKColor(0xf4, 0xf4, 0xf0) };
        // halls along the water, one way in
        for (var i = 0; i < 6; i++)
        {
            canvas.DrawRect(90 + i * 180, 130 + i % 2 * 60, 130, 230, fill);
        }
        fill.Color = new SKColor(0x3c, 0x5a, 0x74);
        canvas.DrawRect(0, 620, 1200, 180, fill);
        (float X, float Y)[] way = [(60, 520), (330, 520), (560, 440), (820, 500), (1090, 420)];
        for (var i = 1; i < way.Length; i++)
        {
            canvas.DrawLine(way[i - 1].X, way[i - 1].Y, way[i].X, way[i].Y, line);
        }
        fill.Color = line.Color;
        foreach (var (x, y) in way)
        {
            canvas.DrawCircle(x, y, 24, fill);
        }
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        try
        {
            var row = new TextImage
            {
                EntityType = nameof(PresentationSlide),
                EntityId = slideId,
                ContentType = "image/png",
                SizeBytes = data.Size,
                FileNameSaved = await textImages.SaveAsync(data.AsStream(), "image/png", ct),
            };
            db.TextImages.Add(row);
            return row.Id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
