using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class PdfSupportTests
{
    private static string SamplePdfPath => Path.Combine(AppContext.BaseDirectory, "Assets", "sample-invoice.pdf");

    [Fact]
    public void RenderPage_TwoPagePdf_ReturnsReadableImages()
    {
        Assert.Equal(2, PdfRenderService.GetPageCount(SamplePdfPath));
        var pages = new[]
        {
            PdfRenderService.RenderPage(SamplePdfPath, 0, CancellationToken.None),
            PdfRenderService.RenderPage(SamplePdfPath, 1, CancellationToken.None)
        };
        Assert.All(pages, page =>
        {
            Assert.True(page.Width > 0);
            Assert.True(page.Height > 0);
            Assert.Equal(page.Width * page.Height * 4, page.Pixels.Length);
        });
        var png = PdfRenderService.EncodePng(pages[0]);
        Assert.Equal(new byte[] { 137, 80, 78, 71 }, png[..4]);
    }

    [Fact]
    public void CompositeTransparencyOnWhite_TransparentPixel_BecomesWhite()
    {
        var pixel = new byte[] { 0, 0, 0, 0 };
        PdfRenderService.CompositeTransparencyOnWhite(pixel);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, pixel);
    }

    [Fact]
    public void ExtractTextLayer_TextPdf_ReturnsPositionedOfflineText()
    {
        var page = PdfTextLayerService.Extract(SamplePdfPath, 0);

        Assert.True(page.IsUsable);
        Assert.Contains("87654321", page.FullText);
        Assert.True(page.WordCount >= 10);
    }

    [Fact]
    public void Recognize_TwoPagePdf_KeepsPagesAsSeparateResults()
    {
        using var service = new OcrService();
        var firstPage = service.Recognize(SamplePdfPath, 0, CancellationToken.None);
        var secondPage = service.Recognize(SamplePdfPath, 1, CancellationToken.None);
        Assert.Contains("87654321", firstPage.RawText);
        Assert.DoesNotContain("91310000", firstPage.RawText);
        Assert.Contains("91310000", secondPage.RawText);
        Assert.Contains("PDF 页 1", firstPage.RawText);
        Assert.Contains("PDF 页 2", secondPage.RawText);
    }
}
