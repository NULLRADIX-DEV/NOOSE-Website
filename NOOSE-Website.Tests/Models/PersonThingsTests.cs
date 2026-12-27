using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>One row of a profile list, added, changed or removed.</summary>
public sealed class PersonThingsTests
{
    private static readonly string? Cars = FieldList.Pack([("Sultan", "LS 1"), ("Buffalo", (string?)null)]);

    [Fact]
    public void Adding_keeps_the_other_rows()
    {
        var packed = PersonThings.Change(Cars, null, new ThingRow(ThingKind.Vehicle, " Kuruma ", " LS 2 "));

        Assert.Equal([("Buffalo", null), ("Kuruma", "LS 2"), ("Sultan", "LS 1")], FieldList.Unpack(packed));
    }

    [Fact]
    public void Changing_replaces_only_the_chosen_row()
    {
        var packed = PersonThings.Change(Cars, new ThingRow(ThingKind.Vehicle, "Sultan", "LS 1"),
            new ThingRow(ThingKind.Vehicle, "Sultan", "LS 9"));

        Assert.Equal([("Buffalo", null), ("Sultan", "LS 9")], FieldList.Unpack(packed));
    }

    [Fact]
    public void Removing_the_last_row_empties_the_field()
    {
        var packed = FieldList.Pack([("Sultan", (string?)null)]);

        Assert.Null(PersonThings.Change(packed, new ThingRow(ThingKind.Vehicle, "Sultan"), null));
    }

    [Fact]
    public void Weapons_and_aliases_store_no_note()
    {
        var packed = PersonThings.Change(null, null, new ThingRow(ThingKind.Weapon, "Messer", "alt"));

        Assert.Equal([("Messer", null)], FieldList.Unpack(packed));
        Assert.Null(PersonThings.NoteLabel(ThingKind.Alias));
    }

    [Fact]
    public void A_value_already_there_is_found_in_any_case()
        => Assert.True(PersonThings.Holds(Cars, "sultan "));
}
