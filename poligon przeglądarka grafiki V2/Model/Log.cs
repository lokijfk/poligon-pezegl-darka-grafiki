using System.IO;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Poziomy błędów zapisywanych w dzienniku aplikacji.</summary>
internal enum LogLevel { Warning, Error, Critical }

/// <summary>Przechowuje dzienniki w profilu użytkownika poza katalogiem instalacji.</summary>
internal static class Log
{
    private static readonly object Gate = new();

    internal static void Write(LogLevel level, string message) => TryWrite(level, message);

    /// <summary>Zwraca ścieżkę dziennika. Awaria zapisu nie może maskować przyczyny błędu aplikacji.</summary>
    internal static string? TryWrite(LogLevel level, string message, string? folder = null)
    {
        try
        {
            folder ??= Path.Combine(Path.GetDirectoryName(PhotoLibrary.DefaultPath)!, "Log");
            var now = DateTime.Now;
            var file = Path.Combine(folder, $"poligon-{now:yyyy-MM-dd}.log");
            lock (Gate)
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(file, $"{now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}");
            }
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or System.Security.SecurityException) { return null; }
    }
}
