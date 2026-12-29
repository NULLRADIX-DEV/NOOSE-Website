using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>A source shows its own text in full.</summary>
public sealed class SourcesPanelTests
{
    [Fact]
    public async Task A_long_free_text_is_shown_to_the_end()
    {
        var text = $"Erste Zeile\n{new string('x', 700)} Ende";
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var sources = Substitute.For<ISourceService>();
        sources.GetForRecordAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns([new Source { Id = "s1", Type = SourceType.FreeText, Title = "Mitschrift", Description = text }]);
        context.Services.AddLogging();
        context.Services.AddMudServices();
        context.Services.AddSingleton(sources);
        context.Services.AddSingleton(Substitute.For<ISourcesStorageService>());
        context.Services.AddSingleton(Substitute.For<IPartnerShareService>());
        context.Services.AddSingleton(Substitute.For<IMentionService>());
        context.Services.AddSingleton(Substitute.For<IDialogService>());
        context.Services.AddSingleton(Substitute.For<ISnackbar>());
        ClaimsPrincipal reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Trainee).AsTeamLead().Build();

        var panel = context.Render<SourcesPanel>(p => p
            .Add(x => x.Section, new SectionLink("quellen", "Quellen", "Akte", "Worauf stützt sich das?", "/personen/p1?tab=quellen"))
            .Add(x => x.EntityType, "Person")
            .Add(x => x.EntityId, "p1")
            .Add(x => x.User, reader));

        panel.WaitForAssertion(() => Assert.Contains(text, panel.Find(".unter").TextContent));
    }
}
