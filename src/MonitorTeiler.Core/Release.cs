using System.Security.Cryptography;
using System.Text.Json;

namespace MonitorTeiler.Core;

public sealed record Release(Version Version, Uri Download, long Size, string Digest)
{
    public const string Repository = "CodingEmil/monitor-teiler";
    public const long MaxSize = 250_000_000;

    public static Release? Parse(string json, Version installed)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.GetProperty("prerelease").GetBoolean() || root.GetProperty("draft").GetBoolean()) return null;
        var tag = root.GetProperty("tag_name").GetString();
        if (tag is not ['v', ..] || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}")
            throw new InvalidDataException("Ungültige Versionsnummer im GitHub-Release.");
        if (version <= installed) return null;
        var url = $"https://github.com/{Repository}/releases/download/{tag}/MonitorTeiler.exe";
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != "MonitorTeiler.exe" ||
                asset.GetProperty("browser_download_url").GetString() != url) continue;
            var size = asset.GetProperty("size").GetInt64();
            var digest = asset.GetProperty("digest").GetString();
            if (size is > 0 and <= MaxSize && digest is { Length: 71 } &&
                digest.StartsWith("sha256:", StringComparison.Ordinal) && digest[7..].All(Uri.IsHexDigit))
                return new(version, new(url), size, digest[7..]);
        }
        throw new InvalidDataException("Keine passende EXE mit SHA-256-Prüfsumme gefunden.");
    }

    public async Task VerifyAsync(Stream stream, CancellationToken token)
    {
        if (stream.Length != Size || !Convert.ToHexString(await SHA256.HashDataAsync(stream, token))
                .Equals(Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Das Update ist unvollständig oder die Prüfsumme stimmt nicht.");
    }
}
