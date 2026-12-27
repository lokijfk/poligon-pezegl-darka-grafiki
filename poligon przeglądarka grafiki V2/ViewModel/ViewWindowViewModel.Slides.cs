using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class ViewWindowViewModel
{
    /// <summary>Jedna sesja odliczania związana z bieżącą galerią.</summary>
    private CancellationTokenSource? slides;
    /// <summary>Stan sterowania na ukrywanym pasku.</summary>
    public bool Playing => slides != null;
    /// <summary>Symbol czynności dostępnej po kliknięciu.</summary>
    public string SlideSymbol => Playing ? "Ⅱ" : "▶";
    /// <summary>Podpowiedź dla myszy i czytnika ekranu.</summary>
    public string SlideHint => Playing ? Txt.Get("Message.PauseSlideshowSpace") : Txt.Get("Message.StartSlideshowSpace");

    private void SetSlides(CancellationTokenSource? source)
    {
        slides = source;
        OnPropertyChanged(nameof(Playing));
        OnPropertyChanged(nameof(SlideSymbol));
        OnPropertyChanged(nameof(SlideHint));
    }

    /// <summary>Wznawia pokaz od widocznego zdjęcia albo zatrzymuje go bez zamykania podglądu.</summary>
    [RelayCommand]
    internal void ToggleSlides()
    {
        if (Playing) { PauseSlides(); return; }
        if (closed || session.IsCancellationRequested || Total < 2 || CurrentPath == null || requested != Index) return;
        var source = CancellationTokenSource.CreateLinkedTokenSource(session);
        SetSlides(source);
        _ = PlayAsync(source);
    }

    /// <summary>Unieważnia również automatyczny odczyt, który mógł już trafić do dekodera.</summary>
    private void PauseSlides()
    {
        if (slides is not { } source) return;
        revision++;
        SetSlides(null);
        source.Cancel();
    }

    /// <summary>Odlicza pełny czas dopiero po pokazaniu zdjęcia. Nie zapętla samych błędnych plików.</summary>
    private async Task PlayAsync(CancellationTokenSource source)
    {
        var token = source.Token;
        try
        {
            var settings = BrokerIni.GetBroker();
            var interval = TimeSpan.FromSeconds(settings.SlideSeconds);
            bool repeat = settings.RepeatSlides;
            while (!token.IsCancellationRequested && Total > 1)
            {
                if (Image != null) await Task.Delay(interval, token);
                token.ThrowIfCancellationRequested();
                int start = Index;
                for (int offset = 1; offset < Total; offset++)
                {
                    int target = start + offset;
                    if (target >= Total && !repeat) return;
                    await LoadAsync(target % Total, true);
                    token.ThrowIfCancellationRequested();
                    if (Index != start) break;
                }
                if (Index == start) return;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) Status = Txt.Get("Message.SlideshowStopped") + ex.Message;
        }
        finally
        {
            if (slides == source) SetSlides(null);
            source.Dispose();
        }
    }
}
