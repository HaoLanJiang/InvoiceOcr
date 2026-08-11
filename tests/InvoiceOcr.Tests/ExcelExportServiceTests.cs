using ClosedXML.Excel;
using InvoiceOcr.App.Models;
using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class ExcelExportServiceTests
{
    [Fact]
    public void Export_ElectronicInvoice_WritesNewDetailColumns()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), $"invoice-ocr-{Guid.NewGuid():N}.xlsx");
        try
        {
            var record = new InvoiceRecord("invoice.png")
            {
                InvoiceType = "电子发票（普通发票）",
                InvoiceNumber = "26322000005800386586",
                ItemName = "*化学药品制剂*测试药品",
                Specification = "5ml:30mg",
                Unit = "瓶",
                Quantity = "1",
                UnitPrice = "-1175.15",
                AmountWithoutTax = "-1175.15",
                TaxRate = "3%",
                TaxAmount = "-35.25",
                TotalAmount = "-1210.40",
                Remarks = "原蓝字发票号码 1234567890",
                Issuer = "高莹"
            };

            new ExcelExportService().Export(outputPath, [record]);

            using var workbook = new XLWorkbook(outputPath);
            var sheet = workbook.Worksheet("发票明细");
            Assert.Equal("发票类型", sheet.Cell("E1").GetString());
            Assert.Equal("项目名称", sheet.Cell("M1").GetString());
            Assert.Equal("税率/征收率", sheet.Cell("S1").GetString());
            Assert.Equal("开票人", sheet.Cell("X1").GetString());
            Assert.Equal("电子发票（普通发票）", sheet.Cell("E2").GetString());
            Assert.Equal("*化学药品制剂*测试药品", sheet.Cell("M2").GetString());
            Assert.Equal("高莹", sheet.Cell("X2").GetString());
        }
        finally
        {
            if (File.Exists(outputPath)) File.Delete(outputPath);
        }
    }
}
