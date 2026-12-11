using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WirePulse;

internal static class StableUpdateManifest
{
    internal const string ManifestName = "UPDATE-MANIFEST.json";
    internal const string SignatureName = "UPDATE-MANIFEST.sig";
    const int ManifestLimit = 65536;
    const int SignatureLimit = 256;

    public static bool Required(ReleaseVersion version) => version.Pre.Length == 0 &&
        version.CompareTo(new ReleaseVersion(5, 3, 0)) >= 0;

    static async Task<byte[]> ReadBounded(HttpClient client, UpdateRelease release, UpdateAsset? asset, string name, int maximum, CancellationToken cancel)
    {
        if (asset == null || asset.Size <= 0 || asset.Size > maximum || !UpdateService.IsReleaseAsset(asset, release.Tag, name))
            throw new InvalidDataException("Falta el manifiesto firmado de la actualización.");
        using var response = await client.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != asset.Size)
            throw new InvalidDataException("Tamaño del manifiesto de actualización no válido.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancel);
        var bytes = new byte[(int)asset.Size];
        await stream.ReadExactlyAsync(bytes, cancel);
        var trailing = new byte[1];
        if (await stream.ReadAsync(trailing, cancel) != 0)
            throw new InvalidDataException("Tamaño del manifiesto de actualización no válido.");
        return bytes;
    }

    public static async Task<string> VerifiedHash(HttpClient client, UpdateRelease release, CancellationToken cancel)
    {
        using var key = typeof(StableUpdateManifest).Assembly.GetManifestResourceStream("WirePulse.UpdateRoot");
        if (key == null) throw new InvalidDataException("No se ha configurado la clave pública de actualizaciones.");
        using var reader = new StreamReader(key);
        string pem = await reader.ReadToEndAsync(cancel);
        var manifest = await ReadBounded(client, release, release.SignedManifest, ManifestName, ManifestLimit, cancel);
        var signature = await ReadBounded(client, release, release.ManifestSignature, SignatureName, SignatureLimit, cancel);
        using var signer = ECDsa.Create();
        signer.ImportFromPem(pem);
        if (signer.ExportParameters(false).Curve.Oid.Value != "1.2.840.10045.3.1.7" ||
            !signer.VerifyData(manifest, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
            throw new InvalidDataException("Firma del manifiesto de actualización no válida.");

        using var document = JsonDocument.Parse(manifest);
        var root = document.RootElement;
        if (root.GetProperty("schema").GetInt32() != 1 || root.GetProperty("tag").GetString() != release.Tag ||
            !Regex.IsMatch(root.GetProperty("commit").GetString() ?? "", "^[a-f0-9]{40}$") ||
            !root.GetProperty("assets").TryGetProperty(release.Asset.Name, out var asset) ||
            asset.GetProperty("size").GetInt64() != release.Asset.Size ||
            !UpdateService.IsReleaseAsset(release.Asset, release.Tag, release.Asset.Name))
            throw new InvalidDataException("El manifiesto no corresponde a esta actualización.");
        string hash = asset.GetProperty("sha256").GetString() ?? "";
        if (!Regex.IsMatch(hash, "^[a-f0-9]{64}$")) throw new InvalidDataException("Suma de verificación no válida.");
        return hash;
    }
}
