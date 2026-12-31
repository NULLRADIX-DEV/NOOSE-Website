namespace NOOSE_Website.Models.Common;

/// <summary>Which written addresses may become a link.</summary>
public static class WebAddress
{
    /// <summary>The address when it is an absolute http or https one, else null.</summary>
    public static string? Link(string? address)
        => address?.Trim() is { Length: > 0 } trimmed
           && Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? trimmed
            : null;
}
