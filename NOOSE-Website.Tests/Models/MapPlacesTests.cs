using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>Free-text places on the stage map.</summary>
public sealed class MapPlacesTests
{
    [Theory]
    [InlineData("Lagerhalle 4, Elysian Island", "Elysian Island")]
    [InlineData("elysian island", "Elysian Island")]
    [InlineData("Sandy Shores Trailer", "Sandy Shores")]
    [InlineData("Vinewood Hills, Anwesen", "Vinewood Hills")]
    [InlineData("Vinewood Boulevard 12", "Vinewood")]
    [InlineData("Grove Street, Davis", "Grove Street")]
    [InlineData("Rancho, East LS", "Rancho")]
    [InlineData("Él Burro Héights", "El Burro Heights")]
    [InlineData("Alta Street", "Alta")]
    [InlineData("Hafen von Paleto Bay", "Paleto Bay")]
    public void Places_match_ignoring_case_and_suffixes(string text, string place)
        => Assert.Equal(place, MapPlaces.Find(text)?.Name);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unbekannt")]
    [InlineData("Am Altar")]
    [InlineData("Ranch am Waldrand")]
    public void Unknown_places_get_no_pin(string text) => Assert.Null(MapPlaces.Find(text));

    [Theory]
    [InlineData("Paleto Bay", 0.46, 0.10)]
    [InlineData("Lago Zancudo", 0.31, 0.38)]
    [InlineData("La Mesa", 0.66, 0.78)]
    [InlineData("Elysian Island", 0.56, 0.93)]
    public void Anchors_keep_the_coordinates_of_the_coast(string place, double x, double y)
    {
        var pin = MapPlaces.Find(place);

        Assert.NotNull(pin);
        Assert.Equal((x, y), (pin.X, pin.Y));
    }
}
