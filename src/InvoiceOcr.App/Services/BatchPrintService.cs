using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InvoiceOcr.App.Models;

namespace InvoiceOcr.App.Services;

public static class BatchPrintService
{
    public static bool ShowPrintDialogAndPrint(Window owner, IReadOnlyList<InvoiceRecord> records)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (records.Count == 0) return false;

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return false;

        var pageSize = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
        dialog.PrintDocument(CreatePaginator(records, pageSize), $"发票批量打印（{records.Count} 页）");
        return true;
    }

    public static DocumentPaginator CreatePaginator(IReadOnlyList<InvoiceRecord> records, Size pageSize)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (pageSize.Width <= 0 || pageSize.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "打印页面尺寸必须大于零。");
        return new InvoiceDocumentPaginator(records, pageSize);
    }

    private sealed class InvoiceDocumentPaginator(IReadOnlyList<InvoiceRecord> records, Size pageSize) : DocumentPaginator
    {
        private const double PageMargin = 24;

        public override bool IsPageCountValid => true;
        public override int PageCount => records.Count;
        public override IDocumentPaginatorSource? Source => null;
        public override Size PageSize { get; set; } = pageSize;

        public override DocumentPage GetPage(int pageNumber)
        {
            if (pageNumber < 0 || pageNumber >= records.Count) return DocumentPage.Missing;

            var contentWidth = Math.Max(1, PageSize.Width - PageMargin * 2);
            var contentHeight = Math.Max(1, PageSize.Height - PageMargin * 2);
            var bitmap = LoadPageBitmap(records[pageNumber]);
            var scale = Math.Min(contentWidth / bitmap.PixelWidth, contentHeight / bitmap.PixelHeight);
            var imageWidth = bitmap.PixelWidth * scale;
            var imageHeight = bitmap.PixelHeight * scale;
            var imageBounds = new Rect(
                (PageSize.Width - imageWidth) / 2,
                (PageSize.Height - imageHeight) / 2,
                imageWidth,
                imageHeight);

            var page = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(page, BitmapScalingMode.HighQuality);
            using (var drawing = page.RenderOpen())
            {
                drawing.DrawRectangle(Brushes.White, null, new Rect(PageSize));
                drawing.DrawImage(bitmap, imageBounds);
            }

            var contentBox = new Rect(PageMargin, PageMargin, contentWidth, contentHeight);
            return new DocumentPage(page, PageSize, contentBox, contentBox);
        }

    }

    internal static BitmapSource LoadPageBitmap(InvoiceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (DocumentFormatService.GetFormat(record.FilePath) == SupportedDocumentFormat.Pdf)
            return PdfRenderService.RenderForPrint(record.FilePath, record.PdfPageIndex ?? 0);

        return ImageLoadService.LoadBitmap(record.FilePath);
    }
}
