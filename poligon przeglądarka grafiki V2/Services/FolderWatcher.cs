using System.IO;
using System.Windows.Threading;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Łączy serię powiadomień o zapisie w jeden odczyt katalogu. Każda sesja ma własny obserwator.</summary>
internal sealed class FolderWatcher : IDisposable
{
    private readonly FileSystemWatcher watcher;
    private readonly DispatcherTimer timer;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private readonly BrowsingFilter filter;
    private readonly Func<Dictionary<string, string>, HashSet<string>, Task<bool>> refresh;
    private readonly HashSet<string> changed = new(StringComparer.OrdinalIgnoreCase);
    private readonly object gate = new();
    private readonly Dictionary<string, string> renames = new(StringComparer.OrdinalIgnoreCase);
    private bool pending, busy, closed;
    private long revision;

    internal FolderWatcher(string path, BrowsingFilter filter, Func<Dictionary<string, string>, HashSet<string>, Task<bool>> refresh)
    {
        this.filter = filter;
        this.refresh = refresh;
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
        timer.Tick += Tick;
        watcher = new FileSystemWatcher(path)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime
        };
        watcher.Created += Change;
        watcher.Deleted += Change;
        watcher.Changed += Change;
        watcher.Renamed += Change;
        watcher.Error += (_, _) => Schedule(null);
        try { watcher.EnableRaisingEvents = true; }
        catch { Dispose(); throw; }
    }

    private void Change(object sender, FileSystemEventArgs e)
    {
        var rename = e as RenamedEventArgs;
        if (filter.AllowsFile(e.FullPath) || rename != null && filter.AllowsFile(rename.OldFullPath))
            Schedule(e);
    }

    private void Schedule(FileSystemEventArgs? e)
    {
        lock (gate)
        {
            if (closed) return;
            if (e != null && e.ChangeType != WatcherChangeTypes.Deleted) changed.Add(e.FullPath);
            if (e is RenamedEventArgs rename)
            {
                foreach (var key in renames.Where(pair => StringComparer.OrdinalIgnoreCase.Equals(pair.Value, rename.OldFullPath))
                    .Select(pair => pair.Key).ToArray()) renames[key] = rename.FullPath;
                renames[rename.OldFullPath] = rename.FullPath;
            }
            revision++;
            if (pending) return;
            pending = true;
            dispatcher.InvokeAsync(() => { if (!closed) timer.Start(); });
        }
    }

    private async void Tick(object? sender, EventArgs e)
    {
        timer.Stop();
        if (closed || busy) return;
        busy = true;
        bool done = false;
        long start;
        Dictionary<string, string> changes;
        HashSet<string> modified;
        lock (gate)
        {
            start = revision;
            changes = new(renames, renames.Comparer);
            modified = new(changed, changed.Comparer);
        }
        try { done = await refresh(changes, modified); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            done = true;
        }
        finally
        {
            busy = false;
            lock (gate)
            {
                if (done && revision == start)
                {
                    pending = false;
                    renames.Clear();
                    changed.Clear();
                }
                else if (!closed) timer.Start();
            }
        }
    }

    public void Dispose()
    {
        lock (gate) closed = true;
        timer.Stop();
        timer.Tick -= Tick;
        watcher.Dispose();
    }
}
