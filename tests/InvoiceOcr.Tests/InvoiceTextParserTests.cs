using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class InvoiceTextParserTests
{
    [Fact]
    public void Parse_StandardVatInvoice_ExtractsCoreFields()
    {
        const string text = """
            增值税专用发票
            发票代码：123456789012
            发票号码：87654321
            开票日期：2026年08月11日
            购买方
            名称：深圳市示例科技有限公司
            纳税人识别号：91440300ABC1234567
            合计 ¥1,000.00 ¥130.00
            价税合计（小写）¥1,130.00
            销售方
            名称：上海市测试服务有限公司
            纳税人识别号：91310000XYZ7654321
            """;
        var result = InvoiceTextParser.Parse(text, 0.92f);
        Assert.Equal("123456789012", result.InvoiceCode);
        Assert.Equal("87654321", result.InvoiceNumber);
        Assert.Equal("2026-08-11", result.InvoiceDate);
        Assert.Equal("深圳市示例科技有限公司", result.BuyerName);
        Assert.Equal("91440300ABC1234567", result.BuyerTaxId);
        Assert.Equal("上海市测试服务有限公司", result.SellerName);
        Assert.Equal("91310000XYZ7654321", result.SellerTaxId);
        Assert.Equal("1000.00", result.AmountWithoutTax);
        Assert.Equal("130.00", result.TaxAmount);
        Assert.Equal("1130.00", result.TotalAmount);
    }

    [Fact]
    public void Parse_MissingFields_ReturnsEmptyStrings()
    {
        var result = InvoiceTextParser.Parse("无法识别的内容", 0.1f);
        Assert.Equal(string.Empty, result.InvoiceCode);
        Assert.Equal(string.Empty, result.TotalAmount);
        Assert.Equal(0.1f, result.Confidence);
    }

    [Fact]
    public void Parse_SlashDate_NormalizesDate()
    {
        var result = InvoiceTextParser.Parse("发票号码: 12345678\n开票日期: 2026/8/1", 0.8f);
        Assert.Equal("2026-08-01", result.InvoiceDate);
    }
}
