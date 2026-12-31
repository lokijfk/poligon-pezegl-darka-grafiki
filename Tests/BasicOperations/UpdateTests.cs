using poligon_pezeglądarka_grafiki.Services;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BasicOperations;

[TestClass]
public sealed class UpdateTests : TemporaryFolder
{
    private sealed class Responses(params byte[][] data) : HttpMessageHandler
    {
        internal List<Uri> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.IsTrue(request.Headers.UserAgent.Any());
            Requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new ByteArrayContent(data[Requests.Count - 1]) });
        }
    }

    private static byte[] TestZip(bool complete, bool includeEnglish = true)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            string name = BrokerFile.GetProjectName;
            foreach (string file in InstallationService.Dependencies.Concat(
                [name + ".exe", name + ".dll", name + ".runtimeconfig.json", name + ".deps.json", "Config/default.ini"]))
            {
                if (!complete && file == "Config/default.ini") continue;
                using var output = zip.CreateEntry(file).Open();
                output.WriteByte(1);
            }
            if (includeEnglish)
            {
                using var language = zip.CreateEntry("Languages/en-US.txt").Open();
                language.WriteByte(1);
            }
        }
        return buffer.ToArray();
    }

    private static readonly byte[] Zip = TestZip(true);
    private static readonly string Hash = Convert.ToHexString(SHA256.HashData(Zip));
    private const string Name = "Poligon-V2.10.0-win-x64.zip";

    private static byte[] Metadata(bool draft = false, bool preview = false, string name = Name) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            tag_name = "v2.10.0", draft, prerelease = preview, body = "Zażółć",
            assets = new object[]
            {
                new { name, state = "uploaded", digest = "sha256:" + Hash, browser_download_url = "https://example.org" },
                new { name = name + ".sha256", state = "uploaded" }
            }
        });

    [TestMethod]
    public async Task MissingCodecsMayOnlyRequestSameRelease()
    {
        var handler = new Responses(Metadata(), Metadata());
        using var client = new HttpClient(handler);
        var updates = new GitHubUpdates(client);
        Assert.IsNotNull(await updates.CheckAsync(new(2, 10, 0), default, exact: true));
        Assert.IsNull(await updates.CheckAsync(new(2, 3, 0), default, exact: true));
        Assert.IsTrue(handler.Requests.Last().AbsolutePath.EndsWith("/releases/tags/v2.3.0"));
    }

    [TestMethod]
    public async Task CheckReadsOnlyMetadataAndComparesNumbers()
    {
        var handler = new Responses(Metadata(), Metadata(), Metadata(), Metadata(true), Metadata(preview: true));
        using var client = new HttpClient(handler);
        var updates = new GitHubUpdates(client);
        Assert.AreEqual("Zażółć", (await updates.CheckAsync(new(2, 9, 0), default))?.Notes);
        Assert.IsNull(await updates.CheckAsync(new(2, 10, 0), default));
        Assert.IsNull(await updates.CheckAsync(new(3, 0, 0), default));
        Assert.IsNull(await updates.CheckAsync(new(2, 0, 0), default));
        Assert.IsNull(await updates.CheckAsync(new(2, 0, 0), default));
        Assert.IsTrue(handler.Requests.All(u => u.Host == "api.github.com" && u.AbsolutePath.EndsWith("/releases/latest")));
    }

    [TestMethod]
    public async Task MissingWindowsPackageIsNotOffered()
    {
        using var client = new HttpClient(new Responses(Metadata(name: "other.zip")));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new GitHubUpdates(client).CheckAsync(new(2, 0, 0), default));
    }

    [TestMethod]
    public async Task ExplicitDownloadChecksBothHashesAndIgnoresRemoteUrl()
    {
        byte[] sum = Encoding.ASCII.GetBytes($"{Hash}  {Name}\r\n");
        var handler = new Responses(Metadata(), sum, Zip, sum, [4], [5]);
        using var client = new HttpClient(handler);
        var updates = new GitHubUpdates(client);
        var release = (await updates.CheckAsync(new(2, 0, 0), default))!;
        CollectionAssert.AreEqual(Zip, await updates.DownloadAsync(release, default));
        Assert.AreEqual($"https://github.com/lokijfk/poligon-pezegl-darka-grafiki/releases/download/v2.10.0/{Name}",
            handler.Requests.Last().AbsoluteUri);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => updates.DownloadAsync(release, default));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => updates.DownloadAsync(release, default));
        Assert.AreEqual(6, handler.Requests.Count);
    }

    [TestMethod]
    public async Task MissingBaseLanguageBlocksMultilingualUpdate()
    {
        byte[] zip = TestZip(true, false);
        string digest = Convert.ToHexString(SHA256.HashData(zip));
        using var client = new HttpClient(new Responses(Encoding.ASCII.GetBytes($"{digest}  {Name}"), zip));
        var error = await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            new GitHubUpdates(client).DownloadAsync(new(new Version(2, 10, 0), "", digest), default));
        StringAssert.Contains(error.Message, "Languages/en-US.txt");
    }

    [TestMethod]
    public async Task ValidDigestCannotHideMissingFileAtDownload()
    {
        byte[] zip = TestZip(false);
        string digest = Convert.ToHexString(SHA256.HashData(zip));
        using var client = new HttpClient(new Responses(Encoding.ASCII.GetBytes($"{digest}  {Name}"), zip));
        var error = await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            new GitHubUpdates(client).DownloadAsync(new(new Version(2, 10, 0), "", digest), default));
        StringAssert.Contains(error.Message, "Config/default.ini");
    }

    [TestMethod]
    public void IncompleteArchiveNeverWritesFiles()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true)) zip.CreateEntry("../outside");
        Assert.ThrowsException<InvalidDataException>(() => GitHubUpdates.Prepare(stream.ToArray(), new(2, 0, 0), At("packages")));
        Assert.IsFalse(Directory.Exists(At("packages")));
        Assert.IsFalse(File.Exists(At("outside")));
    }

    [TestMethod]
    [TestCategory("Online")]
    public async Task PublicPackageMatchesReleaseWithoutRunningIt()
    {
        if (Environment.GetEnvironmentVariable("POLIGON_TEST_GITHUB") != "1")
            Assert.Inconclusive("Test rzeczywistej paczki wymaga POLIGON_TEST_GITHUB=1.");
        var updates = GitHubUpdates.Shared;
        var release = await updates.CheckAsync(new(0, 0, 0), default);
        Assert.IsNotNull(release);
        byte[] bytes = await updates.DownloadAsync(release, default);
        string exe = GitHubUpdates.Prepare(bytes, release.Version, At("packages"));
        Assert.IsTrue(InstallationService.Complete(Path.GetDirectoryName(exe)!, BrokerFile.GetProjectName, release.Version));
    }
}
