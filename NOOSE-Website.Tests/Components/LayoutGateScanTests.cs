using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Both layouts hold a partner's body until rights load.</summary>
public sealed class LayoutGateScanTests
{
    private static readonly Regex GateCheck = new(@"[!=]=\s*PartnerGate\.\w+", RegexOptions.Compiled);

    private static string Source(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

    [Theory]
    [InlineData("Components/Layout/MainLayout.razor")]
    [InlineData("Components/Layout/PrintLayout.razor")]
    public void Partner_defaults_are_closed(string file)
    {
        var text = Source(file);

        Assert.Matches(new Regex(@"_allowedPartnerTypes\s*=\s*FrozenSet<string>\.Empty;"), text);
        Assert.Matches(new Regex(@"PartnerFeature _partnerFeatures\s*=\s*PartnerFeature\.None;"), text);
        Assert.Contains("PartnerRoutes.LayoutGate(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PartnerRoutes.IsBlocked(", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Components/Layout/MainLayout.razor", "await Loader.")]
    [InlineData("Components/Layout/PrintLayout.razor", "await PartnerPolicy.")]
    public void Partner_flag_comes_from_claims_before_rights_load(string file, string load)
    {
        var text = Source(file);
        var init = text.IndexOf("OnInitializedAsync()", StringComparison.Ordinal);
        var claim = text.IndexOf("_isPartner = user.IsPartner();", init, StringComparison.Ordinal);
        var rights = text.IndexOf(load, init, StringComparison.Ordinal);

        Assert.True(init > 0 && claim > init && claim < rights, $"{file} setzt _isPartner erst nach dem Laden.");
    }

    [Theory]
    [InlineData("Components/Layout/MainLayout.razor")]
    [InlineData("Components/Layout/PrintLayout.razor")]
    public void Body_renders_only_when_the_gate_is_open(string file)
    {
        var text = Source(file);
        var body = text.IndexOf("@Body", StringComparison.Ordinal);

        Assert.True(body > 0, $"{file} rendert keinen Body.");
        Assert.Equal(body, text.LastIndexOf("@Body", StringComparison.Ordinal));
        var gate = GateCheck.Matches(text[..body]).LastOrDefault();
        Assert.True(gate is not null, $"{file} rendert den Body ohne Partner-Gate.");
        Assert.Equal("== PartnerGate.Open", Regex.Replace(gate.Value, @"\s+", " "));
    }

    [Theory]
    [InlineData("Components/Layout/MainLayout.razor")]
    [InlineData("Components/Layout/PrintLayout.razor")]
    public void Unknown_sign_in_holds_the_gate(string file)
    {
        var text = Source(file);
        var init = text.IndexOf("OnInitializedAsync()", StringComparison.Ordinal);
        var claim = text.IndexOf("_isPartner = user.IsPartner();", init, StringComparison.Ordinal);
        var known = text.IndexOf("_signInKnown = true;", init, StringComparison.Ordinal);

        Assert.Contains("PartnerRoutes.LayoutGate(_signInKnown ? _isPartner : null,", text, StringComparison.Ordinal);
        Assert.True(claim > init && known > claim, $"{file} gibt die Anmeldung frei, bevor die Claims gelesen sind.");
        Assert.Single(Regex.Matches(text, @"_signInKnown\s*=\s*true;"));
    }
}
