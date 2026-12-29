using System.Globalization;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Marks on photos: what is accepted, where the dots lie, how they are stored and told.</summary>
public sealed class PhotoMarkTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static PhotoMark Mark(PhotoMarkKind kind, params double[] points) => new("m", kind, points, null, "falke", Now);

    private static PhotoMarkInput Input(string? kind = "kreis", double[]? points = null, string? text = null, string? id = null)
        => new(id, kind, points ?? [0.2, 0.2, 0.6, 0.8], text);

    private static PhotoMarkSet Apply(params PhotoMarkInput[] marks) => PhotoMarkRules.Apply(PhotoMarkSet.Empty, marks, 1.5, "falke", Now);

    // ---- geometry ----

    [Theory]
    [InlineData(72, 48)]
    [InlineData(1376, 917)]
    [InlineData(375, 1500)]
    public void A_mark_spans_the_same_share_of_a_picture_of_any_size(double width, double height)
    {
        foreach (var kind in new[] { PhotoMarkKind.Circle, PhotoMarkKind.Rectangle })
        {
            var dots = PhotoMarkGeometry.Dots(Mark(kind, 0.25, 0.4, 0.75, 0.9), width, height, 4);

            Assert.InRange(dots.Min(d => d.X) / width, 0.25 - 1e-9, 0.25 + 3 / width);
            Assert.InRange(dots.Max(d => d.X) / width, 0.75 - 3 / width, 0.75 + 1e-9);
            Assert.InRange(dots.Min(d => d.Y) / height, 0.4 - 1e-9, 0.4 + 3 / height);
            Assert.InRange(dots.Max(d => d.Y) / height, 0.9 - 3 / height, 0.9 + 1e-9);
        }
    }

    [Fact]
    public void The_dots_of_an_ellipse_lie_evenly()
    {
        var dots = PhotoMarkGeometry.Dots(Mark(PhotoMarkKind.Circle, 0.05, 0.4, 0.95, 0.6), 1000, 1000, 10);
        var gaps = dots.Select((d, i) => (d, Next: dots[(i + 1) % dots.Count]))
            .Select(p => Math.Sqrt(Math.Pow(p.Next.X - p.d.X, 2) + Math.Pow(p.Next.Y - p.d.Y, 2))).ToList();

        Assert.InRange(gaps.Min(), 9, 10.5);
        Assert.InRange(gaps.Max(), 9, 10.5);
    }

    [Theory]
    [InlineData(0.1, 0.5, 0.9, 0.5)]
    [InlineData(0.9, 0.5, 0.1, 0.5)]
    [InlineData(0.5, 0.9, 0.5, 0.1)]
    [InlineData(0.2, 0.2, 0.8, 0.7)]
    public void An_arrow_turns_with_its_ends_and_its_head_stays_behind_the_tip(double x1, double y1, double x2, double y2)
    {
        var dots = PhotoMarkGeometry.Dots(Mark(PhotoMarkKind.Arrow, x1, y1, x2, y2), 400, 400, 8);
        var (dx, dy) = ((x2 - x1) * 400, (y2 - y1) * 400);
        var length = Math.Sqrt(dx * dx + dy * dy);
        double Along((double X, double Y) d) => ((d.X - x1 * 400) * dx + (d.Y - y1 * 400) * dy) / length;
        double Beside((double X, double Y) d) => ((d.X - x1 * 400) * dy - (d.Y - y1 * 400) * dx) / length;

        Assert.Equal(0, dots.Min(Along), 6);
        Assert.Equal(length, dots.Max(Along), 6);
        Assert.Equal(dots.Max(Beside), -dots.Min(Beside), 6);
        Assert.InRange(dots.Max(Beside), 15, 40);
    }

    // values from marken.js
    [Theory]
    [InlineData(PhotoMarkKind.Circle, 110, 66, 141.1905, 142.4443, 62425.000)]
    [InlineData(PhotoMarkKind.Arrow, 61, 36, 425.6, 316.8, 38198.218)]
    [InlineData(PhotoMarkKind.Rectangle, 138, 82, 411.4286, 405, 78315.000)]
    public void The_server_places_the_dots_like_the_script(PhotoMarkKind kind, int count, int at, double x, double y, double sum)
    {
        var dots = PhotoMarkGeometry.Dots(Mark(kind, 0.1, 0.2, 0.7, 0.9), 800, 450, 11.5);

        Assert.Equal(count, dots.Count);
        Assert.Equal((x, y), (Math.Round(dots[at].X, 4), Math.Round(dots[at].Y, 4)));
        Assert.Equal(sum, dots.Sum(d => d.X + d.Y), 2);
    }

    [Fact]
    public void The_tiny_picture_of_a_list_stays_small_on_the_page()
    {
        var set = Apply(Enumerable.Range(0, 20).Select(_ => Input("rechteck", [0, 0, 1, 1])).ToArray());

        Assert.InRange(PhotoMarkGeometry.Path(set, 72, 48, 5.6).Length, 1, 20_000);
        Assert.StartsWith("M0 0h.01", PhotoMarkGeometry.Path(set, 72, 48, 5.6), StringComparison.Ordinal);
    }

    [Fact]
    public void Grain_scatters_finely_beside_the_line_and_the_bed_follows_it()
    {
        var set = Apply(Input("rechteck", [0.25, 0.25, 0.75, 0.75]));

        var grain = PhotoMarkGeometry.Path(set, 360, 240, 0.7, 3.6).Split('M', StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Split(' ', 'h')).Select(d => (X: double.Parse(d[0], CultureInfo.InvariantCulture), Y: double.Parse(d[1], CultureInfo.InvariantCulture))).ToList();

        Assert.True(grain.Count > 800, $"only {grain.Count} dots");
        Assert.All(grain, d => Assert.InRange(Math.Min(Math.Min(Math.Abs(d.X - 90), Math.Abs(d.X - 270)), Math.Min(Math.Abs(d.Y - 60), Math.Abs(d.Y - 180))), 0, 1.9));
        Assert.True(grain.Distinct().Count() > grain.Count * 0.7);
        Assert.Equal("M90 60H270V180H90Z", PhotoMarkGeometry.Outline(set, 360, 240, 26));
    }

    [Fact]
    public void Kind_points_text_author_and_time_are_stored()
    {
        var mark = Assert.Single(PhotoMarkSet.Parse(Apply(Input("pfeil", [0.123456, 1, 0.5, 0], "  Narbe  ")).Stored()).Marks);

        Assert.Equal((PhotoMarkKind.Arrow, "Narbe", "falke", Now), (mark.Kind, mark.Text, mark.AuthorId, mark.At.ToUniversalTime()));
        Assert.Equal([0.1235, 1, 0.5, 0], mark.Points);
    }

    public static TheoryData<string, double[]?> Refused => new()
    {
        { "stern", [0.1, 0.1, 0.5, 0.5] },
        { "kreis", null },
        { "kreis", [0.1, 0.1, 0.5] },
        { "kreis", [-0.01, 0.1, 0.5, 0.5] },
        { "rechteck", [0.1, 0.1, 1.01, 0.5] },
        { "kreis", [0.1, 0.1, double.NaN, 0.5] },
        { "pfeil", [0.1, 0.1, double.PositiveInfinity, 0.5] },
        { "kreis", [0.5, 0.1, 0.1, 0.5] },
        { "rechteck", [0.1, 0.1, 0.5, 0.1] },
        { "pfeil", [0.1, 0.1, 0.1, 0.1] },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_shape_outside_the_rules_is_refused(string kind, double[]? points)
        => Assert.Throws<InvalidOperationException>(() => PhotoMarkRules.Apply(PhotoMarkSet.Empty, [new(null, kind, points, null)], 1.5, "falke", Now));

    [Fact]
    public void Twenty_marks_fit_and_not_one_more()
    {
        Assert.Equal(20, Apply(Enumerable.Repeat(Input(), 20).ToArray()).Marks.Count);
        Assert.Throws<InvalidOperationException>(() => Apply(Enumerable.Repeat(Input(), 21).ToArray()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(1000)]
    public void A_picture_without_a_real_ratio_is_refused(double ratio)
        => Assert.Throws<InvalidOperationException>(() => PhotoMarkRules.Apply(PhotoMarkSet.Empty, [Input()], ratio, "falke", Now));

    [Fact]
    public void A_text_is_short_and_has_one_line()
    {
        Assert.Equal(60, Assert.Single(Apply(Input(text: new string('x', 60))).Marks).Text!.Length);
        Assert.Throws<InvalidOperationException>(() => Apply(Input(text: new string('x', 61))));
        Assert.Throws<InvalidOperationException>(() => Apply(Input(text: "oben\nunten")));
    }

    [Fact]
    public void An_untouched_mark_keeps_its_author_and_time()
    {
        var before = Apply(Input(text: "Narbe"), Input("rechteck"));
        var (kept, moved) = (before.Marks[0], before.Marks[1]);

        var after = PhotoMarkRules.Apply(before,
            [new(kept.Id, "kreis", kept.Points, "Narbe"), new(moved.Id, "rechteck", [0.3, 0.3, 0.6, 0.8], null), new(kept.Id, "kreis", kept.Points, null)],
            1.5, "adler", Now.AddDays(1));

        Assert.Equal(kept, after.Marks[0]);
        Assert.Equal((moved.Id, "adler", Now.AddDays(1)), (after.Marks[1].Id, after.Marks[1].AuthorId, after.Marks[1].At));
        Assert.Equal(3, after.Marks.Select(m => m.Id).Distinct().Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"ratio":1.5}""")]
    [InlineData("""{"ratio":1.5,"marks":[{"id":"a","kind":"circle","points":[0,0,9,9],"at":"2026-12-28T12:00:00Z"}]}""")]
    public void Broken_text_is_no_mark(string? stored) => Assert.Empty(PhotoMarkSet.Parse(stored).Marks);

    [Fact]
    public void No_mark_is_stored_as_nothing()
    {
        Assert.Null(Apply().Stored());
        Assert.Null(PhotoMarkSet.Stamp(null));
        Assert.NotEqual(PhotoMarkSet.Stamp(Apply(Input()).Stored()), PhotoMarkSet.Stamp(Apply(Input("pfeil")).Stored()));
    }

    [Fact]
    public void The_browser_never_gets_author_or_time()
    {
        var scene = Scenes.Marked(Scenes.Photo("/dateien/personen/foto/1"), Apply(Input(text: "Narbe \"<b>")), "PersonPhoto/1", "abc").ToAttribute();

        Assert.Contains("\"marken\"", scene, StringComparison.Ordinal);
        Assert.DoesNotContain("falke", scene, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-12", scene, StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_without_marks_and_key_stays_as_it_was()
    {
        var photo = Scenes.Photo("/dateien/personen/foto/1");

        Assert.Same(photo, Scenes.Marked(photo, PhotoMarkSet.Empty));
        Assert.DoesNotContain("marken", Scenes.Marked(photo, PhotoMarkSet.Empty, "PersonPhoto/1").ToAttribute(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_history_tells_the_marks_in_words()
    {
        var stored = System.Text.Json.JsonSerializer.Serialize(Apply(Input(text: "Narbe"), Input("pfeil")).Stored());

        var change = Assert.Single(AuditDisplay.Parse($$"""{"PhotoMarks":[null,{{stored}}]}""", entityType: "PersonPhoto"));

        Assert.Equal(("Markierungen", "—", "Kreis (Narbe), Pfeil"), (change.Field, change.Alt, change.New));
    }
}
