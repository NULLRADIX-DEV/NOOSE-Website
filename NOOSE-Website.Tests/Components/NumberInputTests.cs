using Bunit;
using NOOSE_Website.Components.Common.Nr;

namespace NOOSE_Website.Tests.Components;

/// <summary>The one number field: limits, comma and what it hands on.</summary>
public sealed class NumberInputTests
{
    private static IRenderedComponent<NumberInput<T>> Field<T>(BunitContext context, T value, Action<T> set, decimal? min = null,
        decimal? max = null, bool immediate = false)
        => context.Render<NumberInput<T>>(p => p.Add(n => n.Value, value).Add(n => n.ValueChanged, set)
            .Add(n => n.Min, min).Add(n => n.Max, max).Add(n => n.Immediate, immediate).Add(n => n.Id, "zahl"));

    [Fact]
    public async Task It_tells_the_script_and_a_reader_its_limits()
    {
        await using var context = new BunitContext();

        var input = Field(context, 3, _ => { }, 1, 20).Find("input");

        Assert.Equal("spinbutton", input.GetAttribute("role"));
        Assert.Equal("1 20 3", $"{input.GetAttribute("aria-valuemin")} {input.GetAttribute("aria-valuemax")} {input.GetAttribute("aria-valuenow")}");
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
        Assert.Equal("0", input.GetAttribute("data-stellen"));
        Assert.False(input.HasAttribute("data-leer"));
    }

    [Theory]
    [InlineData("99", 20)]
    [InlineData("-4", 1)]
    [InlineData("7", 7)]
    public async Task A_value_outside_comes_back_inside_on_leaving(string typed, int expected)
    {
        await using var context = new BunitContext();
        var heard = new List<int>();
        var field = Field(context, 3, heard.Add, 1, 20);

        field.Find("input").Change(typed);

        Assert.Equal(expected, Assert.Single(heard));
    }

    [Fact]
    public async Task Words_leave_the_old_number()
    {
        await using var context = new BunitContext();
        var heard = new List<int>();
        var field = Field(context, 3, heard.Add, 1, 20);

        field.Find("input").Change("viele");

        Assert.Empty(heard);
        Assert.Equal("3", field.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task An_amount_takes_a_comma()
    {
        await using var context = new BunitContext();
        var heard = new List<decimal?>();
        var field = Field<decimal?>(context, null, heard.Add, 0);

        field.Find("input").Change("1.250,755");

        Assert.Equal(1250.76m, Assert.Single(heard));
        Assert.Equal("decimal", field.Find("input").GetAttribute("inputmode"));
    }

    [Fact]
    public async Task Only_a_nullable_number_may_be_emptied()
    {
        await using var context = new BunitContext();
        var whole = new List<int>();
        var maybe = new List<int?>();

        Field(context, 3, whole.Add).Find("input").Change(string.Empty);
        Field<int?>(context, 3, maybe.Add).Find("input").Change(string.Empty);

        Assert.Empty(whole);
        Assert.Null(Assert.Single(maybe));
    }

    [Fact]
    public async Task While_typing_nothing_is_corrected_and_only_a_listener_hears_it()
    {
        await using var context = new BunitContext();
        var heard = new List<int>();

        Field(context, 3, heard.Add, 10, 20, immediate: true).Find("input").Input("1");

        Assert.Equal(1, Assert.Single(heard));
        Assert.Throws<MissingEventHandlerException>(() => Field(context, 3, heard.Add).Find("input").Input("1"));
    }

    [Fact]
    public async Task A_new_value_from_outside_is_shown()
    {
        await using var context = new BunitContext();
        var field = Field(context, 3, _ => { });

        field.Render(p => p.Add(n => n.Value, 8));

        Assert.Equal("8", field.Find("input").GetAttribute("value"));
    }
}
