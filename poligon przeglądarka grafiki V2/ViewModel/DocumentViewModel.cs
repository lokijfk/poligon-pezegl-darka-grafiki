using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Nawigacja po stronach PDF i zdjęciach w archiwum bez modyfikowania galerii.</summary>
public sealed partial class DocumentViewModel : ObservableObject, IAsyncDisposable
{
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? reading;
    private DocumentSource? document;
    [ObservableProperty] private string[] items = [];
    [ObservableProperty] private BitmapSource? image;
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool busy;
    [ObservableProperty] private int index = -1;
    public string Title { get; }
    public string Counter => Index < 0 ? "" : $"{Index + 1} / {Items.Length}";

    internal DocumentViewModel(string path) => Title = Path.GetFileName(path);

    internal async Task LoadAsync(string path)
    {
        Busy = true;
        var token = lifetime.Token;
        try
        {
            var opened = await DocumentSource.OpenAsync(path, BrokerIni.GetBroker().AutoRotateExif, token);
            if (token.IsCancellationRequested) { await opened.DisposeAsync(); return; }
            document = opened;
            Items = opened.Items;
            if (Items.Length == 0) Status = Txt.Get("UI.DocEmpty");
            else Index = 0;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception) { Status = Txt.Get("UI.DocError"); }
        finally { if (reading == null) Busy = false; }
    }

    partial void OnIndexChanged(int value)
    {
        OnPropertyChanged(nameof(Counter));
        NextCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        reading?.Cancel();
        Image = null;
        if (document != null && value >= 0 && value < Items.Length) _ = DisplayAsync(document, value);
    }

    private async Task DisplayAsync(DocumentSource source, int index)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        reading = request;
        Busy = true;
        Status = "";
        try
        {
            var result = await source.ReadAsync(index, request.Token);
            if (!request.IsCancellationRequested) Image = result;
        }
        catch (Exception) { if (!request.IsCancellationRequested) Status = Txt.Get("UI.DocEntryError"); }
        finally
        {
            if (reading == request) { reading = null; Busy = false; }
        }
    }

    private bool CanPrevious => Index > 0;
    private bool CanNext => Index >= 0 && Index + 1 < Items.Length;
    [RelayCommand(CanExecute = nameof(CanPrevious))]
    private void Previous() { if (CanPrevious) Index--; }
    [RelayCommand(CanExecute = nameof(CanNext))]
    private void Next() { if (CanNext) Index++; }

    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel();
        if (document != null) await document.DisposeAsync();
        lifetime.Dispose();
        Image = null;
    }
}
