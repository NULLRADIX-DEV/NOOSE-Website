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
    [InlineData("Request to \"https://a\" for \"Max Muster\" failed", "Request to \"…\" for \"…\" failed")]
    [InlineData("Aufruf „https://a“ für „Max Muster“ fehlt", "Aufruf „…“ für „…“ fehlt")]
    [InlineData("Request to 'https://a' for 'Max Muster' failed", "Request to '…' for '…' failed")]
    [InlineData("‚O’Brien‘ fehlt", "„…“ fehlt")]
    [InlineData("can’t find „Max Muster“", "can’t find „…“")]
    [InlineData("Jonas’ Akte „Max Muster“ fehlt", "Jonas’ Akte „…“ fehlt")]
    [InlineData("‚Jess’ Muster‘ fehlt", "„…“ fehlt")]
    [InlineData("Duplicate entry 'Jess' Muster' for key 'IX'", "Duplicate entry '…' for key '…'")]
    [InlineData("Incorrect string value: 'Jess' Muster' for column 'Name' at row 1", "Incorrect string value: '…' for column '…' at row 1")]
    [InlineData("Truncated incorrect DOUBLE value: 'Jess' Muster'", "Truncated incorrect DOUBLE value: '…'")]
    [InlineData("The given key 'Jess' Muster' was not present", "The given key '…' was not present")]
    [InlineData("Could not find file '/app/data/Jess' Akte Muster.pdf'.", "Could not find file '…'.")]
    [InlineData("Requested value 'Jess' Muster' was not found.", "Requested value '…' was not found.")]
    [InlineData("'Max 'Mo' Muster' fehlt", "'…'")]
    [InlineData("An item with the same key has already been added. Key: Max Muster", "An item with the same key has already been added. Key: …")]
    [InlineData("An item with the same key has already been added. Key: (Max Muster, 12)", "An item with the same key has already been added. Key: …")]
    [InlineData("Out of range. (Parameter 'x')\nActual value was Max Muster.", "Out of range. (Parameter '…') Actual value was …")]
    [InlineData("The JSON value could not be converted. Path: $.Muster | LineNumber: 0", "The JSON value could not be converted. Path: … | LineNumber: 0")]
    [InlineData("Path: $['Max Muster'].Id | LineNumber: 0", "Path: … | LineNumber: 0")]
    [InlineData("Connection refused (10.42.0.17:3306)", "Connection refused (…:…)")]
    [InlineData("Connection refused [fe80::1ff:fe23:4567:890a]:80", "Connection refused […]:80")]
    [InlineData("Peer ::ffff:10.42.0.17 closed", "Peer … closed")]
    [InlineData("person_7f3c1a52-abcd-4000-8000-00000000000a.pdf", "person_….pdf")]
    [InlineData("GET HTTPS://example.org/Max and ftp://host/Muster", "GET … and …")]
    [InlineData("Mail o'brien@fib.de an max@localhost", "Mail … an …")]
    [InlineData("User 'o'brien@fib.de' for '(Max) Muster'", "User '…'")]
    [InlineData("Hook_https://example.org/Max failed", "Hook_… failed")]
    [InlineData("404https://example.org/Max failed", "404… failed")]
    [InlineData("Path: $['A]B Muster'].Id | LineNumber: 0", "Path: … | LineNumber: 0")]
    public void Clean_masks_hard_cases(string input, string expected)
        => Assert.Equal(expected, ErrorText.Clean(input));

    [Theory]
    [InlineData("max.muster@fib.de")]
    [InlineData("7f3c1a52-abcd-4000-8000-00000000000a")]
    public void Clean_leaves_no_half_word_at_the_cap(string value)
    {
        var start = new string('x', 3989) + " ";

        Assert.Equal(start.TrimEnd(), ErrorText.Clean(start + value));
    }

    [Fact]
    public void Describe_walks_depth_first_and_skips_empty_messages()
    {
        var tree = new AggregateException(
            new AggregateException(new IOException("a", new IOException("b")), new IOException("c")),
            new IOException(" ", new IOException("d")));

        Assert.Equal("a → b → c → d", ErrorText.Describe(tree));
    }

    [Fact]
    public void Trace_starts_with_the_outer_error()
    {
        var trace = ErrorText.Trace(Record.Exception(() => Thrower.Wrapped("weg"))!);

        Assert.StartsWith("System.IO.IOException", trace);
        Assert.True(trace.IndexOf("System.InvalidOperationException", StringComparison.Ordinal) > 0,
            "Innerer Fehler fehlt.");
    }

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
