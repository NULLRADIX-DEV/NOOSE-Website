using System.Security.Cryptography;

namespace NOOSE_Website.Services.WebPush;

/// <summary>The <c>--vapid-schluessel</c> switch: prints a fresh key pair and exits.</summary>
public static class VapidKeyTool
{
    public const string Switch = "--vapid-schluessel";

    /// <summary>A P-256 pair as base64url: the public key uncompressed (65 bytes), the private key raw (32 bytes).</summary>
    public static (string PublicKey, string PrivateKey) Create()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(includePrivateParameters: true);
        var publicKey = new byte[65];
        publicKey[0] = 0x04;
        p.Q.X!.CopyTo(publicKey, 1);
        p.Q.Y!.CopyTo(publicKey, 33);
        return (System.Buffers.Text.Base64Url.EncodeToString(publicKey), System.Buffers.Text.Base64Url.EncodeToString(p.D!));
    }

    public static int Run()
    {
        var (publicKey, privateKey) = Create();
        Console.WriteLine($"WebPush__PublicKey={publicKey}");
        Console.WriteLine($"WebPush__PrivateKey={privateKey}");
        Console.WriteLine("WebPush__Subject=https://fibhq.com");
        return 0;
    }
}
