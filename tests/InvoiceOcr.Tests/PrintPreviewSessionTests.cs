using InvoiceOcr.App.Models;
using InvoiceOcr.App.Services;

namespace InvoiceOcr.Tests;

public sealed class PrintPreviewSessionTests
{
    [Fact]
    public void Navigation_StaysWithinAvailablePages()
    {
        var records = new[]
        {
            new InvoiceRecord("invoice-1.png"),
            new InvoiceRecord("invoice-2.png"),
            new InvoiceRecord("invoice-3.png")
        };
        var session = new PrintPreviewSession(records);

        Assert.Equal(1, session.CurrentPageNumber);
        Assert.Equal(3, session.PageCount);
        Assert.False(session.CanGoPrevious);
        Assert.True(session.CanGoNext);
        Assert.Same(records[0], session.CurrentRecord);

        session.GoPrevious();
        Assert.Equal(1, session.CurrentPageNumber);

        session.GoNext();
        session.GoNext();
        session.GoNext();

        Assert.Equal(3, session.CurrentPageNumber);
        Assert.True(session.CanGoPrevious);
        Assert.False(session.CanGoNext);
        Assert.Same(records[2], session.CurrentRecord);
    }
}
