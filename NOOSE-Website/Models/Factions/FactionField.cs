using System.Globalization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Factions;

/// <summary>Fields of a faction that can be changed one at a time; a list counts as one field.</summary>
public enum FactionField
{
    Name,
    Kind,
    Radio,
    Darkchat,
    IssuingTimes,
    Estate,
    RecognitionColor,
    Targets,
    Description,
    SecrecyLevel,
    Standing,
    EstimatedMemberCount,
    Ranks,
    WeaponStock,
    Inventory,
}

/// <summary>The two flags of a faction as one choice, they exclude each other.</summary>
public enum FactionStanding
{
    Neutral,
    State,
    Bad,
}

/// <summary>German labels of faction fields.</summary>
public static class FactionFieldDisplay
{
    public static string Label(FactionField field) => field switch
    {
        FactionField.Name => "Name",
        FactionField.Kind => "Art",
        FactionField.Radio => "Funk",
        FactionField.Darkchat => "Darkchat",
        FactionField.IssuingTimes => "Aufstellungszeiten",
        FactionField.Estate => "Anwesen",
        FactionField.RecognitionColor => "Erkennungsfarbe",
        FactionField.Targets => "Ziele",
        FactionField.Description => "Beschreibung",
        FactionField.SecrecyLevel => "Freigabestufe",
        FactionField.Standing => "Kennzeichen",
        FactionField.EstimatedMemberCount => "Geschätzte Mitgliederzahl",
        FactionField.Ranks => "Ränge",
        FactionField.WeaponStock => "Waffenbestand",
        FactionField.Inventory => "Inventar",
        _ => field.ToString(),
    };

    public static string Label(FactionStanding standing) => standing switch
    {
        FactionStanding.State => "Staatsfraktion",
        FactionStanding.Bad => "Badfrak",
        _ => "Kein Kennzeichen",
    };
}

/// <summary>Canonical string form of faction fields, comparable between loaded and stored.</summary>
public static class FactionFieldFormat
{
    public static IReadOnlyList<FactionField> All { get; } = Enum.GetValues<FactionField>();

    public static string? Of(FactionField field, FactionInput i) => field switch
    {
        FactionField.Name => InlineEditingRules.Normalize(i.Name),
        FactionField.Kind => InlineEditingRules.Normalize(i.Kind),
        FactionField.Radio => InlineEditingRules.Normalize(i.Radio),
        FactionField.Darkchat => InlineEditingRules.Normalize(i.Darkchat),
        FactionField.IssuingTimes => InlineEditingRules.Normalize(i.IssuingTimes),
        FactionField.Estate => InlineEditingRules.Normalize(i.Estate),
        FactionField.RecognitionColor => InlineEditingRules.Normalize(i.RecognitionColor),
        FactionField.Targets => InlineEditingRules.Normalize(i.Targets),
        FactionField.Description => InlineEditingRules.Normalize(i.Description),
        FactionField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        FactionField.Standing => StandingOf(i).ToString(),
        FactionField.EstimatedMemberCount => i.EstimatedMemberCount?.ToString(CultureInfo.InvariantCulture),
        // id follows a rename
        FactionField.Ranks => FieldList.Pack(i.Ranks.Where(r => !string.IsNullOrWhiteSpace(r.Designation)).Select(r => ((string?)r.Designation, r.Id)), ordered: true),
        FactionField.WeaponStock => Stock(i.WeaponStock),
        FactionField.Inventory => Stock(i.Inventory),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(FactionInput i, FactionField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case FactionField.Name: i.Name = text ?? string.Empty; break;
            case FactionField.Kind: i.Kind = text; break;
            case FactionField.Radio: i.Radio = text; break;
            case FactionField.Darkchat: i.Darkchat = text; break;
            case FactionField.IssuingTimes: i.IssuingTimes = text; break;
            case FactionField.Estate: i.Estate = text; break;
            case FactionField.RecognitionColor: i.RecognitionColor = text; break;
            case FactionField.Targets: i.Targets = text; break;
            case FactionField.Description: i.Description = text; break;
            case FactionField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            case FactionField.Standing:
                var standing = InlineEditingRules.ParseEnum<FactionStanding>(text);
                i.IsStateFaction = standing == FactionStanding.State;
                i.IsBadFaction = standing == FactionStanding.Bad;
                break;
            case FactionField.EstimatedMemberCount: i.EstimatedMemberCount = Count(text); break;
            case FactionField.Ranks: i.Ranks = FieldList.Unpack(text).Select(r => new RankInput { Designation = r.Main, Id = r.Extra }).ToList(); break;
            case FactionField.WeaponStock: i.WeaponStock = StockOf(text); break;
            case FactionField.Inventory: i.Inventory = StockOf(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Whether a colour is empty or a hex value; it ends up in a style attribute.</summary>
    public static bool IsColour(string? value)
        => value.TrimToNull() is not { } text
           || (text.Length is 7 or 9 && text[0] == '#' && text.Skip(1).All(char.IsAsciiHexDigit));

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(FactionInput input, FactionInput loaded, FactionInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }

    private static FactionStanding StandingOf(FactionInput i)
        => i.IsStateFaction ? FactionStanding.State : i.IsBadFaction ? FactionStanding.Bad : FactionStanding.Neutral;

    private static string? Stock(IEnumerable<StockInput> rows)
        => FieldList.Pack(rows.Where(r => !string.IsNullOrWhiteSpace(r.Designation)).Select(r => ((string?)r.Designation, r.Quantity)));

    private static List<StockInput> StockOf(string? text)
        => FieldList.Unpack(text).Select(r => new StockInput { Designation = r.Main, Quantity = r.Extra }).ToList();

    private static int? Count(string? text)
        => text is null ? null
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new ArgumentException($"„{text}“ ist keine gültige Zahl.");
}
