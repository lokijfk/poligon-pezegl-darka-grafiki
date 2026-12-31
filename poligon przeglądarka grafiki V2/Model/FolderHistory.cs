using System.IO;
using System.Text.Json;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Wybrane zdjęcie i pierwszy widoczny wiersz są niezależne, gdy użytkownik tylko przewija.</summary>
internal sealed record FolderPosition(string Folder, string? Selected, string Anchor, double WithinRow, int VisibleCount);

/// <summary>Przechowuje wyłącznie ścieżki, bez referencji do widoków, drzewa ani bitmap.</summary>
internal sealed class FolderHistory
{
    private const int Limit = 200;
    private readonly List<string> visits = [];
    private readonly List<FolderPosition> positions = [];
    private readonly string file;
    private int index = -1;
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

    internal FolderHistory(string directory)
    {
        file = Path.Combine(directory, "gallery-positions.json");
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= 4194304)
                foreach (var item in JsonSerializer.Deserialize<FolderPosition[]>(File.ReadAllBytes(file)) ?? [])
                    if (item != null && !string.IsNullOrEmpty(item.Folder) && !string.IsNullOrEmpty(item.Anchor)
                        && item.VisibleCount is > 0 and <= 10000 && item.WithinRow is >= 0 and <= 1)
                        Remember(item);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { System.Diagnostics.Debug.WriteLine(ex); }
    }

    internal bool CanBack => index > 0;
    internal bool CanForward => index + 1 < visits.Count;

    internal void Visit(string path)
    {
        if (index >= 0 && Paths.Equals(visits[index], path)) return;
        visits.RemoveRange(index + 1, visits.Count - index - 1);
        visits.Add(path);
        if (visits.Count > Limit) visits.RemoveAt(0);
        index = visits.Count - 1;
    }

    /// <summary>Pomija katalogi usunięte z drzewa lub dysku bez ponownego dodawania ich do historii.</summary>
    internal string? Move(bool forward, Func<string, bool> available)
    {
        while (forward ? CanForward : CanBack)
        {
            int target = index + (forward ? 1 : -1);
            string path = visits[target];
            if (available(path))
            {
                index = target;
                return path;
            }
            visits.RemoveAt(target);
            if (!forward) index--;
        }
        return null;
    }

    internal FolderPosition? Get(string folder) => positions.Find(p => Paths.Equals(p.Folder, folder));

    internal void Remember(FolderPosition value)
    {
        positions.RemoveAll(p => Paths.Equals(p.Folder, value.Folder));
        positions.Add(value);
        if (positions.Count > Limit) positions.RemoveAt(0);
    }

    /// <summary>Atomowo podmienia plik tylko przy zamykaniu głównego okna.</summary>
    internal void Save()
    {
        if (positions.Count == 0) return;
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(positions));
            File.Move(temp, file, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            try { File.Delete(temp); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
