namespace BasicOperations;

[TestClass]
public sealed class FolderTests : TemporaryFolder
{
    [TestMethod]
    public void RenameKeepsNestedFiles()
    {
        Folder("stary/podfolder");
        Write("stary/podfolder/test.jpg");
        string result = SafeFiles.Rename(At("stary"), "Łódź 2026", true);
        Assert.AreEqual(At("Łódź 2026"), result);
        Assert.IsFalse(Directory.Exists(At("stary")));
        Assert.AreEqual("oryginał", File.ReadAllText(At("Łódź 2026/podfolder/test.jpg")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TransferIncludesEmptyDirectoriesAndBinaryData(bool copy)
    {
        Folder("album/pusty");
        Folder("album/rok");
        byte[] bytes = [0, 1, 128, 254, 255];
        File.WriteAllBytes(At("album/rok/zdjęcie.jpg"), bytes);
        SafeFiles.TransferDirectory(At("album"), At("cel"), copy);
        Assert.AreEqual(copy, Directory.Exists(At("album")));
        Assert.IsTrue(Directory.Exists(At("cel/pusty")));
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(At("cel/rok/zdjęcie.jpg")));
    }

    [TestMethod]
    [DataRow(true, "ALBUM")]
    [DataRow(false, "album/rok/../nowy")]
    [DataRow(true, "album/rok/nowy")]
    [DataRow(false, "album")]
    public void RejectsSelfAndDescendants(bool copy, string destination)
    {
        Folder("album/rok");
        string original = Write("album/rok/plik.jpg");
        Assert.ThrowsException<IOException>(() =>
            SafeFiles.TransferDirectory(At("album"), At(destination), copy));
        Assert.AreEqual("oryginał", File.ReadAllText(original));
        Assert.AreEqual(1, Directory.GetDirectories(At("album"), "*", SearchOption.AllDirectories).Length);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExistingDestinationIsNotMerged(bool copy)
    {
        string source = Folder("album");
        string target = Folder("album2");
        string first = Write("album/plik.jpg");
        string second = Write("album2/plik.jpg", "inne");
        Assert.ThrowsException<IOException>(() => SafeFiles.TransferDirectory(source, target, copy));
        Assert.AreEqual("oryginał", File.ReadAllText(first));
        Assert.AreEqual("inne", File.ReadAllText(second));
    }
}
