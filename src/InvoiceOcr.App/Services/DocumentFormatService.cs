using System.IO;

namespace InvoiceOcr.App.Services;

public static class DocumentFormatService
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff"
    };

    public static bool IsSupported(string path) => GetFormat(path) != SupportedDocumentFormat.Unsupported;

    public static SupportedDocumentFormat GetFormat(string path)
    {
        var extension = Path.GetExtension(path);
        if (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return SupportedDocumentFormat.Pdf;
        return ImageExtensions.Contains(extension) ? SupportedDocumentFormat.Image : SupportedDocumentFormat.Unsupported;
    }
}

public enum SupportedDocumentFormat
{
    Unsupported,
    Image,
    Pdf
}
