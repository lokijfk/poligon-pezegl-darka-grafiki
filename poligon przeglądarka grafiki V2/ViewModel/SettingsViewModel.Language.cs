using CommunityToolkit.Mvvm.Input;
using poligon_pezeglądarka_grafiki.Services;
using System.IO;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class SettingsViewModel
{
    internal event Action? LanguageChanged;
    public LanguagePack[] Languages => Txt.Current.Languages;

    /// <summary>Zapisuje kod, a nie zależną od tłumacza nazwę lub pozycję na liście.</summary>
    public LanguagePack SelectedLanguage
    {
        get => Txt.Current.Selected;
        set
        {
            if (value == null || value == SelectedLanguage) return;
            settings.LanguageCode = value.Code;
            Txt.Current.Select(value.Code);
            NotifyLanguage();
        }
    }

    public string LanguageInfo => Txt.Get("UI.Info", SelectedLanguage.Author, Txt.Current.Coverage)
        + (Txt.Current.Issues.Count == 0 ? "" : Environment.NewLine + Txt.Get("UI.Invalid", Txt.Current.Issues.Count));

    /// <summary>Lista do skopiowania dla autora tłumaczenia, bez zapisu w jego plikach.</summary>
    public string TranslationReport => string.Join(Environment.NewLine, Txt.Current.Issues.Concat(Txt.Current.Missing));

    private void NotifyLanguage()
    {
        OnPropertyChanged(nameof(SelectedLanguage));
        OnPropertyChanged(nameof(LanguageInfo));
        OnPropertyChanged(nameof(TranslationReport));
        SettingsHint = release == null ? Txt.Get("UI.Settings") : Txt.Get("Message.SettingsVersion0Available", release.Version);
        FilterStatus = "";
        RefreshCommands();
        LanguageChanged?.Invoke();
    }

    /// <summary>Odczytuje także zmiany wprowadzone w edytorze tekstu podczas pracy programu.</summary>
    [RelayCommand]
    private void ReloadLanguages()
    {
        try
        {
            Txt.Current.Reload(Txt.OfficialFolder, Txt.UserFolder, SelectedLanguage.Code);
            OnPropertyChanged(nameof(Languages));
            NotifyLanguage();
        }
        catch (InvalidDataException ex) { dialogs.Show(new(Txt.Get("UI.Language"), ex.Message, error: true)); }
    }

    [RelayCommand]
    private void OpenLanguages()
    {
        try
        {
            Directory.CreateDirectory(Txt.UserFolder);
            string template = Path.Combine(Txt.UserFolder, "Template.txt");
            if (!File.Exists(template)) File.Copy(Path.Combine(Txt.OfficialFolder, "Template.txt"), template);
            OpenExplorer(Txt.UserFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            dialogs.Show(new(Txt.Get("Message.CouldNotOpenFolder"), ex.Message, error: true));
        }
    }
}
