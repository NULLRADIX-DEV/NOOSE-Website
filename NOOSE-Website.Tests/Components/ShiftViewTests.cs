using Bunit;
using Microsoft.AspNetCore.Components.Web;
using NOOSE_Website.Components.Pages.Shift;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Shift;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Components;

/// <summary>The shift offers one next thing and its topics in place.</summary>
public sealed class ShiftViewTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static ShiftAcknowledgment Notice(string id, bool regulation = false, DateTime? due = null)
        => new((regulation ? "/dienstverordnung/absatz/" : "/brett/") + id, "Aushang " + id, false, regulation, Now.AddDays(-2), due, id);

    private static JobRow Late() => new() { Id = "j", Title = "Bericht schreiben", DueDate = Now.Date.AddDays(-2), MayStatusChange = true };

    private static ShiftPlan Plan(params ShiftAcknowledgment[] acks) => ShiftPlan.Of([Late()], [], [], [], acks, Now);

    private static ShiftTopic Topic(ShiftPlan plan, string key, IReadOnlyList<ShiftThing> things)
        => new(key, key, ShiftTopic.Of(plan, things), things.Count, 0, things.Count, "Nichts da.", plan.Path(), ("Alle", "/aufgaben"));

    private static IRenderedComponent<ShiftView> Render(BunitContext context, ShiftPlan plan, bool mayWrite, Action<ShiftThing>? confirm = null,
        Action<ShiftThing>? finish = null)
        => context.Render<ShiftView>(p => p.Add(s => s.Greeting, "Guten Tag").Add(s => s.Name, "Rookie").Add(s => s.Sentence, "Ein Satz.")
            .Add(s => s.Plan, plan)
            .Add(s => s.Topics, new List<ShiftTopic> { Topic(plan, ShiftView.ToDo, plan.Due), Topic(plan, ShiftView.Confirm, plan.ToConfirm) })
            .Add(s => s.Loaded, true)
            .Add(s => s.MayWrite, mayWrite)
            .Add(s => s.OnConfirm, (ShiftThing thing) => confirm?.Invoke(thing))
            .Add(s => s.OnFinish, (ShiftThing thing) => finish?.Invoke(thing)));

    [Fact]
    public async Task The_next_thing_stands_large_with_its_action()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        ShiftThing? finished = null;

        var view = Render(context, Plan(), mayWrite: true, finish: t => finished = t);

        Assert.Equal("Rookie", view.Find("h1").TextContent);
        Assert.Equal("Bericht schreiben", view.Find(".naechstes .was").TextContent);
        Assert.Equal("/aufgaben/j", view.Find(".naechstes a.knopf").GetAttribute("href"));
        // not said a second time below
        Assert.Equal("Nichts da.", view.Find("#sicht .lead").TextContent);

        await view.Find(".naechstes button").ClickAsync(new MouseEventArgs());
        Assert.Equal("j", finished!.Id);
    }

    [Fact]
    public async Task A_notice_is_acknowledged_in_its_line_but_a_paragraph_is_read_first()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        ShiftThing? confirmed = null;
        var view = Render(context, Plan(Notice("n"), Notice("p", regulation: true)), mayWrite: true, confirm: t => confirmed = t);

        await view.Find(".sichten").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal(2, view.FindAll("#sicht li.mit-mehr").Count);
        Assert.Equal("/dienstverordnung/absatz/p", view.Find("#sicht a.leise").GetAttribute("href"));

        await view.Find("#sicht button.leise").ClickAsync(new MouseEventArgs());
        Assert.Equal("n", confirmed!.Id);
    }

    [Fact]
    public async Task Who_only_reads_gets_no_action()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var view = Render(context, Plan(Notice("n")), mayWrite: false);
        Assert.Empty(view.FindAll(".naechstes button"));

        await view.FindAll("[role=tab]")[1].ClickAsync(new MouseEventArgs());
        Assert.Empty(view.FindAll("#sicht button.leise"));
        Assert.Equal("/brett/n", view.Find("#sicht a.eintrag").GetAttribute("href"));
    }
}
