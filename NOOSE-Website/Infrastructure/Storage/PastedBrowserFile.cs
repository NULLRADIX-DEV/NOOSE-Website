using Microsoft.AspNetCore.Components.Forms;

namespace NOOSE_Website.Infrastructure.Storage;

/// <summary>Pasted bytes shaped like a picked file.</summary>
public sealed class PastedBrowserFile(byte[] bytes, string name, string contentType) : IBrowserFile
{
    public string Name => name;

    public DateTimeOffset LastModified { get; } = DateTimeOffset.Now;

    public long Size => bytes.Length;

    public string ContentType => contentType;

    public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        => bytes.Length <= maxAllowedSize
            ? new MemoryStream(bytes, writable: false)
            : throw new IOException($"'{name}' is larger than {maxAllowedSize} bytes.");
}
