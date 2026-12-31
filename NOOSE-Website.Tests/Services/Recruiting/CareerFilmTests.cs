using System.Runtime.CompilerServices;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services.Recruiting;

namespace NOOSE_Website.Tests.Services.Recruiting;

/// <summary>When the career page opens its film, and what ships with it.</summary>
public sealed class CareerFilmTests
{
    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "NOOSE-Website"));

    private static PublicJobPosting Posting(JobAudience audience)
        => new("stelle", "Stelle", null, default, audience, null, null, null, null, null, false, [], [], [], []);

    [Fact]
    public void Without_an_open_job_there_is_no_film() => Assert.False(CareerFilm.Plays([]));

    [Theory]
    [InlineData(JobAudience.External, true)]
    [InlineData(JobAudience.Former, true)]
    [InlineData(JobAudience.External | JobAudience.Agents, true)]
    [InlineData(JobAudience.Agents, false)]
    public void The_film_needs_a_job_a_visitor_can_apply_for(JobAudience audience, bool plays)
        => Assert.Equal(plays, CareerFilm.Plays([Posting(audience)]));

    [Fact]
    public void One_job_for_visitors_is_enough()
        => Assert.True(CareerFilm.Plays([Posting(JobAudience.Agents), Posting(JobAudience.External)]));

    [Theory]
    [InlineData(CareerFilm.WidePath, 20)]
    [InlineData(CareerFilm.TallPath, 20)]
    [InlineData(CareerFilm.WideStillPath, 1)]
    [InlineData(CareerFilm.TallStillPath, 1)]
    public void Films_and_stills_exist_and_stay_small(string path, int megabytes)
    {
        var file = new FileInfo(Path.Combine(Web(), "wwwroot", path));

        Assert.True(file.Exists, path);
        Assert.InRange(file.Length, 1, megabytes * 1024L * 1024L);
    }

    [Fact]
    public void The_career_page_asks_the_rule_and_loads_nothing_before_the_film_opens()
    {
        var pages = Path.Combine(Web(), "Components", "Pages", "Public");
        var film = File.ReadAllText(Path.Combine(pages, "Shared", "CareerFilmDialog.razor"));

        Assert.Contains("CareerFilm.Plays(_postings)", File.ReadAllText(Path.Combine(pages, "Karriere.razor")));
        Assert.DoesNotContain(" src=\"@Assets[CareerFilm", film);
        Assert.DoesNotContain("@onclick", film);
    }

    [Fact]
    public void The_first_time_plays_to_the_end_and_a_button_brings_the_film_back()
    {
        var pages = Path.Combine(Web(), "Components", "Pages", "Public");
        var script = File.ReadAllText(Path.Combine(Web(), "wwwroot", "nr", "film.js"));

        Assert.Contains("class=\"ueberspringen\" type=\"button\" hidden", File.ReadAllText(Path.Combine(pages, "Shared", "CareerFilmDialog.razor")));
        Assert.Contains("skip.hidden = first;", script);
        Assert.DoesNotContain("muted = true", script);
        Assert.Contains("'ended', () => { remember();", script);
        Assert.Contains("id=\"film-ansehen\"", File.ReadAllText(Path.Combine(pages, "Karriere.razor")));
    }
}
