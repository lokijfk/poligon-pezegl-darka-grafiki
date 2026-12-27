using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Wiersz podglądu i raportu wykonywanej operacji.</summary>
internal sealed partial class BatchRow(BatchItem item) : ObservableObject
{
    public string Source => item.Source;
    public string Target => item.Target;
    internal bool Succeeded { get; set; }
    [ObservableProperty] private string status = Txt.Get("Message.Pending");
}

/// <summary>Obsługuje przygotowanie planu, jego zatwierdzenie i anulowanie pracy w tle.</summary>
internal sealed partial class BatchViewModel(string[] sources, IDialogService dialogs) : ObservableObject
{
    private BatchPlan? plan;
    private CancellationTokenSource? cancellation;
    public int Total => sources.Length;
    public string Heading => Txt.Current.PhotoCount(Total);
    [ObservableProperty] private bool rename;
    [ObservableProperty] private string prefix = Txt.Get("Message.Photo");
    [ObservableProperty] private string start = "1";
    [ObservableProperty] private string folder = "";
    [ObservableProperty] private bool jpeg;
    [ObservableProperty] private int quality = 92;
    [ObservableProperty] private bool resize;
    [ObservableProperty] private string longEdge = "1920";
    [ObservableProperty] private bool preserveExif = true;
    [ObservableProperty] private BatchRow[] rows = [];
    [ObservableProperty] private int completed;
    [ObservableProperty] private string message = Txt.Get("Message.ChooseOptionsAndPreviewFilesWill");
    [ObservableProperty] private bool busy;
    [ObservableProperty] private bool finished;
    public bool Changed { get; private set; }
    public bool Editable => plan == null && !Busy;
    public bool Ready => plan != null && !Busy && !Finished;
    public bool Preparing => Busy && plan == null;
    public string RunLabel => Rename ? Txt.Get("Message.RenameFiles") : Txt.Get("Message.Export");

    partial void OnRenameChanged(bool value) => OnPropertyChanged(nameof(RunLabel));

    /// <summary>Blokuje modyfikację opcji i ponowne uruchomienie w trakcie pracy.</summary>
    private void SetBusy(bool value)
    {
        Busy = value;
        OnPropertyChanged(nameof(Editable));
        OnPropertyChanged(nameof(Ready));
        OnPropertyChanged(nameof(Preparing));
        PrepareCommand.NotifyCanExecuteChanged();
        RunCommand.NotifyCanExecuteChanged();
        BackCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Wybiera folder dla nowych kopii.</summary>
    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFolderDialog
        {
            Title = Txt.Get("Message.ChooseAFolderForPhotoCopies"),
            InitialDirectory = Directory.Exists(Folder) ? Folder : Path.GetDirectoryName(sources[0])
        };
        if (dialog.ShowDialog() == true) Folder = dialog.FolderName;
    }

    private BatchOptions Options()
    {
        if (Rename)
        {
            if (!int.TryParse(Start, out int first)) throw new ArgumentException(Txt.Get("Message.EnterAWholeStartNumber"));
            return new RenameOptions(Prefix.Trim(), first);
        }
        int edge = 0;
        if (Resize && !int.TryParse(LongEdge, out edge)) throw new ArgumentException(Txt.Get("Message.EnterTheSideLengthInPixels"));
        return new ExportOptions(Folder.Trim(), Jpeg, Resize ? edge : null, Quality, PreserveExif);
    }

    /// <summary>Ustala kompletną listę ścieżek przed uzyskaniem zgody na zapis.</summary>
    [RelayCommand(CanExecute = nameof(Editable))]
    private async Task PrepareAsync()
    {
        if (!Editable) return;
        using var source = new CancellationTokenSource();
        cancellation = source;
        SetBusy(true);
        Message = Txt.Get("Message.CheckingNamesAndFiles");
        try
        {
            var options = Options();
            var prepared = await Task.Run(() => BatchService.Prepare(sources, options, source.Token));
            source.Token.ThrowIfCancellationRequested();
            Rows = prepared.Items.Select(item => new BatchRow(item)).ToArray();
            plan = prepared;
            Message = Rename ? Txt.Get("Message.CheckTheNewNamesOfThe")
                : Txt.Get("Message.CheckCopyPathsNumbersWereAdded");
        }
        catch (OperationCanceledException) { Message = Txt.Get("Message.PreviewCancelled"); }
        catch (Exception ex) { Message = ex.Message; }
        finally { cancellation = null; SetBusy(false); }
    }

    /// <summary>Wycofuje podgląd przed wykonaniem, aby można było poprawić opcje.</summary>
    [RelayCommand(CanExecute = nameof(Ready))]
    private void Back()
    {
        if (!Ready) return;
        plan = null;
        Rows = [];
        Message = Txt.Get("Message.ChangeOptionsAndPreviewAgain");
        SetBusy(false);
    }

    /// <summary>Wykonuje wyłącznie zaakceptowany plan i zachowuje wynik każdego pliku.</summary>
    [RelayCommand(CanExecute = nameof(Ready))]
    private async Task RunAsync()
    {
        if (plan is not BatchPlan current || !Ready) return;
        if (current.Options is RenameOptions && dialogs.Show(new(Txt.Get("Message.RenameOriginalFiles"),
            Txt.Get("Message.Files0NamesAlreadyChangedWill", Total),
            Txt.Get("Message.RenameFiles"), destructive: true)) != DialogChoice.Accept) return;

        using var source = new CancellationTokenSource();
        cancellation = source;
        SetBusy(true);
        Message = Txt.Get("Message.ProcessingPhotos");
        var progress = new Progress<BatchUpdate>(update =>
        {
            var row = Rows[update.Index];
            row.Succeeded = update.Error == null;
            row.Status = row.Succeeded ? Txt.Get("Message.Done") : Txt.Get("Message.Error") + update.Error;
            Completed = update.Index + 1;
            if (row.Succeeded) Changed = true;
            if (Busy && !source.IsCancellationRequested && Completed < Total)
                Message = Txt.Get("UI.Processing") + Path.GetFileName(current.Items[Completed].Source);
        });
        try
        {
            var result = await Task.Run(() => BatchService.Run(current, progress, source.Token));
            Changed = result.Successful > 0;
            Completed = Total - result.Remaining;
            Message = (result.Remaining > 0 ? Txt.Get("UI.Cancelled") : Txt.Get("Message.Finished")) +
                Txt.Get("Message.BatchSummary", result.Successful, result.Failed, result.Remaining);
        }
        catch (Exception ex) { Message = Txt.Get("Message.OperationCancelled") + ex.Message; }
        finally
        {
            foreach (var row in Rows.Skip(Completed)) row.Status = Txt.Get("Message.Skipped");
            Finished = true;
            cancellation = null;
            SetBusy(false);
        }
    }

    /// <summary>Przerywa pracę bez usuwania już ukończonych plików.</summary>
    [RelayCommand(CanExecute = nameof(Busy))]
    private void Cancel()
    {
        cancellation?.Cancel();
        Message = Txt.Get("Message.Cancelling");
    }
}
