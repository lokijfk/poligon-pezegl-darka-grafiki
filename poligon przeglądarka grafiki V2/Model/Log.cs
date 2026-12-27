using System.IO;
using System;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Poziom szczegółowości wpisu w dzienniku.</summary>
internal enum LogLevel
{
    /// <summary>Szczegółowy ślad wykonania.</summary>
    Trace,
    /// <summary>Informacja diagnostyczna.</summary>
    Debug,
    /// <summary>Zwykłe zdarzenie aplikacji.</summary>
    Info,
    /// <summary>Sytuacja wymagająca uwagi.</summary>
    Warning,
    /// <summary>Błąd operacji.</summary>
    Error,
    /// <summary>Błąd krytyczny.</summary>
    Critical,
    /// <summary>Brak przypisanego poziomu.</summary>
    None
}

/// <summary>Zapisuje komunikaty w dziennych plikach tekstowych.</summary>
internal class Log
{
    // do uzupełnienia całość
    /// <summary>Poziom komunikatów dziennika.</summary>
    public static object? LogLevel { get; private set; }

    /// <summary>Dopisuje komunikat z datą i godziną do dziennika we wskazanym katalogu.</summary>
    static public void Write(string message, string path)
    {
        string logFilePath = string.IsNullOrEmpty(path) ? "log - " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt" : path+ "\\log - " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
        string logMessage = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {message}";
        if (!string.IsNullOrEmpty(path) && !Directory.Exists(path))
            Directory.CreateDirectory(path);
        File.AppendAllText(logFilePath, logMessage + Environment.NewLine);
    }

    /// <summary>Dodaje poziom komunikatu i zapisuje wpis we wskazanej lokalizacji.</summary>
    internal static void Write(LogLevel info, string v, string path = "")
    {
        // zapisz poziom w komunikacie i przekaż dalej
        Write($"[{info}]:  {v}", path);
    }

    /// <summary>Zapisuje komunikat z poziomem w domyślnym dzienniku.</summary>
    static public void Write(LogLevel logLevel, string message)
    {
        // Implement logging with log level if needed        
        Write($"[{logLevel}]:  {message}");
    }

    /// <summary>Dopisuje komunikat w katalogu dzienników użytkownika.</summary>
    static public void Write(string message)
    {
        // Implement logging with log level if needed
        Write(message, BrokerFile.GetUserAppDataPath + "\\Log");
    }
}
