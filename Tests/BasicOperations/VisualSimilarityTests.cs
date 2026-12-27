using System.Windows.Media;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Services;

namespace BasicOperations;

[TestClass]
public sealed class VisualSimilarityTests : TemporaryFolder
{
    private string Picture(string name, int size = 240, int brightness = 0, bool reverse = false)
    {
        byte[] rgb = new byte[size * size * 3];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int i = (y * size + x) * 3;
            int value = ((x < size / 3 || y >= size * 2 / 3) ^ reverse ? 160 : 20) + brightness;
            rgb[i] = (byte)value;
            rgb[i + 1] = (byte)(value + 12);
            rgb[i + 2] = (byte)(value + 25);
        }
        BitmapEncoder encoder = name.EndsWith(".jpg") ? new JpegBitmapEncoder { QualityLevel = 70 } : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size, size, 96, 96, PixelFormats.Rgb24, null, rgb, size * 3)));
        string path = Path.GetFullPath(At(name));
        using var output = File.Create(path);
        encoder.Save(output);
        return path;
    }

    private SearchResult Find(string path, int threshold = 80, bool recursive = false, string[]? paths = null,
        string name = "", CancellationToken token = default, IProgress<(int, int)>? progress = null) =>
        PhotoSearch.Find(Path.GetDirectoryName(At("x"))!, new BrowsingFilter([".png", ".jpg"]),
            new(Name: name, Recursive: recursive, Similar: new(path, threshold)), "Nazwa", "Rosnąco", token, paths, true, progress);

    [TestMethod]
    public void RanksResizedRecompressedAndLightenedCopiesBeforeDifferentLayouts()
    {
        string reference = Picture("z.png");
        string resized = Picture("small.png", 96);
        string jpeg = Picture("copy.jpg");
        string light = Picture("a.png", brightness: 20);
        Picture("other.png", reverse: true);
        Write("broken.png");
        var result = Find(reference);
        Assert.AreEqual(1, result.Skipped);
        Assert.AreEqual(reference, result.Files.First().FullName);
        Assert.AreEqual("Wzorzec", result.SimilarityBadge(reference));
        CollectionAssert.AreEquivalent(new[] { resized, jpeg, light }, result.Scores!.Keys.ToArray());
        Assert.IsTrue(result.Scores[resized] > result.Scores[light]);
        Assert.AreEqual(light, result.Files.Last().FullName);
        Assert.IsFalse(Find(reference, 99).Scores!.ContainsKey(light));
        Assert.AreEqual(0, result.Groups.Count);
        using var unlocked = File.Open(reference, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [TestMethod]
    public void SearchesOnlyTheRequestedScopeAndDoesNotForceReferenceThroughFilters()
    {
        string reference = Picture("base.png");
        Folder("album");
        string match = Picture("album/other.jpg");
        Assert.AreEqual(0, Find(reference).Scores!.Count);
        Assert.AreEqual(1, Find(reference, recursive: true).Scores!.Count);
        var library = Find(reference, paths: [match]);
        Assert.IsNull(library.Original);
        Assert.AreEqual(match, library.Files.Single().FullName);
        Assert.AreEqual(0, Find(reference, recursive: true, name: "missing").Files.Length);
    }

    [TestMethod]
    public void MissingReferenceIsReported()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Find(At("missing.png")));
    }

    private sealed class StopAfterFirst(CancellationTokenSource source) : IProgress<(int, int)>
    {
        public void Report((int, int) value) => source.Cancel();
    }

    [TestMethod]
    public void CanCancelDuringComparison()
    {
        string reference = Picture("a.png");
        Picture("b.png");
        using var stop = new CancellationTokenSource();
        Assert.ThrowsExactly<OperationCanceledException>(() =>
            Find(reference, token: stop.Token, progress: new StopAfterFirst(stop)));
    }
}
