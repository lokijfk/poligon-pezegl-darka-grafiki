using System.IO;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;

/// <summary>Opcjonalny test integracyjny. Wymaga drugiego dysku i używa systemowego Kosza.</summary>
internal static class VolumeTransfers
{
    internal static void Run(string first, string second, BitmapSource image)
    {
        if (!Directory.Exists(second) || !Path.IsPathFullyQualified(second) ||
            string.Equals(Path.GetPathRoot(first), Path.GetPathRoot(second), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Wskaż istniejący katalog na innym dysku.");
        string other = Path.Combine(second, "Poligon-test-" + Guid.NewGuid().ToString("N"));
        if (Path.Exists(other)) throw new IOException(other);
        var temp = Directory.CreateDirectory(other);
        try
        {
            foreach (var (from, to) in new[] { (first, other), (other, first) })
            foreach (bool folder in new[] { false, true })
            foreach (bool copy in new[] { true, false })
            foreach (bool cancel in new[] { true, false })
            {
                string id = Guid.NewGuid().ToString("N");
                string source = Directory.CreateDirectory(Path.Combine(from, id)).FullName;
                string target = Directory.CreateDirectory(Path.Combine(to, id)).FullName;
                Verify(source, target, folder, copy, cancel, image);
                Console.WriteLine($"OK {Path.GetPathRoot(from)} → {Path.GetPathRoot(to)} " +
                    $"{(folder ? "katalogi" : "pliki")} {(copy ? "kopia" : "przeniesienie")} " +
                    $"{(cancel ? "anulowanie i cofnięcie" : "przerwanie i wznowienie cofania")}");
            }
        }
        finally { temp.Delete(true); }
    }

    private static void Verify(string source, string target, bool folder, bool copy, bool cancel, BitmapSource image)
    {
        string[] names = folder ? ["Poligon-test-Łódź", "Poligon-test-B"] : ["Łódź.png", "B.png"];
        string[] paths = names.Select(n => Path.Combine(source, n)).ToArray();
        foreach (string path in paths)
        {
            if (!folder) SafeFiles.Save(image, path);
            else
            {
                Directory.CreateDirectory(Path.Combine(path, "pusty"));
                Directory.CreateDirectory(Path.Combine(path, "rok"));
                SafeFiles.Save(image, Path.Combine(path, "a.png"));
                File.WriteAllBytes(Path.Combine(path, "rok", "b.bin"), new byte[1024 * 1024]);
            }
        }
        var baseline = Contents(source);
        var session = new TransferSession(paths, target, copy, true, [".png"]);
        void Execute(bool undo, bool interrupt)
        {
            using var stop = new CancellationTokenSource();
            double previous = 0;
            try
            {
                session.Run(undo, stop.Token, (path, percent) =>
                {
                    if (percent < previous || percent > 100) throw new Exception("Nieprawidłowy postęp");
                    previous = percent;
                    if (interrupt && percent >= 50 && percent < 100 &&
                        (!folder || Path.GetFileName(path) == "b.bin")) stop.Cancel();
                });
                if (interrupt || previous != 100) throw new Exception("Nieprawidłowe zakończenie");
            }
            catch (OperationCanceledException) when (interrupt && stop.IsCancellationRequested) { }
            if (session.Errors.Count != 0) throw new Exception(string.Join(Environment.NewLine, session.Errors));
        }

        Execute(false, cancel);
        CheckState(cancel ? 1 : 2);
        if (!cancel)
        {
            Execute(true, true);
            CheckState(1);
        }
        Execute(true, false);
        CheckState(0);

        void CheckState(int done)
        {
            bool Sent(string relative) => names.Take(done).Contains(relative.Split(Path.DirectorySeparatorChar)[0]);
            if (session.Changes.Count != done || !Contents(target).SequenceEqual(baseline.Where(p => Sent(p.Path))) ||
                !Contents(source).SequenceEqual(baseline.Where(p => copy || !Sent(p.Path))))
                throw new IOException($"Niezgodność danych po transferze {source} → {target}, oczekiwano {done}.");
        }
    }

    private static (string Path, string Data)[] Contents(string root) =>
        Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(p => (Path.GetRelativePath(root, p), Directory.Exists(p) ? "folder" :
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p))))).ToArray();
}
