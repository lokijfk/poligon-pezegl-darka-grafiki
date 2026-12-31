using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;
using System.Diagnostics;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class SettingsViewModel
{
    public int[] CacheLimits { get; } = [256, 512, 1024, 2048, 4096, 8192];
    public int[] CachePeriods { get; } = [7, 30, 90, 180, 365];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WithoutCache))]
    private bool cacheEnabled;
    public bool WithoutCache
    {
        get => !CacheEnabled;
        set { if (value) CacheEnabled = false; }
    }
    [ObservableProperty] private bool cacheEvict;
    [ObservableProperty] private bool cacheMissing;
    [ObservableProperty] private int cacheLimit;
    [ObservableProperty] private int cacheDays;
    [ObservableProperty] private string cacheStatus = "";

    private void LoadCacheOptions()
    {
        var policy = settings.ThumbnailPolicy;
        CacheEnabled = policy.Enabled;
        CacheEvict = policy.Evict;
        CacheMissing = policy.Missing;
        CacheLimit = policy.LimitMiB;
        CacheDays = policy.Days;
    }

    /// <summary>Zapisuje zasady bez blokowania okna podczas porządkowania bazy.</summary>
    [RelayCommand]
    private async Task ApplyCacheAsync()
    {
        if (ThumbnailService.Disk is not { } disk || !CacheLimits.Contains(CacheLimit) || !CachePeriods.Contains(CacheDays)) return;
        try
        {
            var value = new CachePolicy(CacheEnabled, CacheLimit, CacheDays, CacheEvict, CacheMissing);
            settings.ThumbnailPolicy = value;
            await disk.ConfigureAsync(value);
            await RefreshCacheAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CacheStatus = Txt.Get("Message.ChangesNotSaved") + ex.Message;
        }
    }

    [RelayCommand]
    internal Task RefreshCacheAsync() => ReadCacheAsync(false);

    [RelayCommand]
    private Task ClearCacheAsync() => ReadCacheAsync(true);

    private async Task ReadCacheAsync(bool clear)
    {
        var stats = await Task.Run(() => ThumbnailService.Disk?.Stats(clear));
        CacheStatus = stats is { } s ? Txt.Get("UI.CacheStats", s.Count, s.Bytes / 1048576d)
            : Txt.Get("UI.CacheError");
    }

    [RelayCommand]
    private void OpenCache()
    {
        if (ThumbnailService.Disk is not { } disk) return;
        try
        {
            Directory.CreateDirectory(disk.Folder);
            Process.Start(new ProcessStartInfo(disk.Folder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            CacheStatus = ex.Message;
        }
    }
}
