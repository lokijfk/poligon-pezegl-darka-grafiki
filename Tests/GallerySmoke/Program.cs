using poligon_pezeglądarka_grafiki.View.Control;
using poligon_pezeglądarka_grafiki.View;
using poligon_pezeglądarka_grafiki.View.ext;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;
using poligon_pezeglądarka_grafiki.Services;

internal static class Program
{
    [STAThread]
    static int Main()
    {
        Assembly.SetEntryAssembly(typeof(App).Assembly);
        string previous = Environment.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("PoligonGallery-");
        try
        {
            Environment.CurrentDirectory = root.FullName;
            string small = root.CreateSubdirectory("mały").FullName;
            string large = root.CreateSubdirectory("duży").FullName;
            string file = Path.Combine(small, "zdjęcie z bardzo długą nazwą do sprawdzenia szerokości podpisów.PNG");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 1, 96, 96,
                PixelFormats.Bgr24, null, new byte[6], 6)));
            using (var stream = File.Create(file)) encoder.Save(stream);
            byte[] png = File.ReadAllBytes(file);
            byte[] parameters = "parameters\0las\nNegative prompt: mgła\nSteps: 14"u8.ToArray();
            using (var stream = File.Create(file))
            {
                stream.Write(png.AsSpan(0, png.Length - 12));
                using var writer = new BinaryWriter(stream);
                writer.Write(System.Net.IPAddress.HostToNetworkOrder(parameters.Length));
                writer.Write("tEXt"u8);
                writer.Write(parameters);
                writer.Write(System.Net.IPAddress.HostToNetworkOrder((int)ExifBlock.PngCrc("tEXt"u8, parameters)));
                writer.Write(png.AsSpan(png.Length - 12));
            }
            File.WriteAllText(Path.Combine(small, "tekst.txt"), "test");
            bool benchmark = Environment.GetEnvironmentVariable("POLIGON_BENCHMARK") == "10000";
            string? mode = Environment.GetEnvironmentVariable("POLIGON_BENCHMARK_MODE");
            string? shared = Environment.GetEnvironmentVariable("POLIGON_BENCHMARK_ROOT");
            if (benchmark && mode == null)
            {
                GalleryBenchmark.Prepare(large);
                return GalleryBenchmark.Compare(root.FullName);
            }
            if (benchmark) large = Path.Combine(shared!, "duży");
            else
            {
                for (int i = 0; i < 250; i++)
                    File.Copy(file, Path.Combine(large, $"{i:D3}.png"));
                File.WriteAllText(Path.Combine(large, "999.png"), "uszkodzony");
            }
            string iniName = typeof(App).Assembly.GetName().Name + ".ini";
            string settingsDirectory = root.CreateSubdirectory("program").FullName;
            File.WriteAllText(iniName, "[Interface]\nWheelChangesPhoto=False\n");
            File.WriteAllText(Path.Combine(settingsDirectory, iniName),
                $"[General]\nCheckOnStartup=False\n[Interface]\nVisibleFilesInTree=True\n[Folders]\nPathFolderTree={small};{large}\n");

            if (benchmark)
                File.AppendAllText(Path.Combine(settingsDirectory, iniName), $"[Thumbnails]\nEnabled={mode != "off"}\n");
            var app = new App { SettingsDirectory = settingsDirectory, LibraryPath = Path.Combine(benchmark ? shared! : root.FullName, "biblioteka.json") };
            app.InitializeComponent();
            app.Startup += async (_, _) =>
            {
                try
                {
                    var vm = (MainWindowViewModel)app.MainWindow.DataContext;
                    if (Environment.GetEnvironmentVariable("POLIGON_TEST_PDF") == "1")
                        await CheckPdf(app.MainWindow);
                    else if (Environment.GetEnvironmentVariable("POLIGON_TEST_PICKER") == "1")
                        await AssociationPickerSmoke.RunAsync(vm);
                    else if (benchmark)
                    {
                        await GalleryBenchmark.RunAsync(vm);
                        if (mode == "warm" && ThumbnailService.Disk!.Hits < 10000)
                            throw new Exception("Brakuje trafień w bazie");
                    }
                    else
                    {
                        await CheckStandaloneWheelAsync(vm, large);
                        await CheckGifAsync(root.CreateSubdirectory("animacja").FullName);
                        await CheckTransferClosingAsync(root.CreateSubdirectory("transfer"), file);
                        await RunAsync(vm);
                    }
                    app.Shutdown(0);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    app.Shutdown(1);
                }
            };
            return app.Run();
        }
        finally
        {
            Environment.CurrentDirectory = previous;
            root.Delete(true);
        }
    }

    static async Task CheckPdf(Window owner)
    {
        string path = Path.Combine(Environment.CurrentDirectory, "dwie strony.pdf");
        var pdf = new System.Text.StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        void Object(string value)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{offsets.Count} 0 obj\n<< {value} >>\nendobj\n");
        }
        Object("/Type /Catalog /Pages 2 0 R");
        Object("/Type /Pages /Kids [3 0 R 4 0 R] /Count 2");
        Object("/Type /Page /Parent 2 0 R /Resources << >> /MediaBox [0 0 200 300]");
        Object("/Type /Page /Parent 2 0 R /Resources << >> /MediaBox [0 0 300 200]");
        int xref = pdf.Length;
        pdf.Append("xref\n0 5\n0000000000 65535 f \n");
        foreach (int offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        File.WriteAllText(path, pdf.ToString(), System.Text.Encoding.ASCII);
        var viewer = new DocumentWindow(path) { Owner = owner };
        var model = (DocumentViewModel)viewer.DataContext;
        viewer.Show();
        try
        {
            await WaitFor(() => model.Image != null || model.Status.Length > 0);
            Check(model.Items.Length == 2 && model.Image != null && model.Image.PixelWidth < model.Image.PixelHeight,
                "PDF otwiera pierwszą pionową stronę");
            model.NextCommand.Execute(null);
            await WaitFor(() => !model.Busy);
            Check(model.Image != null && model.Image.PixelWidth > model.Image.PixelHeight && model.Counter == "2 / 2",
                "PDF przechodzi do strony poziomej");
            model.PreviousCommand.Execute(null);
            await WaitFor(() => !model.Busy);
            Check(model.Image != null && model.Index == 0, "powrót na początek PDF");
        }
        finally { viewer.Close(); }
        File.Move(path, Path.Combine(Environment.CurrentDirectory, "closed.pdf"));
    }

    static async Task CheckDocumentViewer(Window owner, string picture)
    {
        var open = (System.Windows.Controls.Button)owner.FindName("OpenDocument");
        Check(open.Command == ApplicationCommands.Open && open.IsEnabled &&
              owner.InputBindings.OfType<KeyBinding>().Any(b => b.Key == Key.O && b.Modifiers == ModifierKeys.Control &&
              b.Command == ApplicationCommands.Open), "przycisk i Ctrl+O otwierają archiwum lub PDF");
        var path = Path.Combine(Environment.CurrentDirectory, "test-archive.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (string key in new[] { "01.png", "02.png", "sub/03.png" })
            {
                using var output = zip.CreateEntry(key).Open();
                if (key != "02.png") output.Write(File.ReadAllBytes(picture));
            }
        }
        var viewer = new DocumentWindow(path) { Owner = owner };
        var model = (DocumentViewModel)viewer.DataContext;
        viewer.Show();
        try
        {
            await WaitFor(() => model.Image != null || model.Status.Length > 0);
            Check(model.Image?.PixelWidth == 2 && model.Counter == "1 / 3" && !model.PreviousCommand.CanExecute(null),
                "okno archiwum pokazuje pierwszy obraz i licznik");
            model.NextCommand.Execute(null);
            await WaitFor(() => !model.Busy);
            Check(model.Status.Length > 0 && model.Image == null, "uszkodzony wpis nie zatrzymuje nawigacji");
            model.NextCommand.Execute(null);
            await WaitFor(() => !model.Busy);
            Check(model.Image != null && !model.NextCommand.CanExecute(null) && model.Items[2] == "sub/03.png",
                "nawigacja do podkatalogu i koniec archiwum");
            model.Index = 0;
            model.Index = 1;
            model.Index = 2;
            await WaitFor(() => !model.Busy);
            Check(model.Image != null && model.Index == 2 && model.Status.Length == 0, "szybkie zmiany stron pomijają nieaktualny wynik");
        }
        finally { viewer.Close(); }
        File.Delete(path);
    }

    static bool HasPrintShortcut(Window window) => window.InputBindings.OfType<KeyBinding>().Any(b =>
        b.Key == Key.P && b.Modifiers == ModifierKeys.Control && b.Command == ApplicationCommands.Print);

    static async Task CheckEditorTools()
    {
        string file = Path.Combine(Path.GetDirectoryName(((App)Application.Current).LibraryPath)!, "edytor.png");
        byte[] blank = new byte[160 * 120 * 4];
        var bitmap = BitmapSource.Create(160, 120, 144, 144, PixelFormats.Bgra32, null, blank, 640);
        SafeFiles.Save(bitmap, file);
        var vm = new EditWindowViewModel(file) { MarkText = "Żółć 日本語", MarkColor = "#FF7000", MarkOpacity = 60 };
        var window = new EditWindow { DataContext = vm };
        window.Show();
        window.UpdateLayout();
        Check(HasPrintShortcut(window) && HasPrintShortcut(Application.Current.MainWindow), "Ctrl+P w galerii i edytorze");
        vm.Selection = new Int32Rect(5, 6, 40, 30);
        vm.Selection = vm.MoveSelection(vm.Selection, new Vector(500, 300), new Size(80, 60));
        Check(vm.Selection == new Int32Rect(120, 90, 40, 30), "przesuwanie ramki do narożnika bez zmiany rozmiaru");
        var printModel = new PrintViewModel(vm.PrintSource(), vm.Selection, new PrintOptions());
        var preview = new PrintWindow(file, printModel) { Owner = window };
        preview.Show();
        preview.UpdateLayout();
        Check(printModel.Layout.Image.PixelWidth == 40, "podgląd wydruku zaznaczenia");
        printModel.SelectedOnly = false;
        preview.UpdateLayout();
        Check(printModel.Layout.Image.PixelWidth == 160, "podgląd całego zdjęcia");
        preview.Close();
        Check(vm.Selection.Width == 40 && !vm.Dirty, "podgląd zachowuje ramkę i zdjęcie");
        vm.Selection = Int32Rect.Empty;
        var ratios = (System.Windows.Controls.ComboBox)window.FindName("Ratios");
        Check(window.WindowStyle == WindowStyle.None && System.Windows.Shell.WindowChrome.GetWindowChrome(window) != null
            && window.FindName("SizeIcon") != null, "belka edytora zgodna z motywem aplikacji");
        window.WindowState = WindowState.Normal;
        window.UpdateLayout();
        var layer = (FrameworkElement)window.FindName("CropLayer");
        Check(layer.ActualWidth == 160 && layer.ActualHeight == 120, "współrzędne kadru po przywróceniu okna");
        var toggle = (System.Windows.Controls.CheckBox)window.FindName("ToolsToggle");
        var panel = (FrameworkElement)window.FindName("ToolsPanel");
        Check(!panel.IsVisible && ratios.IsVisible, "pasek kadrowania dostępny bez panelu");
        toggle.IsChecked = true;
        window.UpdateLayout();
        Check(panel.IsVisible && layer.IsVisible, "otwieranie narzędzi obok podglądu");
        toggle.IsChecked = false;
        window.UpdateLayout();
        Check(!panel.IsVisible, "zamykanie panelu narzędzi");
        window.WindowState = WindowState.Maximized;
        window.UpdateLayout();
        ratios.SelectedIndex = 3;
        vm.Select(new(0, 0), new(160, 120), new(160, 120));
        Check(vm.Selection.Height == 90 && vm.Selection.Width == 160, "proporcje 16:9 w oknie edytora");
        ratios.SelectedIndex = 0;
        foreach (var mark in new[] { "EdText", "EdFrame", "EdEllipse" })
        {
            vm.Select(new(20, 20), new(140, 100), new(160, 120));
            vm.AddMarkCommand.Execute(mark);
            byte[] result = new byte[blank.Length];
            vm.Image!.CopyPixels(result, 640, 0);
            Check(vm.Dirty && result[3] == 0 && result.Where((b, i) => i % 4 == 3).Max() is > 0 and < 255,
                $"krycie, przezroczystość i zaznaczenie — {mark}");
            vm.UndoCommand.Execute(null);
            Check(!vm.Dirty, $"cofnięcie — {mark}");
        }
        var logo = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 255, 255 }, 4);
        var marked = EditorTools.Overlay(bitmap, new Int32Rect(20, 20, 50, 50), "EdLogo", "", Colors.White, 100, logo);
        marked.CopyPixels(blank, 640, 0);
        Check(blank[(30 * 160 + 30) * 4 + 2] == 255 && blank[3] == 0 && marked.DpiX == 144, "logo w zaznaczonym miejscu i zachowanie DPI");
        await vm.FilterCommand.ExecuteAsync("EdBlur");
        Check(vm.Dirty && vm.Available && vm.Histogram != null, "filtr w tle i histogram");
        vm.UndoCommand.Execute(null);
        window.Close();
    }

    static async Task CheckFolderWatcher(MainWindowViewModel vm, System.Windows.Controls.ListBox list, TreeModel folder)
    {
        var source = vm.Photos[140];
        var other = vm.Photos[145];
        vm.CurSelectionMode = System.Windows.Controls.SelectionMode.Multiple;
        list.SelectedItem = source;
        list.SelectedItems.Add(other);
        list.ScrollIntoView(source);
        await list.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        double Y() => ((FrameworkElement)list.ItemContainerGenerator.ContainerFromItem(source)).TranslatePoint(new Point(), list).Y;
        double before = Y();
        var names = Enumerable.Range(0, 7).Select(i => Path.Combine(folder.Path, $"000-watch-{i}.png")).ToArray();
        foreach (var name in names.Skip(1)) File.Copy(source.Path, name);
        using (var locked = new FileStream(names[0], FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            locked.Write(File.ReadAllBytes(source.Path));
            locked.Flush();
            await Task.Delay(750);
        }
        await WaitFor(() => vm.Photos.Count == 258 && vm.Lock == Marker.End);
        Check(vm.Photos.Single(p => p.Path == names[0]).ThumbnailAspect == source.ThumbnailAspect,
            "odczyt po zwolnieniu blokady zapisywanego obrazu");
        Check(vm.FilesToLoad == 258 && folder.CountFiles == 258 && list.SelectedItems.Count == 2 &&
            list.SelectedItems.Contains(source) && list.SelectedItems.Contains(other) && Math.Abs(Y() - before) < 1,
            "seria nowych plików zachowuje zaznaczenia i przewinięcie drugiej strony");
        var renamed = Path.Combine(folder.Path, "145-renamed.png");
        File.Move(other.Path, renamed);
        await WaitFor(() => list.SelectedItems.OfType<Photo>().Any(p => p.Path == renamed));
        Check(list.SelectedItems.Count == 2 && list.SelectedItems.Contains(source), "zmiana nazwy zachowuje zaznaczenia");
        var changed = vm.Photos.Single(p => p.Path == names[0]);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(1, 2, 96, 96, PixelFormats.Bgr24, null, new byte[6], 3)));
        using (var stream = File.Create(names[0])) encoder.Save(stream);
        await WaitFor(() => vm.Photos.Any(p => p.Path == names[0] && p.ThumbnailAspect < 1));
        Check(!vm.Photos.Contains(changed) && Math.Abs(Y() - before) < 1, "nadpisanie odświeża miniaturę bez skoku");
        File.Move(renamed, other.Path);
        foreach (var name in names) File.Delete(name);
        await WaitFor(() => vm.Photos.Count == 251 && vm.Lock == Marker.End);
        Check(vm.FileLoaded == 251 && list.SelectedItems.Count == 2 && Math.Abs(Y() - before) < 1,
            "usuwanie zewnętrzne aktualizuje liczniki i zachowuje pozycję");
        list.UnselectAll();
        vm.CurSelectionMode = System.Windows.Controls.SelectionMode.Single;
    }

    static async Task WaitFor(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!ready()) await Task.Delay(20, limit.Token);
    }

    static void Check(bool success, string scenario)
    {
        if (!success) throw new Exception(scenario);
        Console.WriteLine("OK " + scenario);
    }

    static async Task CheckTransferClosingAsync(DirectoryInfo root, string image)
    {
        foreach (bool copy in new[] { true, false })
        {
            string target = root.CreateSubdirectory(copy ? "kopie" : "przeniesione").FullName;
            string[] paths = [Path.Combine(root.FullName, "1.png"), Path.Combine(root.FullName, "2.png")];
            foreach (var path in paths) File.Copy(image, path, true);
            var session = new poligon_pezeglądarka_grafiki.Services.TransferSession(paths, target, copy, true, [".png"]);
            var model = new TransferViewModel(session);
            var dialog = new TransferWindow(model) { Owner = Application.Current.MainWindow };
            var timer = new System.Diagnostics.Stopwatch();
            model.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(model.Busy) && !model.Busy) timer.Start();
            };
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Closed += (_, _) => { timer.Stop(); closed.TrySetResult(); };
            dialog.Show();
            try
            {
                await Task.WhenAny(closed.Task, Task.Delay(6000));
                Check(closed.Task.IsCompleted && timer.ElapsedMilliseconds is >= 2900 and < 5000 &&
                    Directory.GetFiles(target).Length == 2 && paths.All(p => File.Exists(p) == copy),
                    $"samoczynne zamknięcie: {(copy ? "kopiowanie" : "przenoszenie")} {timer.ElapsedMilliseconds} ms, {model.Status}");
            }
            finally { if (dialog.IsVisible) dialog.Close(); }
        }
    }

    static async Task CheckGifAsync(string folder)
    {
        string gif = Path.Combine(folder, "1.gif");
        string tif = Path.Combine(folder, "2.tif");
        string tiff = Path.Combine(folder, "3.tiff");
        // Dwie klatki 1×1, czarna i biała, po 100 ms, nieskończona pętla.
        File.WriteAllBytes(gif, Convert.FromHexString(
            "47494638396101000100800000000000FFFFFF21FF0B4E45545343415045322E300301000000" +
            "21F904000A0000002C0000000001000100000202440100" +
            "21F904000A0000002C00000000010001000002024C01003B"));
        var encoder = new TiffBitmapEncoder();
        foreach (int width in new[] { 2, 3 })
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, 1, 96, 96,
                PixelFormats.Bgr24, null, new byte[width * 3], width * 3)));
        using (var stream = File.Create(tif)) encoder.Save(stream);
        File.Copy(tif, tiff);
        var filter = BrokerIni.GetBroker().Filter;
        Check(filter.AllowsFile(gif) && filter.AllowsFile(tif) && filter.AllowsFile(tiff), "filtr GIF, TIF i TIFF");
        using var viewer = new ViewWindowViewModel(gif);
        await viewer.MoveAsync(0);
        var surface = viewer.Image as WriteableBitmap ?? throw new Exception("Brak animacji GIF");
        byte Pixel()
        {
            byte[] pixels = new byte[4];
            surface.CopyPixels(pixels, 4, 0);
            return pixels[0];
        }
        await WaitFor(() => Pixel() == 255);
        await WaitFor(() => Pixel() == 0);
        Check(viewer.Image == surface, "GIF zmienia klatki i powtarza animację bez wymiany obrazu");
        File.Move(gif, gif + ".tmp");
        File.Move(gif + ".tmp", gif);
        await viewer.MoveAsync(viewer.Index == 0 ? 1 : -1);
        byte last = Pixel();
        await Task.Delay(150);
        Check(viewer.Image?.PixelWidth == 2 && Pixel() == last, "po GIF wyświetla pierwszą stronę TIFF i zatrzymuje animację");
        await viewer.ChangePageCommand.ExecuteAsync("+");
        Check(viewer.MultiplePages && viewer.PageLabel == "2 / 2" && viewer.Image?.PixelWidth == 3, "TIFF druga strona");
        await viewer.ChangePageCommand.ExecuteAsync("-");
        Check(viewer.Image?.PixelWidth == 2, "TIFF poprzednia strona");
        // APNG pod zwykłym rozszerzeniem PNG, czarna i niebieska klatka 1×1.
        string apng = Path.Combine(folder, "animacja.png");
        File.WriteAllBytes(apng, Convert.FromHexString(
            "89504e470d0a1a0a0000000d49484452000000010000000108060000001f15c4890000000861" +
            "63544c0000000200000000f38d93700000001a6663544c000000000000000100000001000000" +
            "00000000000001000a00005a7f30d000000010494441547801010500faff00000000ff010401" +
            "00797e5e310000001a6663544c00000001000000010000000100000000000000000001000a00" +
            "00c10cda040000001466644154000000027801010500faff000000ffff030201ff7c2e20c900" +
            "00000049454e44ae426082"));
        using var animated = new ViewWindowViewModel(apng);
        await animated.MoveAsync(0);
        surface = animated.Image as WriteableBitmap ?? throw new Exception("Brak animacji APNG");
        await WaitFor(() => Pixel() == 255);
        await WaitFor(() => Pixel() == 0);
        Check(animated.Image == surface, "APNG odtwarza obie klatki bez zmiany powierzchni");
    }

    static async Task CheckStandaloneWheelAsync(MainWindowViewModel vm, string folder)
    {
        bool previous = vm.Preferences.WheelChangesPhoto;
        vm.Preferences.WheelChangesPhoto = true;
        var preview = new ViewWindowViewModel(Path.GetRelativePath(Environment.CurrentDirectory, Path.Combine(folder, "001.png")));
        var window = new ViewWindow { DataContext = preview };
        try
        {
            window.Show();
            await WaitFor(() => preview.Image != null);
            Check(preview.Standalone && new BrokerIni().WheelChangesPhoto &&
                File.ReadAllText(BrokerFile.GetProjectName + ".ini").Contains("WheelChangesPhoto=False"),
                "podgląd z pliku ignoruje obcy INI katalogu roboczego");
            await window.HandleWheelAsync(-120, false, new Point(50, 50));
            Check(Path.GetFileName(preview.CurrentPath) == "000.png", "rolka z pliku przechodzi do następnego zdjęcia według sortowania malejącego");
            double zoom = window.Zoom;
            await window.HandleWheelAsync(-120, true, new Point(50, 50));
            Check(window.Zoom < zoom && Path.GetFileName(preview.CurrentPath) == "000.png",
                "Ctrl i rolka z pliku skalują bez zmiany zdjęcia");
            await window.HandleWheelAsync(120, false, new Point(50, 50));
            Check(Path.GetFileName(preview.CurrentPath) == "001.png", "rolka z pliku wraca do poprzedniego zdjęcia");
        }
        finally
        {
            window.Close();
            vm.Preferences.WheelChangesPhoto = previous;
        }
    }

    static async Task RunAsync(MainWindowViewModel vm)
    {
        await WaitFor(() => vm.Tree?.Count == 2);
        var small = vm.Tree![0];
        var large = vm.Tree[1];
        Check(small.CountFiles == 1 && large.CountFiles == 251, "liczniki i filtrowanie");
        void Open(TreeModel folder) => vm.OpenFolderCommand.Execute(folder);
        var window = Application.Current.MainWindow;
        var shortcutTree = (System.Windows.Controls.TreeView)window.FindName("ShortcutTree");
        Check(vm.Shortcuts.Count == 0 && !shortcutTree.IsVisible, "pusta biblioteka i historia nie zajmują miejsca");
        var gesture = new DragGesture<TreeModel>();
        var far = new Point(100, 100);
        gesture.Press(new Point(), small);
        gesture.Cancel();
        Check(gesture.Move(far, true) == null, "zamknięcie menu nie zostawia aktywnego przeciągania");
        gesture.Press(new Point(), large);
        Check(gesture.Move(new Point(1, 1), true) == null && gesture.Move(far, false) == null &&
            gesture.Move(far, true) == null, "kliknięcie i puszczenie przycisku nie rozpoczyna transferu");
        gesture.Press(new Point(), small);
        Check(gesture.Move(far, true) == small && gesture.Move(far, true) == null,
            "przeciąganie działa raz i wskazuje źródło z miejsca naciśnięcia");
        Check(window.GetBindingExpression(Window.WindowStateProperty)?.ResolvedSource == vm.Shell &&
            window.GetBindingExpression(FrameworkElement.WidthProperty)?.ResolvedSource == vm.Shell,
            "powiązania stanu i rozmiaru okna");
        bool theme = vm.Shell.DarkMode;
        var navigationPanel = (System.Windows.Controls.DockPanel)window.FindName("NavigationPanel");
        vm.Shell.DarkMode = !theme;
        Check(BrokerIni.GetBroker().SwitchToggleButton != theme, "zapis zmiany motywu");
        vm.Shell.DarkMode = false;
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(((SolidColorBrush)window.Background).Color == Color.FromRgb(246, 239, 222),
            "kremowe tło okna w jasnym motywie");
        Check(navigationPanel.Background is SolidColorBrush sidebarBrush && sidebarBrush.Color == Color.FromRgb(237, 227, 207),
            "panel drzewa ma ciemniejszy odcień kremu");
        vm.Shell.DarkMode = true;
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(((SolidColorBrush)window.Background).Color.R < 100, "powrót z kremowego do ciemnego motywu");
        Check(navigationPanel.Background == null, "ciemny motyw usuwa kremowe tło drzewa");
        vm.Shell.DarkMode = theme;
        Check(GalleryDragDrop.ChooseEffect(DragDropEffects.Copy, false) == DragDropEffects.Copy &&
            GalleryDragDrop.ChooseEffect(DragDropEffects.Move, true) == DragDropEffects.None &&
            GalleryDragDrop.ChooseEffect(DragDropEffects.Copy | DragDropEffects.Move, false) == DragDropEffects.Move,
            "dozwolone operacje przeciągania");
        var clipboard = new poligon_pezeglądarka_grafiki.Services.ImageClipboard();
        string source = Directory.GetFiles(small.Path, "*.png").Single();
        await CheckDocumentViewer(window, source);
        await CheckPdf(window);
        await CheckEditorTools();
        var editor = new EditWindowViewModel(source);
        var editorWindow = new EditWindow { DataContext = editor };
        editorWindow.Show();
        editorWindow.UpdateLayout();
        Check(editorWindow.Title.Contains(Path.GetFileName(source)) &&
            editorWindow.FindName("CropLayer") is FrameworkElement { ActualWidth: > 0 }, "okno edytora i obszar kadrowania");
        editor.SepiaCommand.Execute(null);
        bool safeFocus = false;
        void CloseEditor(bool discard)
        {
            _ = editorWindow.Dispatcher.InvokeAsync(() =>
            {
                var dialog = Application.Current.Windows.OfType<DecisionWindow>().Single();
                var cancel = (System.Windows.Controls.Button)dialog.FindName("CancelButton");
                safeFocus = System.Windows.Input.FocusManager.GetFocusedElement(dialog) == cancel &&
                    (!dialog.IsActive || cancel.IsKeyboardFocusWithin) && dialog.Owner == editorWindow;
                var model = (DialogViewModel)dialog.DataContext;
                if (discard) model.DiscardCommand.Execute(null);
                else cancel.Command.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            editorWindow.Close();
        }
        CloseEditor(false);
        Check(editorWindow.IsVisible && editor.Dirty && !editor.IsSaved, "anulowanie zamknięcia edytora");
        Check(safeFocus, "aktywne Anuluj w oknie nad edytorem");
        CloseEditor(true);
        Check(!editorWindow.IsVisible && !editor.IsSaved, "odrzucenie zmian bez zapisu");
        editor.UndoCommand.Execute(null);
        editor.RotateRightCommand.Execute(null);
        editor.FlipHorizontalCommand.Execute(null);
        editor.ToGrayScaleCommand.Execute(null);
        Check(editor.Image is BitmapSource { PixelWidth: 1, PixelHeight: 2 } transformed &&
            transformed.Format == PixelFormats.Gray32Float, "obrót, odbicie i skala szarości");
        var empty = new EditWindowViewModel(Path.Combine(small.Path, "brak.png"));
        empty.RotateLeftCommand.Execute(null);
        empty.ToGrayScaleCommand.Execute(null);
        Check(empty.Image == null && !empty.IsSaved, "brak pliku w edytorze");

        var panel = new System.Windows.Controls.Grid();
        Check(panel.FindTextBox() == null, "brak pola zmiany nazwy");
        var input = new System.Windows.Controls.TextBox();
        panel.Children.Add(new System.Windows.Controls.Border { Child = input });
        Check(panel.FindTextBox() == input, "zagnieżdżone pole zmiany nazwy");
        var cut = clipboard.Prepare([source], true);
        var external = new DataObject(DataFormats.FileDrop, new[] { source });
        Check(clipboard.Read(cut, [".png"]).Move && !clipboard.Read(external, [".png"]).Move,
            "wycięcie nie wpływa na obce dane schowka");

        Open(small);
        await WaitFor(() => vm.Lock == Marker.End);
        var original = vm.Photos.Single();
        vm.Files.ReconcileDrag([original]);
        Check(vm.Photos.Contains(original), "anulowane przenoszenie zachowuje zdjęcie");
        var child = vm.Files.AddFolder(small)!;
        var folderData = new DataObject(DataFormats.FileDrop, new[] { child.Path });
        Check(clipboard.Read(folderData, [".png"]).Paths.Single() == child.Path, "katalog ze schowka");
        var session = new poligon_pezeglądarka_grafiki.Services.TransferSession(
            [source, source], child.Path, true, true, [".png"]);
        var transfer = new TransferViewModel(session);
        var progressWindow = new TransferWindow(transfer);
        progressWindow.Show();
        try
        {
            await WaitFor(() => transfer.CanUndo);
            Check(transfer.Percent == 100 && Directory.GetFiles(child.Path).Length == 2, "okno postępu kopiowania");
            await transfer.UndoCommand.ExecuteAsync(null);
            Check(!transfer.CanUndo && Directory.GetFiles(child.Path).Length == 0 && File.Exists(source),
                "cofnięcie kopii z okna postępu");
        }
        finally { progressWindow.Close(); }
        vm.Files.Transfer([source], child, true);
        Check(child.CountFiles == 1 && small.CountFiles == 1 && File.Exists(source), "kopia do podfolderu");
        vm.Files.Transfer([Directory.GetFiles(child.Path).Single()], small, false);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(child.CountFiles == 0 && small.CountFiles == 2 && vm.Photos.Count == 2, "przenoszenie i kolizja nazw");
        vm.Files.DeleteFile([vm.Photos.Single(p => p.Path != source)], permanently: true);
        Check(vm.Photos.Count == 1 && small.CountFiles == 1 && vm.FileLoaded == 1, "liczniki po usunięciu kopii");
        Open(large);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(vm.SelectedView == "Gallery" && vm.Photos.Count == 100 && vm.FileLoaded == 100,
            "pierwsza strona z uszkodzonym obrazem");
        var queued = Path.Combine(large.Path, "130-watch.png");
        File.Copy(vm.Photos[0].Path, queued);
        await WaitFor(() => vm.FilesToLoad == 252);
        Check(vm.Photos.Count == 100 && vm.FileLoaded == 100 && large.CountFiles == 252,
            "zmiana poza pierwszą stroną aktualizuje tylko kolejkę");
        var page = vm.LoadPartFileList();
        var repeat = vm.LoadPartFileList();
        await Task.WhenAll(page, repeat);
        Check(vm.Photos.Count == 200 && vm.Photos.DistinctBy(p => p.Path).Count() == 200,
            "równoczesne żądania strony");
        Check(vm.Photos.Any(p => p.Path == queued), "nowy plik znajduje się na właściwej stronie");
        File.Delete(queued);
        await WaitFor(() => vm.FilesToLoad == 251 && vm.Lock == Marker.Unlock);
        var photoList = ((Gallery)vm.SelectedViewModel).Lista;
        var copyScroll = photoList.GetScrollViewer()!;
        photoList.SelectedIndex = 132;
        string chosen = vm.Photos[132].Path;
        photoList.UpdateLayout();
        photoList.ScrollIntoView(vm.Photos[132]);
        await WaitFor(() => copyScroll.VerticalOffset > 0);
        double TileY() => ((FrameworkElement)photoList.ItemContainerGenerator.ContainerFromItem(photoList.SelectedItem))
            .TranslatePoint(new Point(), photoList).Y;
        double previousY = TileY();
        vm.Files.Transfer([source, source], large, true);
        await WaitFor(() => vm.Lock != Marker.Lock && vm.FilesToLoad == 253);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(!Application.Current.Windows.OfType<TransferWindow>().Any() && vm.GalleryState.SelectedPhoto?.Path == chosen &&
            copyScroll.VerticalOffset > 0 && Math.Abs(TileY() - previousY) < 1,
            $"automatyczne zamknięcie i zachowanie zdjęcia po kopiowaniu ({previousY} → {TileY()}, {photoList.SelectedIndex})");
        int movedIndex = photoList.SelectedIndex;
        string nextPhoto = vm.Photos[movedIndex + 1].Path;
        var dragPhoto = vm.Photos[movedIndex];
        var neighbor = vm.Photos[movedIndex + 1];
        var folderTree = (System.Windows.Controls.TreeView)window.FindName("TreeViewX");
        large.IsSelected = true;
        small.IsExpanded = true;
        window.UpdateLayout();
        var parentItem = (System.Windows.Controls.TreeViewItem)folderTree.ItemContainerGenerator.ContainerFromItem(small);
        var childItem = (System.Windows.Controls.TreeViewItem)parentItem.ItemContainerGenerator.ContainerFromItem(child);
        var point = childItem.TranslatePoint(new Point(55, 10), folderTree);
        Check(folderTree.GetItem(point)?.DataContext == child, "trafienie w podkatalog na drzewie");
        var draggedTile = (FrameworkElement)photoList.ItemContainerGenerator.ContainerFromItem(dragPhoto);
        draggedTile.Focus();
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        previousY = TileY();
        bool hadFocus = photoList.IsKeyboardFocusWithin;
        // WPF udostępnia konstruktor argumentów upuszczenia tylko wewnątrz PresentationCore.
        var drop = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            [new DataObject(DataFormats.FileDrop, new[] { chosen }), DragDropKeyStates.None,
                DragDropEffects.Copy | DragDropEffects.Move, folderTree, point], null)!;
        drop.RoutedEvent = DragDrop.DropEvent;
        folderTree.RaiseEvent(drop);
        vm.Files.ReconcileDrag([dragPhoto]);
        folderTree.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        Check(drop.Effects == DragDropEffects.Move && vm.Photos.Contains(neighbor) && File.Exists(Path.Combine(child.Path, Path.GetFileName(chosen))),
            "upuszczenie w drzewie bez ponownego tworzenia miniatur");
        await WaitFor(() => vm.Lock != Marker.Lock && vm.FilesToLoad == 252);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(vm.GalleryState.SelectedPhoto?.Path == nextPhoto && photoList.SelectedIndex == movedIndex &&
            Math.Abs(TileY() - previousY) < 1, "po przeniesieniu na drugiej stronie następne zdjęcie pozostaje w miejscu");
        Check(!hadFocus || ((FrameworkElement)photoList.ItemContainerGenerator.ContainerFromItem(neighbor)).IsKeyboardFocusWithin,
            $"fokus po upuszczeniu w drzewie (aktywny przed operacją: {hadFocus})");
        await vm.LoadPartFileList(true);
        var lastPhoto = vm.Photos[^1];
        var precedingPath = vm.Photos[^2].Path;
        photoList.SelectedItem = lastPhoto;
        photoList.UpdateLayout();
        photoList.ScrollIntoView(lastPhoto);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        string outside = Path.Combine(child.Path, Path.GetFileName(lastPhoto.Path));
        File.Move(lastPhoto.Path, outside);
        vm.Files.ReconcileDrag([lastPhoto]);
        await WaitFor(() => vm.Lock == Marker.End && vm.FilesToLoad == 251);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(vm.GalleryState.SelectedPhoto?.Path == precedingPath && photoList.SelectedIndex == 250 &&
            copyScroll.VerticalOffset > 0, "po przeniesieniu ostatniego pliku poza aplikację zaznaczone jest poprzednie zdjęcie");
        File.Move(outside, lastPhoto.Path);
        File.Move(Path.Combine(child.Path, Path.GetFileName(chosen)), chosen);
        foreach (var file in Directory.GetFiles(large.Path, "zdjęcie*")) File.Delete(file);
        var old = vm.LoadPartFileList(true);
        for (int i = 0; i < 10; i++) { Open(small); Open(large); }
        Open(small);
        await old;
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.FileLoaded == 1 && vm.FilesToLoad == 1 && vm.Photos.Count == 1 &&
            Path.GetDirectoryName(vm.Photos[0].Path) == small.Path &&
            vm.Photos[0].Image is BitmapSource { IsFrozen: true, PixelHeight: 200, PixelWidth: 400 },
            "zmiana folderu podczas ładowania");
        foreach (var mode in new[] { "FList", "GalleryCan", "Gallery" })
        {
            vm.SelectionChangedCommand.Execute(mode);
            await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
            var view = (FrameworkElement)vm.SelectedViewModel;
            var items = (System.Windows.Controls.ListBox)view.FindName("Lista");
            await WaitFor(() => items.ItemContainerGenerator.ContainerFromIndex(0) != null);
            var tile = items.ItemContainerGenerator.ContainerFromIndex(0);
            var caption = FindVisual<System.Windows.Controls.TextBlock>(tile, "FileCaption")!;
            var image = FindVisual<System.Windows.Controls.Image>(tile, "Thumbnail")!;
            await WaitFor(() => caption.ActualHeight > 0 && image.ActualWidth > 0);
            if (mode == "FList")
            {
                Check(image.Source != null && image.ActualWidth == 42 && caption.Text == vm.Photos[0].Name &&
                    ((FrameworkElement)view.FindName("ListHeader")).IsVisible, "lista z miniaturą i nazwą");
                items.SelectedIndex = 0;
                var box = FindVisual<System.Windows.Controls.TextBox>(tile, "RenameBox")!;
                void Press(UIElement target, Key key) => target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(window), Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Press(items, Key.F2);
                Check(box.IsVisible && box.SelectedText == Path.GetFileNameWithoutExtension(vm.Photos[0].Name),
                    "F2 zaznacza nazwę bez rozszerzenia");
                box.Text = "cancelled.png";
                Press(box, Key.Escape);
                Check(!box.IsVisible && caption.IsVisible && File.Exists(vm.Photos[0].Path), "Escape anuluje zmianę nazwy");
                items.Focus();
                void ClickName()
                {
                    caption.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                        { RoutedEvent = Mouse.PreviewMouseDownEvent });
                    caption.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                        { RoutedEvent = Mouse.PreviewMouseUpEvent });
                }
                ClickName();
                await Task.Delay(1000);
                Check(!box.IsVisible, "pierwsze kliknięcie zaznaczonej nazwy nie otwiera edycji");
                ClickName();
                await WaitFor(() => box.IsVisible);
                Check(box.IsKeyboardFocused, "drugie pojedyncze kliknięcie nazwy uruchamia edycję");
                Press(box, Key.Escape);
                var rows = (Gallery)view;
                var columns = rows.FileColumns;
                Check(columns.Count == 4 && columns[0].Width >= 125, "podstawowe kolumny listy");
                var nameHeader = (System.Windows.Controls.GridViewColumnHeader)columns[0].Header;
                var frame = FindVisual<System.Windows.Controls.Border>(nameHeader, "HeaderFrame");
                Check(frame?.BorderThickness == new Thickness(2) &&
                    FindVisual<System.Windows.Controls.Primitives.Thumb>(nameHeader, "PART_HeaderGripper")?.ActualWidth > 0,
                    "ramka nagłówka i uchwyt zmiany szerokości");
                bool originalTheme = vm.Shell.DarkMode;
                foreach (bool dark in new[] { !originalTheme, originalTheme })
                {
                    vm.Shell.DarkMode = dark;
                    window.UpdateLayout();
                    var expected = (SolidColorBrush)caption.FindResource("MaterialDesign.Brush.Foreground");
                    var splitter = FindVisual<System.Windows.Controls.GridSplitter>(window, "")!;
                    Check(frame?.BorderBrush is SolidColorBrush outline && splitter.Background is SolidColorBrush divider &&
                        outline.Color == divider.Color, $"obramowanie nagłówka zgodne z belką, ciemny motyw = {dark}");
                    var cell = FindVisual<System.Windows.Controls.TextBlock>(tile, "")!;
                    Check(caption.Foreground is SolidColorBrush nameBrush && nameBrush.Color == expected.Color &&
                        cell.Foreground is SolidColorBrush cellBrush && cellBrush.Color == expected.Color &&
                        nameHeader.Foreground is SolidColorBrush headerBrush && headerBrush.Color == expected.Color,
                        $"kolor listy zgodny z podpisami miniatur, ciemny motyw = {dark}");
                }
                columns[0].Width = 416;
                var columnPicker = (System.Windows.Controls.Button)view.FindName("ChooseColumns");
                var dimensionOption = (System.Windows.Controls.MenuItem)columnPicker.ContextMenu.Items[3];
                dimensionOption.IsChecked = true;
                dimensionOption.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                await WaitFor(() => vm.Photos[0].Dimensions != "…");
                Check(columns.Count == 5 && vm.Photos[0].Dimensions.Contains('×'), "opcjonalna kolumna wymiarów");
                dimensionOption.IsChecked = false;
                dimensionOption.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                vm.Preferences.ListIcons = true;
                vm.SelectionChangedCommand.Execute("FList");
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
                var iconView = (Gallery)vm.SelectedViewModel;
                Check(iconView.FileColumns.Count == 4 && iconView.FileColumns[0].Width == 416 &&
                    new BrokerIni().ListIcons, "odtworzenie kolumn, szerokości i ikon z INI");
                // Oddzielny katalog nie nadpisuje pozycji zapisanej w teście przenoszenia zdjęć.
                string iconFolder = Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory, "test-icons")).FullName;
                for (int i = 0; i < 135; i++)
                {
                    int w = 640 + i * 19 % 133;
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w, 480, 96, 96,
                        PixelFormats.Bgr24, null, new byte[w * 480 * 3], w * 3)));
                    using var output = File.Create(Path.Combine(iconFolder, $"{i:D3}.png"));
                    png.Save(output);
                }
                var elapsed = System.Diagnostics.Stopwatch.StartNew();
                Open(new TreeModel { Name = "test-icons", Path = iconFolder });
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count > 100);
                long iconTime = elapsed.ElapsedMilliseconds;
                Check(vm.Photos.Count == vm.FilesToLoad && vm.Thumbnails == null &&
                    vm.Photos[0].Image is BitmapSource { PixelWidth: 48 } && vm.Photos[0].Image == vm.Photos[1].Image,
                    "cała lista z ikonami formatu bez dekodowania miniatur");
                var sizeHeader = (System.Windows.Controls.GridViewColumnHeader)iconView.FileColumns[2].Header;
                sizeHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count > 100);
                Check(vm.Photos.Select(p => p.Size).SequenceEqual(vm.Photos.Select(p => p.Size).Order()), "nagłówek sortuje cały katalog");
                sizeHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count > 100);
                Check(vm.Photos.Select(p => p.Size).SequenceEqual(vm.Photos.Select(p => p.Size).OrderDescending()), "ponowne kliknięcie odwraca kierunek");
                vm.SortByColumn("Dimensions");
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 135);
                Check(vm.Photos[0].Name == "000.png" && Photo.ReadSize(vm.Photos[^1].Path).Pixels > 640 * 480,
                    "sortowanie po liczbie pikseli");
                vm.SortByColumn("Nazwa");
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 135);
                vm.Preferences.ListIcons = false;
                elapsed.Restart();
                vm.SelectionChangedCommand.Execute("FList");
                await WaitFor(() => vm.Lock != Marker.Lock && vm.Photos.Count >= 100);
                await vm.LoadPartFileList(true);
                Check(vm.Photos.Count == 135 && vm.Thumbnails != null,
                    $"135 PNG, ikony {iconTime} ms, miniatury {elapsed.ElapsedMilliseconds} ms");
                Open(small);
                await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
                continue;
            }
            double wrapped = caption.ActualHeight;
            double originalWidth = image.ActualWidth;
            Check(caption.TextWrapping == TextWrapping.Wrap, mode + " domyślnie zawija nazwy");
            vm.Preferences.SingleLineCaptions = true;
            vm.ThumbnailHeight = 120;
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(Math.Abs(caption.ActualWidth - image.ActualWidth) < 1 && image.ActualWidth > 0 && image.ActualWidth < originalWidth,
                $"{mode} podpis {caption.ActualWidth:F1}, miniatura {image.ActualWidth:F1} × {image.ActualHeight:F1} po zmianie rozmiaru");
            Check(caption.TextWrapping == TextWrapping.NoWrap && caption.TextTrimming == TextTrimming.CharacterEllipsis &&
                caption.ActualHeight < wrapped && caption.ToolTip as string == Path.GetFileName(source) &&
                new BrokerIni().SingleLineCaptions, mode + " jeden wiersz, wielokropek, pełna nazwa i zapis INI");
            vm.ThumbnailHeight = 200;
            vm.Preferences.SingleLineCaptions = false;
        }
        vm.SelectionChangedCommand.Execute("Settings");
        var settings = (FrameworkElement)vm.SelectedViewModel;
        await WaitFor(() => settings.IsLoaded);
        var sections = ((System.Windows.Controls.StackPanel)settings.FindName("Sections"))
            .Children.OfType<System.Windows.Controls.Expander>().ToArray();
        Check(sections.Length == 10 && sections.All(s => !s.IsExpanded), "ustawienia startują zwinięte");
        var about = (System.Windows.Controls.Expander)settings.FindName("AboutPanel");
        about.IsExpanded = true;
        window.UpdateLayout();
        var packages = (System.Windows.Controls.ItemsControl)settings.FindName("PackageList");
        var engines = (System.Windows.Controls.ItemsControl)settings.FindName("EngineList");
        await WaitFor(() => packages.IsVisible && packages.Items.Count > 0);
        using (var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, BrokerFile.GetProjectName + ".deps.json"))))
        {
            var dependencies = manifest.RootElement.GetProperty("libraries").EnumerateObject()
                .Where(x => x.Value.GetProperty("type").GetString() == "package").Select(x => x.Name).Order();
            Check(packages.Items.Cast<LicenseEntry>().Select(p => p.Name + "/" + p.Version)
                .Order().SequenceEqual(dependencies), "nazwy i wersje pakietów zgodne z manifestem aplikacji");
        }
        Check(engines.Items.Count >= 5 && packages.Items.Cast<LicenseEntry>().Concat(engines.Items.Cast<LicenseEntry>())
            .All(p => p.Author.Length > 0 && p.License.Length > 0 && p.Version.Length > 0),
            "autorzy, wersje i licencje pakietów oraz silników");
        var notices = (System.Windows.Controls.ComboBox)settings.FindName("NoticePicker");
        await WaitFor(() => notices.Items.Count > 0);
        Check(notices.Items.OfType<LicenseNotice>().Any(n => n.Component.Contains("libpng") && n.Text.Length > 100)
            && notices.Items.OfType<LicenseNotice>().Any(n => n.Component.Contains("pdfium.txt") && n.Text.Length > 100),
            "lokalne licencje składników Magick.NET i PDFium");
        about.IsExpanded = false;
        var off = (System.Windows.Controls.RadioButton)settings.FindName("WithoutCache");
        var on = (System.Windows.Controls.RadioButton)settings.FindName("WithCache");
        Check(on.IsChecked == true && off.IsChecked == false, "start z bazą miniatur");
        off.IsChecked = true;
        await vm.Preferences.ApplyCacheCommand.ExecuteAsync(null);
        Check(on.IsChecked == false && !new BrokerIni().ThumbnailPolicy.Enabled && ThumbnailService.Disk?.Enabled == false,
            "wybór pracy bez bazy i zapis do INI");
        on.IsChecked = true;
        vm.Preferences.CacheLimit = 512;
        vm.Preferences.CacheDays = 30;
        await vm.Preferences.ApplyCacheCommand.ExecuteAsync(null);
        Check(new BrokerIni().ThumbnailPolicy is { Enabled: true, LimitMiB: 512, Days: 30 } &&
            off.IsChecked == false && ThumbnailService.Disk?.Enabled == true, "ponowne włączenie bazy i zapis do INI");
        vm.Preferences.ShowTransferProgress = false;
        vm.Preferences.TransferThreshold = 25;
        Check(new BrokerIni() is { ShowTransferProgress: false, TransferThreshold: 25 }, "zapis ustawień postępu w INI");
        vm.Preferences.ShowTransferProgress = true;
        vm.Preferences.TransferThreshold = 2;
        var picker = (System.Windows.Controls.ComboBox)settings.FindName("LanguagePicker");
        var languageSection = (System.Windows.Controls.Expander)settings.FindName("LanguageSection");
        languageSection.IsExpanded = true;
        foreach (var (code, language, filters) in new[]
        {
            ("en-US", "Application language", "Photo and folder filters"),
            ("uk-UA", "Мова програми", "Фільтри фото й папок"),
            ("ja-JP", "表示言語", "写真とフォルダーのフィルター"),
            ("pl-PL", "Język aplikacji", "Filtry zdjęć i katalogów")
        })
        {
            picker.SelectedItem = vm.Preferences.Languages.Single(pack => pack.Code == code);
            await WaitFor(() => Equals(languageSection.Header, language));
            Check(Equals(about.Header, poligon_pezeglądarka_grafiki.Services.Localization.Get("UI.AboutLicenses")),
                "język informacji o licencjach " + code);
            Check(Equals(sections.First().Header, filters) && new BrokerIni().LanguageCode == code,
                $"język {code} bez restartu, tłumaczenie filtrów i zapis w INI");
        }
        languageSection.IsExpanded = false;
        var badge = (FrameworkElement)window.FindName("UpdateBadge");
        Check(!vm.Preferences.CheckOnStartup && vm.Preferences.UpdateStatus == "" &&
            badge.Visibility == Visibility.Collapsed && !vm.Preferences.DownloadUpdateCommand.CanExecute(null) &&
            !vm.Preferences.StartUpdateCommand.CanExecute(null), "wyłączone sprawdzanie wydań i brak pobierania");
        var updateMessage = (System.Windows.Controls.TextBlock)settings.FindName("UpdateMessage");
        vm.Preferences.UpdateError = true;
        await WaitFor(() => updateMessage.FontWeight == FontWeights.Bold);
        Check(updateMessage.Foreground is SolidColorBrush brush && brush.Color == Color.FromRgb(176, 0, 32),
            "czerwony komunikat błędu aktualizacji");
        vm.Preferences.UpdateError = false;
        await WaitFor(() => updateMessage.FontWeight != FontWeights.Bold);
        vm.Preferences.UpdateAvailable = true;
        await WaitFor(() => badge.Visibility == Visibility.Visible);
        Check(sections.Any(s => s.Header.ToString()!.Contains("Dostępna")) && sections.All(s => !s.IsExpanded),
            "znacznik aktualizacji nie rozwija ustawień");
        vm.Preferences.UpdateAvailable = false;
        vm.Preferences.CheckOnStartup = true;
        Check(new BrokerIni().CheckOnStartup, "zapis preferencji sprawdzania aktualizacji");
        vm.Preferences.CheckOnStartup = false;
        foreach (var section in sections)
        {
            section.IsExpanded = true;
            Check(sections.Single(s => s.IsExpanded) == section, $"jedna otwarta sekcja – {section.Header}");
        }
        sections.Last().IsExpanded = false;
        Check(sections.All(s => !s.IsExpanded), "można zamknąć wszystkie sekcje");
        Check(((System.Windows.Controls.Button)settings.FindName("ImportV1")).Command == vm.Preferences.ImportV1Command &&
            ((System.Windows.Controls.Button)settings.FindName("RemoveV1")).Command == vm.Preferences.RemoveV1Command,
            "przyciski importu i usuwania V1 w ustawieniach");
        ((System.Windows.Controls.Expander)settings.FindName("CodecsPanel")).IsExpanded = true;
        Check(((System.Windows.Controls.WrapPanel)settings.FindName("CodecsList")).Children.Count == ImageAssociations.Extensions.Length,
            "panel dekoderów zawiera wszystkie formaty");
        ((System.Windows.Controls.Expander)settings.FindName("AssociationPanel")).IsExpanded = true;
        var formatList = (System.Windows.Controls.ItemsControl)settings.FindName("FormatList");
        await WaitFor(() => vm.Preferences.Associations.Ready && formatList.Items.Count == ImageAssociations.Extensions.Length);
        formatList.UpdateLayout();
        var boxes = Enumerable.Range(0, formatList.Items.Count).Select(i =>
            FindVisual<System.Windows.Controls.CheckBox>(formatList.ItemContainerGenerator.ContainerFromIndex(i), "FormatChoice")!).ToList();
        Check(boxes.All(b => b.Content is System.Windows.Controls.StackPanel stack &&
            stack.Children[1] is System.Windows.Controls.TextBlock text &&
            text.ActualWidth > 0 && text.TranslatePoint(new Point(text.ActualWidth, 0), b).X <= b.ActualWidth + 1),
            "pełne nazwy rozszerzeń mieszczą się obok ikon");
        void ClickFormats(string name)
        {
            var control = (System.Windows.Controls.Button)settings.FindName(name);
            control.Command.Execute(control.CommandParameter);
        }
        ClickFormats("SelectAllFormats");
        Check(boxes.Count == ImageAssociations.Extensions.Length && boxes.All(b => b.IsChecked == true), "wybór wszystkich formatów");
        boxes[0].IsChecked = false;
        Check(boxes.Count(b => b.IsChecked == true) == boxes.Count - 1, "niezależny wybór formatu");
        Check(vm.Preferences.Associations.Rows[0].Selected == false, "zmiana zaznaczenia nie zapisuje skojarzeń");
        ClickFormats("ClearFormats");
        Check(boxes.All(b => b.IsChecked == false), "odznaczenie wszystkich formatów");
        var associations = vm.Preferences.Associations;
        var groups = associations.Rows.Where(r => r.Header != null).Select(r => r.Header!).ToArray();
        Check(groups.Length == 5 && associations.Rows.All(r => r.Icon.PixelWidth == 48), "pięć grup i ikony formatów");
        groups[0].ToggleCommand.Execute(null);
        Check(boxes[0].IsChecked == true && groups.Skip(1).All(g => g.Checked == false), "wybór jednej grupy rozszerzeń");
        groups[0].ToggleCommand.Execute(null);
        Check(boxes.All(b => b.IsChecked == false) && settings.FindName("RepairFormats") is System.Windows.Controls.Button repair &&
            repair.Command == associations.RepairCommand, "odznaczenie grupy i polecenie naprawy");
        Check(settings.FindName("InstallButton") is System.Windows.Controls.Button button &&
            button.Command == vm.Preferences.InstallCommand, "powiązanie ustawień z poleceniem instalacji");
        Open(large);
        await WaitFor(() => vm.Lock != Marker.Lock);
        Check(vm.GalleryState.SelectedPhoto?.Path == precedingPath,
            "powrót po zmianach w katalogu przywraca ostatnie zdjęcie po ścieżce");
        await vm.LoadPartFileList(true);
        Check(vm.Lock == Marker.End && vm.Photos.Count == 251 && vm.FileLoaded == 251 &&
            vm.Photos.DistinctBy(p => p.Path).Count() == 251, "ostatnia strona i powrót z ustawień");

        vm.ApplySort(vm.MenuSort.Single(item => item.Name == "Rosnąco"));
        await WaitFor(() => vm.Lock == Marker.Unlock);
        var gallery = (FrameworkElement)vm.SelectedViewModel;
        var list = (System.Windows.Controls.ListBox)gallery.FindName("Lista");
        var showInfo = (System.Windows.Controls.Primitives.ToggleButton)gallery.FindName("ShowDetails");
        var exifToggle = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("ExifToggle");
        var searchToggle = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("SearchToggle");
        var searchBar = (FrameworkElement)gallery.FindName("SearchBar");
        var hourglass = (FrameworkElement)gallery.FindName("SearchHourglass");
        Check(searchToggle.IsEnabled && !searchBar.IsVisible && !hourglass.IsVisible, "pasek wyszukiwania początkowo ukryty");
        searchToggle.IsChecked = true;
        Check(searchBar.IsVisible && !hourglass.IsVisible, "lupa pokazuje pasek wyszukiwania");
        var details = (PhotoDetails)gallery.FindName("DetailsPanel");
        list.SelectedIndex = 0;
        showInfo.IsChecked = true;
        await WaitFor(() => details.Model.Info?.Status == "Brak EXIF");
        var aiSection = (System.Windows.Controls.Expander)details.FindName("AiSection");
        aiSection.IsExpanded = true;
        var fields = (System.Windows.Controls.ComboBox)details.FindName("AiFields");
        await WaitFor(() => fields.SelectedItem is AiItem { Text: "las" });
        Check(aiSection.IsVisible && fields.Items.Count == 4, "Dane AI w galerii bez EXIF");
        var negativePanel = (FrameworkElement)details.FindName("NegativePanel");
        var aiPreview = (FrameworkElement)details.FindName("AiPreview");
        await WaitFor(() => negativePanel.IsVisible && aiPreview.ActualHeight > 0);
        Check(details.Model.Info?.Ai?.Negative?.Text == "mgła", "prompt negatywny obok głównego");
        Check(details.Model.EditExifCommand.CanExecute(null), "edycja EXIF dostępna dla PNG bez metadanych");
        var document = new ExifDocument(details.PhotoPath!);
        var gpsModel = new ExifEditorViewModel(document);
        var gpsWindow = new ExifWindow(gpsModel) { Owner = window };
        gpsWindow.Show();
        try
        {
            gpsModel.Pick(new GeoPoint(52.23, 21.01));
            gpsWindow.UpdateLayout();
            await gpsWindow.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(gpsWindow.FindName("World") is WorldMap { ActualWidth: > 0, Location: GeoPoint } &&
                gpsModel.BrowserCommand.CanExecute(null), "lokalna mapa i punkt GPS");
            string copy = Path.Combine(Path.GetDirectoryName(((App)Application.Current).LibraryPath)!, "exif-ai.png");
            document.Save(copy, gpsModel.Validate());
            var combined = PhotoDetailsViewModel.Read(copy);
            Check(combined.Ai?.Negative?.Text == "mgła" && combined.Map!.Contains("52.230000"), "zapis GPS zachowuje prompt AI");
            gpsModel.ClearGpsCommand.Execute(null);
            Check(!gpsModel.BrowserCommand.CanExecute(null), "wyczyszczenie GPS wyłącza przekazanie położenia");
        }
        finally { gpsWindow.Close(); }
        var grip = (System.Windows.Controls.Primitives.Thumb)details.FindName("AiGrip");
        grip.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(0, -50)
            { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragDeltaEvent });
        await WaitFor(() => aiPreview.ActualHeight > 160);
        fields.SelectedIndex = 1;
        await WaitFor(() => !negativePanel.IsVisible);
        Check(fields.SelectedItem is AiItem { Text: "mgła" }, "powiększony podgląd promptu negatywnego");
        aiSection.IsExpanded = false;
        Check(details.IsVisible && details.Model.Info!.File.Contains(vm.Photos[0].Name), "panel właściwości w galerii");
        exifToggle.IsChecked = false;
        Check(!showInfo.IsVisible && !details.IsVisible, "ukrycie przycisku i panelu EXIF");
        Check(!new BrokerIni().ShowExifButton, "ukrycie EXIF i AI po ponownym odczycie INI");
        exifToggle.IsChecked = true;
        Check(showInfo.IsVisible && details.IsVisible, "przywrócenie przycisku i panelu EXIF");
        Check(new BrokerIni().ShowExifButton, "ponowne włączenie EXIF i AI w INI");
        list.SelectedIndex = 1;
        await WaitFor(() => details.Model.Info?.Status == "Brak EXIF" && details.PhotoPath == vm.Photos[1].Path);
        Check(details.Model.Info!.File.Contains(vm.Photos[1].Name), "zmiana zdjęcia w panelu EXIF");
        var footer = (System.Windows.Controls.TextBlock)window.FindName("SelectedFilePath");
        Check(footer.Text == vm.Photos[1].Path, "stopka wybranego pliku zamiast katalogu");
        var menu = footer.ContextMenu!;
        menu.PlacementTarget = footer;
        menu.IsOpen = true;
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var copyPath = (System.Windows.Controls.MenuItem)menu.Items[0];
        bool validPath = copyPath.Command == vm.Files.CopyPathCommand &&
            copyPath.CommandParameter as string == vm.Photos[1].Path && copyPath.IsEnabled;
        menu.IsOpen = false;
        Check(validPath && !vm.Files.CopyPathCommand.CanExecute(null), "Kopiuj otrzymuje samą ścieżkę zdjęcia");
        showInfo.IsChecked = false;
        list.SelectedIndex = 0;
        Check(!details.IsVisible && details.Model.Info == null, "wyłączenie odczytu właściwości");
        list.SelectedIndex = 7;
        var similarButton = (System.Windows.Controls.Button)gallery.FindName("FindSimilarButton");
        var threshold = (System.Windows.Controls.Slider)gallery.FindName("SimilarityThreshold");
        Check(similarButton.Command == vm.FindSimilarCommand && similarButton.CommandParameter == vm.Photos[7],
            "wyszukiwanie wizualne korzysta z zaznaczonej miniatury");
        var shortcut = list.InputBindings.OfType<KeyBinding>().Single(b => b.Key == Key.F &&
            b.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift));
        Check(shortcut.Command == vm.FindSimilarCommand && shortcut.CommandParameter == vm.Photos[7],
            "Ctrl+Shift+F używa zaznaczonego wzorca");
        var imageMenu = list.ContextMenu!;
        imageMenu.PlacementTarget = list;
        imageMenu.IsOpen = true;
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var similarItem = imageMenu.Items.OfType<System.Windows.Controls.MenuItem>()
            .Single(item => item.Command == vm.FindSimilarCommand);
        Check(similarItem.IsEnabled && similarItem.CommandParameter == vm.Photos[7], "wzorzec w menu kontekstowym");
        imageMenu.IsOpen = false;
        searchToggle.IsChecked = false;
        similarButton.Command.Execute(similarButton.CommandParameter);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(searchBar.IsVisible && threshold.IsVisible && threshold.Value == 80 &&
            vm.Photos[0].Name == "007.png" && vm.Photos[0].SimilarityBadge == "Wzorzec" &&
            vm.Photos[1].SimilarityBadge == "100%" && vm.FilesToLoad == 250 &&
            vm.GalleryState.SearchStatus.Contains("Podobne: 249") && vm.GalleryState.SearchStatus.Contains("pominięto: 1"),
            "wzorzec przed wynikami, procenty i pominięcie uszkodzonego obrazu");
        await vm.LoadPartFileList();
        Check(vm.Photos.Count == 200 && vm.Photos.Last().SimilarityBadge == "100%",
            "podobieństwo pozostaje na drugiej stronie");
        threshold.Value = 95;
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        var visualHistory = vm.Shortcuts.Single().Children.First();
        vm.Search.ClearCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(!threshold.IsVisible && vm.FilesToLoad == 251 && vm.Photos.All(p => p.SimilarityBadge == ""),
            "czyszczenie podobieństwa przywraca katalog");
        visualHistory.Open!.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(vm.Search.ReferenceName == "007.png" && vm.Search.SimilarityThreshold == 95 && vm.FilesToLoad == 250,
            "historia odtwarza zdjęcie wzorcowe i próg");
        vm.Search.Name = "009.png";
        vm.Search.RemoveReferenceCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(!vm.Search.HasReference && vm.Photos.Single().Name == "009.png",
            "usunięcie wzorca zachowuje filtr nazwy");
        vm.ClearHistoryCommand.Execute(null);
        vm.Search.ClearCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        var search = (System.Windows.Controls.TextBox)gallery.FindName("SearchName");
        search.Text = "249.PNG";
        searchToggle.IsChecked = false;
        Check(!searchBar.IsVisible && vm.Search.Name == "249.PNG", "ukrycie paska zachowuje kryteria");
        searchToggle.IsChecked = true;
        vm.GalleryState.IsSearching = true;
        await WaitFor(() => hourglass.IsVisible && hourglass.RenderTransform is RotateTransform { Angle: > 0 });
        Check(hourglass.RenderTransform.HasAnimatedProperties, "animowana klepsydra wyszukiwania");
        vm.GalleryState.IsSearching = false;
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(!hourglass.IsVisible && !hourglass.RenderTransform.HasAnimatedProperties, "zatrzymanie klepsydry po wyszukaniu");
        Check(vm.FilesToLoad == 1 && vm.Photos.Single().Name == "249.png" && large.CountFiles == 251,
            "wyszukiwanie poza pierwszą stroną zachowuje licznik katalogu");
        var history = vm.Shortcuts.Single();
        Check(shortcutTree.IsVisible && history.Label == "Wyszukiwane" && history.Children.Count == 1,
            "pierwsze wyszukiwanie tworzy gałąź sesji");
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(history.Children.Count == 1, "powtarzanie zapytania bez duplikatów");
        search.Text = "brak-wyników";
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Count == 0 && string.IsNullOrEmpty(footer.Text), "puste wyniki czyszczą ścieżkę");
        vm.Search.Name = "";
        vm.Search.Duplicates = true;
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(vm.FilesToLoad == 250 && vm.Photos.Count == 100 && vm.Photos.All(p => p.DuplicateGroup == 1),
            "duplikaty ze wszystkich stron bez unikalnego pliku");
        await vm.LoadPartFileList();
        Check(vm.Photos.Count == 200 && vm.Photos[^1].DuplicateGroup == 1 && large.CountFiles == 251,
            "zachowanie grupy duplikatów na kolejnej stronie");
        vm.Search.ClearCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(vm.Photos.Count == 100 && vm.FilesToLoad == 251, "wyczyszczenie filtrów przywraca strony");
        vm.SelectAllCommand.Execute(null);
        Check(list.SelectedItems.Count == 100, "zaznaczenie do operacji grupowych poza ekranem");
        vm.SelectAllCommand.Execute(null);
        Check(list.SelectedItems.Count == 0, "wyczyszczenie zaznaczenia grupowego");
        window.UpdateLayout();
        var selectionPanel = list.GetGalleryPanel()!;
        var selectionView = (Gallery)vm.SelectedViewModel;
        selectionView.SelectArea(selectionPanel, new Rect(0, 0, selectionPanel.ViewportWidth, selectionPanel.ExtentHeight), false);
        Check(list.SelectedItems.Count == 100, "ramka obejmuje wszystkie załadowane wiersze");
        Check(vm.GalleryState.SelectionSummary == "100 · " +
            poligon_pezeglądarka_grafiki.View.Converters.SizeConverter.Format(vm.Photos.Sum(p => p.Size)),
            "licznik i suma rozmiarów zaznaczonych zdjęć");
        Check(Gallery.EdgeDistance(5, 600) < 0 && Gallery.EdgeDistance(300, 600) == 0 &&
            Gallery.EdgeDistance(600, 600) > 0, "kierunki automatycznego przewijania przy krawędziach");
        selectionView.SelectArea(selectionPanel, new Rect(10, 10, 5, 5), false);
        Check(list.SelectedItems.Count == 1 && list.SelectedItem == vm.Photos[0], "zmniejszenie ramki do pierwszego zdjęcia");
        selectionView.SelectArea(selectionPanel, new Rect(0, 0, 1, 1), false);
        Check(list.SelectedItems.Count == 0, "odstęp poza miniaturą nie zaznacza zdjęcia");
        list.SelectedItems.Add(vm.Photos[99]);
        list.SelectedItems.Add(vm.Photos[0]);
        var compareButton = (System.Windows.Controls.Button)window.FindName("CompareButton");
        Check(compareButton.Command == vm.CompareCommand && compareButton.IsEnabled &&
            list.InputBindings.OfType<KeyBinding>().Any(b => b.Command == vm.CompareCommand &&
                b.Key == Key.P && b.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)), "przycisk i skrót porównania");
        var comparison = ExerciseComparisonAsync(vm);
        compareButton.Command.Execute(null);
        await comparison;
        Check(list.SelectedItems.Count == 2 && list.SelectedItems.Contains(vm.Photos[99]) &&
            list.SelectedItems.Contains(vm.Photos[0]), "porównanie zachowuje zaznaczenie poza ekranem");
        var batchButton = (System.Windows.Controls.Button)window.FindName("BatchButton");
        Check(batchButton.Command == vm.BatchCommand && batchButton.IsEnabled, "przycisk operacji grupowych");
        var batchTest = ExerciseBatchAsync(vm);
        await vm.BatchCommand.ExecuteAsync(null);
        await batchTest;
        await WaitFor(() => vm.Lock == Marker.Unlock && vm.Photos.Count == 100);
        vm.CurSelectionMode = System.Windows.Controls.SelectionMode.Single;
        var libraryToggle = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("LibraryToggle");
        libraryToggle.IsChecked = true;
        var libraryPanel = (LibraryPanel)gallery.FindName("LibraryTools");
        Check(libraryPanel.IsVisible && libraryPanel.DataContext == vm.Library, "otwarcie biblioteki zdjęć");
        list.SelectedIndex = 0;
        var lib = vm.Library;
        var heart = (System.Windows.Controls.Button)libraryPanel.FindName("HeartButton");
        heart.Command.Execute(heart.CommandParameter);
        Check(vm.Shortcuts[0].Children.Single().Label.Contains("Ulubione (1)"), "pierwsze serce dodaje ulubione");
        heart.Command.Execute(heart.CommandParameter);
        Check(vm.Shortcuts.Single() == history, "usunięcie ostatniego serca ukrywa pustą bibliotekę");
        heart.Command.Execute(heart.CommandParameter);
        lib.MarkCommand.Execute("4");
        list.SelectedIndex = 1;
        lib.MarkCommand.Execute("5");
        var ratings = vm.Shortcuts.First().Children.Single(x => x.Label == "Oceny").Children;
        Check(ratings.Select(x => x.Label).SequenceEqual(["4 ★", "5 ★"]), "drzewo ukrywa nieużywane oceny");
        list.SelectedIndex = 0;
        ((System.Windows.Controls.ComboBox)libraryPanel.FindName("TagInput")).Text = "Góry";
        lib.MarkCommand.Execute("tag+");
        ((System.Windows.Controls.ComboBox)libraryPanel.FindName("AlbumInput")).Text = "Wakacje";
        lib.MarkCommand.Execute("album+");
        Check(vm.Photos[0].LibraryBadge == "♥  ★ 4  #  ▣" && lib.Stars.Count(s => s == "★") == 4,
            "ulubione, gwiazdki, tag i album na miniaturze");
        libraryToggle.IsChecked = false;
        var photoMenu = list.ContextMenu!;
        photoMenu.PlacementTarget = list;
        photoMenu.IsOpen = true;
        await WaitFor(() => photoMenu.IsOpen);
        var addMenu = photoMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.Header as string == "Dodaj do…");
        var tagMenu = (System.Windows.Controls.MenuItem)addMenu.Items[1];
        var newTag = (System.Windows.Controls.MenuItem)tagMenu.Items[0];
        photoMenu.IsOpen = false;
        newTag.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        var tagField = (System.Windows.Controls.ComboBox)libraryPanel.FindName("TagInput");
        await WaitFor(() => libraryPanel.IsVisible && tagField.Text == "");
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(lib.Expanded && list.SelectedIndex == 0 && (!window.IsActive || tagField.IsKeyboardFocusWithin),
            "Nowy tag otwiera pusty edytor w panelu i zachowuje zaznaczenie");
        lib.Tag = "Góry";
        Open(small);
        await WaitFor(() => vm.Lock == Marker.End);
        list.SelectedIndex = 0;
        lib.MarkCommand.Execute("album+");
        lib.ShowCommand.Execute("album");
        await WaitFor(() => vm.Lock == Marker.End);
        Check(lib.Active && vm.Photos.Count == 2 && small.CountFiles == 1 && large.CountFiles == 251,
            "album z dwóch katalogów zachowuje liczniki drzewa");
        var storedLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(storedLibrary.Get(source).Albums.Contains("Wakacje"), "odczyt albumu z pliku biblioteki");
        vm.Search.Name = "000.png";
        vm.Search.ApplyCommand.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Single().Name == "000.png", "wyszukiwanie w wirtualnym albumie");
        var links = vm.Shortcuts.First().Children;
        Check(links.Count == 4 && links.Single(x => x.Label == "Albumy").Children.Single().Label == "Wakacje",
            "drzewo biblioteki zawiera ulubione, albumy, tagi i oceny");
        shortcutTree.UpdateLayout();
        var libraryNode = (System.Windows.Controls.TreeViewItem)shortcutTree.ItemContainerGenerator.ContainerFromIndex(0);
        Check(libraryNode.IsExpanded && libraryNode.Items.Count == 4, "rozwinięta biblioteka w panelu drzewa");
        var favoriteNode = (System.Windows.Controls.TreeViewItem)libraryNode.ItemContainerGenerator.ContainerFromIndex(0);
        var favoriteButton = FindVisual<System.Windows.Controls.Button>(favoriteNode, "OpenLink");
        Check(favoriteButton is { IsVisible: true } && favoriteButton.Command == links.First().Open,
            "widoczny przycisk ulubionych połączony z poleceniem");
        favoriteButton!.Command.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(lib.Title == "Ulubione" && vm.Photos.Single().Name == "000.png" && vm.Search.Name == "",
            "ulubione z drzewa bez poprzednich filtrów");
        history.Children.Last().Open!.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(!lib.Active && vm.SelectedItem == large && vm.Photos.Single().Name == "249.png" &&
            vm.Search.Name == "249.PNG" && vm.ShowSearchBar, "historia przywraca katalog i pola wyszukiwania");
        history.Children.First().Open!.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(lib.Title == "Album: Wakacje" && vm.Photos.Single().Name == "000.png",
            "historia odtwarza wyszukiwanie w albumie");
        history.Clear!.Execute(null);
        Check(vm.Shortcuts.Count == 1 && history.Children.Count == 0 && lib.Active && vm.Photos.Count == 1,
            "czyszczenie historii zachowuje bibliotekę i bieżące wyniki");
        foreach (var filter in new[] { "favorites", "rating", "tag" })
        {
            lib.RatingIndex = 3;
            lib.ShowCommand.Execute(filter);
            await WaitFor(() => vm.Lock == Marker.End);
            Check(vm.Photos.Single().Name == "000.png", "filtr biblioteki " + filter);
        }
        ratings.Last().Open!.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Single().Name == "001.png", "grupa 5 ★ zawiera tylko zdjęcie z pięcioma gwiazdkami");
        list.SelectedIndex = 0;
        lib.MarkCommand.Execute("0");
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Count == 0 && ratings.Single().Label == "4 ★", "usunięcie ostatniej oceny ukrywa jej grupę");
        lib.ShowCommand.Execute("album");
        await WaitFor(() => vm.Lock == Marker.End);
        list.SelectedIndex = 0;
        string detached = vm.Photos[0].Path;
        lib.MarkCommand.Execute("album-");
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Count == 1 && File.Exists(detached), "odpięcie z albumu zachowuje plik");
        libraryToggle.IsChecked = false;
        Open(large);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(!lib.Active && vm.Photos.Count == 100, "powrót z albumu do katalogu");
        var dragged = new[] { vm.Photos[1].Path, vm.Photos[2].Path };
        list.SelectedIndex = 1;
        lib.MarkCommand.Execute("5");
        Check(ratings.Count == 2, "przed upuszczeniem istnieją oceny 4 i 5");
        async Task DropOnLibrary(string kind, string? name = null)
        {
            bool Matches(SidebarItem link) => link.DropScope?.Kind == kind && (name == null || link.Label == name);
            var group = kind == "favorites" ? vm.Shortcuts.First() : links.Single(g => g.Children.Any(Matches));
            var targetLink = group.Children.Single(Matches);
            group.Expanded = true;
            shortcutTree.UpdateLayout();
            var branch = kind == "favorites" ? libraryNode :
                (System.Windows.Controls.TreeViewItem)libraryNode.ItemContainerGenerator.ContainerFromItem(group);
            await WaitFor(() => branch.ItemContainerGenerator.ContainerFromItem(targetLink) is FrameworkElement { IsVisible: true });
            var node = (System.Windows.Controls.TreeViewItem)branch.ItemContainerGenerator.ContainerFromItem(targetLink);
            var button = FindVisual<System.Windows.Controls.Button>(node, "OpenLink")!;
            button.BringIntoView();
            Point CenterOfLink() => button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), shortcutTree);
            await WaitFor(() => shortcutTree.GetItem(CenterOfLink())?.DataContext == targetLink);
            var position = CenterOfLink();
            Check(shortcutTree.GetItem(position)?.DataContext == targetLink, "cel w bibliotece " + kind);
            foreach (var routed in new[] { DragDrop.PreviewDragOverEvent, DragDrop.PreviewDropEvent })
            {
                var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    [new DataObject(DataFormats.FileDrop, dragged), DragDropKeyStates.None,
                        DragDropEffects.Copy | DragDropEffects.Move, shortcutTree, position], null)!;
                args.RoutedEvent = routed;
                shortcutTree.RaiseEvent(args);
                Check(args.Handled && args.Effects == DragDropEffects.Copy, $"biblioteka {kind} {routed.Name}");
            }
            if (kind != "favorites") group.Expanded = false;
        }
        await DropOnLibrary("tag");
        await DropOnLibrary("tag");
        await DropOnLibrary("rating", "4 ★");
        await DropOnLibrary("favorites");
        await DropOnLibrary("favorites");
        lib.Album = "Test";
        lib.ManageCommand.Execute("create");
        await DropOnLibrary("album", "Test");
        await DropOnLibrary("album", "Wakacje");
        await DropOnLibrary("album", "Wakacje");
        var tagged = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(dragged.All(path => tagged.Get(path).Favorite &&
            tagged.Get(path).Albums.Order().SequenceEqual(["Test", "Wakacje"])) &&
            lib.FavoriteCount == 3 && vm.Photos[2].LibraryBadge.Contains("♥"),
            "ulubione i dwa albumy bez duplikatów po ponownym upuszczeniu");
        Check(dragged.All(path => File.Exists(path) && tagged.Get(path).Tags.SequenceEqual(["Góry"]) &&
            tagged.Get(path).Rating == 4) && ratings.Single().Label == "4 ★" && vm.Photos[2].LibraryBadge.Contains("#") &&
            Directory.GetFiles(large.Path, "*.png").Length == 251,
            "przeciąganie grupy zapisuje ocenę i tag bez duplikatów i operacji na plikach");
        vm.CurSelectionMode = System.Windows.Controls.SelectionMode.Multiple;
        list.UnselectAll();
        list.SelectedItems.Add(vm.Photos[3]);
        list.SelectedItems.Add(vm.Photos[4]);
        photoMenu.IsOpen = true;
        await WaitFor(() => photoMenu.IsOpen);
        tagMenu = (System.Windows.Controls.MenuItem)addMenu.Items[1];
        var tagAction = tagMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.CommandParameter as string == "Góry");
        var ratingMenu = (System.Windows.Controls.MenuItem)addMenu.Items[0];
        var rate = ratingMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.CommandParameter as string == "3");
        photoMenu.IsOpen = false;
        tagAction.Command.Execute(tagAction.CommandParameter);
        rate.Command.Execute(rate.CommandParameter);
        var menuLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(list.SelectedItems.Count == 2 && list.SelectedItems.Cast<Photo>().All(p =>
            menuLibrary.Get(p.Path).Rating == 3 && menuLibrary.Get(p.Path).Tags.SequenceEqual(["Góry"])),
            "Dodaj do… zapisuje istniejący tag i ocenę dla grupy miniatur");
        var favoritesMenu = addMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.Header as string == "Ulubione");
        var albumsMenu = addMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.Header as string == "Albumy");
        var existingAlbum = albumsMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.CommandParameter as string == "Wakacje");
        for (int menuAttempt = 0; menuAttempt < 2; menuAttempt++)
        {
            favoritesMenu.Command.Execute(null);
            existingAlbum.Command.Execute(existingAlbum.CommandParameter);
        }
        menuLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(list.SelectedItems.Count == 2 && list.SelectedItems.Cast<Photo>().All(p =>
            menuLibrary.Get(p.Path).Favorite && menuLibrary.Get(p.Path).Albums.SequenceEqual(["Wakacje"])),
            "Dodaj do… zachowuje serduszko i nie powiela albumu dla grupy");
        libraryToggle.IsChecked = false;
        var createAlbum = albumsMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.Header as string == "Nowy album…");
        createAlbum.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        var albumField = (System.Windows.Controls.ComboBox)libraryPanel.FindName("AlbumInput");
        await WaitFor(() => libraryPanel.IsVisible && albumField.Text == "");
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(list.SelectedItems.Count == 2 && (!window.IsActive || albumField.IsKeyboardFocusWithin),
            "Nowy album otwiera pusty edytor z zachowaniem zaznaczenia");
        albumField.Text = "Lato";
        lib.MarkCommand.Execute("album+");
        menuLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(list.SelectedItems.Cast<Photo>().All(p => menuLibrary.Get(p.Path).Albums.Order().SequenceEqual(["Lato", "Wakacje"])),
            "Nowy album zawiera zaznaczone zdjęcia i zachowuje poprzednie przypisania");
        libraryToggle.IsChecked = false;
        list.SelectedItems.Add(vm.Photos[5]);
        photoMenu.IsOpen = true;
        await WaitFor(() => photoMenu.IsOpen);
        var removeMenu = photoMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i => i.Header as string == "Usuń z…");
        Check(removeMenu.Visibility == Visibility.Visible, "Usuń z… widoczne dla mieszanego zaznaczenia");
        photoMenu.IsOpen = false;
        removeMenu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        await WaitFor(() => libraryPanel.IsVisible && lib.Removing && lib.Removals.Length == 4);
        Check(lib.Removals.All(r => r.Label.Contains("(2)")) &&
            ((System.Windows.Controls.Expander)libraryPanel.FindName("RemovalSection")).IsExpanded,
            "Usuń z… otwiera panel z licznikami przypisań");
        foreach (var label in new[] { "Ulubione", "Góry", "Lato" })
            lib.Removals.Single(r => r.Label.Contains(label)).Detach.Execute(null);
        menuLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(vm.Photos.Skip(3).Take(2).All(p => File.Exists(p.Path) && !menuLibrary.Get(p.Path).Favorite &&
            menuLibrary.Get(p.Path).Albums.SequenceEqual(["Wakacje"]) && menuLibrary.Get(p.Path).Rating == 3 &&
            menuLibrary.Get(p.Path).Tags.Length == 0) && menuLibrary.Get(vm.Photos[5].Path).IsEmpty,
            "odpięcie zachowuje pliki, oceny, drugi album i nieoznaczone zdjęcie");
        lib.Removals.Single().Detach.Execute(null);
        photoMenu.IsOpen = true;
        await WaitFor(() => photoMenu.IsOpen);
        Check(lib.Removals.Length == 0 && removeMenu.Visibility == Visibility.Collapsed,
            "Usuń z… znika po odpięciu ostatniego albumu mimo ocen");
        photoMenu.IsOpen = false;
        var closeLibrary = (System.Windows.Controls.Button)libraryPanel.FindName("CloseLibrary");
        closeLibrary.Command.Execute(null);
        await WaitFor(() => !libraryPanel.IsVisible && libraryToggle.IsChecked == false);
        Check(!lib.Expanded && !lib.Removing, "krzyżyk zamyka panel biblioteki i odznacza przycisk na pasku");
        list.UnselectAll();
        vm.CurSelectionMode = System.Windows.Controls.SelectionMode.Single;
        var commands = list.InputBindings.Cast<System.Windows.Input.InputBinding>().Select(binding => binding.Command).ToList();
        Check(commands.Contains(vm.Files.CopyCommand) && commands.Contains(vm.Files.CutCommand) &&
            commands.Contains(vm.Files.RecycleCommand) && commands.Contains(vm.Files.DeletePermanentlyCommand),
            "skróty operacji na zdjęciach");
        var delete = list.InputBindings.Cast<System.Windows.Input.InputBinding>()
            .Single(binding => binding.Command == vm.Files.RecycleCommand);
        Check(ReferenceEquals(delete.CommandParameter, list.SelectedItems), "zaznaczenie przekazane do usuwania");
        var viewer = GalleryBenchmark.FindScroll(list)!;
        viewer.ScrollToEnd();
        await WaitFor(() => vm.FileLoaded >= 200 && vm.Lock != Marker.Lock);
        Check(vm.Photos.Count == 200 && viewer.VerticalOffset < viewer.ScrollableHeight,
            "skok na koniec dodaje tylko jedną stronę");
        viewer.ScrollToEnd();
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.Photos.Count == 251 && vm.Photos[0].Name == "000.png" &&
            vm.Photos[^1].Name == "999.png", "sortowanie całego folderu");
        await CheckFolderWatcher(vm, list, large);

        static bool HasThumbnail(Photo p) => p.Image is BitmapSource { PixelHeight: 200, IsFrozen: true };
        Check(vm.Photos.Count(HasThumbnail) <= ThumbnailCache.Capacity, "limit pamięci miniatur");
        var evicted = vm.Photos.Take(100).First(p => !HasThumbnail(p));
        double extent = viewer.ExtentHeight;
        list.ScrollIntoView(evicted);
        await WaitFor(() => HasThumbnail(evicted));
        Check(viewer.ExtentHeight == extent && vm.Photos.Count(HasThumbnail) <= ThumbnailCache.Capacity,
            "odtworzenie miniatury bez zmiany układu");

        list.SelectedIndex = 42;
        list.ScrollIntoView(vm.Photos[42]);
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(42) != null);
        viewer.ScrollToEnd();
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(250) != null);
        Check(list.ItemContainerGenerator.ContainerFromIndex(42) == null && list.SelectedIndex == 42,
            "zaznaczenie poza ekranem");
        list.SelectedIndex = 250;
        Check(!vm.Photos[42].IsSelected && vm.Photos[250].IsSelected &&
            vm.Photos.Count(p => p.IsSelected) == 1 && vm.GalleryState.SelectedPhoto == vm.Photos[250],
            "wybór nowej miniatury odznacza poprzednią poza ekranem");
        list.ScrollIntoView(vm.Photos[42]);
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(42) != null);
        Check(list.SelectedIndex == 250 && !vm.Photos[42].IsSelected, "powrót do poprzedniej miniatury nie zmienia wyboru");
        list.SelectedIndex = 42;
        vm.Photos.RemoveAt(42);
        list.UpdateLayout();
        Check(list.ItemContainerGenerator.ContainerFromIndex(42) is FrameworkElement element &&
            element.DataContext == vm.Photos[42], "powrót i usunięcie elementu w środku strony");

        Open(large);
        await WaitFor(() => vm.Lock == Marker.Unlock && vm.Photos.Count == 100);
        list = (System.Windows.Controls.ListBox)((FrameworkElement)vm.SelectedViewModel).FindName("Lista");
        list.SelectedItem = vm.Photos[73];
        var navigation = ExerciseFullscreenAsync(vm);
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window),
            Environment.TickCount, Key.F5) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        await navigation;
        Check(list.SelectedIndex == 249, "powrót z pełnego ekranu do ostatnio oglądanego zdjęcia");

        Open(large);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        using (var boundary = new ViewWindowViewModel(vm, 99))
        {
            var first = boundary.MoveAsync(0);
            var next = boundary.MoveAsync(1);
            await Task.WhenAll(first, next);
            Check(boundary.Index == 100 && boundary.CurrentPath == vm.Photos[100].Path &&
                vm.Photos.Count == 200, "strzałka na granicy nie gubi żądania ani nie powiela strony");
        }
        list.SelectedIndex = 140;
        list.ScrollIntoView(vm.Photos[140]);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var savedScroll = list.GetScrollViewer()!.VerticalOffset;
        var savedPath = vm.Photos[140].Path;
        Check(savedScroll > 0, "przewinięcie przed zmianą katalogu");
        vm.SaveFolderPositions();
        var reopened = new MainWindowViewModel();
        var secondWindow = new Window { Owner = window, DataContext = reopened, Content = reopened.SelectedViewModel,
            Width = gallery.ActualWidth, Height = gallery.ActualHeight, ShowInTaskbar = false, ShowActivated = false };
        try
        {
            secondWindow.Show();
            await WaitFor(() => reopened.Lock != Marker.Lock);
            Check(reopened.SelectedTreeItem == large.Path && reopened.GalleryState.SelectedPhoto?.Path == savedPath &&
                ((Gallery)reopened.SelectedViewModel).Lista.GetScrollViewer()!.VerticalOffset > 0 &&
                !reopened.FolderBackCommand.CanExecute(null), "nowa sesja przywraca zdjęcie i przewinięcie bez historii przejść");
        }
        finally
        {
            secondWindow.Close();
            reopened.StopLoading();
        }
        Open(small);
        await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
        var backButton = (System.Windows.Controls.Button)window.FindName("FolderBack");
        var forwardButton = (System.Windows.Controls.Button)window.FindName("FolderForward");
        Check(backButton.IsEnabled && !forwardButton.IsEnabled, "dostępność przycisków historii katalogów");
        backButton.Command.Execute(null);
        await WaitFor(() => vm.Lock != Marker.Lock && vm.Photos.Count >= 141);
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(list.SelectedIndex == 140 && vm.GalleryState.SelectedPhoto?.Path == savedPath &&
            Math.Abs(list.GetScrollViewer()!.VerticalOffset - savedScroll) < 1,
            $"wstecz przywraca zaznaczenie i przewinięcie na drugiej stronie ({list.SelectedIndex}, {list.GetScrollViewer()!.VerticalOffset}/{savedScroll})");
        forwardButton.Command.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End && vm.Photos.Count == 1);
        Check(vm.SelectedItem == small && !forwardButton.IsEnabled, "dalej wraca do małego katalogu");
        Open(large);
        vm.SelectionChangedCommand.Execute("Welcome");
        await Task.Delay(150);
        var welcome = (Welcome)vm.SelectedViewModel;
        await WaitFor(() => welcome.IsLoaded);
        var welcomeVersion = (System.Windows.Documents.Run)welcome.FindName("WelcomeVersion");
        var similarHelp = (System.Windows.Controls.TextBlock)welcome.FindName("SimilarHelp");
        var infoScroll = (System.Windows.Controls.ScrollViewer)welcome.FindName("InfoBlock");
        Check(welcomeVersion.Text == vm.Version, $"Welcome wyświetla wersję {vm.Version}, odczytano „{welcomeVersion.Text}”");
        Check(new System.Windows.Documents.TextRange(similarHelp.ContentStart, similarHelp.ContentEnd).Text.Contains("Ctrl+Shift+F"),
            "Welcome zawiera skrót wyszukiwania");
        Check(((System.Windows.Controls.TextBlock)welcome.FindName("BackupHelp")).Text.Contains("nie zawiera zdjęć"),
            "Welcome wyjaśnia zakres kopii biblioteki");
        Check(infoScroll.VerticalScrollBarVisibility == System.Windows.Controls.ScrollBarVisibility.Auto,
            "Welcome pozwala przewijać instrukcje");
        Check(vm.Lock == Marker.End && vm.Photos.Count == 0 && vm.FileLoaded == 0,
            "anulowanie po opuszczeniu galerii");

        vm.SelectionChangedCommand.Execute("Settings");
        var pageSettings = (FrameworkElement)vm.SelectedViewModel;
        await WaitFor(() => pageSettings.IsLoaded);
        var preferences = vm.Preferences;
        var rotate = (System.Windows.Controls.CheckBox)pageSettings.FindName("AutoRotateExif");
        rotate.IsChecked = false;
        Check(!new BrokerIni().AutoRotateExif, "zapis wyłączenia orientacji EXIF");
        var slider = (System.Windows.Controls.Slider)pageSettings.FindName("FitPercentSlider");
        slider.Value = 87;
        Check(new BrokerIni().FullscreenFitPercent == 87, "zapis dopasowania w ustawieniach");
        var inputExtensions = (System.Windows.Controls.TextBox)pageSettings.FindName("ExtensionsInput");
        var hideEmpty = (System.Windows.Controls.CheckBox)pageSettings.FindName("HideEmpty");
        var apply = (System.Windows.Controls.Button)pageSettings.FindName("ApplyFiltersButton");
        Check(apply.Command == preferences.ApplyFiltersCommand, "polecenie zapisu filtrów");
        inputExtensions.Text = "*.png";
        await preferences.ApplyFiltersCommand.ExecuteAsync(null);
        Check(preferences.FilterStatus.StartsWith("Nie zapisano") && vm.Tree.Count == 2,
            "błędny filtr nie zmienia widoku");
        inputExtensions.Text = "PNG, .png";
        hideEmpty.IsChecked = true;
        string excluded = Path.Combine(large.Path, "żółć;test=2.png");
        File.Copy(source, excluded);
        preferences.Exclude([excluded, excluded], false);
        preferences.Exclude([small.Path], true);
        await preferences.ApplyFiltersCommand.ExecuteAsync(null);
        var saved = new BrokerIni();
        Check(saved.HideEmpty && saved.Extension == ".png" && !saved.Filter.AllowsFile(excluded)
            && !saved.Filter.AllowsFolder(small.Path) && saved.Exclusions("PathFileExcluded").Length == 1,
            "ponowny odczyt filtrów z INI i ścieżka ze średnikiem");
        Check(vm.Tree.Count == 1 && vm.Tree[0].CountFiles == 251 && vm.FolderTree.Roots.Length == 2,
            "wykluczenia zachowują korzenie i aktualizują liczniki");
        Open(vm.Tree[0]);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        Check(vm.FilesToLoad == 251 && !vm.Photos.Any(p => p.Path == excluded), "filtry w galerii");
        vm.SelectionChangedCommand.Execute("Settings");
        preferences.IncludeFolderCommand.Execute(small.Path);
        preferences.IncludeFileCommand.Execute(excluded);
        await preferences.ApplyFiltersCommand.ExecuteAsync(null);
        Check(vm.Tree.Count == 2 && vm.Tree[0].Children.Count == 0 && vm.Tree[1].CountFiles == 252,
            "cofnięcie wykluczeń oraz ukrycie pustej gałęzi");
        Open(vm.Tree[0]);
        await WaitFor(() => vm.Lock == Marker.End);
        vm.Files.Transfer([source], vm.Tree[1], false);
        var relocatedLibrary = new PhotoLibrary(((App)Application.Current).LibraryPath);
        Check(relocatedLibrary.Get(source).IsEmpty &&
            relocatedLibrary.Get(Path.Combine(large.Path, Path.GetFileName(source))).Albums.Contains("Wakacje"),
            "przeniesienie zdjęcia zachowuje album");
        Check(vm.Tree.Count == 1 && vm.FolderTree.Roots.Length == 2 && vm.Photos.Count == 0,
            "przeniesienie ostatniego zdjęcia ukrywa pusty korzeń bez usuwania ustawień");
        File.Move(Path.Combine(large.Path, Path.GetFileName(source)), source);
        await vm.MenuRefreshCommand.ExecuteAsync(null);
        Check(vm.Tree.Count == 2, "odświeżenie przywraca katalog po dodaniu zdjęcia");
        var recoveryTest = ExerciseRecoveryAsync(source);
        vm.Library.RecoveryCommand.Execute(null);
        await recoveryTest;
        Check(new PhotoLibrary(((App)Application.Current).LibraryPath).Get(source).Albums.Contains("Wakacje"),
            "naprawa przypisania do albumu po przeniesieniu poza aplikacją");
        vm.SelectionChangedCommand.Execute("Settings");
        preferences.VisibleStatusBar = false;
        preferences.ShowExifButton = false;
        await preferences.SaveAsync(true);
        Check(preferences.ShowExifButton && exifToggle.IsChecked == true, "przywrócenie EXIF i AI po resecie ustawień");
        Check(preferences.FullscreenFitPercent == 95, "domyślne dopasowanie po resecie");
        Check(preferences.AutoRotateExif, "domyślna orientacja EXIF po resecie");
        Check(preferences.SlideSeconds == 5 && !preferences.RepeatSlides, "domyślne ustawienia pokazu");
        Check(!preferences.WheelChangesPhoto, "reset przywraca skalowanie rolką");
        Check(!preferences.CheckOnStartup, "reset wyglądu nie włącza ponownie połączeń z GitHubem");
        Check(preferences.VisibleStatusBar && !preferences.HideEmpty && vm.Tree.Count == 2 &&
            vm.Tree[0].Children.Count == 1 && preferences.ExtensionText.Contains(".jpg") &&
            File.Exists(source) && File.Exists(excluded), "reset ustawień zachowuje katalogi i pliki");
        vm.Shortcuts.First().Children.Single(x => x.Label == "Albumy").Children.Single(x => x.Label == "Wakacje").Open!.Execute(null);
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.IsGallery && lib.Title == "Album: Wakacje", "skrót do albumu otwiera galerię z ustawień");
        vm.Search.Name = "tylko-w-pamięci";
        vm.Search.ApplyCommand.Execute(null);
        Check(history.Children.Count == 1, "ponowne użycie historii po wyczyszczeniu");
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        window.Close();
        Check(history.Children.Count == 0 && vm.Shortcuts.Single().Label == "Biblioteka",
            "zamykanie okna usuwa historię i zachowuje bibliotekę");
    }

    static T? FindVisual<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        if (parent is T element && element.Name == name) return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindVisual<T>(VisualTreeHelper.GetChild(parent, i), name) is { } child) return child;
        return null;
    }

    static async Task ExerciseRecoveryAsync(string source)
    {
        await Task.Yield();
        await WaitFor(() => Application.Current.Windows.OfType<LibraryRecoveryWindow>().Any());
        var window = Application.Current.Windows.OfType<LibraryRecoveryWindow>().Single();
        try
        {
            var model = (LibraryRecoveryViewModel)window.DataContext;
            model.Folder = Path.GetDirectoryName(source)!;
            await model.ScanCommand.ExecuteAsync(null);
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(model.Rows.Length == 1 && model.Rows[0].Target == source && !model.Rows[0].Approved,
                "okno naprawy proponuje ścieżkę bez automatycznej zmiany");
            var apply = (System.Windows.Controls.Button)window.FindName("ApplyLinks");
            Check(window.WindowStyle == WindowStyle.None && apply.Command == model.RepairCommand,
                "okno naprawy korzysta z własnej belki i polecenia MVVM");
            model.SelectUniqueCommand.Execute(null);
            var confirmation = window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = Application.Current.Windows.OfType<DecisionWindow>().Single();
                ((DialogViewModel)dialog.DataContext).AcceptCommand.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            apply.Command.Execute(null);
            await confirmation;
            Check(model.Changed && model.Rows.Length == 0 &&
                Directory.GetFiles(model.BackupFolder, "*przed-naprawa*").Length == 1, "potwierdzona naprawa tworzy kopię");
        }
        finally { window.Close(); }
    }

    static async Task ExerciseComparisonAsync(MainWindowViewModel main)
    {
        await Task.Yield();
        await WaitFor(() => Application.Current.Windows.OfType<ComparisonWindow>().Any());
        var window = Application.Current.Windows.OfType<ComparisonWindow>().Single();
        var a = window.First;
        var b = window.Second;
        void Press(Key key) => window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(window), Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        try
        {
            await WaitFor(() => a.Width > 0 && b.Width > 0);
            Check(a.FilePath == main.Photos[0].Path && b.FilePath == main.Photos[99].Path &&
                a.Image!.IsFrozen && b.Image!.IsFrozen, "porównanie otwiera pełne obrazy w kolejności galerii");
            var first = (FrameworkElement)window.FindName("FirstPane");
            var second = (FrameworkElement)window.FindName("SecondPane");
            Check(first.TranslatePoint(new Point(first.ActualWidth, 0), window).X <=
                second.TranslatePoint(new Point(), window).X, "panele porównania leżą obok siebie");
            var linked = (System.Windows.Controls.CheckBox)window.FindName("Linked");
            double fit = a.Width;
            window.UpdateView(a, a.ZoomAt(new Point(a.Left + fit / 2, a.Top + a.Height / 2), 3));
            Check(a.Width > fit && a.Position == b.Position, "wspólne powiększenie zdjęć");
            double left = a.Left;
            window.UpdateView(a, a.Pan(new Vector(30, 0)));
            Check(a.Left > left && a.Position == b.Position, "wspólne przesunięcie porównywanych zdjęć");
            linked.IsChecked = false;
            window.UpdateView(b, b.ZoomAt(new Point(120, 100), 1.5));
            Check(a.Position != b.Position, "niezależna skala po rozłączeniu");
            linked.IsChecked = true;
            Check(a.Position == b.Position, "ponowna synchronizacja z aktywnego panelu");
            Press(Key.D1);
            Check(Math.Abs(a.Width * VisualTreeHelper.GetDpi(window).DpiScaleX - a.Image!.PixelWidth) < 0.01,
                "porównanie 1:1 uwzględnia DPI");
            var image = a.Image;
            Press(Key.X);
            Check(System.Windows.Controls.Grid.GetColumn(first) == 2 && a.Image == image,
                "zamiana stron bez ponownego odczytu");
            Press(Key.D0);
            Check(a.Position == ComparisonPosition.Fit && b.Position == a.Position, "dopasowanie obu zdjęć");
            Press(Key.Escape);
            Check(!window.IsVisible && a.Image == null && b.Image == null, "Esc zwalnia obrazy porównania");
        }
        finally { if (window.IsVisible) window.Close(); }
    }

    static async Task ExerciseBatchAsync(MainWindowViewModel main)
    {
        await Task.Yield();
        await WaitFor(() => Application.Current.Windows.OfType<BatchWindow>().Any());
        var batch = Application.Current.Windows.OfType<BatchWindow>().Single();
        try
        {
            var model = (BatchViewModel)batch.DataContext;
            var bar = (System.Windows.Controls.Border)batch.FindName("BatchTitleBar");
            var originalTheme = main.Shell.DarkMode;
            var originalColor = ((SolidColorBrush)bar.Background).Color;
            main.Shell.DarkMode = !originalTheme;
            await batch.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(batch.WindowStyle == WindowStyle.None && bar.IsVisible &&
                ((SolidColorBrush)bar.Background).Color != originalColor &&
                ((SolidColorBrush)bar.Background).Color == ((SolidColorBrush)batch.Background).Color,
                "belka operacji grupowych zmienia kolor razem z oknem");
            main.Shell.DarkMode = originalTheme;
            await batch.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(((SolidColorBrush)bar.Background).Color == originalColor &&
                System.Windows.Shell.WindowChrome.GetWindowChrome(batch)?.CaptionHeight == 40,
                "przywrócenie motywu oraz przesuwalna belka operacji grupowych");
            var rename = (System.Windows.Controls.RadioButton)batch.FindName("RenameRadio");
            rename.IsChecked = true;
            Check(model.Total == 2 && model.Rename, "wybrane zdjęcia i tryb zmiany nazw");
            await model.PrepareCommand.ExecuteAsync(null);
            Check(model.Ready && model.Rows.Length == 2 && model.Rows[0].Source.EndsWith("000.png") &&
                model.Rows[1].Source.EndsWith("099.png") && !File.Exists(model.Rows[0].Target),
                "podgląd w kolejności galerii bez zmian na dysku");
            bool owned = false;
            _ = batch.Dispatcher.InvokeAsync(() =>
            {
                var confirmation = Application.Current.Windows.OfType<DecisionWindow>().Single();
                owned = confirmation.Owner == batch;
                ((DialogViewModel)confirmation.DataContext).CancelCommand.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            await model.RunCommand.ExecuteAsync(null);
            Check(owned, "potwierdzenie należy do okna operacji grupowych");
            Check(model.Ready && !model.Changed && model.Rows.All(row =>
                File.Exists(row.Source) && !File.Exists(row.Target)), "odmowa zmiany nazw pozostawia pliki bez zmian");
            model.BackCommand.Execute(null);
            ((System.Windows.Controls.RadioButton)batch.FindName("ExportRadio")).IsChecked = true;
            var destination = (System.Windows.Controls.TextBox)batch.FindName("Destination");
            destination.Text = Directory.CreateDirectory("eksport").FullName;
            await model.PrepareCommand.ExecuteAsync(null);
            Check(model.Ready && !model.Rename && model.Rows.All(row => Path.GetDirectoryName(row.Target) == destination.Text),
                "zmiana opcji i ponowny podgląd eksportu");
            await model.RunCommand.ExecuteAsync(null);
            Check(model.Finished && model.Completed == 2 && model.Rows.All(row => row.Status == "Gotowe" &&
                File.Exists(row.Source) && File.Exists(row.Target)), "eksport zaznaczenia i raport postępu");
        }
        finally { batch.Close(); }
    }

    static async Task ExerciseFullscreenAsync(MainWindowViewModel vm)
    {
        await Task.Yield();
        await WaitFor(() => Application.Current.Windows.OfType<ViewWindow>().Any());
        var window = Application.Current.Windows.OfType<ViewWindow>().Single();
        var preview = (ViewWindowViewModel)window.DataContext;
        try
        {
            await WaitFor(() => preview.Image != null);
            Check(preview.Index == 73 && vm.Photos.Count == 100 && vm.Lock == Marker.Unlock,
                "pełny ekran nie ładuje kolejnej strony przed progiem");
            void Press(Key key)
            {
                var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window),
                    Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                window.RaiseEvent(args);
            }
            var picture = (System.Windows.Controls.Image)window.FindName("Picture");
            Check(preview.Playing, "F5 uruchamia pokaz od zaznaczonego zdjęcia");
            Press(Key.Space);
            Check(!preview.Playing, "spacja wstrzymuje pokaz");
            var toolbar = (System.Windows.Controls.Border)window.FindName("Toolbar");
            var backdrop = (System.Windows.Controls.Border)window.FindName("Backdrop");
            Check(window.AllowsTransparency && backdrop.Background != null && backdrop.Opacity == 0.9 &&
                picture.Opacity == 1, "półprzezroczyste tło i nieprzezroczysty obraz");
            double Ratio() => Math.Max(picture.Width / window.ActualWidth, picture.Height / window.ActualHeight);
            Check(Math.Abs(Ratio() - 0.95) < 0.001, "początkowy rozmiar 95%");
            Check(!toolbar.IsVisible, "ukryty pasek po otwarciu podglądu");
            window.UpdateToolbar(200);
            Check(!toolbar.IsVisible, "ruch w środku ekranu nie odsłania paska");
            window.UpdateToolbar(4);
            window.UpdateToolbar(30);
            Check(toolbar.IsVisible, "pasek dostępny przy górnej krawędzi i nad przyciskami");
            window.UpdateToolbar(200);
            vm.Preferences.FullscreenFitPercent = 80;
            Press(Key.D0);
            Check(Math.Abs(Ratio() - 0.8) < 0.001 && !toolbar.IsVisible, "regulacja dopasowania bez odsłaniania paska");
            Press(Key.D1);
            vm.Preferences.FullscreenFitPercent = 95;
            Check(Math.Abs(picture.Width * VisualTreeHelper.GetDpi(picture).DpiScaleX - 2) < 0.01,
                "pełny ekran 1:1 uwzględnia skalowanie DPI");
            window.ZoomAt(new Point(1, 1), 2);
            Check(window.Zoom == 2, "powiększenie obrazu");
            var cursor = new Point(1, 1);
            await window.HandleWheelAsync(120, false, cursor);
            Check(Math.Abs(window.Zoom - 2.4) < 0.001 && preview.Index == 73, "domyślnie rolka powiększa");
            vm.Preferences.WheelChangesPhoto = true;
            Check(new BrokerIni().WheelChangesPhoto, "zapis ustawienia rolki");
            await window.HandleWheelAsync(-120, true, cursor);
            Check(Math.Abs(window.Zoom - 2) < 0.001 && preview.Index == 73, "Ctrl i rolka pomniejszają bez zmiany zdjęcia");
            await window.HandleWheelAsync(60, false, cursor);
            Check(preview.Index == 73, "częściowy obrót rolki czeka na pełny skok");
            await window.HandleWheelAsync(60, false, cursor);
            Check(preview.Index == 72, "rolka w górę pokazuje poprzednie zdjęcie");
            await window.HandleWheelAsync(-120, false, cursor);
            Check(preview.Index == 73, "rolka w dół pokazuje następne zdjęcie");
            Press(Key.D0);
            Press(Key.I);
            var details = (PhotoDetails)window.FindName("DetailsPanel");
            await WaitFor(() => details.Model.Info?.Status == "Brak EXIF");
            Check(details.IsVisible, "panel EXIF na pełnym ekranie");
            Check(details.Model.Info?.Ai?.Items.FirstOrDefault()?.Text == "las", "Dane AI na pełnym ekranie");
            Press(Key.I);
            var initialMonitor = FullscreenMonitor.Current(window);
            bool multiple = ((FrameworkElement)window.FindName("MonitorButton")).Visibility == Visibility.Visible;
            Press(Key.M);
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(initialMonitor != 0 && (FullscreenMonitor.Current(window) != initialMonitor) == multiple,
                multiple ? "przełączenie na drugi monitor" : "jeden monitor – pozostanie na bieżącym ekranie");
            Check(window.Zoom > 0 && picture.Width <= window.ActualWidth + 1 &&
                picture.Height <= window.ActualHeight + 1, "dopasowanie do obszaru ekranu");
            vm.Preferences.SlideSeconds = 1;
            Press(Key.Space);
            await WaitFor(() => preview.Index == 74 && vm.Lock == Marker.Unlock && vm.Photos.Count == 200);
            Press(Key.Space);
            Check(preview.Index == 74 && vm.FilesToLoad == 251, "próg 75% doładowuje jedną partię w podglądzie");
            await preview.MoveAsync(25);
            Press(Key.Space);
            await WaitFor(() => preview.Index == 100);
            Check(preview.Playing, "pokaz przechodzi przez granicę stron");
            Press(Key.Space);
            Check(!toolbar.IsVisible, "strzałki nie odsłaniają paska");
            Check(preview.Index == 100 && preview.CurrentPath == vm.Photos[100].Path,
                "przejście ze zdjęcia 100 na 101");
            await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => preview.MoveAsync(1)));
            Check(preview.Index == 200 && preview.CurrentPath == vm.Photos[200].Path &&
                vm.Photos.Count == 251 && vm.Photos.DistinctBy(p => p.Path).Count() == 251,
                "szybka nawigacja przez granicę 200 i ostatnia niepełna strona");
            await preview.MoveAsync(50);
            Check(preview.Image == null && preview.Status.Length > 0 && preview.Index == 250,
                "uszkodzone zdjęcie nie zamyka podglądu");
            Press(Key.Left);
            await WaitFor(() => preview.Index == 249);
            Check(preview.Image != null && preview.Index == 249, "powrót z uszkodzonego pliku");
            Press(Key.Space);
            await WaitFor(() => !preview.Playing);
            Check(preview.Index == 249 && preview.Image != null, "koniec pokazu pomija uszkodzony plik");
            vm.Preferences.RepeatSlides = true;
            Check(new BrokerIni() is { RepeatSlides: true, SlideSeconds: 1 }, "zapis czasu i pętli w INI");
            Press(Key.Space);
            await WaitFor(() => preview.Index == 0);
            Check(preview.Playing && preview.Image != null, "powtórzenie od pierwszego zdjęcia");
            Press(Key.Right);
            await WaitFor(() => preview.Index == 1);
            Check(!preview.Playing, "ręczna nawigacja zatrzymuje pokaz");
            await preview.MoveAsync(248);
            Press(Key.Space);
        }
        finally { window.Close(); }
    }
}
