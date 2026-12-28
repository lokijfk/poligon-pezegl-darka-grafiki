using System.IO;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Rozróżnia własne wycięcie zdjęć od danych skopiowanych w innej aplikacji.</summary>
internal sealed class ImageClipboard
{
    /// <summary>Prywatna nazwa formatu schowka dla identyfikatora wycięcia.</summary>
    private const string CutFormat = "Poligon.ImageCut";
    /// <summary>Identyfikator ostatniej operacji wycięcia, zerowany przy kopiowaniu.</summary>
    private byte[]? cutId;
    /// <summary>Kopia ścieżek służąca do sprawdzenia, czy schowek nadal zawiera te same pliki.</summary>
    private string[] cutPaths = [];

    /// <summary>Tworzy dane schowka i oznacza wycięcie identyfikatorem operacji.</summary>
    internal DataObject Prepare(string[] paths, bool cut)
    {
        var data = new DataObject();
        data.SetFileDropList([.. paths]);
        cutId = cut ? Guid.NewGuid().ToByteArray() : null;
        cutPaths = cut ? paths.ToArray() : [];
        if (cutId != null) data.SetData(CutFormat, new MemoryStream(cutId, writable: false));
        return data;
    }

    /// <summary>Filtruje ścieżki obrazów. Zezwala na przeniesienie tylko przy zgodności identyfikatora i całej listy.</summary>
    /// <param name="data">Dane pobrane ze schowka systemowego.</param>
    /// <param name="extensions">Rozszerzenia z kropką, porównywane bez rozróżniania wielkości liter.</param>
    /// <returns>Obsługiwane ścieżki oraz informacja, czy można przenieść pliki zamiast je kopiować.</returns>
    internal (string[] Paths, bool Move) Read(IDataObject? data, string[] extensions)
    {
        if (data?.GetData(DataFormats.FileDrop) is not string[] paths) return ([], false);
        bool move = cutId != null && paths.SequenceEqual(cutPaths, StringComparer.OrdinalIgnoreCase)
            && data.GetData(CutFormat) is MemoryStream id && id.Length == cutId.Length && id.ToArray().SequenceEqual(cutId);
        return (paths.Where(path => Directory.Exists(path) || extensions.Contains(Path.GetExtension(path),
            StringComparer.OrdinalIgnoreCase)).ToArray(), move);
    }
}
