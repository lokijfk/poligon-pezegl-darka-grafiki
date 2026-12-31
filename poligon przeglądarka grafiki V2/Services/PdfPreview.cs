using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace poligon_pezeglądarka_grafiki.Services;

/// <summary>Renderuje pojedyncze strony PDFium bez wczytywania całego dokumentu do tablicy bajtów.</summary>
internal sealed class PdfPreview : IDisposable
{
    // PDFium wymaga serializacji wywołań także między różnymi oknami.
    private static readonly object Sync = new();
    private readonly MemoryMappedFile mapping;
    private readonly MemoryMappedViewAccessor view;
    private nint document;
    internal int Count { get; }

    internal PdfPreview(FileStream file)
    {
        if (file.Length == 0) throw new InvalidDataException();
        mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read,
            HandleInheritability.None, true);
        try
        {
            view = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            lock (Sync)
            {
                document = Native.FPDF_LoadMemDocument64(view.SafeMemoryMappedViewHandle.DangerousGetHandle(),
                    checked((nuint)file.Length), 0);
                if (document == 0) throw new InvalidDataException();
                Count = Native.FPDF_GetPageCount(document);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Kopiuje gotowy obraz do WPF przed zwolnieniem strony i bufora biblioteki.</summary>
    internal BitmapSource Render(int index, CancellationToken token)
    {
        lock (Sync)
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(document == 0, this);
            var page = Native.FPDF_LoadPage(document, index);
            if (page == 0) throw new InvalidDataException();
            try
            {
                double w = Native.FPDF_GetPageWidthF(page), h = Native.FPDF_GetPageHeightF(page);
                if (!(w > 0 && h > 0 && double.IsFinite(w + h))) throw new InvalidDataException();
                double scale = 3200 / Math.Max(w, h);
                int width = Math.Max(1, (int)Math.Round(w * scale));
                int height = Math.Max(1, (int)Math.Round(h * scale));
                var bitmap = Native.FPDFBitmap_Create(width, height, 0);
                if (bitmap == 0) throw new InvalidDataException();
                try
                {
                    if (Native.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xffffffff) == 0)
                        throw new InvalidDataException();
                    Native.FPDF_RenderPageBitmap(bitmap, page, 0, 0, width, height, 0, 1);
                    token.ThrowIfCancellationRequested();
                    int stride = Native.FPDFBitmap_GetStride(bitmap);
                    var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null,
                        Native.FPDFBitmap_GetBuffer(bitmap), checked(stride * height), stride);
                    result.Freeze();
                    return result;
                }
                finally { Native.FPDFBitmap_Destroy(bitmap); }
            }
            finally { Native.FPDF_ClosePage(page); }
        }
    }

    public void Dispose()
    {
        lock (Sync)
        {
            if (document != 0) Native.FPDF_CloseDocument(document);
            document = 0;
            view?.Dispose();
            mapping.Dispose();
        }
    }

    private static class Native
    {
        private const string Dll = "pdfium.dll";
        static Native()
        {
            NativeLibrary.SetDllImportResolver(typeof(PdfPreview).Assembly, (name, _, _) =>
                name == Dll ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, Dll)) : 0);
            FPDF_InitLibrary();
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { lock (Sync) FPDF_DestroyLibrary(); };
        }

        [DllImport(Dll)] private static extern void FPDF_InitLibrary();
        [DllImport(Dll)] private static extern void FPDF_DestroyLibrary();
        [DllImport(Dll)] internal static extern nint FPDF_LoadMemDocument64(nint data, nuint length, nint password);
        [DllImport(Dll)] internal static extern int FPDF_GetPageCount(nint document);
        [DllImport(Dll)] internal static extern void FPDF_CloseDocument(nint document);
        [DllImport(Dll)] internal static extern nint FPDF_LoadPage(nint document, int index);
        [DllImport(Dll)] internal static extern float FPDF_GetPageWidthF(nint page);
        [DllImport(Dll)] internal static extern float FPDF_GetPageHeightF(nint page);
        [DllImport(Dll)] internal static extern void FPDF_ClosePage(nint page);
        [DllImport(Dll)] internal static extern nint FPDFBitmap_Create(int width, int height, int alpha);
        [DllImport(Dll)] internal static extern int FPDFBitmap_FillRect(nint bitmap, int x, int y, int w, int h, uint color);
        [DllImport(Dll)] internal static extern void FPDF_RenderPageBitmap(nint bitmap, nint page, int x, int y, int w, int h, int rotation, int flags);
        [DllImport(Dll)] internal static extern int FPDFBitmap_GetStride(nint bitmap);
        [DllImport(Dll)] internal static extern nint FPDFBitmap_GetBuffer(nint bitmap);
        [DllImport(Dll)] internal static extern void FPDFBitmap_Destroy(nint bitmap);
    }
}
