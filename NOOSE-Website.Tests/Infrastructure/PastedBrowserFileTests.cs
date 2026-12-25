using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Infrastructure.Storage;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Pasted pictures behave like picked files.</summary>
public sealed class PastedBrowserFileTests
{
    private const long Megabyte = 1024 * 1024;

    [Fact]
    public async Task Paste_ReadsBackItsBytes()
    {
        var file = new PastedBrowserFile([1, 2, 3], "bild.png", "image/png");

        await using var stream = file.OpenReadStream(10);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);

        Assert.Equal(new byte[] { 1, 2, 3 }, copy.ToArray());
        Assert.Equal(3, file.Size);
        Assert.Equal("bild.png", file.Name);
        Assert.Equal("image/png", file.ContentType);
    }

    [Fact]
    public void Paste_OverTheCallersLimit_Throws()
    {
        var file = new PastedBrowserFile([1, 2, 3], "bild.png", "image/png");

        Assert.Throws<IOException>(() => file.OpenReadStream(2));
    }

    [Fact]
    public void Limit_NeverExceedsTheTransport()
    {
        Assert.Equal(15 * Megabyte, PasteImageButton.Limit(25 * Megabyte));
        Assert.Equal(2 * Megabyte, PasteImageButton.Limit(2 * Megabyte));
    }
}
