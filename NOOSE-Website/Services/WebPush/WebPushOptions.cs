namespace NOOSE_Website.Services.WebPush;

/// <summary>VAPID keys for phone pushes (section <c>WebPush</c>); without all three nothing shows and nothing is sent.</summary>
public sealed class WebPushOptions
{
    public const string Section = "WebPush";

    /// <summary>Public key, base64url; the browser subscribes with it.</summary>
    public string? PublicKey { get; set; }

    /// <summary>Private key, base64url; signs every request, never leaves the server.</summary>
    public string? PrivateKey { get; set; }

    /// <summary>Contact for the push services, an https address or a mailto link.</summary>
    public string? Subject { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey)
        && !string.IsNullOrWhiteSpace(Subject);
}
