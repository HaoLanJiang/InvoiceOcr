using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Docnet.Core;
using Docnet.Core.Models;

namespace InvoiceOcr.App.Services;

public static class PdfRenderService
{
    private static readonly PageDimensions OcrDimensions = new(2000, 2828);
    private static readonly PageDimensions PreviewDimensions = new(1400, 1980);

    public static int GetPageCount(string pdfPath)
    {
        using var document = DocLib.Instance.GetDocReader(pdfPath, PreviewDimensions);
        return document.GetPageCount();
    }

    public static PdfPageImage RenderPage(string pdfPath, int pageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var document = DocLib.Instance.GetDocReader(pdfPath, OcrDimensions);
        ValidatePageIndex(document, pageIndex);
        return RenderPage(document, pageIndex);
    }

    public static BitmapSource RenderPreview(string pdfPath, int pageIndex)
    {
        using var document = DocLib.Instance.GetDocReader(pdfPath, PreviewDimensions);
        ValidatePageIndex(document, pageIndex);
        var page = RenderPage(document, pageIndex);
        var bitmap = CreateBitmapSource(page, 96);
        bitmap.Freeze();
        return bitmap;
    }

    public static BitmapSource RenderForPrint(string pdfPath, int pageIndex)
    {
        using var document = DocLib.Instance.GetDocReader(pdfPath, OcrDimensions);
        ValidatePageIndex(document, pageIndex);
        var page = RenderPage(document, pageIndex);
        var bitmap = CreateBitmapSource(page, 300);
        bitmap.Freeze();
        return bitmap;
    }

    public static byte[] EncodePng(PdfPageImage page)
    {
        var bitmap = CreateBitmapSource(page, 300);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static PdfPageImage RenderPage(Docnet.Core.Readers.IDocReader document, int pageIndex)
    {
        using var page = document.GetPageReader(pageIndex);
        var pixels = page.GetImage();
        CompositeTransparencyOnWhite(pixels);
        return new PdfPageImage(pixels, page.GetPageWidth(), page.GetPageHeight());
    }

    private static BitmapSource CreateBitmapSource(PdfPageImage page, double dpi) =>
        BitmapSource.Create(page.Width, page.Height, dpi, dpi, PixelFormats.Bgra32, null, page.Pixels, page.Width * 4);

    private static void ValidatePageIndex(Docnet.Core.Readers.IDocReader document, int pageIndex)
    {
        if (document.GetPageCount() == 0) throw new InvalidDataException("PDF 中没有可读取的页面。");
        if (pageIndex < 0 || pageIndex >= document.GetPageCount())
            throw new ArgumentOutOfRangeException(nameof(pageIndex), $"PDF 页码超出范围，共 {document.GetPageCount()} 页。");
    }

    internal static void CompositeTransparencyOnWhite(byte[] bgraPixels)
    {
        for (var offset = 0; offset + 3 < bgraPixels.Length; offset += 4)
        {
            var alpha = bgraPixels[offset + 3];
            if (alpha == byte.MaxValue) continue;
            var inverseAlpha = byte.MaxValue - alpha;
            bgraPixels[offset] = BlendWithWhite(bgraPixels[offset], alpha, inverseAlpha);
            bgraPixels[offset + 1] = BlendWithWhite(bgraPixels[offset + 1], alpha, inverseAlpha);
            bgraPixels[offset + 2] = BlendWithWhite(bgraPixels[offset + 2], alpha, inverseAlpha);
            bgraPixels[offset + 3] = byte.MaxValue;
        }
    }

    private static byte BlendWithWhite(byte color, int alpha, int inverseAlpha) =>
        (byte)((color * alpha + byte.MaxValue * inverseAlpha) / byte.MaxValue);
}

public sealed record PdfPageImage(byte[] Pixels, int Width, int Height);
