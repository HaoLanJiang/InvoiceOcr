using InvoiceOcr.App.Models;

namespace InvoiceOcr.App.Services;

public sealed class PrintPreviewSession
{
    private readonly IReadOnlyList<InvoiceRecord> _records;
    private int _currentIndex;

    public PrintPreviewSession(IReadOnlyList<InvoiceRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
            throw new ArgumentException("打印预览至少需要一页内容。", nameof(records));

        _records = records;
    }

    public int CurrentPageNumber => _currentIndex + 1;
    public int PageCount => _records.Count;
    public bool CanGoPrevious => _currentIndex > 0;
    public bool CanGoNext => _currentIndex < _records.Count - 1;
    public InvoiceRecord CurrentRecord => _records[_currentIndex];

    public void GoPrevious()
    {
        if (CanGoPrevious) _currentIndex--;
    }

    public void GoNext()
    {
        if (CanGoNext) _currentIndex++;
    }
}
