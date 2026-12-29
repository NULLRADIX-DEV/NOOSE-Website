using System.Globalization;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Figures as German sentences say them.</summary>
public static class NumberWords
{
    public static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly string[] Small = ["null", "eins", "zwei", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun", "zehn", "elf", "zwölf"];

    /// <summary>With thousands separators.</summary>
    public static string Digits(double n) => n.ToString("#,##0.##", German);

    /// <summary>The figure with its noun, singular for one.</summary>
    public static string Counted(long n, string one, string many) => $"{Digits(n)} {(n == 1 ? one : many)}";

    /// <summary>"elf" up to twelve, digits beyond.</summary>
    public static string Of(int n) => n >= 0 && n < Small.Length ? Small[n] : Digits(n);

    /// <summary>"keine Akten", "eine Akte" or "elf Akten".</summary>
    public static string Count(int n, string one, string many) => n switch
    {
        0 => $"keine {many}",
        1 => one,
        _ => $"{Of(n)} {many}",
    };

    /// <summary>"Elf von 40 Akten", "Keine von 40 Akten"; one is "eine" or "einer".</summary>
    public static string Part(int part, int of, string many, string one = "eine")
        => $"{Start(part switch { 0 => $"k{one}", 1 => one, _ => Of(part) })} von {(of == 1 ? "1" : Of(of))} {many}";

    /// <summary>The verb for a figure; none counts as one.</summary>
    public static string Verb(int n, string single, string plural) => n < 2 ? single : plural;

    /// <summary>First letter in capitals.</summary>
    public static string Start(string text) => text.Length == 0 ? text : $"{char.ToUpper(text[0], German)}{text[1..]}";

    /// <summary>"12 %", kept on one line.</summary>
    public static string Share(double part, double of) => $"{(of <= 0 ? 0 : (int)Math.Round(100 * part / of, MidpointRounding.AwayFromZero))}\u00a0%";

    /// <summary>"a, b und c".</summary>
    public static string Join(IReadOnlyList<string> parts)
        => parts.Count < 2 ? string.Concat(parts) : $"{string.Join(", ", parts.Take(parts.Count - 1))} und {parts[^1]}";

    /// <summary>With a real minus sign.</summary>
    public static string Signed(int n) => n > 0 ? $"+{n}" : n < 0 ? $"\u2212{-n}" : "0";
}
