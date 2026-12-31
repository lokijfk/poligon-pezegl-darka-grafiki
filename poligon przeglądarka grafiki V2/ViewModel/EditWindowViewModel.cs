using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Stan edycji obrazu. Historia zawiera zatwierdzone wersje, a suwaki korzystają z mniejszego podglądu.</summary>
public sealed partial class EditWindowViewModel : ObservableObject
{
    /// <summary>Identyfikator odróżnia zapisany stan od nowej gałęzi historii po cofnięciu.</summary>
    private sealed record Version(int Id, BitmapSource Pixels, string Description, int? Turns = null)
    {
        internal long Cost => (long)Pixels.PixelWidth * Pixels.PixelHeight * ((Pixels.Format.BitsPerPixel + 7) / 8);
    }

    /// <summary>Limit historii poza bieżącym obrazem. Zachowujemy przynajmniej jedno cofnięcie.</summary>
    private const long HistoryBudget = 192L * 1024 * 1024;
    /// <summary>Wersje obrazu w kolejności zatwierdzania.</summary>
    private readonly List<Version> history = [];
    /// <summary>Indeks bieżącej wersji oraz identyfikatory ostatniej utworzonej i zapisanej wersji.</summary>
    private int index, nextId, savedId;
    private readonly ExifBlock? exif;
    private string path;
    /// <summary>Blokada wzajemnej aktualizacji pól podczas zmiany wersji.</summary>
    private bool syncing;
    /// <summary>Pomniejszony obraz używany przy kolejnych ruchach suwaków.</summary>
    private BitmapSource? previewBase;
    private BitmapSource Current => history[index].Pixels;
    /// <summary>Szerokość obrazu przed zmniejszeniem do podglądu.</summary>
    internal int SourceWidth => Current.PixelWidth;
    /// <summary>Wysokość obrazu przed zmniejszeniem do podglądu.</summary>
    internal int SourceHeight => Current.PixelHeight;

    /// <summary>Pełna rozdzielczość z bieżącą korekcją, bez zmian historii i stanu zapisu.</summary>
    internal BitmapSource PrintSource() => Pending ? AdjustColors(Current) : Current;
    internal string PrintPath => path;

    /// <summary>Przenosi ramkę o przesunięcie myszy w podglądzie, zachowując rozmiar w pikselach.</summary>
    internal Int32Rect MoveSelection(Int32Rect original, Vector delta, Size view)
    {
        if (!Loaded || view.Width <= 0 || view.Height <= 0 || original.IsEmpty ||
            original.Width > SourceWidth || original.Height > SourceHeight) return Int32Rect.Empty;
        int x = (int)Math.Clamp(original.X + Math.Round(delta.X * SourceWidth / view.Width), 0, SourceWidth - original.Width);
        int y = (int)Math.Clamp(original.Y + Math.Round(delta.Y * SourceHeight / view.Height), 0, SourceHeight - original.Height);
        return new(x, y, original.Width, original.Height);
    }

    /// <summary>Obraz do wyświetlenia, z uwzględnieniem bieżącej korekty suwaków.</summary>
    [ObservableProperty] private BitmapSource? image;
    /// <summary>Informacja o zapisaniu co najmniej jednej wersji do odświeżenia galerii.</summary>
    [ObservableProperty] private bool isSaved;
    [ObservableProperty] private string status = string.Empty;
    [ObservableProperty] private int brightness;
    [ObservableProperty] private int contrast;
    [ObservableProperty] private bool keepRatio = true;
    [ObservableProperty] private string targetWidth = "";
    [ObservableProperty] private string targetHeight = "";
    [ObservableProperty] private Int32Rect selection;
    [ObservableProperty] private bool preserveExif = true;

    /// <summary>Nazwa pliku z oznaczeniem niezapisanych zmian.</summary>
    public string WindowTitle => Txt.Get("Message.EditorTitle", Path.GetFileName(path), (Dirty ? " *" : ""));
    /// <summary>Czy udało się odczytać obraz.</summary>
    public bool Loaded => history.Count > 0;
    /// <summary>Czy odczytano blok EXIF.</summary>
    public bool HasExif => exif != null;
    /// <summary>Czy suwaki zmieniają podgląd.</summary>
    public bool Pending => (Brightness | Contrast | Saturation | Red | Green | Blue) != 0;
    /// <summary>Czy zamknięcie wymaga potwierdzenia.</summary>
    public bool Dirty => Loaded && (Pending || history[index].Id != savedId);
    /// <summary>Rozmiar bieżącej wersji w pikselach.</summary>
    public string Dimensions => Loaded ? $"{Current.PixelWidth} × {Current.PixelHeight} px" : "";
    /// <summary>Wymiary zaznaczonego kadru lub instrukcja zaznaczania.</summary>
    public string CropLabel => CanCrop ? Txt.Get("Message.Crop01Px", Selection.Width, Selection.Height) : Txt.Get("Message.DragOnThePhotoToSelect");
    private bool CanCrop => Loaded && Selection.Width > 0 && Selection.Height > 0;
    private bool CanUndo => Available && (Pending || index > 0);
    private bool CanRedo => Available && !Pending && index + 1 < history.Count;

    /// <summary>Wczytuje plik bez blokady i uwzględnia orientację zapisaną przez aparat.</summary>
    public EditWindowViewModel(string path) : this(path, new DialogService()) { }

    private readonly IDialogService dialogs;

    internal EditWindowViewModel(string path, IDialogService dialogs)
    {
        this.dialogs = dialogs;
        this.path = path;
        try
        {
            if (!File.Exists(path)) { Status = Txt.Get("Message.FileNotFound"); return; }
            try { exif = ExifBlock.Read(path); }
            catch (Exception ex) when (ex is InvalidDataException or OverflowException or EndOfStreamException)
            {
                Status = Txt.Get("Message.CannotReadExifMetadataWillNot");
            }
            using var stream = File.OpenRead(path);
            string kind = ImageReader.Identify(stream, path);
            allowOverwrite = (kind == ".jpg" && Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg") ||
                (kind == ".png" && Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
                    && !PngAnimation.HasFrames(stream));
            var input = ImageReader.Read(stream, path, out _);
            var oriented = ImageEdits.Orient(input, exif?.Orientation ?? 1);
            oriented.Freeze();
            if (kind == ".jpg" && oriented.PixelWidth % 16 == 0 && oriented.PixelHeight % 16 == 0 &&
                (exif?.Orientation ?? 1) is 0 or 1 or 3 or 6 or 8)
                jpeg = RotationSource.Capture(path);
            history.Add(new(0, oriented, Txt.Get("Message.Original"), jpeg == null ? null : 0));
            PreserveExif = HasExif;
            Display();
        }
        catch (Exception ex) { Status = Txt.Get("Message.CannotOpenImage0", ex.Message); }
    }

    /// <summary>Odświeża tytuł i dostępność poleceń.</summary>
    private void NotifyState()
    {
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(Dirty));
        OnPropertyChanged(nameof(Pending));
        OnPropertyChanged(nameof(RotationHint));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        ApplyToneCommand.NotifyCanExecuteChanged();
        ResetToneCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Przywraca widok wybranej wersji i zeruje korektę.</summary>
    private void Display()
    {
        syncing = true;
        Brightness = Contrast = Saturation = Red = Green = Blue = 0;
        TargetWidth = Current.PixelWidth.ToString();
        TargetHeight = Current.PixelHeight.ToString();
        syncing = false;
        previewBase = null;
        Selection = Int32Rect.Empty;
        Image = Current;
        OnPropertyChanged(nameof(Dimensions));
        NotifyState();
    }

    /// <summary>Oddziela piksele od łańcucha przekształceń WPF, aby można było zwolnić starsze wersje.</summary>
    private void Commit(BitmapSource bitmap, string description, int? turns = null)
    {
        int stride = checked((bitmap.PixelWidth * bitmap.Format.BitsPerPixel + 7) / 8);
        var data = new byte[checked(stride * bitmap.PixelHeight)];
        bitmap.CopyPixels(data, stride, 0);
        var snapshot = BitmapSource.Create(bitmap.PixelWidth, bitmap.PixelHeight, bitmap.DpiX, bitmap.DpiY,
            bitmap.Format, bitmap.Palette, data, stride);
        snapshot.Freeze();
        history.RemoveRange(index + 1, history.Count - index - 1);
        history.Add(new(++nextId, snapshot, description, turns));
        while (history.Count > 2 && (history.Count > 25 ||
               history.Sum(item => item.Cost) - history[^1].Cost > HistoryBudget))
            history.RemoveAt(0);
        index = history.Count - 1;
        Display();
        Status = description;
    }

    /// <summary>Przed kolejną operacją zatwierdza ewentualną korektę w pełnej rozdzielczości.</summary>
    private void Edit(string name, Func<BitmapSource, BitmapSource> change, int? turns = null)
    {
        if (!Loaded) return;
        try
        {
            CommitTone();
            Commit(change(Current), name, (history[index].Turns + turns + 4) % 4);
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (Pending) { ResetTone(); return; }
        if (index == 0) return;
        Status = Txt.Get("Message.Undone0", history[index--].Description);
        Display();
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (!CanRedo) return;
        Status = Txt.Get("Message.Redone0", history[++index].Description);
        Display();
    }

    [RelayCommand] private void RotateLeft() => Edit(Txt.Get("Message.RotateLeft"), image => ImageEdits.Orient(image, 8), -1);
    [RelayCommand] private void RotateRight() => Edit(Txt.Get("Message.RotateRight"), image => ImageEdits.Orient(image, 6), 1);
    [RelayCommand] private void FlipHorizontal() => Edit(Txt.Get("Message.FlipHorizontally"), image => ImageEdits.Orient(image, 2));
    [RelayCommand] private void FlipVertical() => Edit(Txt.Get("Message.FlipVertically"), image => ImageEdits.Orient(image, 4));
    [RelayCommand] private void ToGrayScale() => Edit(Txt.Get("UI.Grayscale"), ImageEdits.Grayscale);
    /// <summary>Dodaje sepię jako osobny krok historii.</summary>
    [RelayCommand] private void Sepia() => Edit(Txt.Get("UI.Sepia"), ImageEdits.Sepia);

    partial void OnSelectionChanged(Int32Rect value)
    {
        CropCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CropLabel));
    }

    /// <summary>Odwzorowuje prostokąt z podglądu na piksele aktualnego obrazu.</summary>
    internal void Select(Point from, Point to, Size size)
    {
        if (Loaded) Selection = PreviewSelection(from, to, size);
    }

    /// <summary>Wyznacza podgląd bez odświeżania poleceń przy każdym ruchu myszy.</summary>
    internal Int32Rect PreviewSelection(Point from, Point to, Size size) =>
        Loaded ? Constrain(ImageEdits.Selection(from, to, size, Current), from, to) : Int32Rect.Empty;

    [RelayCommand(CanExecute = nameof(CanCrop))]
    private void Crop()
    {
        var rect = Selection;
        if (CanCrop) Edit(Txt.Get("UI.Crop"), image => new CroppedBitmap(image, rect));
    }

    partial void OnTargetWidthChanged(string value) => SyncSize(true);
    partial void OnTargetHeightChanged(string value) => SyncSize(false);
    partial void OnKeepRatioChanged(bool value) => SyncSize(true);

    /// <summary>Przelicza drugi wymiar bez ponownego wywoływania przeliczenia.</summary>
    private void SyncSize(bool width)
    {
        if (!Loaded || !KeepRatio || syncing || !int.TryParse(width ? TargetWidth : TargetHeight, out int n) || n <= 0) return;
        syncing = true;
        double ratio = (double)Current.PixelWidth / Current.PixelHeight;
        if (width) TargetHeight = Math.Max(1, Math.Round(n / ratio)).ToString();
        else TargetWidth = Math.Max(1, Math.Round(n * ratio)).ToString();
        syncing = false;
    }

    [RelayCommand]
    private void Resize()
    {
        if (!int.TryParse(TargetWidth, out int w) || !int.TryParse(TargetHeight, out int h))
        {
            Status = Txt.Get("Message.EnterWidthAndHeightInWhole");
            return;
        }
        if (Loaded && (w != Current.PixelWidth || h != Current.PixelHeight))
            Edit(Txt.Get("Message.Resize"), image => ImageEdits.Scale(image, w, h));
    }

    partial void OnBrightnessChanged(int value) => PreviewTone();
    partial void OnContrastChanged(int value) => PreviewTone();

    /// <summary>Ogranicza dłuższy bok podglądu do 1200 pikseli.</summary>
    private void PreviewTone()
    {
        if (!Loaded || syncing) return;
        double factor = Math.Min(1, 1200.0 / Math.Max(Current.PixelWidth, Current.PixelHeight));
        previewBase ??= factor == 1 ? Current : ImageEdits.Scale(Current,
            Math.Max(1, (int)Math.Round(Current.PixelWidth * factor)),
            Math.Max(1, (int)Math.Round(Current.PixelHeight * factor)));
        Image = Pending ? AdjustColors(previewBase) : Current;
        Status = Pending ? Txt.Get("Message.AdjustmentPreviewSavingOrAnotherOperation") : "";
        NotifyState();
    }

    /// <summary>Przenosi ustawienia suwaków na pełny obraz.</summary>
    private void CommitTone()
    {
        if (Pending) Commit(AdjustColors(Current), Txt.Get("UI.Adjustments"));
    }

    [RelayCommand(CanExecute = nameof(Pending))]
    private void ApplyTone()
    {
        try { CommitTone(); }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand(CanExecute = nameof(Pending))]
    private void ResetTone()
    {
        syncing = true;
        Brightness = Contrast = Saturation = Red = Green = Blue = 0;
        syncing = false;
        Image = Current;
        Status = "";
        NotifyState();
    }

    /// <summary>Zapisuje pełny obraz. Stan zapisu zmienia się dopiero po podmianie pliku.</summary>
    internal void SaveTo(string filename)
    {
        if (!Loaded) return;
        if (!CanOverwrite && Path.GetFullPath(filename).Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException(Txt.Get("Message.ChooseSaveAsAndSelectJpg"));
        CommitTone();
        bool lossless = jpeg != null && history[index].Turns is int turns &&
            Path.GetExtension(filename).ToLowerInvariant() is ".jpg" or ".jpeg" &&
            jpeg.Save(filename, (turns + (exif?.Orientation switch { 6 => 1, 3 => 2, 8 => 3, _ => 0 })) % 4,
                PreserveExif ? exif : null);
        if (!lossless) SafeFiles.Save(Current, filename, PreserveExif ? exif : null);
        allowOverwrite = true;
        path = filename;
        savedId = history[index].Id;
        IsSaved = true;
        Status = Txt.Get("Message.Saved0", Path.GetFileName(filename)) + (lossless ? " · " + Txt.Get("UI.EdLossless") : "");
        NotifyState();
    }

    private void TrySave(string filename)
    {
        try { SaveTo(filename); }
        catch (Exception ex) { dialogs.Show(new(Txt.Get("Message.CouldNotSaveImage"), ex.Message, error: true)); }
    }

    private bool allowOverwrite;
    private bool CanOverwrite => allowOverwrite && Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg";

    /// <summary>Pozwala zamknąć okno po zapisaniu lub świadomym odrzuceniu zmian.</summary>
    internal bool RequestClose()
    {
        if (!Dirty) return true;
        var choice = dialogs.Show(new(Txt.Get("Message.UnsavedChanges"),
            CanOverwrite ? Txt.Get("Message.SavingReplacesTheFileOnDisk", path)
                         : Txt.Get("Message.SaveChangesToANewFile"),
            CanOverwrite ? Txt.Get("Message.SaveAndReplace") : Txt.Get("UI.SaveAs"), allowDiscard: true));
        if (choice == DialogChoice.Discard) return true;
        if (choice != DialogChoice.Accept) return false;
        if (CanOverwrite) TrySave(path);
        else SaveAs();
        return !Dirty;
    }

    [RelayCommand(CanExecute = nameof(Loaded))]
    private void Save()
    {
        if (!Available) return;
        if (!CanOverwrite) { SaveAs(); return; }
        if (dialogs.Show(new(Txt.Get("Message.ReplaceImage"), Txt.Get("Message.ThePreviousFileWillBeOverwritten", path),
            Txt.Get("Message.Replace"), destructive: true)) == DialogChoice.Accept)
            TrySave(path);
    }

    [RelayCommand(CanExecute = nameof(Loaded))]
    private void SaveAs()
    {
        if (!Available) return;
        var dialog = new SaveFileDialog
        {
            InitialDirectory = Path.GetDirectoryName(path),
            FileName = Path.GetFileNameWithoutExtension(path),
            Filter = "JPEG (*.jpg)|*.jpg|PNG (*.png)|*.png|JPEG (*.jpeg)|*.jpeg",
            FilterIndex = Path.GetExtension(path).ToLowerInvariant() switch { ".png" => 2, ".jpeg" => 3, _ => 1 },
            OverwritePrompt = true,
            Title = Txt.Get("Message.SaveImageAs")
        };
        if (dialog.ShowDialog() == true) TrySave(dialog.FileName);
    }
}
