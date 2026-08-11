using ClosedXML.Excel;
using InvoiceOcr.App.Models;

namespace InvoiceOcr.App.Services;

public sealed class ExcelExportService
{
    private static readonly string[] Headers =
    [
        "序号", "文件名", "文件路径", "PDF页码", "发票代码", "发票号码", "开票日期", "购买方名称", "购买方税号",
        "销售方名称", "销售方税号", "未税金额", "税额", "价税合计", "OCR置信度", "原始识别文字"
    ];

    public void Export(string outputPath, IReadOnlyCollection<InvoiceRecord> records)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("发票明细");
        for (var column = 0; column < Headers.Length; column++) sheet.Cell(1, column + 1).Value = Headers[column];
        var row = 2;
        foreach (var record in records)
        {
            var values = new object[]
            {
                row - 1, record.FileName, record.FilePath, record.PdfPageNumber?.ToString() ?? string.Empty, record.InvoiceCode, record.InvoiceNumber,
                record.InvoiceDate, record.BuyerName, record.BuyerTaxId, record.SellerName, record.SellerTaxId,
                record.AmountWithoutTax, record.TaxAmount, record.TotalAmount, record.Confidence, record.RawText
            };
            for (var column = 0; column < values.Length; column++) sheet.Cell(row, column + 1).Value = XLCellValue.FromObject(values[column]);
            row++;
        }
        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#2563EB");
        header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()!.SetAutoFilter();
        sheet.Columns(1, 15).AdjustToContents(8, 48);
        sheet.Column(16).Width = 70;
        sheet.Column(16).Style.Alignment.WrapText = true;
        sheet.Column(15).Style.NumberFormat.Format = "0.0%";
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
}
