using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Services;

/// <summary>Placeholders and the death tick on the record heads (polish batch 2).</summary>
public sealed class RecordPolishScanTests
{
    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Src(params string[] parts)
        => File.ReadAllText(Path.Combine([Root(), "Components", .. parts])).ReplaceLineEndings("\n");

    [Fact]
    public void Head_badge_takes_the_tick_time()
    {
        var countdown = Src("Common", "Shared", "DeathCountdown.razor");
        var badge = Src("Pages", "People", "Shared", "LifeStatusBadge.razor");
        var card = Src("Pages", "People", "Shared", "IdentityCard.razor");

        // enum and DateTime parameters count as unchanged, so the tick must arrive as a changing value
        Assert.Contains("RenderFragment<DateTime>? ChildContent", countdown, StringComparison.Ordinal);
        Assert.Contains("@ChildContent(DateTime.UtcNow)", countdown, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public DateTime? Now", badge, StringComparison.Ordinal);
        Assert.Contains("var now = Now ?? DateTime.UtcNow;", badge, StringComparison.Ordinal);
        Assert.Matches(@"<DeathCountdown [^>]*Context=""now""[^>]*>\s*<LifeStatusBadge [^>]*Now=""now""", card);
    }
}
