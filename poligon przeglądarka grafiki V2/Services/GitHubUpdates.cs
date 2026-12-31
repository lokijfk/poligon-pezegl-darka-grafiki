using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Stabilne wydanie z paczką dla Windows x64 i sumą kontrolną GitHuba.</summary>
internal sealed record ReleaseInfo(Version Version, string Notes, string Digest)
{
    internal string FileName => $"Poligon-V{Version}-win-x64.zip";
}

/// <summary>Sprawdza wydania bez uwierzytelniania. Adresy buduje wyłącznie dla repozytorium projektu.</summary>
internal sealed class GitHubUpdates(HttpClient client)
{
    private const string Repository = "lokijfk/poligon-pezegl-darka-grafiki";
    private const int MaxZip = 64 * 1024 * 1024;
    internal static GitHubUpdates Shared { get; } = new(new HttpClient { Timeout = TimeSpan.FromMinutes(3) });

    /// <summary>Limit obejmuje też odpowiedzi bez nagłówka Content-Length.</summary>
    private async Task<byte[]> ReadAsync(string url, int limit, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd($"Poligon/{InstallationService.Version}");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(limit, token).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
    }

    /// <summary>Pobiera wyłącznie opis wydania. Pomija szkice i wersje testowe.</summary>
    internal async Task<ReleaseInfo?> CheckAsync(Version current, CancellationToken token, bool exact = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        string route = exact ? $"tags/v{current}" : "latest";
        using var json = JsonDocument.Parse(await ReadAsync($"https://api.github.com/repos/{Repository}/releases/{route}",
            1024 * 1024, timeout.Token).ConfigureAwait(false));
        var root = json.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        string? tag = root.GetProperty("tag_name").GetString();
        if (tag is not ['v', ..] || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}")
            throw new InvalidDataException(Txt.Get("Message.UnknownVersionFormat"));
        if (exact ? version != current : version <= current) return null;
        var assets = root.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("state").GetString() == "uploaded")
            .ToDictionary(a => a.GetProperty("name").GetString()!);
        string name = $"Poligon-V{version}-win-x64.zip";
        if (!assets.TryGetValue(name, out var zip) || !assets.ContainsKey(name + ".sha256") ||
            zip.GetProperty("digest").GetString() is not string digest || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
            digest.Length != 71 || !digest[7..].All(Uri.IsHexDigit))
            throw new InvalidDataException(Txt.Get("Message.MissingPackageOrSha256Checksum"));
        return new(version, root.GetProperty("body").GetString() ?? "", digest[7..]);
    }

    /// <summary>Po decyzji użytkownika porównuje ZIP z sumą z API i osobnego pliku wydania.</summary>
    internal async Task<byte[]> DownloadAsync(ReleaseInfo release, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        string url = $"https://github.com/{Repository}/releases/download/v{release.Version}/{release.FileName}";
        string checksum = Encoding.ASCII.GetString(await ReadAsync(url + ".sha256", 512, timeout.Token).ConfigureAwait(false));
        if (!checksum.Trim().Equals($"{release.Digest}  {release.FileName}", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Txt.Get("Message.ChecksumFileDoesNotMatchThe"));
        byte[] bytes = await ReadAsync(url, MaxZip, timeout.Token).ConfigureAwait(false);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(release.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Txt.Get("Message.IncorrectSha256ChecksumForDownloaded"));
        using var archive = new ZipArchive(new MemoryStream(bytes));
        CheckContents(archive, release.Version);
        return bytes;
    }

    /// <summary>Sprawdza kompletność już przy pobieraniu. Klucze pochodzą z listy aplikacji.</summary>
    private static Dictionary<string, ZipArchiveEntry> CheckContents(ZipArchive archive, Version version)
    {
        string name = BrokerFile.GetProjectName;
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
            if (!entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException(Txt.Get("Message.ThePackageContainsDuplicateFileNames"));
        var required = new[] { name + ".exe", name + ".dll", name + ".deps.json", name + ".runtimeconfig.json",
            "Config/default.ini" }.Concat(InstallationService.RequiredFor(version)).ToArray();
        long remaining = 256L * 1024 * 1024;
        var files = new Dictionary<string, ZipArchiveEntry>();
        foreach (string key in required)
        {
            if (!entries.TryGetValue(key, out var entry) || entry.Length == 0)
                throw new InvalidDataException(Txt.Get("Message.MissingOrEmptyFileInPackage", key));
            if (entry.Length > remaining)
                throw new InvalidDataException(Txt.Get("Message.TheExtractedProgramExceedsThe256"));
            remaining -= entry.Length;
            files.Add(key, entry);
        }
        foreach (var file in Localization.Files)
        {
            string key = "Languages/" + file;
            if (!entries.TryGetValue(key, out var entry))
            {
                if (version >= new Version(2, 2, 0) && file == "en-US.txt")
                    throw new InvalidDataException(Txt.Get("Message.MissingOrEmptyFileInPackage", key));
                continue;
            }
            if (entry.Length is <= 0 or > 2097152 || entry.Length > remaining) throw new InvalidDataException(key);
            remaining -= entry.Length;
            files.Add(key, entry);
        }
        return files;
    }

    /// <summary>Rozpakowuje tylko znane składniki do nowego katalogu. Nigdy nie zapisuje ścieżek z ZIP-a.</summary>
    internal static string Prepare(byte[] bytes, Version expected, string parent)
    {
        string name = BrokerFile.GetProjectName;
        using var archive = new ZipArchive(new MemoryStream(bytes));
        var files = CheckContents(archive, expected);
        string folder = Path.Combine(parent, $"{expected}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "Config"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "Languages"));
            foreach (var (key, entry) in files)
                entry.ExtractToFile(Path.Combine(folder, key));
            var actual = AssemblyName.GetAssemblyName(Path.Combine(folder, name + ".dll")).Version;
            if (actual?.ToString(3) != expected.ToString())
                throw new InvalidDataException(Txt.Get("Message.TheApplicationVersionDoesNotMatch"));
            return Path.Combine(folder, name + ".exe");
        }
        catch
        {
            Directory.Delete(folder, true);
            throw;
        }
    }
}
