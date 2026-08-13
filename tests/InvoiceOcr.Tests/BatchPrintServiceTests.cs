using System.Windows;
using System.Windows.Documents;
using System.Windows.Xps.Packaging;
using InvoiceOcr.App.Models;
using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class BatchPrintServiceTests
{
    private static string SamplePdfPath => Path.Combine(AppContext.BaseDirectory, "Assets", "sample-invoice.pdf");

    [Fact]
    public void CreatePaginator_MultiPagePdfRecords_CreatesOnePrintablePagePerRecord()
    {
        RunInSta(() =>
        {
            var records = new[]
            {
                new InvoiceRecord(SamplePdfPath, 0),
                new InvoiceRecord(SamplePdfPath, 1)
            };

            var paginator = BatchPrintService.CreatePaginator(records, new Size(793, 1122));

            Assert.True(paginator.IsPageCountValid);
            Assert.Equal(2, paginator.PageCount);
            var firstPage = paginator.GetPage(0);
            Assert.NotSame(System.Windows.Documents.DocumentPage.Missing, firstPage);
            Assert.IsNotType<FixedPage>(firstPage.Visual);
            Assert.NotSame(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(1));
            Assert.Same(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(2));

            var xpsPath = Path.Combine(Path.GetTempPath(), $"invoice-print-{Guid.NewGuid():N}.xps");
            try
            {
                using (var xps = new XpsDocument(xpsPath, FileAccess.ReadWrite))
                {
                    XpsDocument.CreateXpsDocumentWriter(xps).Write(paginator);
                }
                Assert.True(new FileInfo(xpsPath).Length > 0);
            }
            finally
            {
                File.Delete(xpsPath);
            }
        });
    }

    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw failure;
    }
}
