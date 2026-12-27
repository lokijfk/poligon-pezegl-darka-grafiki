using poligon_pezeglądarka_grafiki.View.Control;
using poligon_pezeglądarka_grafiki.View.ext;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;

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
            string file = Path.Combine(small, "zdjęcie.PNG");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 1, 96, 96,
                PixelFormats.Bgr24, null, new byte[6], 6)));
            using (var stream = File.Create(file)) encoder.Save(stream);
            File.WriteAllText(Path.Combine(small, "tekst.txt"), "test");
            bool benchmark = Environment.GetEnvironmentVariable("POLIGON_BENCHMARK") == "10000";
            if (benchmark) GalleryBenchmark.Prepare(large);
            else
            {
                for (int i = 0; i < 250; i++)
                    File.Copy(file, Path.Combine(large, $"{i:D3}.png"));
                File.WriteAllText(Path.Combine(large, "999.png"), "uszkodzony");
            }
            File.WriteAllText(typeof(App).Assembly.GetName().Name + ".ini",
                $"[Interface]\nVisibleFilesInTree=True\n[Folders]\nPathFolderTree={small};{large}\n");

            var app = new App();
            app.InitializeComponent();
            app.Startup += async (_, _) =>
            {
                try
                {
                    var vm = (MainWindowViewModel)app.MainWindow.DataContext;
                    if (benchmark) await GalleryBenchmark.RunAsync(vm);
                    else await RunAsync(vm);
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

    static async Task RunAsync(MainWindowViewModel vm)
    {
        await WaitFor(() => vm.Tree?.Count == 2);
        var small = vm.Tree![0];
        var large = vm.Tree[1];
        Check(small.CountFiles == 1 && large.CountFiles == 251, "liczniki i filtrowanie");
        void Open(TreeModel folder) => vm.OpenFolderCommand.Execute(folder);
        var window = Application.Current.MainWindow;
        Check(window.GetBindingExpression(Window.WindowStateProperty)?.ResolvedSource == vm.Shell &&
            window.GetBindingExpression(FrameworkElement.WidthProperty)?.ResolvedSource == vm.Shell,
            "powiązania stanu i rozmiaru okna");
        bool theme = vm.Shell.DarkMode;
        vm.Shell.DarkMode = !theme;
        Check(BrokerIni.GetBroker().SwitchToggleButton != theme, "zapis zmiany motywu");
        vm.Shell.DarkMode = theme;
        Check(GalleryDragDrop.ChooseEffect(DragDropEffects.Copy, false) == DragDropEffects.Copy &&
            GalleryDragDrop.ChooseEffect(DragDropEffects.Move, true) == DragDropEffects.None &&
            GalleryDragDrop.ChooseEffect(DragDropEffects.Copy | DragDropEffects.Move, false) == DragDropEffects.Move,
            "dozwolone operacje przeciągania");
        var clipboard = new poligon_pezeglądarka_grafiki.Services.ImageClipboard();
        string source = Directory.GetFiles(small.Path, "*.png").Single();
        var editor = new EditWindowViewModel(source);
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
        var page = vm.LoadPartFileList();
        var repeat = vm.LoadPartFileList();
        await Task.WhenAll(page, repeat);
        Check(vm.Photos.Count == 200 && vm.Photos.DistinctBy(p => p.Path).Count() == 200,
            "równoczesne żądania strony");
        var old = vm.LoadPartFileList(true);
        for (int i = 0; i < 10; i++) { Open(small); Open(large); }
        Open(small);
        await old;
        await WaitFor(() => vm.Lock == Marker.End);
        Check(vm.FileLoaded == 1 && vm.FilesToLoad == 1 && vm.Photos.Count == 1 &&
            Path.GetDirectoryName(vm.Photos[0].Path) == small.Path &&
            vm.Photos[0].Image is BitmapImage { IsFrozen: true, PixelHeight: 200 },
            "zmiana folderu podczas ładowania");
        vm.SelectionChangedCommand.Execute("Settings");
        var settings = (FrameworkElement)vm.SelectedViewModel;
        await WaitFor(() => settings.IsLoaded);
        Check(settings.FindName("InstallButton") is System.Windows.Controls.Button button &&
            button.Command == vm.Preferences.InstallCommand, "powiązanie ustawień z poleceniem instalacji");
        Open(large);
        await WaitFor(() => vm.Lock == Marker.Unlock);
        await vm.LoadPartFileList(true);
        Check(vm.Lock == Marker.End && vm.Photos.Count == 251 && vm.FileLoaded == 251 &&
            vm.Photos.DistinctBy(p => p.Path).Count() == 251, "ostatnia strona i powrót z ustawień");

        vm.ApplySort(vm.MenuSort.Single(item => item.Name == "Rosnąco"));
        await WaitFor(() => vm.Lock == Marker.Unlock);
        var gallery = (FrameworkElement)vm.SelectedViewModel;
        var list = (System.Windows.Controls.ListBox)gallery.FindName("Lista");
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

        static bool HasThumbnail(Photo p) => p.Image is BitmapImage { PixelHeight: 200, IsFrozen: true };
        Check(vm.Photos.Count(HasThumbnail) <= 200, "limit pamięci miniatur");
        var evicted = vm.Photos.Take(100).First(p => !HasThumbnail(p));
        double extent = viewer.ExtentHeight;
        list.ScrollIntoView(evicted);
        await WaitFor(() => HasThumbnail(evicted));
        Check(viewer.ExtentHeight == extent && vm.Photos.Count(HasThumbnail) <= 200,
            "odtworzenie miniatury bez zmiany układu");

        list.SelectedIndex = 42;
        list.ScrollIntoView(vm.Photos[42]);
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(42) != null);
        viewer.ScrollToEnd();
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(250) != null);
        Check(list.ItemContainerGenerator.ContainerFromIndex(42) == null && list.SelectedIndex == 42,
            "zaznaczenie poza ekranem");
        list.ScrollIntoView(vm.Photos[42]);
        await WaitFor(() => list.ItemContainerGenerator.ContainerFromIndex(42) != null);
        vm.Photos.RemoveAt(42);
        list.UpdateLayout();
        Check(list.ItemContainerGenerator.ContainerFromIndex(42) is FrameworkElement element &&
            element.DataContext == vm.Photos[42], "powrót i usunięcie elementu w środku strony");

        Open(large);
        vm.SelectionChangedCommand.Execute("Welcome");
        await Task.Delay(150);
        Check(vm.Lock == Marker.End && vm.Photos.Count == 0 && vm.FileLoaded == 0,
            "anulowanie po opuszczeniu galerii");

        vm.SelectionChangedCommand.Execute("Settings");
        var pageSettings = (FrameworkElement)vm.SelectedViewModel;
        await WaitFor(() => pageSettings.IsLoaded);
        var preferences = vm.Preferences;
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
        Check(vm.Tree.Count == 1 && vm.FolderTree.Roots.Length == 2 && vm.Photos.Count == 0,
            "przeniesienie ostatniego zdjęcia ukrywa pusty korzeń bez usuwania ustawień");
        File.Move(Path.Combine(large.Path, Path.GetFileName(source)), source);
        await vm.MenuRefreshCommand.ExecuteAsync(null);
        Check(vm.Tree.Count == 2, "odświeżenie przywraca katalog po dodaniu zdjęcia");
        vm.SelectionChangedCommand.Execute("Settings");
        preferences.VisibleStatusBar = false;
        await preferences.SaveAsync(true);
        Check(preferences.VisibleStatusBar && !preferences.HideEmpty && vm.Tree.Count == 2 &&
            vm.Tree[0].Children.Count == 1 && preferences.ExtensionText.Contains(".jpg") &&
            File.Exists(source) && File.Exists(excluded), "reset ustawień zachowuje katalogi i pliki");
    }
}
