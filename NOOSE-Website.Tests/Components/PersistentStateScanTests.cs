using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Components;

/// <summary>The layout hands its prerendered state to the circuit, and the banners stay out of the prerender.</summary>
public sealed class PersistentStateScanTests
{
    private static readonly Regex PersistentSnapshot = new(
        @"\[PersistentState(\([^)]*\))?\]\s*public\s+LayoutSnapshot\?\s+\w+\s*\{\s*get;\s*set;\s*\}", RegexOptions.Compiled);

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Source(string relative)
    {
        var path = Path.Combine(SourceRoot(), relative);
        Assert.True(File.Exists(path), $"Datei nicht gefunden: {path}");
        return File.ReadAllText(path);
    }

    [Fact]
    public void Layout_state_is_declared_persistent()
    {
        Assert.Matches(PersistentSnapshot, Source("Components/Layout/MainLayout.razor"));

        // one persisted copy
        foreach (var child in new[] { "Components/Layout/Shell/ShellFavorites.razor", "Components/Layout/NotificationBell.razor" })
        {
            var text = Source(child);
            Assert.True(text.Contains("LayoutSnapshotLoader", StringComparison.Ordinal),
                $"{child} liest den Zustand des Layouts nicht über LayoutSnapshotLoader.");
            Assert.True(text.Contains("TryJoin(", StringComparison.Ordinal),
                $"{child} übernimmt den geladenen Zustand des Layouts nicht.");
        }
    }

    [Fact]
    public void Layout_snapshot_skips_the_paused_circuit_copy()
    {
        var attribute = typeof(MainLayout).GetProperty(nameof(MainLayout.Snapshot))!.GetCustomAttribute<PersistentStateAttribute>();

        Assert.NotNull(attribute);
        Assert.True(attribute.RestoreBehavior.HasFlag(RestoreBehavior.SkipLastSnapshot),
            "MainLayout übernimmt beim Fortsetzen eines Circuits einen alten Snapshot.");
    }

    [Fact]
    public void Layout_adopts_the_snapshot_in_the_interactive_branch()
        => Assert.Matches(
            new Regex(@"if \(RendererInfo\.IsInteractive\)\s*\{\s*state = await Loader\.AdoptAsync\(Snapshot,"),
            Source("Components/Layout/MainLayout.razor"));

    [Fact]
    public void Layout_stale_check_waits_for_state_and_survives_faults()
    {
        var text = Source("Components/Layout/MainLayout.razor");

        Assert.DoesNotContain("!firstRender", text, StringComparison.Ordinal);
        Assert.Matches(new Regex(@"try\s*\{[^}]*Loader\.RefreshAsync\("), text);
    }

    [Fact]
    public void Layout_takes_the_partner_flag_from_claims_before_loading()
    {
        var text = Source("Components/Layout/MainLayout.razor");
        var init = text.IndexOf("OnInitializedAsync()", StringComparison.Ordinal);
        var claim = text.IndexOf("_isPartner = user.IsPartner();", init, StringComparison.Ordinal);
        var load = text.IndexOf("await Loader.", init, StringComparison.Ordinal);

        Assert.True(claim > init && claim < load, "MainLayout setzt _isPartner erst nach dem Laden.");
        Assert.Matches(new Regex(@"_allowedPartnerTypes\s*=\s*FrozenSet<string>\.Empty;"), text);
        Assert.Contains("PartnerRoutes.LayoutGate(", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Banners_skip_data_loading_while_prerendering()
    {
        foreach (var file in new[]
                 {
                     "Components/Layout/EmergencyAlarmBanner.razor",
                     "Components/Layout/LivePresentationBanner.razor",
                     "Components/Pages/Changelog/Shared/ChangelogNewsPrompt.razor",
                     "Components/Layout/NotificationBell.razor",
                 })
        {
            Assert.True(Source(file).Contains("PrerenderGate", StringComparison.Ordinal),
                $"{file} lädt beim Prerendern, ohne PrerenderGate zu fragen.");
        }
    }

    [Fact]
    public void Snapshot_has_no_secret_fields()
    {
        var forbidden = new[] { typeof(ClaimsPrincipal), typeof(ClaimsIdentity), typeof(Claim), typeof(Agent), typeof(NavBadgeState) };
        var seen = new HashSet<Type>();
        var reached = new List<Type>();
        Walk(typeof(LayoutSnapshot), seen, reached);

        foreach (var type in reached)
        {
            Assert.DoesNotContain(type, forbidden);
        }
        var names = seen.SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)).Select(p => p.Name);
        Assert.DoesNotContain(names, n => Regex.IsMatch(n, "Token|Password|Secret|Webhook|ApiKey", RegexOptions.IgnoreCase));
    }

    // serializer-reachable types
    private static void Walk(Type type, HashSet<Type> seen, List<Type> reached)
    {
        reached.Add(type);
        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                Walk(argument, seen, reached);
            }
        }
        if (type.IsArray)
        {
            Walk(type.GetElementType()!, seen, reached);
        }
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true
            || !seen.Add(type))
        {
            return;
        }
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            Walk(property.PropertyType, seen, reached);
        }
    }
}
