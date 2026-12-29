using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Recruiting;

/// <summary>When a posting is open, for whom, and how its lists are read.</summary>
public sealed class JobPostingRulesTests
{
    private static readonly DateTime Today = new(2026, 12, 29, 15, 0, 0);

    private static JobPosting Posting(JobPostingStatus status, DateTime? deadline = null) => new() { Title = "Stelle", Status = status, Deadline = deadline };

    [Theory]
    [InlineData(JobPostingStatus.Published, null, true)]
    [InlineData(JobPostingStatus.Published, 0, true)]
    [InlineData(JobPostingStatus.Published, -1, false)]
    [InlineData(JobPostingStatus.Draft, 5, false)]
    [InlineData(JobPostingStatus.Closed, 5, false)]
    public void Only_a_published_posting_within_its_deadline_is_open(JobPostingStatus status, int? days, bool open)
        => Assert.Equal(open, JobPostingRules.IsOpen(Posting(status, days is { } d ? Today.Date.AddDays(d) : null), Today));

    [Theory]
    [InlineData(null, "Ohne Frist")]
    [InlineData(-1, "Abgelaufen")]
    [InlineData(0, "Nur noch heute")]
    [InlineData(1, "Noch 1 Tag")]
    [InlineData(14, "Noch 14 Tage")]
    [InlineData(15, "Bis 13.01.2027")]
    public void The_deadline_counts_down_at_the_end(int? days, string word)
        => Assert.Equal(word, JobPostingRules.DeadlineWord(days is { } d ? Today.Date.AddDays(d) : null, Today));

    [Theory]
    [InlineData(JobAudience.External, "Bewerber von außen", true, false)]
    [InlineData(JobAudience.Former, "Ehemalige Agenten", true, false)]
    [InlineData(JobAudience.Agents, "Agenten im Dienst", false, true)]
    [InlineData(JobAudience.External | JobAudience.Agents, "Bewerber von außen und Agenten im Dienst", true, true)]
    [InlineData(JobAudience.External | JobAudience.Former | JobAudience.Agents, "Alle", true, true)]
    public void The_audience_says_who_may_apply(JobAudience audience, string name, bool outside, bool agent)
    {
        Assert.Equal(name, JobPostingRules.Name(audience));
        Assert.Equal(outside, JobPostingRules.Admits(audience, agent: false));
        Assert.Equal(agent, JobPostingRules.Admits(audience, agent: true));
    }

    [Fact]
    public void A_line_with_oder_belongs_to_the_requirement_above()
    {
        const string text = "Ein Monat Dienst\noder drei Monate Nationalgarde\noder vier Monate beim SAMS\nAnwaltslizenz";

        var read = JobPostingRules.ReadRequirements(text);

        Assert.Equal(["Ein Monat Dienst", "Anwaltslizenz"], read.Select(r => r.Text));
        Assert.Equal(["drei Monate Nationalgarde", "vier Monate beim SAMS"], read[0].Alternatives);
        Assert.Equal(text, JobPostingRules.WriteRequirements(read));
    }

    [Fact]
    public void Lists_drop_blank_lines_and_typed_bullets()
        => Assert.Equal(["Eins", "Zwei"], JobPostingRules.Lines("• Eins\r\n\r\n  - Zwei  \n"));

    [Fact]
    public void Broken_requirements_never_break_the_page()
    {
        Assert.Empty(JobPostingRules.Requirements("{kaputt"));
        Assert.Empty(JobPostingRules.Requirements(null));
    }

    [Fact]
    public void The_form_names_what_is_wrong()
    {
        var input = new JobPostingInput { Title = "Ausbildung" };
        Assert.Null(JobPostingRules.Problem(input));

        Assert.Contains("Titel", JobPostingRules.Problem(input with { Title = " " }), StringComparison.Ordinal);
        Assert.Contains("für wen", JobPostingRules.Problem(input with { Audience = JobAudience.None }), StringComparison.Ordinal);
        Assert.Contains("Schritte", JobPostingRules.Problem(input with { Steps = "1\n2\n3\n4\n5\n6\n7" }), StringComparison.Ordinal);
        Assert.Contains("Alternativen", JobPostingRules.Problem(input with { Requirements = "a\noder b\noder c\noder d\noder e\noder f\noder g\noder h" }), StringComparison.Ordinal);
    }

    [Fact]
    public void Editing_brings_back_what_was_stored()
    {
        var posting = Posting(JobPostingStatus.Draft);
        posting.RequirementsJson = """[{"Text":"Visum","Alternatives":["Ausweis"]}]""";

        Assert.Equal("Visum\noder Ausweis", JobPostingRules.Editable(posting).Requirements);
        Assert.Equal("Visum", Assert.Single(JobPostingRules.Outward(posting, DateTime.UtcNow).Requirements).Text);
    }

    [Fact]
    public void The_outward_shape_names_no_author_and_no_id()
        => Assert.DoesNotContain(typeof(PublicJobPosting).GetProperties(),
            p => p.Name is "Id" or "Status" || p.Name.Contains("ById", StringComparison.Ordinal));
}
