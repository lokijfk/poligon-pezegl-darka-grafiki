using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;

namespace BasicOperations;

[TestClass]
public sealed class UpgradeIntegrationTests : TemporaryFolder
{
    private const string OldHash = "845B183BDC7D3356E9900D100C734B67480C2ED22225A876F12AF6C437F3B7D5";
    private static readonly Version Next = Version.Parse(InstallationService.Version);

    /// <summary>Udostępnia lokalny odpowiednik nieopublikowanego wydania pod ścisłą listą adresów.</summary>
    private sealed class Release(byte[] zip) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string name = $"Poligon-V{Next}-win-x64.zip";
            string download = $"/lokijfk/poligon-pezegl-darka-grafiki/releases/download/v{Next}/{name}";
            string hash = Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant();
            HttpContent data = request.RequestUri!.AbsolutePath switch
            {
                var url when url == $"/repos/lokijfk/poligon-pezegl-darka-grafiki/releases/tags/v{Next}" =>
                    new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        tag_name = $"v{Next}", draft = false, prerelease = false, body = "",
                        assets = new[] { new { name, state = "uploaded", digest = "sha256:" + hash },
                            new { name = name + ".sha256", state = "uploaded", digest = "" } }
                    })),
                var url when url == download + ".sha256" =>
                    new StringContent(hash + "  " + name),
                var url when url == download => new ByteArrayContent(zip),
                _ => throw new AssertFailedException(request.RequestUri.ToString())
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = data });
        }
    }

    [TestMethod]
    public async Task Upgrade222ThenMigrateWithAssociations()
    {
        var old = Environment.GetEnvironmentVariable("POLIGON_TEST_222_ZIP");
        var current = Environment.GetEnvironmentVariable("POLIGON_TEST_RELEASE_ZIP");
        if (string.IsNullOrEmpty(old) || string.IsNullOrEmpty(current))
            Assert.Inconclusive($"Wymagane są paczki 2.2.2 i {Next}.");
        byte[] previous = File.ReadAllBytes(old);
        Assert.AreEqual(OldHash, Convert.ToHexString(SHA256.HashData(previous)));
        var profile = new ProfileInstallation(Folder("profil użytkownika"));
        ZipFile.ExtractToDirectory(new MemoryStream(previous), profile.Legacy);
        string name = BrokerFile.GetProjectName;
        string original = Path.Combine(profile.Legacy, name + ".exe");
        string ini = Path.Combine(profile.Legacy, name + ".ini");
        File.WriteAllText(ini, "[General]\nExtensionDefaultsVersion=2\nExtension=.jpg,.heic\n[Interface]\nWheelChangesPhoto=True");
        var config = File.ReadAllBytes(ini);
        var db = Path.Combine(Folder(@"profil użytkownika\Poligon\GrafikaV2"), "biblioteka.json");
        File.WriteAllText(db, "test");
        Assert.IsTrue(profile.CanMigrate);
        byte[] zip = File.ReadAllBytes(current);
        var context = new AssemblyLoadContext("Poligon 2.2.2", isCollectible: true);
        try
        {
            using var input = File.OpenRead(Path.ChangeExtension(original, ".dll"));
            var assembly = context.LoadFromStream(input);
            Assert.AreEqual("2.2.2", assembly.GetName().Version!.ToString(3));
            var type = assembly.GetType(typeof(GitHubUpdates).FullName!, true)!;
            var method = type.GetMethod("Prepare", BindingFlags.Static | BindingFlags.NonPublic)!;
            string partial = Path.GetDirectoryName((string)method.Invoke(null, [zip, Next, At("stary")])!)!;
            Assert.IsFalse(InstallationService.Complete(partial, name));
            Assert.ThrowsException<IOException>(() => InstallationService.InstallFrom(partial, profile, out _));
            CollectionAssert.AreEqual(config, File.ReadAllBytes(ini));
        }
        finally { context.Unload(); }

        using var http = new HttpClient(new Release(zip));
        var updates = new GitHubUpdates(http);
        var release = await updates.CheckAsync(Next, default, exact: true);
        Assert.IsNotNull(release);
        var verified = await updates.DownloadAsync(release, default);
        string source = Path.GetDirectoryName(GitHubUpdates.Prepare(verified, Next, At("pełny")))!;
        string key = @"Software\PoligonTest-" + Guid.NewGuid().ToString("N");
        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(key);
            using var classes = root.CreateSubKey(@"Software\Classes");
            using var choice = root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoice");
            choice.SetValue("ProgId", "Old.Editor");
            var associations = new ImageAssociations(root, classes);
            Assert.IsFalse(associations.Retarget(original));
            string[] formats = [".jpg", ".gif", ".heic", ".webp", ".tiff"];
            associations.Apply(formats.ToHashSet(), original);
            string link = At("skrót.lnk");
            Shortcut.Create(link, original, "", profile.Legacy, name, "", original);
            Assert.AreEqual(original, Shortcut.Target(link), true);
            string upgraded = InstallationService.InstallFrom(source, profile, out string? backup);
            Assert.AreEqual(original, upgraded);
            Assert.IsNotNull(backup);
            Assert.AreEqual("2.2.2", AssemblyName.GetAssemblyName(Path.Combine(backup, name + ".dll")).Version!.ToString(3));
            CollectionAssert.AreEqual(config, File.ReadAllBytes(ini));
            string exe = InstallationService.InstallFrom(source, profile, out _, profile.Suggested, ini);
            string target = new ProfileInstallation(At("profil użytkownika")).Target;
            Assert.AreEqual(profile.Suggested, target);
            Assert.IsFalse(profile.CanMigrate);
            Assert.IsTrue(InstallationService.Complete(target, name));
            Assert.AreEqual(Next.ToString(), AssemblyName.GetAssemblyName(Path.ChangeExtension(exe, ".dll")).Version!.ToString(3));
            CollectionAssert.AreEqual(config, File.ReadAllBytes(Path.Combine(target, name + ".ini")));
            Assert.AreEqual("test", File.ReadAllText(db));
            Assert.IsTrue(File.Exists(original));
            Shortcut.Create(link, exe, "", target, name, "", exe);
            Assert.AreEqual(exe, Shortcut.Target(link), true);
            Assert.IsTrue(associations.Retarget(exe));
            using var command = classes.OpenSubKey(ImageAssociations.Id + @"\shell\open\command");
            Assert.AreEqual($"\"{exe}\" \"%1\"", command!.GetValue(""));
            CollectionAssert.AreEquivalent(formats, associations.List().Where(x => x.Enabled).Select(x => x.Extension).ToArray());
            Assert.AreEqual("Old.Editor", choice.GetValue("ProgId"));
            Assert.AreEqual("Old.Editor", associations.List().Single(x => x.Extension == ".jpg").Previous);
            associations.Apply(new HashSet<string>(), exe);
            Assert.IsFalse(associations.List().Any(x => x.Enabled));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
    }
}
