using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Components.Layout.Shell;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>What an anonymous visitor receives: the frame, its own files, and no trace of what is off or inside.</summary>
public sealed class VisitorPageTests(UnmatchedRouteTests.Site site) : IClassFixture<UnmatchedRouteTests.Site>
{
    [Fact]
    public async Task A_visitor_loads_the_small_set_only()
    {
        using var response = await site.Client.GetAsync("/gibt-es-nicht");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("nr/amt-grund.css", body);
        Assert.Contains("nr/amt.css", body);
        Assert.Contains("nr/amt.js", body);
        Assert.Contains("data-enhance-nav=\"false\"", body);
        foreach (var inside in new[]
                 {
                     "nullradix.css", "app.css", "NOOSE-Website.styles.css", "MudBlazor", "blazor.web.js", "buehne.js", "bedienung.js", "fluid.js",
                     "kammer", "marken.js", "nooseEntwuerfe", "components-reconnect-modal", "Mein Bereich", "/dashboard", "/Account/Logout",
                 })
        {
            Assert.DoesNotContain(inside, body);
        }
    }

    private static BunitContext Stage(PublicModuleSnapshot snapshot, bool signedIn = false)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var modules = Substitute.For<IPublicModuleService>();
        modules.GetAsync(Arg.Any<CancellationToken>()).Returns(snapshot);
        context.Services.AddSingleton(modules);
        context.Services.AddSingleton(Substitute.For<INotificationService>());
        context.Services.AddSingleton<NOOSE_Website.Infrastructure.Notifications.NotificationBroadcaster>();
        var user = context.AddAuthorization();
        if (signedIn)
        {
            user.SetAuthorized("Buerger");
        }
        return context;
    }

    private static PublicModuleSnapshot On(bool killSwitch, params string[] keys)
        => new(killSwitch, PublicModules.All.Select(m => new PublicModuleState(m.Key, m.Label, m.Description, m.Icon, m.NavRoute, m.Group,
            m.SortOrder, keys.Contains(m.Key), m.DefaultOfflineText, m.Available)).ToList());

    private static readonly RenderFragment Page = b => b.AddMarkupContent(0, "<h1>Seite</h1>");

    [Fact]
    public async Task A_module_that_is_off_leaves_no_trace_in_the_frame()
    {
        await using var context = Stage(On(false, PublicModules.Press));

        var frame = context.Render<PublicFrame>(p => p.Add(f => f.ChildContent, Page));

        Assert.Contains("/presse", frame.Markup);
        foreach (var module in PublicModules.All.Where(m => m.NavRoute is not null && m.Key != PublicModules.Press))
        {
            Assert.DoesNotContain($"\"{module.NavRoute}\"", frame.Markup);
        }
        // no way in while nobody may register
        Assert.DoesNotContain("Anmelden", frame.Markup);
        Assert.DoesNotContain("Abgeschaltet", frame.Markup);
    }

    [Fact]
    public async Task The_kill_switch_says_so_first_and_lists_nothing()
    {
        await using var context = Stage(On(true, PublicModules.Press, PublicModules.Tips, PublicModules.PublicSearch, PublicModules.CitizenRegistration));

        var frame = context.Render<PublicFrame>(p => p.Add(f => f.ChildContent, Page).Add(f => f.ShowsOutage, true));

        Assert.Contains("Abgeschaltet", frame.Find("main > :first-child").TextContent);
        Assert.Equal(["/"], frame.FindAll("#nav a").Select(a => a.GetAttribute("href")));
        Assert.Empty(frame.FindAll(".kopf-rechts > *"));
        Assert.DoesNotContain("/hinweis", frame.Markup);
    }

    [Fact]
    public async Task The_frames_beside_the_public_site_keep_the_kill_switch_to_themselves()
    {
        await using var context = Stage(On(true));

        var frame = context.Render<PublicFrame>(p => p.Add(f => f.ChildContent, Page));

        Assert.DoesNotContain("Abgeschaltet", frame.Markup);
    }

    [Fact]
    public async Task A_signed_in_visitor_finds_the_own_area_and_the_way_out()
    {
        await using var context = Stage(On(false, PublicModules.CitizenRegistration), signedIn: true);

        var frame = context.Render<PublicFrame>(p => p.Add(f => f.ChildContent, Page));

        Assert.Contains("/buerger/hinweise", frame.Markup);
        Assert.Equal("/Account/Logout", frame.Find("form").GetAttribute("action"));
        Assert.DoesNotContain("Anmelden", frame.Markup);
    }

    [Fact]
    public async Task A_page_of_its_own_has_no_navigation()
    {
        await using var context = Stage(On(false, PublicModules.Press));

        var frame = context.Render<PublicFrame>(p => p.Add(f => f.ChildContent, Page).Add(f => f.Bare, true));

        Assert.Empty(frame.FindAll("#nav, .kopf-rechts"));
        Assert.DoesNotContain("/presse", frame.Markup);
        Assert.Contains("/datenschutz", frame.Markup);
    }
}
