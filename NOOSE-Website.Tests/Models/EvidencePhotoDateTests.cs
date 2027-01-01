using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Tests.Models;

/// <summary>Every evidence photo says when it was added, the title image as well.</summary>
public sealed class EvidencePhotoDateTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_photo_names_day_and_time(bool title)
    {
        var added = new DateTime(2026, 12, 27, 11, 34, 0, DateTimeKind.Utc);

        var entry = Assert.Single(OrgEntries.Photos([new OrgPhoto("f1", "Labor", added, title)], nameof(DrugRoute)));

        Assert.StartsWith(RecordEntries.Moment(added), entry.Meta, StringComparison.Ordinal);
        Assert.Equal(title, entry.Meta!.Contains("Titelbild", StringComparison.Ordinal));
    }
}
