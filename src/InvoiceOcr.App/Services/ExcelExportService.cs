using ClosedXML.Excel;
using InvoiceOcr.App.Models;

namespace InvoiceOcr.App.Services;

public sealed class ExcelExportService
{
    private static readonly ExportColumn[] Columns =
    [
        new("序号", (_, rowNumber) => rowNumber),
        new("文件名", (record, _) => record.FileName),
        new("文件路径", (record, _) => record.FilePath),
        new("PDF页码", (record, _) => record.PdfPageNumber?.ToString() ?? string.Empty),
        new("发票类型", (record, _) => record.InvoiceType),
        new("发票代码", (record, _) => record.InvoiceCode),
        new("发票号码", (record, _) => record.InvoiceNumber),
        new("开票日期", (record, _) => record.InvoiceDate),
        new("购买方名称", (record, _) => record.BuyerName),
        new("购买方税号", (record, _) => record.BuyerTaxId),
        new("销售方名称", (record, _) => record.SellerName),
        new("销售方税号", (record, _) => record.SellerTaxId),
        new("项目名称", (record, _) => record.ItemName),
        new("规格型号", (record, _) => record.Specification),
        new("单位", (record, _) => record.Unit),
        new("数量", (record, _) => record.Quantity),
        new("单价", (record, _) => record.UnitPrice),
        new("金额", (record, _) => record.AmountWithoutTax),
        new("税率/征收率", (record, _) => record.TaxRate),
        new("税额", (record, _) => record.TaxAmount),
        new("价税合计", (record, _) => record.TotalAmount),
        new("OCR置信度", (record, _) => record.Confidence, NumberFormat: "0.0%"),
        new("备注", (record, _) => record.Remarks, Width: 60, WrapText: true),
        new("开票人", (record, _) => record.Issuer),
        new("原始识别文字", (record, _) => record.RawText, Width: 70, WrapText: true)
    ];

    public void Export(string outputPath, IReadOnlyCollection<InvoiceRecord> records)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("发票明细");
        for (var columnIndex = 0; columnIndex < Columns.Length; columnIndex++)
            sheet.Cell(1, columnIndex + 1).Value = Columns[columnIndex].Header;

        var row = 2;
        foreach (var record in records)
        {
            for (var columnIndex = 0; columnIndex < Columns.Length; columnIndex++)
            {
                var value = Columns[columnIndex].ValueSelector(record, row - 1);
                sheet.Cell(row, columnIndex + 1).Value = XLCellValue.FromObject(value);
            }
            row++;
        }

        var header = sheet.Range(1, 1, 1, Columns.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#2563EB");
        header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()!.SetAutoFilter();
        sheet.Columns(1, Columns.Length).AdjustToContents(8, 48);
        ApplyColumnStyles(sheet);
        sheet.Rows().Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

        var info = workbook.Worksheets.Add("导出说明");
        info.Cell("A1").Value = "离线发票识别助手";
        info.Cell("A1").Style.Font.Bold = true;
        info.Cell("A1").Style.Font.FontSize = 16;
        info.Cell("A3").Value = "导出时间";
        info.Cell("B3").Value = DateTime.Now;
        info.Cell("B3").Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
        info.Cell("A4").Value = "记录数";
        info.Cell("B4").Value = records.Count;
        info.Cell("A6").Value = "提示";
        info.Cell("B6").Value = "OCR 结果可能受图片清晰度、倾斜和版式影响，请在使用前人工核对。";
        info.Columns().AdjustToContents();
        workbook.SaveAs(outputPath);
    }

    private static void ApplyColumnStyles(IXLWorksheet sheet)
    {
        for (var columnIndex = 0; columnIndex < Columns.Length; columnIndex++)
        {
            var definition = Columns[columnIndex];
            var column = sheet.Column(columnIndex + 1);
            if (definition.Width is double width) column.Width = width;
            if (definition.WrapText) column.Style.Alignment.WrapText = true;
            if (definition.NumberFormat is not null) column.Style.NumberFormat.Format = definition.NumberFormat;
        }
    }

    private sealed record ExportColumn(
        string Header,
        Func<InvoiceRecord, int, object> ValueSelector,
        double? Width = null,
        bool WrapText = false,
        string? NumberFormat = null);
}
