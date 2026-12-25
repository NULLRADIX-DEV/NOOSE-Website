using Microsoft.AspNetCore.Connections;
using Microsoft.JSInterop;
using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Tests.Services.Errors;

public sealed class ErrorNumberTests
{
    private const string Format = "^F-[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{5}$";

    public ErrorNumberTests() => ErrorRules.TestAssembly = typeof(ErrorNumberTests).Assembly;

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(KeyNotFoundException))]
    [InlineData(typeof(InvalidDataException))]
    [InlineData(typeof(BlockedException))]
    public async Task Own_message_is_a_hint(Type type)
    {
        var direct = Record.Exception(() => Thrower.Own(type))!;
        var awaited = (await Record.ExceptionAsync(() => Thrower.OwnAsync(type)))!;

        Assert.IsType(type, direct);
        Assert.IsType(type, awaited);
        Assert.True(ErrorRules.IsHint(direct), "Eigene Meldung gilt nicht als Hinweis.");
        Assert.True(ErrorRules.IsHint(awaited), "Eigene Meldung nach await gilt nicht als Hinweis.");
    }

    [Theory]
    [InlineData(nameof(Thrower.EmptyList))]
    [InlineData(nameof(Thrower.MissingArgument))]
    [InlineData(nameof(Thrower.OutOfRange))]
    [InlineData(nameof(Thrower.NullReference))]
    [InlineData(nameof(Thrower.Switch))]
    [InlineData(nameof(Thrower.Database))]
    public void Program_fault_is_no_hint(string fault)
    {
        var act = typeof(Thrower).GetMethod(fault)!.CreateDelegate<Action>();

        var ex = Record.Exception(act)!;

        Assert.NotNull(ex);
        Assert.False(ErrorRules.IsHint(ex), "Programmfehler gilt als Hinweis.");
    }

    [Fact]
    public void Runtime_text_is_not_our_own()
    {
        Assert.True(ErrorRules.HasOwnText(Record.Exception(() => Thrower.Own(typeof(ArgumentException)))!));
        Assert.False(ErrorRules.HasOwnText(Record.Exception(Thrower.NullReference)!));
        Assert.False(ErrorRules.HasOwnText(Record.Exception(Thrower.EmptyList)!));
    }

    [Fact]
    public void Own_type_has_own_text_without_being_thrown()
        => Assert.True(ErrorRules.HasOwnText(new BlockedException("Akte fehlt.")));

    [Fact]
    public void Cancelled_and_disconnected_are_ignored()
    {
        Exception[] ignored =
        [
            new OperationCanceledException(),
            new TaskCanceledException(),
            new JSDisconnectedException("weg"),
            new ConnectionResetException("weg"),
            new ConnectionAbortedException("weg"),
        ];

        Assert.All(ignored, ex => Assert.True(ErrorRules.IsIgnored(ex), $"{ex.GetType().Name} wird gezählt."));
        Assert.False(ErrorRules.IsIgnored(new TaskCanceledException("Zeit abgelaufen", new TimeoutException())),
            "HTTP-Zeitüberschreitung wird ignoriert.");
    }

    [Fact]
    public void Aggregate_is_ignored_only_without_a_real_error()
    {
        var cancelled = new AggregateException(
            new OperationCanceledException(), new AggregateException(new TaskCanceledException()));
        var mixed = new AggregateException(new OperationCanceledException(), new IOException("x"));

        Assert.True(ErrorRules.IsIgnored(cancelled), "Nur Abbrüche werden gezählt.");
        Assert.False(ErrorRules.IsIgnored(mixed), "Echter Fehler im Bündel wird ignoriert.");
    }

    [Fact]
    public void Same_place_same_number()
    {
        var first = Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!;
        var second = Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!;

        Assert.Equal(ErrorNumber.For(first), ErrorNumber.For(second));
        Assert.Matches(Format, ErrorNumber.For(first));
    }

    [Fact]
    public void Other_method_or_type_other_number()
    {
        var number = ErrorNumber.For(Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!);
        var otherMethod = Record.Exception(() => Thrower.Other(typeof(InvalidOperationException)))!;
        var otherType = Record.Exception(() => Thrower.Own(typeof(ArgumentException)))!;

        Assert.NotEqual(number, ErrorNumber.For(otherMethod));
        Assert.NotEqual(number, ErrorNumber.For(otherType));
    }

    [Fact]
    public async Task Async_place_reads_like_the_method()
    {
        var direct = (await Record.ExceptionAsync(Thrower.SaveAsync))!;
        var awaited = (await Record.ExceptionAsync(Thrower.AwaitingAsync))!;
        var rethrown = (await Record.ExceptionAsync(Thrower.RethrowingAsync))!;

        Assert.EndsWith("Thrower.SaveAsync", ErrorNumber.Place(direct));
        Assert.EndsWith("Thrower.SaveAsync", ErrorNumber.Place(awaited));
        Assert.EndsWith("Thrower.SaveAsync", ErrorNumber.Place(rethrown));
        Assert.EndsWith("Thrower.Lambda", ErrorNumber.Place(Record.Exception(Thrower.Lambda)!));
        Assert.EndsWith("Thrower.Local", ErrorNumber.Place(Record.Exception(Thrower.Local)!));
        Assert.EndsWith("Thrower.Switch", ErrorNumber.Place(Record.Exception(Thrower.Switch)!));
    }

    [Fact]
    public void Number_is_pinned_to_the_exception()
    {
        var ex = Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!;
        var number = ErrorNumber.For(ex);

        var again = Record.Exception(() => Thrower.Again(ex))!;

        Assert.Same(ex, again);
        Assert.Equal(number, ErrorNumber.For(again));
    }

    [Fact]
    public void Wrapper_has_the_number_of_its_cause()
    {
        var cause = Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!;

        Assert.Equal(ErrorNumber.For(cause), ErrorNumber.For(new AggregateException(cause)));
        Assert.Equal(ErrorNumber.For(cause),
            ErrorNumber.For(new System.Reflection.TargetInvocationException(cause)));
        Assert.NotEqual(ErrorNumber.For(cause), ErrorNumber.For(new AggregateException(cause, cause)));
    }

    [Fact]
    public void Error_without_own_frame_has_a_number()
    {
        var ex = new IOException("x");

        Assert.Matches(Format, ErrorNumber.For(ex));
        Assert.Equal("System.IO.IOException", ErrorNumber.Place(ex));
    }

    [Fact]
    public void Logged_error_has_a_number_per_template()
    {
        var number = ErrorNumber.ForLog("Kategorie", "Lauf {Id} fehlgeschlagen");

        Assert.Matches(Format, number);
        Assert.Equal(number, ErrorNumber.ForLog("Kategorie", "Lauf {Id} fehlgeschlagen"));
        Assert.NotEqual(number, ErrorNumber.ForLog("Kategorie", "Lauf {Id} abgebrochen"));
    }

    [Fact]
    public void Ids_in_a_logged_text_do_not_change_the_number()
    {
        var number = ErrorNumber.ForLog("Kategorie", "Lauf 7f3c1a52-0000-4000-8000-000000000001 fehlgeschlagen");

        Assert.Equal(number,
            ErrorNumber.ForLog("Kategorie", "Lauf 9b2d4e10-1111-4111-8111-111111111111 fehlgeschlagen"));
        Assert.NotEqual(number,
            ErrorNumber.ForLog("Kategorie", "Lauf 7f3c1a52-0000-4000-8000-000000000001 abgebrochen"));
    }

    [Theory]
    [InlineData("7k3qm")]
    [InlineData("f-7k3qm")]
    [InlineData("f 7k3qm")]
    [InlineData(" F-7K3QM ")]
    public void Normalize_accepts_what_people_type(string typed)
        => Assert.Equal("F-7K3QM", ErrorNumber.Normalize(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("F-7K3Q0")]
    public void Normalize_rejects_what_is_no_number(string? typed)
        => Assert.Null(ErrorNumber.Normalize(typed));
}
