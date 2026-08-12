using System.Windows;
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
            Assert.NotSame(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(0));
            Assert.NotSame(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(1));
            Assert.Same(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(2));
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
