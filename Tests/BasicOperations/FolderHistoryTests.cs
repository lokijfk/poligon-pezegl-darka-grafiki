namespace BasicOperations;

[TestClass]
public sealed class FolderHistoryTests : TemporaryFolder
{
    [TestMethod]
    public void NavigationSkipsMissingFoldersAndBranchesAfterBack()
    {
        var history = new FolderHistory(Folder("profil"));
        history.Visit("A");
        history.Visit("a");
        Assert.IsFalse(history.CanBack);
        history.Visit("B");
        history.Visit("C");
        Assert.AreEqual("A", history.Move(false, path => path != "B"));
        Assert.IsFalse(history.CanBack);
        Assert.AreEqual("C", history.Move(true, _ => true));
        Assert.AreEqual("A", history.Move(false, _ => true));
        history.Visit("D");
        Assert.IsFalse(history.CanForward);
        Assert.IsNull(history.Move(false, _ => false));
        Assert.IsFalse(history.CanBack);
    }

    [TestMethod]
    public void RestartRestoresOnlyPositionsAndBoundsHistory()
    {
        var dir = Folder("profil");
        var history = new FolderHistory(dir);
        for (int i = 0; i <= 200; i++)
        {
            history.Visit($"Zdjęcia {i}");
            history.Remember(new($"Zdjęcia {i}", "zdjęcie.png", "kot.jpg", .42, 12));
        }
        history.Save();
        var restored = new FolderHistory(dir);
        Assert.IsFalse(restored.CanBack);
        Assert.IsFalse(restored.CanForward);
        Assert.IsNull(restored.Get("Zdjęcia 0"));
        Assert.AreEqual(new FolderPosition("Zdjęcia 1", "zdjęcie.png", "kot.jpg", .42, 12),
            restored.Get("ZDJĘCIA 1"));
        restored.Remember(new("Zdjęcia 1", null, "inne.jpg", .1, 7));
        restored.Save();
        Assert.AreEqual("inne.jpg", new FolderHistory(dir).Get("Zdjęcia 1")?.Anchor);
        File.WriteAllText(Path.Combine(dir, "gallery-positions.json"), "{");
        Assert.IsNull(new FolderHistory(dir).Get("Zdjęcia 1"));
    }
}
