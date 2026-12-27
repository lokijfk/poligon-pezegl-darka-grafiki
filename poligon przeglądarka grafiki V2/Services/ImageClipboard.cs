using System.IO;
using System.Windows;

namespace poligon_pezeglądarka_grafiki.Services;

internal sealed class ImageClipboard
{
    private const string CutFormat = "Poligon.ImageCut";
    private byte[]? cutId;
    private string[] cutPaths = [];

    internal DataObject Prepare(string[] paths, bool cut)
    {
        var data = new DataObject();
        data.SetFileDropList([.. paths]);
        cutId = cut ? Guid.NewGuid().ToByteArray() : null;
        cutPaths = cut ? paths.ToArray() : [];
        if (cutId != null) data.SetData(CutFormat, new MemoryStream(cutId, writable: false));
        return data;
    }

    internal (string[] Paths, bool Move) Read(IDataObject? data, string[] extensions)
    {
        if (data?.GetData(DataFormats.FileDrop) is not string[] paths) return ([], false);
        bool move = cutId != null && paths.SequenceEqual(cutPaths, StringComparer.OrdinalIgnoreCase)
            && data.GetData(CutFormat) is MemoryStream id && id.Length == cutId.Length && id.ToArray().SequenceEqual(cutId);
        return (paths.Where(path => extensions.Contains(Path.GetExtension(path),
            StringComparer.OrdinalIgnoreCase)).ToArray(), move);
    }
}
