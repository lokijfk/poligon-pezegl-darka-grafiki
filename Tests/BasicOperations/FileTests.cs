namespace BasicOperations;

[TestClass]
public sealed class FileTests : TemporaryFolder
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TransferPreservesContentsAndHandlesCollisions(bool copy)
    {
        string folder = Folder("cel");
        string source = Write("Łódź.01.jpg");
        string occupied = Write("cel/Łódź.01.jpg", "inne zdjęcie");
        string numbered = Write("cel/Łódź.01(1).jpg", "kopia");
        string result = SafeFiles.TransferFile(source, folder, copy);

        Assert.AreEqual(Path.Combine(folder, "Łódź.01(2).jpg"), result);
        Assert.AreEqual("oryginał", File.ReadAllText(result));
        Assert.AreEqual(copy, File.Exists(source));
        if (copy) Assert.AreEqual("oryginał", File.ReadAllText(source));
        Assert.AreEqual("inne zdjęcie", File.ReadAllText(occupied));
        Assert.AreEqual("kopia", File.ReadAllText(numbered));
    }

    [TestMethod]
    public void DirectoryWithSameNameIsAlsoACollision()
    {
        string folder = Folder("cel");
        string existing = Folder("cel/plik");
        string result = SafeFiles.TransferFile(Write("plik"), folder, true);
        Assert.IsTrue(Directory.Exists(existing));
        Assert.AreEqual(Path.Combine(folder, "plik(1)"), result);
        Assert.AreEqual("oryginał", File.ReadAllText(result));
    }

    [TestMethod]
    public void CopyInSameFolderCreatesSeparateFile()
    {
        var file = Write("plik.png");
        string result = SafeFiles.TransferFile(file, Path.GetDirectoryName(file)!, true);
        File.WriteAllText(result, "zmiana");
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MissingDestinationLeavesSourceIntact(bool copy)
    {
        string file = Write("plik.png");
        Assert.ThrowsException<DirectoryNotFoundException>(() =>
            SafeFiles.TransferFile(file, At("brak"), copy));
        Assert.AreEqual("oryginał", File.ReadAllText(file));
        Assert.IsFalse(Directory.Exists(At("brak")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MissingSourceDoesNotCreateDestination(bool copy)
    {
        string folder = Folder("cel");
        Assert.ThrowsException<FileNotFoundException>(() =>
            SafeFiles.TransferFile(At("brak.jpg"), folder, copy));
        Assert.AreEqual(0, Directory.GetFileSystemEntries(folder).Length);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow(".")]
    [DataRow("..")]
    [DataRow("kropka.")]
    [DataRow("spacja ")]
    [DataRow("../poza.jpg")]
    [DataRow(@"katalog\plik.jpg")]
    [DataRow("plik.jpg:strumień")]
    public void InvalidNameLeavesSourceIntact(string name)
    {
        Folder("źródło");
        string file = Write("źródło/plik.jpg");
        Assert.ThrowsException<ArgumentException>(() => SafeFiles.Rename(file, name, false));
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    public void RenameDoesNotOverwriteExistingFile()
    {
        string file = Write("źródło.jpg");
        string other = Write("cel.jpg", "inne");
        Assert.ThrowsException<IOException>(() => SafeFiles.Rename(file, "cel.jpg", false));
        Assert.AreEqual("inne", File.ReadAllText(other));
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    public void PermanentDeleteOnlyRemovesChosenFile()
    {
        string selected = Write("1.jpg");
        string other = Write("2.jpg");
        Assert.IsTrue(BrokerFile.DeleteFileStrong(selected));
        Assert.IsFalse(File.Exists(selected));
        Assert.AreEqual("oryginał", File.ReadAllText(other));
    }

    [TestMethod]
    public void LockedFileReportsDeleteFailure()
    {
        string file = Write("blokada.png");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.IsFalse(BrokerFile.DeleteFileStrong(file));
        Assert.AreEqual("oryginał", File.ReadAllText(file));
    }

    [TestMethod]
    public void MissingFileIsNotSentToRecycleBin() =>
        Assert.IsFalse(BrokerFile.DeleteFile(At("brak.png")));
}
