namespace BasicOperations;

[TestClass]
public sealed class GalleryTests : TemporaryFolder
{
    [TestMethod]
    [DataRow("Nazwa", "Rosnąco", "a.JPG,b.png,c.jpg")]
    [DataRow("Nazwa", "Malejąco", "c.jpg,b.png,a.JPG")]
    [DataRow("Data", "Rosnąco", "c.jpg,a.JPG,b.png")]
    [DataRow("Data", "Malejąco", "b.png,a.JPG,c.jpg")]
    [DataRow("Wielkość", "Rosnąco", "b.png,c.jpg,a.JPG")]
    [DataRow("Wielkość", "Malejąco", "a.JPG,c.jpg,b.png")]
    public async Task SortsFilteredFilesWithoutScanningSubfolders(string sort, string order, string expected)
    {
        string folder = Folder("galeria");
        var day = new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Write("galeria/a.JPG", "123"), day.AddDays(1));
        File.SetLastWriteTimeUtc(Write("galeria/b.png", "1"), day.AddDays(2));
        File.SetLastWriteTimeUtc(Write("galeria/c.jpg", "12"), day);
        Write("galeria/notatka.txt");
        Write("galeria/d.jpg.bak");
        Folder("galeria/podfolder");
        Write("galeria/podfolder/e.jpg");

        var files = await BrokerFile.ReadGalleryAsync(folder, sort, order, [".jpg", ".PNG"], default);
        CollectionAssert.AreEqual(expected.Split(','), files.Select(f => f.Name).ToArray());
    }

    [TestMethod]
    public async Task EqualSizesAreOrderedByName()
    {
        string folder = Folder("galeria");
        Write("galeria/z.jpg");
        Write("galeria/a.jpg");
        var files = await BrokerFile.ReadGalleryAsync(folder, "Wielkość", "Malejąco", [".jpg"], default);
        CollectionAssert.AreEqual(new[] { "a.jpg", "z.jpg" }, files.Select(f => f.Name).ToArray());
    }

    [TestMethod]
    public async Task EmptyFolderReturnsEmptyResult()
    {
        var files = await BrokerFile.ReadGalleryAsync(Folder("pusty"), "Nazwa", "Rosnąco", [".png"], default);
        Assert.AreEqual(0, files.Length);
    }

    [TestMethod]
    public async Task CancelledReadDoesNotAccessMissingFolder()
    {
        var read = BrokerFile.ReadGalleryAsync(At("brak"), "Nazwa", "Rosnąco", [".jpg"], new CancellationToken(true));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => read);
        Assert.IsTrue(read.IsCanceled);
    }
}
