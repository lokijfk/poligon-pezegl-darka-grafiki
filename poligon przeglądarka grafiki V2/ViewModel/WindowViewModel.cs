using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using poligon_pezeglądarka_grafiki.Model;
using System.Windows;
using System.Windows.Media;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class WindowViewModel : ObservableObject
{
    private readonly BrokerIni settings;

    internal WindowViewModel(BrokerIni settings)
    {
        this.settings = settings;
        if (State == WindowState.Minimized) State = WindowState.Normal;
        darkMode = settings.SwitchToggleButton;
        ApplyTheme();
        RefreshButtons();
    }

    [ObservableProperty] private bool darkMode;
    [ObservableProperty] private bool restoreButton;
    [ObservableProperty] private bool maximizeButton;

    partial void OnDarkModeChanged(bool value)
    {
        settings.SwitchToggleButton = value;
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        var palette = new PaletteHelper();
        var theme = palette.GetTheme();
        theme.SetPrimaryColor(DarkMode ? Colors.Blue : Colors.Red);
        theme.SetSecondaryColor(DarkMode ? Colors.Violet : Colors.Yellow);
        theme.SetBaseTheme(DarkMode ? BaseTheme.Dark : BaseTheme.Light);
        palette.SetTheme(theme);
    }

    [RelayCommand]
    private void Minimize()
    {
        State = WindowState.Minimized;
    }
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

    private double LastWidth
    {
        get => settings.LastWidth;
        set => SetProperty(settings.LastWidth, value, settings, static (u, n) => u.LastWidth = n);
    }
    private double LastHeight
    {
        get => settings.LastHeihgt;
        set => SetProperty(settings.LastHeihgt, value, settings, static (u, n) => u.LastHeihgt = n);
    }
    private double LastTop
    {
        get => settings.LastTop;
        set => SetProperty(settings.LastTop, value, settings, static (u, n) => u.LastTop = n);
    }
    private double LastLeft
    {
        get => settings.LastLeft;
        set => SetProperty(settings.LastLeft, value, settings, static (u, n) => u.LastLeft = n);
    }
    public WindowState State
    {
        get => settings.CurMainWindowState;
        set => SetProperty(settings.CurMainWindowState, value, settings, static (u, n) => u.CurMainWindowState = n);
    }

    public double Width
    {
        get => settings.WindowWidth;
        set => SetProperty(settings.WindowWidth, value, settings, static (u, n) => u.WindowWidth = n);
    }
    public double Height
    {
        get => settings.WindowHeight;
        set => SetProperty(settings.WindowHeight, value, settings, static (u, n) => u.WindowHeight = n);
    }
    public double Top
    {
        get => settings.WindowTop;
        set => SetProperty(settings.WindowTop, value, settings, static (u, n) => u.WindowTop = n);
    }
    public double Left
    {
        get => settings.WindowLeft;
        set => SetProperty(settings.WindowLeft, value, settings, static (u, n) => u.WindowLeft = n);
    }
}
