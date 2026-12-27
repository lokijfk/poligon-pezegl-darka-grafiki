using poligon_pezeglądarka_grafiki.Services;
using poligon_pezeglądarka_grafiki.ViewModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BasicOperations;

[TestClass]
public sealed class PhotoSearchTests : TemporaryFolder
{
    private SearchResult Find(SearchCriteria query, BrowsingFilter? filter = null, CancellationToken token = default)
        => PhotoSearch.Find(Path.GetDirectoryName(At("x"))!, filter ?? new BrowsingFilter([".png"]),
            query, "Nazwa", "Rosnąco", token);

    [TestMethod]
    public void RecursiveSearchRespectsExclusionsAndExtensions()
    {
        Folder("album");
        var hidden = Folder("album/hidden");
        Write("album/hidden/Łódź.png");
        string target = Write("album/Łódź 2024.PNG");
        string excluded = Write("album/Łódź 2023.png");
        Write("album/Łódź.txt");
        Write("inne.png");
        var filter = new BrowsingFilter([".png"], [hidden], [excluded]);
        Assert.AreEqual(0, Find(new("ŁÓDŹ"), filter).Files.Length);
        Assert.AreEqual(Path.GetFullPath(target), Find(new("ŁÓDŹ", true), filter).Files.Single().FullName);
    }

    [TestMethod]
    public void InclusiveModificationDayAndSizeBounds()
    {
        var date = new DateTime(2024, 10, 4);
        var target = Write("exact.png", "abcd");
        File.SetLastWriteTime(target, date.AddHours(23));
        File.SetLastWriteTime(Write("other.png", "abcd"), date.AddDays(1));
        File.SetLastWriteTime(Write("short.png", "xyz"), date);
        var bytes = new FileInfo(target).Length;
        Assert.AreEqual(target, Find(new(From: date, To: date, MinBytes: bytes, MaxBytes: bytes)).Files.Single().FullName);
    }

    [TestMethod]
    public void DimensionsIgnoreBrokenImagesAndRespectBothAxes()
    {
        foreach (var (w, h) in new[] { (20, 10), (10, 20), (20, 15) })
            SafeFiles.Save(BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null,
                new byte[w * h], w), At($"{w}-{h}.png"));
        Write("broken.png");
        var result = Find(new(MinWidth: 20, MaxWidth: 20, MinHeight: 10, MaxHeight: 10));
        Assert.AreEqual("20-10.png", result.Files.Single().Name);
        Assert.AreEqual(1, result.Skipped);
    }

    [TestMethod]
    public void DuplicatesGroupCopiesAcrossFoldersAndRejectSameSizeDifferentContent()
    {
        Folder("sub");
        var a = Write("a.png", "111");
        var b = Write("b.png", "222");
        var c = Write("c.png", "333");
        var d = Path.GetFullPath(Write("sub/d.png", "111"));
        var e = Path.GetFullPath(Write("sub/e.png", "222"));
        var result = Find(new(Recursive: true, Duplicates: true));
        CollectionAssert.AreEqual(new[] { a, d, b, e }, result.Files.Select(f => f.FullName).ToArray());
        Assert.AreEqual(result.Groups[a], result.Groups[d]);
        Assert.AreNotEqual(result.Groups[a], result.Groups[b]);
        Assert.IsFalse(result.Groups.ContainsKey(c));
        Assert.AreEqual(0, Find(new(Duplicates: true)).Files.Length);
    }

    [TestMethod]
    public void InvalidRangesKeepLastAppliedSearch()
    {
        int calls = 0;
        var vm = new PhotoSearchViewModel(() => calls++) { MinSize = "2", MaxSize = "3" };
        vm.ApplyCommand.Execute(null);
        Assert.AreEqual(2048L, vm.Active!.MinBytes);
        vm.MinSize = "4";
        vm.ApplyCommand.Execute(null);
        Assert.IsFalse(string.IsNullOrEmpty(vm.Error));
        Assert.AreEqual(2048L, vm.Active.MinBytes);
        vm.MinSize = "abc";
        vm.ApplyCommand.Execute(null);
        Assert.AreEqual(1, calls);
        vm.ClearCommand.Execute(null);
        Assert.IsNull(vm.Active);
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void CancellationStopsSearch()
    {
        Assert.ThrowsExactly<OperationCanceledException>(() =>
            Find(new(Recursive: true, Duplicates: true), token: new CancellationToken(true)));
    }
}
