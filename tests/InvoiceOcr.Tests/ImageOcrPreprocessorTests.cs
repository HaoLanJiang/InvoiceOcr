using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class ImageOcrPreprocessorTests
{
    [Fact]
    public void ToPixelRegion_ConvertsRelativeRegionAndClampsToImage()
    {
        var crop = ImageOcrPreprocessor.ToPixelRegion(
            1000,
            500,
            new RelativeImageRegion(0.90, 0.80, 0.30, 0.40));

        Assert.Equal(900, crop.X);
        Assert.Equal(400, crop.Y);
        Assert.Equal(100, crop.Width);
        Assert.Equal(100, crop.Height);
    }

    [Fact]
    public void AppendEnhancedRemarks_ProducesParserReadableRemarksWithoutMarker()
    {
        var text = OcrService.AppendEnhancedRemarks(
            "电子发票（普通发票）\n开票人：高莹",
            "批号：25010611 生产厂家：扬子江药业集团有限公司");

        var result = InvoiceTextParser.Parse(text, 0.9f);

        Assert.Equal("批号:25010611 生产厂家:扬子江药业集团有限公司", result.Remarks);
        Assert.DoesNotContain("二次识别", result.Remarks);
    }
}
