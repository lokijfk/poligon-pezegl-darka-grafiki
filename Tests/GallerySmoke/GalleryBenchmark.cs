using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;

internal static class GalleryBenchmark
{
    private const int Count = 10_000;

    /// <summary>Trzy niezależne procesy WPF odczytują te same pliki bez współdzielenia pamięci RAM aplikacji.</summary>
    internal static int Compare(string folder)
    {
        foreach (string mode in new[] { "off", "cold", "warm" })
        {
            Console.WriteLine($"Tryb: {mode}");
            var launch = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(launch.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                launch.ArgumentList.Add(typeof(GalleryBenchmark).Assembly.Location);
            launch.Environment["POLIGON_BENCHMARK_MODE"] = mode;
            launch.Environment["POLIGON_BENCHMARK_ROOT"] = folder;
            using var process = Process.Start(launch)!;
            process.WaitForExit();
            if (process.ExitCode != 0) return process.ExitCode;
        }
        return 0;
    }

    public static void Prepare(string folder)
    {
        // Oddzielne pliki, 20 powtarzalnych wzorców JPEG. Bez pobierania danych z sieci.
        var timer = Stopwatch.StartNew();
        var random = new Random(17);
        for (int n = 0; n < 20; n++)
        {
            int width = n % 3 == 0 ? 1200 : 1600;
            int height = width == 1200 ? 1600 : 1200;
            var pixels = new byte[width * height * 3];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (byte)((i / (3 * width) + i / 3 % width + n * 11 + random.Next(17)) % 256);
            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96,
                PixelFormats.Bgr24, null, pixels, width * 3)));
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            var jpeg = buffer.ToArray();
            for (int i = n; i < Count; i += 20)
                File.WriteAllBytes(Path.Combine(folder, $"{i:D5}.jpg"), jpeg);
        }
        Console.WriteLine($"JPEG: {Count}, {new DirectoryInfo(folder).EnumerateFiles().Sum(f => f.Length) / 1048576} MiB, przygotowanie {timer.Elapsed}");
    }

    internal static ScrollViewer? FindScroll(DependencyObject parent)
    {
        if (parent is ScrollViewer scroll) return scroll;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindScroll(VisualTreeHelper.GetChild(parent, i)) is { } child) return child;
        return null;
    }

    private static async Task WaitAsync(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (!ready()) await Task.Delay(10, limit.Token);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    public static async Task RunAsync(MainWindowViewModel vm)
    {
        var clock = Stopwatch.StartNew();
        using var process = Process.GetCurrentProcess();
        long Memory() { process.Refresh(); return process.WorkingSet64 / 1048576; }
        await WaitAsync(() => vm.Tree?.Count == 2);
        var large = vm.Tree![1];
        Console.WriteLine($"Drzewo {clock.ElapsedMilliseconds} ms, plików {large.CountFiles}, RAM {Memory()} MiB");
        if (large.CountFiles != Count) throw new Exception("Niepełne drzewo");
        long last = clock.ElapsedMilliseconds, maxGap = 0;
        var heartbeat = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
        heartbeat.Tick += (_, _) =>
        {
            long now = clock.ElapsedMilliseconds;
            maxGap = Math.Max(maxGap, now - last);
            last = now;
        };
        heartbeat.Start();
        var start = clock.ElapsedMilliseconds;
        vm.OpenFolderCommand.Execute(large);
        await WaitAsync(() => vm.Lock == Marker.Unlock);
        var list = (ListBox)((FrameworkElement)vm.SelectedViewModel).FindName("Lista");
        var viewer = FindScroll(list) ?? throw new Exception("Brak paska przewijania");
        if (!list.IsVisible || viewer.ScrollableHeight <= 0 || vm.Photos.Count != 100 || vm.FileLoaded != 100)
            throw new Exception("Nieprawidłowa pierwsza strona");
        Console.WriteLine($"Pierwsze 100: {clock.ElapsedMilliseconds-start} ms, RAM {Memory()} MiB");
        static bool Ready(Photo p) => p.Image is BitmapSource { PixelHeight: 200, IsFrozen: true };
        void CheckPage(int end)
        {
            for (int i = end - 100; i < end; i++)
                if (!Ready(vm.Photos[i])) throw new Exception($"Nie załadowano {vm.Photos[i].Name}");
        }
        CheckPage(100);
        var times = new List<long>();
        for (int expected = 200; expected <= Count; expected += 100)
        {
            long t = clock.ElapsedMilliseconds;
            if (expected % 200 == 0) viewer.ScrollToEnd();
            else viewer.ScrollToVerticalOffset(viewer.ScrollableHeight);
            try { await WaitAsync(() => vm.FileLoaded >= expected && vm.Lock != Marker.Lock); }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"Przy {expected}: {vm.FileLoaded} {vm.Lock}, {viewer.VerticalOffset}/{viewer.ScrollableHeight}");
            }
            times.Add(clock.ElapsedMilliseconds - t);
            CheckPage(expected);
            if (vm.Photos.Count != expected || vm.FileLoaded != expected || list.Items.Count != expected)
                throw new Exception($"Oczekiwano {expected}, wczytano {vm.Photos.Count}");
            if (expected == 200 || expected % 1000 == 0)
                Console.WriteLine($"{expected}: {times[^1]} ms, RAM {Memory()} MiB, max odstęp UI {maxGap} ms, razem {clock.ElapsedMilliseconds-start} ms");
        }
        heartbeat.Stop();
        var disk = poligon_pezeglądarka_grafiki.Services.ThumbnailService.Disk!;
        Console.WriteLine($"Baza: {disk.Stats()}, trafienia: {disk.Hits}, szczyt RAM: {process.PeakWorkingSet64 / 1048576} MiB");
        string? mode = Environment.GetEnvironmentVariable("POLIGON_BENCHMARK_MODE");
        if (mode == "off" && disk.Enabled || mode == "cold" && (disk.Hits != 0 || disk.Stats()?.Count != Count)
            || mode == "warm" && disk.Hits != Count) throw new Exception("Niewłaściwe użycie bazy");
        times.Sort();
        Console.WriteLine($"Mediana {times[49]} ms, p95 {times[94]} ms, maksimum {times[^1]} ms");
        int retained = vm.Photos.Count(Ready);
        Console.WriteLine($"Miniatury w pamięci: {retained}");
        if (vm.Lock != Marker.End || vm.Photos.DistinctBy(p => p.Path).Count() != Count ||
            retained > ThumbnailCache.Capacity || Ready(vm.Photos[0]))
            throw new Exception("Błąd weryfikacji miniatur");
        foreach (int i in new[] { Count - 1, 0, Count / 2 })
        {
            long jump = clock.ElapsedMilliseconds;
            list.ScrollIntoView(vm.Photos[i]);
            await WaitAsync(() => list.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item &&
                item.IsVisible && item.ActualHeight > 0 && item.DataContext == vm.Photos[i] && Ready(vm.Photos[i]));
            Console.WriteLine($"Skok do {i}: {clock.ElapsedMilliseconds-jump} ms");
        }
        Console.WriteLine("OK koniec, początek i środek galerii");
        long change = clock.ElapsedMilliseconds;
        vm.OpenFolderCommand.Execute(vm.Tree[0]);
        await WaitAsync(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
        Console.WriteLine($"Powrót do małego folderu: {clock.ElapsedMilliseconds-change} ms, RAM {Memory()} MiB");
    }
}
