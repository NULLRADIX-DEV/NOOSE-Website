using NOOSE_Website.Models.Analysis;

namespace NOOSE_Website.Models.Nr;

/// <summary>What a request holds, in words.</summary>
public static class BasketWords
{
    /// <summary>"Nachtsichtgerät", "2× Schutzweste und zwei weitere"; null for an empty one.</summary>
    public static string? Title(IReadOnlyList<(int Quantity, string Name)> lines)
        => lines.Count switch
        {
            0 => null,
            1 => One(lines[0]),
            2 => $"{One(lines[0])} und eine weitere Position",
            var n => $"{One(lines[0])} und {NumberWords.Of(n - 1)} weitere",
        };

    /// <summary>"3 Stück", or "1 von 3" once fewer were granted.</summary>
    public static string Pieces(int asked, int? granted)
        => granted is { } some && some != asked ? $"{some} von {asked}" : $"{asked} Stück";

    private static string One((int Quantity, string Name) line) => line.Quantity == 1 ? line.Name : $"{line.Quantity}× {line.Name}";
}
