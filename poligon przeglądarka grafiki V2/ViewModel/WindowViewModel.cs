using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.Model;
using System.Windows;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.ViewModel;

/// <summary>Zarządza położeniem okna, jego stanem i motywem kolorystycznym.</summary>
public sealed partial class WindowViewModel : ObservableObject
{
    /// <summary>Ustawienia okna przechowywane w pliku INI.</summary>
    private readonly BrokerIni settings;

    /// <summary>Odtwarza motyw i stan okna, pomijając start w trybie zminimalizowanym.</summary>
    internal WindowViewModel(BrokerIni settings)
    {
        this.settings = settings;
        if (State == WindowState.Minimized) State = WindowState.Normal;
        darkMode = settings.SwitchToggleButton;
        ApplyTheme(darkMode);
        RefreshButtons();
    }

    /// <summary>Określa, czy aktywny jest ciemny motyw.</summary>
    [ObservableProperty] private bool darkMode;
    /// <summary>Widoczność przycisku przywracania rozmiaru.</summary>
    [ObservableProperty] private bool restoreButton;
    /// <summary>Widoczność przycisku maksymalizacji.</summary>
    [ObservableProperty] private bool maximizeButton;

    /// <summary>Zapisuje wybór użytkownika i zmienia paletę aplikacji.</summary>
    partial void OnDarkModeChanged(bool value)
    {
        settings.SwitchToggleButton = value;
        ApplyTheme(value);
    }

    /// <summary>Ustawia kolory i jasność motywu Material Design.</summary>
    internal static void ApplyTheme(bool dark)
    {
        var palette = new PaletteHelper();
        var theme = palette.GetTheme();
        theme.SetBaseTheme(dark ? BaseTheme.Dark : BaseTheme.Light);
        theme.SetPrimaryColor(dark ? Colors.Blue : Color.FromRgb(89, 55, 124));
        theme.SetSecondaryColor(dark ? Colors.Violet : Color.FromRgb(142, 80, 31));
        if (!dark)
        {
            theme.Background = Color.FromRgb(246, 239, 222);
            theme.Foreground = Color.FromRgb(50, 42, 35);
            theme.Cards.Background = Color.FromRgb(255, 249, 235);
            theme.StatusBars.Background = theme.ToolBars.Background = Color.FromRgb(230, 218, 196);
            theme.GridSplitters.Background = theme.Separators.Background = Color.FromRgb(181, 164, 139);
        }
        palette.SetTheme(theme);
    }

    /// <summary>Minimalizuje okno główne.</summary>
    [RelayCommand]
    private void Minimize()
    {
        State = WindowState.Minimized;
    }
    /// <summary>Przełącza maksymalizację, zachowując poprzedni rozmiar i położenie.</summary>
    [RelayCommand]
    private void ToggleMaximize()
    {
        if (State == WindowState.Normal)
        {
            LastWidth = Width;
            LastHeight = Height;
            LastTop = Top;
            LastLeft = Left;
            State = WindowState.Maximized;
        }
        else
        {
            State = WindowState.Normal;
            Width = LastWidth;
            Height = LastHeight;
            Top = LastTop;
            Left = LastLeft;
        }
    }
    /// <summary>Dopasowuje przyciski paska tytułowego do bieżącego stanu okna.</summary>
    [RelayCommand]
    private void RefreshButtons()
    {
        if (State == WindowState.Normal)
        {
            RestoreButton = false;
            MaximizeButton = true;
        }
        else if (State == WindowState.Maximized)
        {
            RestoreButton = true;
            MaximizeButton = false;
        }

    }

    /// <summary>Szerokość przed maksymalizacją.</summary>
    private double LastWidth
    {
        get => settings.LastWidth;
        set => SetProperty(settings.LastWidth, value, settings, static (u, n) => u.LastWidth = n);
    }
    /// <summary>Wysokość przed maksymalizacją.</summary>
    private double LastHeight
    {
        get => settings.LastHeihgt;
        set => SetProperty(settings.LastHeihgt, value, settings, static (u, n) => u.LastHeihgt = n);
    }
    /// <summary>Położenie górnej krawędzi przed maksymalizacją.</summary>
    private double LastTop
    {
        get => settings.LastTop;
        set => SetProperty(settings.LastTop, value, settings, static (u, n) => u.LastTop = n);
    }
    /// <summary>Położenie lewej krawędzi przed maksymalizacją.</summary>
    private double LastLeft
    {
        get => settings.LastLeft;
        set => SetProperty(settings.LastLeft, value, settings, static (u, n) => u.LastLeft = n);
    }
    /// <summary>Stan okna synchronizowany z powiązaniem WPF.</summary>
    public WindowState State
    {
        get => settings.CurMainWindowState;
        set => SetProperty(settings.CurMainWindowState, value, settings, static (u, n) => u.CurMainWindowState = n);
    }

    /// <summary>Szerokość okna w jednostkach WPF.</summary>
    public double Width
    {
        get => settings.WindowWidth;
        set => SetProperty(settings.WindowWidth, value, settings, static (u, n) => u.WindowWidth = n);
    }
    /// <summary>Wysokość okna w jednostkach WPF.</summary>
    public double Height
    {
        get => settings.WindowHeight;
        set => SetProperty(settings.WindowHeight, value, settings, static (u, n) => u.WindowHeight = n);
    }
    /// <summary>Położenie górnej krawędzi okna.</summary>
    public double Top
    {
        get => settings.WindowTop;
        set => SetProperty(settings.WindowTop, value, settings, static (u, n) => u.WindowTop = n);
    }
    /// <summary>Położenie lewej krawędzi okna.</summary>
    public double Left
    {
        get => settings.WindowLeft;
        set => SetProperty(settings.WindowLeft, value, settings, static (u, n) => u.WindowLeft = n);
    }
}
