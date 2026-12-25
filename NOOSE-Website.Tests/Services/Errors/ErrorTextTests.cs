using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Tests.Services.Errors;

public sealed class ErrorTextTests
{
    public ErrorTextTests() => ErrorRules.TestAssembly = typeof(ErrorTextTests).Assembly;

    [Theory]
    [InlineData("Duplicate entry 'Max Mustermann' for key 'IX_Name'", "Duplicate entry '…' for key '…'")]
    [InlineData("Duplicate entry 'O'Brien' for key 'IX'", "Duplicate entry '…' for key '…'")]
    [InlineData("can't find 'Max' here, don't", "can't find '…' here, don't")]
    [InlineData("Data too long: 'Max Muster", "Data too long: '…'")]
    [InlineData("Die Akte „Max Muster“ fehlt", "Die Akte „…“ fehlt")]
    [InlineData("Mail a.b@fib.de id 7f3c1a52-0000-4000-8000-000000000001", "Mail … id …")]
    [InlineData("FIB-FA-2026-0001", "FIB-FA-…-…")]
    [InlineData("GET https://example.org/hooks/1/abc failed 404", "GET … failed 404")]
    public void Clean_masks_values(string input, string expected)
        => Assert.Equal(expected, ErrorText.Clean(input));

    [Theory]
    [InlineData("Request to \"https://a\" for \"Max Muster\" failed")]
    [InlineData("Aufruf „https://a“ für „Max Muster“ fehlt")]
    [InlineData("Request to 'https://a' for 'Max Muster' failed")]
    [InlineData("‚O’Brien‘ fehlt")]
    [InlineData("can’t find „Max Muster“")]
    [InlineData("Jonas’ Akte „Max Muster“ fehlt")]
    [InlineData("‚Jess’ Muster‘ fehlt")]
    [InlineData("Duplicate entry 'Jess' Muster' for key 'IX'")]
    [InlineData("Incorrect string value: 'Jess' Muster' for column `db`.`t`.`Name` at row 1")]
    [InlineData("Truncated incorrect DOUBLE value: 'Jess' Muster'")]
    public void Clean_keeps_no_quoted_name(string input)
    {
        var cleaned = ErrorText.Clean(input);

        Assert.DoesNotContain("Muster", cleaned);
        Assert.DoesNotContain("Brien", cleaned);
    }

    [Fact]
    public void Clean_masks_duplicate_values_whole()
        => Assert.Equal("Duplicate entry '…' for key '…'",
            ErrorText.Clean("Duplicate entry 'Jess' Muster' for key 'IX'"));

    [Fact]
    public void Clean_returns_one_line()
    {
        Assert.Equal("", ErrorText.Clean(null));
        Assert.Equal("erste zweite", ErrorText.Clean(" erste\r\n\tzweite "));
    }

    [Fact]
    public void Describe_joins_inner_errors()
    {
        var ex = new DbUpdateException("An error occurred",
            new IOException("Duplicate entry 'Max' for key 'X'"));

        Assert.Equal("An error occurred → Duplicate entry '…' for key '…'", ErrorText.Describe(ex));
    }

    [Fact]
    public void Describe_stops_after_five_errors_and_cuts_long_texts()
    {
        Exception chain = new IOException("sechs");
        foreach (var message in new[] { "fünf", "vier", "drei", "zwei", "eins" })
        {
            chain = new IOException(message, chain);
        }
        var cut = ErrorText.Describe(new IOException(new string('a', 2000)));

        Assert.Equal("eins → zwei → drei → vier → fünf", ErrorText.Describe(chain));
        Assert.Equal(ErrorRules.MaxTextLength, cut.Length);
        Assert.EndsWith("…", cut);
    }

    [Fact]
    public void Own_messages_are_never_described()
    {
        var own = Record.Exception(() => Thrower.Named("Akte Max Muster fehlt"))!;
        Exception[] cases =
        [
            own,
            new IOException("Aussen", own),
            new AggregateException(new IOException("Erster"), own),
        ];

        Assert.All(cases, ex =>
        {
            var text = ErrorText.Describe(ex);
            Assert.Contains(ErrorText.OwnTextOmitted, text);
            Assert.DoesNotContain("Muster", text);
        });
    }

    [Fact]
    public void Trace_holds_methods_only()
    {
        var thrown = Record.Exception(() => Thrower.Wrapped("Max Muster"))!;
        var many = new AggregateException(Enumerable.Range(0, 500).Select(_ => new IOException("Max Muster")));

        var trace = ErrorText.Trace(thrown);

        Assert.Contains("System.IO.IOException", trace);
        Assert.Contains("System.InvalidOperationException", trace);
        Assert.Contains("Thrower", trace);
        Assert.DoesNotContain("Muster", trace);
        Assert.True(trace.Length <= ErrorRules.MaxTraceLength, "Ablauf ist zu lang.");
        Assert.Equal(ErrorRules.MaxTraceLength, ErrorText.Trace(many).Length);
    }
}
