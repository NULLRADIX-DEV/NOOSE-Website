using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Tests.Models;

/// <summary>Only web addresses become links.</summary>
public sealed class WebAddressTests
{
    [Theory]
    [InlineData("http://example.com/a")]
    [InlineData("https://example.com/a?b=1#c")]
    [InlineData("HtTpS://Example.com")]
    public void A_web_address_is_a_link(string address)
        => Assert.Equal(address, WebAddress.Link(address));

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("java\nscript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("vbscript:msgbox")]
    [InlineData("//evil.example")]
    [InlineData("www.example.com")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_text(string? address)
        => Assert.Null(WebAddress.Link(address));
}
