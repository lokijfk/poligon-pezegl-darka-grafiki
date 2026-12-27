using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class BrowsingFilterTests : TemporaryFolder
{
    [TestMethod]
    public void NormalizesExtensionsAndRemovesDuplicates()
    {
        Assert.AreEqual(".jpg,.png,.webp", BrowsingFilter.NormalizeExtensions("JPG, .PNG; jpg webP"));
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow(".")]
    [DataRow("*.jpg")]
    [DataRow("png, ../jpeg")]
    public void InvalidExtensionsAreRejected(string text)
    {
        Assert.ThrowsException<ArgumentException>(() => BrowsingFilter.NormalizeExtensions(text));
    }

    [TestMethod]
    public async Task HiddenBranchDoesNotMatchItsSiblingWithSimilarName()
    {
        string root = Folder("album");
        string hidden = Folder("album/Kot");
        string nested = Folder("album/Kot/sub");
        string sibling = Folder("album/Koty");
        Write("album/Kot/sub/a.jpg");
        Write("album/Koty/a.jpg");
        var filter = new BrowsingFilter([".jpg"], [hidden.ToUpperInvariant()]);
        var tree = DirectoryService.ScanFolder(root, filter);
        Assert.AreEqual(sibling, tree.Children.Single().Path);
        Assert.AreEqual(0, DirectoryService.CountFiles(nested, filter));
        Assert.AreEqual(0, (await BrokerFile.ReadGalleryAsync(nested, "Nazwa", "", filter, default)).Length);
    }

    [TestMethod]
    public async Task TreeAndGalleryUseTheSameFilesAndKeepAncestors()
    {
        string root = Folder("album");
        string leaf = Folder("album/a/b");
        Folder("album/empty");
        Write("album/empty/a.txt");
        Write("album/a/b/1.jpg");
        Write("album/a/b/2.JPG");
        Write("album/a/b/3.png");
        var filter = new BrowsingFilter([".jpg"], [], [Path.Combine(leaf, "1.JPG")], true);
        var tree = DirectoryService.ScanFolder(root, filter);
        Assert.AreEqual(0, tree.CountFiles);
        var node = tree.Children.Single().Children.Single();
        Assert.AreEqual(1, node.CountFiles);
        var files = await BrokerFile.ReadGalleryAsync(leaf, "Nazwa", "", filter, default);
        Assert.AreEqual("2.JPG", files.Single().Name);
        Assert.AreEqual(files.Length, DirectoryService.CountFiles(leaf, filter));
    }

    [TestMethod]
    public void InterruptedUpdateDoesNotChangeMemoryOrDisk()
    {
        string path = Write("settings.ini", "[General]\nExtension=.png\n");
        var ini = new IniFile(path);
        Assert.ThrowsException<IOException>(() => ini.Update(copy =>
        {
            copy.SetValue("General", "Extension", ".jpg");
            throw new IOException("Przerwany zapis");
        }));
        Assert.AreEqual(".png", ini.GetValue("General", "Extension"));
        Assert.AreEqual(".png", new IniFile(path).GetValue("General", "Extension"));
    }
}
