using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Components.Layout.Shell;
using NOOSE_Website.Components.Pages.Legal;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The legal texts: open to everyone, with a list that leads to every section, and nothing of the inside.</summary>
public sealed class LegalPagesTests
{
    private static BunitContext Stage(string address, Action<BunitContext>? register = null)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.ComponentFactories.AddStub<MudThemeProvider>();
        context.ComponentFactories.AddStub<LinkPreview>();
        // before first read
        register?.Invoke(context);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return context;
    }

    private static void ListLeadsToEverySection<TPage>(string address, int sections) where TPage : IComponent
    {
        using var context = Stage(address);

        var page = context.Render<TPage>();

        var ids = page.FindAll(".lesen h2").Select(h => h.Id).ToList();
        Assert.Equal(sections, ids.Count);
        Assert.Equal(ids.Select(id => $"{address}#{id}"), page.FindAll("aside a").Select(a => a.GetAttribute("href")));
        // the list counts by itself, the text carries the number
        Assert.Equal(page.FindAll(".lesen h2").Select((h, i) => h.TextContent), page.FindAll("aside a").Select((a, i) => $"{i + 1}. {a.TextContent}"));
        Assert.Single(page.FindAll("h1"));
        Assert.Contains(typeof(TPage).GetCustomAttributes(true), a => a is AllowAnonymousAttribute);
    }

    [Fact]
    public void Privacy_lists_its_sections() => ListLeadsToEverySection<Privacy>("/datenschutz", 15);

    [Fact]
    public void Terms_list_their_sections() => ListLeadsToEverySection<Nutzungsbedingungen>("/nutzungsbedingungen", 13);

    [Fact]
    public void The_address_the_terms_point_at_still_exists()
    {
        using var context = Stage("/datenschutz");
        Assert.Single(context.Render<Privacy>().FindAll("h2#google"));
    }

    [Theory]
    [InlineData("/datenschutz", "Datenschutz")]
    [InlineData("/nutzungsbedingungen?x=1", "Nutzungsbedingungen")]
    public void The_frame_names_the_open_text_and_shows_only_public_links(string address, string open)
    {
        using var context = Stage(address, c =>
        {
            var modules = Substitute.For<IPublicModuleService>();
            modules.GetAsync(Arg.Any<CancellationToken>()).Returns(new PublicModuleSnapshot(false, []));
            c.Services.AddSingleton(modules);
            c.Services.AddSingleton(Substitute.For<INotificationService>());
            c.Services.AddSingleton<NotificationBroadcaster>();
            c.AddAuthorization();
        });

        RenderFragment body = b => b.AddMarkupContent(0, "<p>Text</p>");
        var frame = context.Render<LegalLayout>(p => p.Add(l => l.Body, body));

        Assert.Equal(open, frame.Find("[aria-current='page']").TextContent);
        string[] legal = [LegalData.ImprintUrl, "/datenschutz", "/nutzungsbedingungen"];
        // wordmark, then the phone menu and the footer
        Assert.Equal(["/", .. legal, .. legal], frame.FindAll("a").Select(a => a.GetAttribute("href")));
    }
}
