using System.Security.Cryptography;
using System.Text.Json;

namespace MusicDL.Portable;

internal static class GitHubReleaseDownload
{
    internal sealed record Asset(string Name, Uri Url, long Size, string? Sha256);

    internal static Asset? FindPortableZip(JsonElement release, string owner, string repository, string tag)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var item in assets.EnumerateArray())
        {
            if (!item.TryGetProperty("name", out var nameValue)
                || !item.TryGetProperty("browser_download_url", out var urlValue)
                || !item.TryGetProperty("size", out var sizeValue) || !sizeValue.TryGetInt64(out var size) || size <= 0)
                continue;
            var name = nameValue.GetString();
            if (string.IsNullOrEmpty(name) || name.Contains('/') || name.Contains('\\')
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !(name.StartsWith("MusicDL.Portable-", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("MusicDL.Portable.zip", StringComparison.OrdinalIgnoreCase))
                || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                || !Uri.TryCreate(urlValue.GetString(), UriKind.Absolute, out var url)
                || url.Scheme != Uri.UriSchemeHttps || !url.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                continue;
            var expectedPath = $"/{owner}/{repository}/releases/download/{tag}/{name}";
            if (!Uri.UnescapeDataString(url.AbsolutePath).Equals(expectedPath, StringComparison.OrdinalIgnoreCase))
                continue;
            var digest = item.TryGetProperty("digest", out var digestValue) ? digestValue.GetString() : null;
            var sha256 = digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true
                ? digest[7..] : null;
            if (sha256 is not null && (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit)))
                continue;
            return new Asset(name, url, size, sha256);
        }
        return null;
    }

    internal static async Task DownloadAsync(HttpClient client, Asset asset, string destination,
        IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, asset.Url);
            request.Headers.UserAgent.ParseAdd("MusicDLPortable");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920];
                long total = 0;
                var previousPercent = -1;
                int count;
                while ((count = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += count;
                    if (total > asset.Size) throw new InvalidDataException("更新檔驗證失敗，請重新下載。");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                    var percent = (int)(total * 100.0 / asset.Size);
                    if (percent != previousPercent) progress?.Report(previousPercent = percent);
                }
                var actualHash = Convert.ToHexString(hash.GetHashAndReset());
                if (total != asset.Size || (asset.Sha256 is not null
                    && !actualHash.Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("更新檔驗證失敗，請重新下載。");
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
