using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using poligon_pezeglądarka_grafiki.Model;

namespace poligon_pezeglądarka_grafiki.ViewModel;

public sealed partial class GalleryViewModel
{
    private bool iconsOnly;
    private readonly Dictionary<string, ImageSource> formatImages = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Współdzieli jedną ikonę na każdy format, bez dostępu do zawartości zdjęcia.</summary>
    private ImageSource FormatImage(string extension)
    {
        if (formatImages.TryGetValue(extension, out var result)) return result;
        try
        {
            using var input = new MemoryStream(FormatIcons.Create(extension.ToLowerInvariant()));
            var frames = new IconBitmapDecoder(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
            var frame = frames.MinBy(f => Math.Abs(f.PixelWidth - 48))!;
            frame.Freeze();
            return formatImages[extension] = frame;
        }
        catch (Exception) { return formatImages[extension] = placeholder.Value; }
    }

    /// <summary>Sortuje cały wynik przed podziałem na strony. Dodatkowe odczyty tylko na żądanie.</summary>
    private Task<FileInfo[]> SortDetailsAsync(FileInfo[] files, GalleryRequest request, CancellationToken token)
    {
        if (request.Sort is not ("Rating" or "Taken" or "Dimensions")) return Task.FromResult(files);
        var library = Library;
        var ratings = request.Sort == "Rating" ? files.Select(f => library?.RatingFor(f.FullName) ?? 0).ToArray() : null;
        return Task.Run(() =>
        {
            var keyed = files.Select((file, i) =>
            {
                token.ThrowIfCancellationRequested();
                long key = request.Sort switch
                {
                    "Rating" => ratings![i],
                    "Dimensions" => Photo.ReadSize(file.FullName).Pixels,
                    _ => Photo.ReadDate(file.FullName)?.Ticks ?? 0
                };
                return (file, key);
            });
            var ordered = request.Direction == "Malejąco" ? keyed.OrderByDescending(x => x.key) : keyed.OrderBy(x => x.key);
            return ordered.Select(x => x.file).ToArray();
        }, token);
    }
}
