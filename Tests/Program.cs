using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Model;

internal static class Program
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("OK " + name);
    }

    static void Expect<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Oczekiwano {typeof(T).Name}");
    }

    [STAThread]
    static void Main()
    {
        var root = Directory.CreateTempSubdirectory("Poligon-tests-");
        string P(string name) => Path.Combine(root.FullName, name);
        try
        {
            var image = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgr24, null,
                new byte[] { 0, 0, 255, 255, 0, 0 }, 6);
            if (Environment.GetEnvironmentVariable("POLIGON_TEST_SECOND_VOLUME") is { Length: > 0 } second)
                VolumeTransfers.Run(root.FullName, second, image);
            foreach (string ext in new[] { ".JPG", ".jpeg", ".png" })
            {
                string path = P("zdjęcie" + ext);
                SafeFiles.Save(image, path);
                SafeFiles.Save(image, path);
                using var input = File.OpenRead(path);
                var decoded = BitmapDecoder.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                Check(decoded.Frames[0].PixelWidth == 2 &&
                    (ext == ".png" ? decoded is PngBitmapDecoder : decoded is JpegBitmapDecoder), ext);
            }
            Expect<ArgumentException>(() => SafeFiles.Rename(P("zdjęcie.png"), "../outside.png", false));
            Expect<IOException>(() => SafeFiles.Rename(P("zdjęcie.png"), "zdjęcie.jpeg", false));
            string renamed = SafeFiles.Rename(P("zdjęcie.png"), "nowe.png", false);
            Check(File.Exists(renamed) && !File.Exists(P("zdjęcie.png")), "zmiana nazwy");
            string original = P("original.bmp");
            File.WriteAllText(original, "original");
            Expect<NotSupportedException>(() => SafeFiles.Save(image, original));
            Expect<IOException>(() => SafeFiles.Write(original, stream =>
            {
                stream.WriteByte(42);
                throw new IOException();
            }));
            Check(File.ReadAllText(original) == "original" && root.GetFiles().Length == 4, "awaria zapisu");
            using (File.Open(original, FileMode.Open, FileAccess.Read, FileShare.None))
                Expect<IOException>(() => SafeFiles.Write(original, stream => stream.WriteByte(1)));
            Check(File.ReadAllText(original) == "original", "blokada pliku");

            Directory.CreateDirectory(P("src/sub"));
            File.WriteAllText(P("src/sub/file"), "data");
            Expect<IOException>(() => SafeFiles.TransferDirectory(P("src"), P("SRC/sub/../child"), false));
            Expect<IOException>(() => SafeFiles.TransferDirectory(P("src"), P("src"), true));
            SafeFiles.TransferDirectory(P("src"), P("copy"), true);
            Expect<IOException>(() => SafeFiles.TransferDirectory(P("src"), P("copy"), false));
            Check(File.ReadAllText(P("copy/sub/file")) == "data" && File.Exists(P("src/sub/file")), "kopia i kolizje");
            SafeFiles.TransferDirectory(P("src"), P("src2"), false);
            Check(!Directory.Exists(P("src")) && File.Exists(P("src2/sub/file")), "przenoszenie");

            Directory.CreateDirectory(P("installed"));
            File.WriteAllText(P("installed/app.ini"), "settings");
            File.WriteAllText(P("installed/app.exe"), "old");
            Directory.CreateDirectory(P("package/Config"));
            foreach (var suffix in new[] { ".exe", ".dll", ".deps.json", ".runtimeconfig.json" })
                File.WriteAllText(P("package/app" + suffix), "new");
            Expect<IOException>(() => SafeFiles.Install(P("package"), P("installed"), "app"));
            Check(File.ReadAllText(P("installed/app.exe")) == "old", "niepełna aktualizacja");
            File.WriteAllText(P("package/Config/default.ini"), "default");
            string exe = SafeFiles.Install(P("package"), P("installed"), "app");
            string backup = root.GetDirectories("installed.backup-*").Single().FullName;
            Check(File.ReadAllText(exe) == "new" && File.ReadAllText(P("installed/app.ini")) == "settings" &&
                File.ReadAllText(Path.Combine(backup, "app.exe")) == "old", "aktualizacja i kopia");
        }
        finally { root.Delete(true); }
    }
}
