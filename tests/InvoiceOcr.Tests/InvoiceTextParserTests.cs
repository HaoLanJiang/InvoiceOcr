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

    [Fact]
    public void Parse_ElectronicOrdinaryInvoice_ExtractsVisibleDetailFields()
    {
        const string text = """
            电子发票（普通发票）
            发票号码：26322000005800386586
            开票日期：2026年07月16日
            项目名称：*化学药品制剂*测试药品
            规格型号：5ml:30mg
            单位：瓶
            数量：1
            单价：-1175.15
            合计 ¥-1175.15 ¥-35.25
            税率/征收率：3%
            价税合计（小写）¥-1210.40
            备注：原蓝字发票号码 1234567890
            开票人：高莹
            """;

        var result = InvoiceTextParser.Parse(text, 0.9f);

        Assert.Equal("电子发票（普通发票）", result.InvoiceType);
        Assert.Equal("26322000005800386586", result.InvoiceNumber);
        Assert.Equal("2026-07-16", result.InvoiceDate);
        Assert.Equal("*化学药品制剂*测试药品", result.ItemName);
        Assert.Equal("5ml:30mg", result.Specification);
        Assert.Equal("瓶", result.Unit);
        Assert.Equal("1", result.Quantity);
        Assert.Equal("-1175.15", result.UnitPrice);
        Assert.Equal("-1175.15", result.AmountWithoutTax);
        Assert.Equal("3%", result.TaxRate);
        Assert.Equal("-35.25", result.TaxAmount);
        Assert.Equal("-1210.40", result.TotalAmount);
        Assert.Equal("原蓝字发票号码 1234567890", result.Remarks);
        Assert.Equal("高莹", result.Issuer);
    }

    [Fact]
    public void Parse_SideBySideParties_KeepsBuyerAndSellerSeparate()
    {
        const string text = """
            购买方信息 名称：南京医药（淮安）天颐有限公司    销售方信息 名称：江苏测试医药有限公司
            统一社会信用代码/纳税人识别号：91320800139432190H    统一社会信用代码/纳税人识别号：913201927621075686
            """;

        var result = InvoiceTextParser.Parse(text, 0.9f);

        Assert.Equal("南京医药（淮安）天颐有限公司", result.BuyerName);
        Assert.Equal("91320800139432190H", result.BuyerTaxId);
        Assert.Equal("江苏测试医药有限公司", result.SellerName);
        Assert.Equal("913201927621075686", result.SellerTaxId);
    }

    [Fact]
    public void Parse_TableHeaderWithValuesOnNextLine_ExtractsLineItemByColumns()
    {
        var header = BuildFixedWidthLine(
            (0, "项目名称"), (24, "规格型号"), (40, "单位"), (48, "数量"),
            (56, "单价"), (68, "金额"), (82, "税率/征收率"), (100, "税额"));
        var values = BuildFixedWidthLine(
            (0, "*化学药品制剂*测试药品"), (24, "5ml:30mg"), (40, "瓶"), (48, "1"),
            (56, "1175.15"), (68, "1175.15"), (82, "3%"), (100, "35.25"));

        var result = InvoiceTextParser.Parse($"{header}\n{values}\n合计 ¥1175.15 ¥35.25", 0.9f);

        Assert.Equal("*化学药品制剂*测试药品", result.ItemName);
        Assert.Equal("5ml:30mg", result.Specification);
        Assert.Equal("瓶", result.Unit);
        Assert.Equal("1", result.Quantity);
        Assert.Equal("1175.15", result.UnitPrice);
        Assert.Equal("3%", result.TaxRate);
    }

    private static string BuildFixedWidthLine(params (int Start, string Value)[] fields)
    {
        var buffer = Enumerable.Repeat(' ', 112).ToArray();
        foreach (var (start, value) in fields) value.CopyTo(0, buffer, start, value.Length);
        return new string(buffer);
    }
}
