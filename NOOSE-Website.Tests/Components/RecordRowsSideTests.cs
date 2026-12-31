using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Components;

/// <summary>The number beside a row stays apart from the words after it.</summary>
public sealed class RecordRowsSideTests
{
    [Fact]
    public async Task A_space_stands_between_number_and_place()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLogging();
        var row = new RowView("r1", "/personen/r1", "Milo Varga", "FIB-P-2026-0001", "eingegangen", null, null, false, null,
            Scenes.Figure("akte"), new PreviewView(null, null, []));

        var list = context.Render<RecordRows<RowView>>(p => p
            .Add(x => x.Load, (_, _) => Task.FromResult(new ListPage<RowView>([row], 1)))
            .Add(x => x.Initial, new ListPage<RowView>([row], 1))
            .Add(x => x.View, r => r)
            .Add(x => x.EmptyTitle, "Leer")
            .Add(x => x.EmptyText, "Nichts da."));

        Assert.Contains("0001 eingegangen", list.Find(".wo").TextContent.Replace('\u2011', '-'), StringComparison.Ordinal);
    }
}
