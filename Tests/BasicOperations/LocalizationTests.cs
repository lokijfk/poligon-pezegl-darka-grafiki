using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class LocalizationTests : TemporaryFolder
{
    [TestMethod]
    public void FullTranslationsAndTemplateHaveSameKeys()
    {
        var texts = new Localization(Localization.OfficialFolder, null, "pl-PL");
        Assert.AreEqual(0, texts.Issues.Count, string.Join(", ", texts.Issues));
        var english = texts.Languages.Single(pack => pack.Code == "en-US").Entries;
        Assert.IsTrue(english.Count > 580);
        foreach (var code in new[] { "en-US", "pl-PL", "uk-UA", "ja-JP" })
        {
            texts.Select(code);
            Assert.AreEqual(code, texts.Selected.Code);
            CollectionAssert.AreEquivalent(english.Keys.ToArray(), texts.Selected.Entries.Keys.ToArray(), code);
            Assert.AreEqual(1d, texts.Coverage, code);
        }
        var template = File.ReadAllLines(Path.Combine(Localization.OfficialFolder, "Template.txt"));
        var keys = new List<string>();
        string group = "";
        foreach (var line in template)
        {
            if (line.StartsWith('[')) group = line[1..^1];
            if (group != "Language" && line.EndsWith('=') && !line.StartsWith('#')) keys.Add(group + "." + line[..^1]);
        }
        CollectionAssert.AreEquivalent(english.Keys.ToArray(), keys);
        foreach (var pair in english)
        {
            Assert.IsTrue(texts.Selected.Entries.ContainsKey(pair.Key), pair.Key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(pair.Value), pair.Key);
        }
    }

    [TestMethod]
    public void SystemRegionAndEnglishFallback()
    {
        var texts = new Localization(Localization.OfficialFolder, null, "pl");
        Assert.AreEqual("Ustawienia", texts["UI.Settings"]);
        texts.Select("ja-JP");
        Assert.AreEqual("設定", texts["UI.Settings"]);
        Assert.AreEqual("写真とフォルダーのフィルター", texts["UI.PhotoAndFolderFilters"]);
        texts.Select("uk");
        Assert.AreEqual("Налаштування", texts["UI.Settings"]);
        Assert.AreEqual("Фільтри фото й папок", texts["UI.PhotoAndFolderFilters"]);
        texts.Select("no-such-language");
        Assert.AreEqual("en-US", texts.Selected.Code);
        Assert.AreEqual("[UI.Absent]", texts["UI.Absent"]);
    }

    [TestMethod]
    public void ReloadRespectsUserEditsAndSkipsBrokenEntries()
    {
        string user = Folder("Languages");
        const string header = "[Language]\nCode=fr-FR\nName=Français\nAuthor=Zoé\n[UI]\n";
        string path = Write("Languages/fr.txt", header + "Settings=Écran = 2\\nLigne\nClose=\nInfo={5}\nSettings=Duplicate\n");
        Write("Languages/invalid.txt", "broken");
        Write("Languages/custom.txt", "[Language]\nCode=pl-PL\nName=Polski\n[UI]\nSettings=Moje opcje");
        var texts = new Localization(Localization.OfficialFolder, user, "fr-FR");
        Assert.IsTrue(texts.Coverage is > 0 and < 1);
        Assert.AreEqual("Photo and folder filters", texts["UI.PhotoAndFolderFilters"]);
        Assert.AreEqual("Écran = 2\nLigne", texts["UI.Settings"]);
        Assert.AreEqual("Close", texts["UI.Close"]);
        Assert.AreEqual("Author: {0}   ·   Translated: {1:P0}", texts["UI.Info"]);
        Assert.AreEqual("Zoé", texts.Selected.Author);
        Assert.IsTrue(texts.Issues.Count >= 3);
        texts.Select("pl-PL");
        Assert.AreEqual("Moje opcje", texts["UI.Settings"]);
        Assert.AreEqual("Zamknij", texts["UI.Close"]);
        File.WriteAllText(path, header + "Settings=Paramètres");
        texts.Reload(Localization.OfficialFolder, user, "fr-FR");
        Assert.AreEqual("Paramètres", texts["UI.Settings"]);
    }

    [TestMethod]
    public void PhotoCountsUseLanguageRules()
    {
        var texts = new Localization(Localization.OfficialFolder, null, "pl-PL");
        Assert.AreEqual("Wybrano 1 zdjęcie", texts.PhotoCount(1));
        Assert.AreEqual("Wybrano 22 zdjęcia", texts.PhotoCount(22));
        Assert.AreEqual("Wybrano 12 zdjęć", texts.PhotoCount(12));
        texts.Select("uk-UA");
        Assert.AreEqual("Вибрано 21 фото", texts.PhotoCount(21));
        texts.Select("ja-JP");
        Assert.AreEqual("写真を21枚選択中", texts.PhotoCount(21));
        texts.Select("en-US");
        Assert.AreEqual("1 photo selected", texts.PhotoCount(1));
    }

    [TestMethod]
    public void UpdaterExtractsOfficialTextsAndSkipsUnknownPaths()
    {
        using var buffer = new MemoryStream();
        string name = BrokerFile.GetProjectName;
        using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            foreach (var file in InstallationService.Dependencies.Concat(
                [name + ".exe", name + ".dll", name + ".runtimeconfig.json", name + ".deps.json", "Config/default.ini",
                    "Languages/../outside.txt", "Languages/custom.txt"]).Concat(Localization.Files.Select(f => "Languages/" + f)))
            {
                using var output = zip.CreateEntry(file).Open();
                if (file == name + ".dll") output.Write(File.ReadAllBytes(typeof(Localization).Assembly.Location));
                else if (file == "Languages/../outside.txt" || file == "Languages/custom.txt") output.WriteByte(1);
                else if (file.StartsWith("Languages/")) output.Write(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file)));
                else output.WriteByte(1);
            }
        }
        var exe = GitHubUpdates.Prepare(buffer.ToArray(), Version.Parse(InstallationService.Version), At("packages"));
        string root = Path.GetDirectoryName(exe)!;
        Assert.IsFalse(File.Exists(Path.Combine(root, "outside.txt")));
        var path = Path.Combine(root, "Languages");
        Assert.IsFalse(File.Exists(Path.Combine(path, "custom.txt")));
        Assert.AreEqual("Налаштування", new Localization(path, null, "uk-UA")["UI.Settings"]);
    }

    [TestMethod]
    public void InstallCopiesOfficialLanguages()
    {
        var source = Folder("source");
        Folder("source/Config");
        Write("source/Config/default.ini");
        Folder("source/Languages");
        foreach (var file in Localization.Files)
            File.Copy(Path.Combine(Localization.OfficialFolder, file), At("source/Languages/" + file));
        foreach (var file in new[] { "app.exe", "app.dll", "app.deps.json", "app.runtimeconfig.json" })
            Write("source/" + file);
        SafeFiles.Install(source, At("install"), "app", []);
        Assert.AreEqual("設定", new Localization(At("install/Languages"), null, "ja-JP")["UI.Settings"]);
    }
}
