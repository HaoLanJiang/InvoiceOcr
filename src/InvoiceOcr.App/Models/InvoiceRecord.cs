using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace InvoiceOcr.App.Models;

public sealed class InvoiceRecord(string filePath, int? pdfPageIndex = null) : INotifyPropertyChanged
{
    private InvoiceRecognitionStatus _status = InvoiceRecognitionStatus.Pending;
    private float _confidence;
    private string _invoiceCode = string.Empty;
    private string _invoiceNumber = string.Empty;
    private string _invoiceDate = string.Empty;
    private string _buyerName = string.Empty;
    private string _buyerTaxId = string.Empty;
    private string _sellerName = string.Empty;
    private string _sellerTaxId = string.Empty;
    private string _amountWithoutTax = string.Empty;
    private string _taxAmount = string.Empty;
    private string _totalAmount = string.Empty;
    private string _rawText = string.Empty;

    public string FilePath { get; } = filePath;
    public int? PdfPageIndex { get; } = pdfPageIndex;
    public int? PdfPageNumber => PdfPageIndex + 1;
    public string FileName { get; } = pdfPageIndex is int index
        ? $"{Path.GetFileName(filePath)}（第 {index + 1} 页）"
        : Path.GetFileName(filePath);
    public string ErrorMessage { get; set; } = string.Empty;
    public InvoiceRecognitionStatus Status
    {
        get => _status;
        set
        {
            if (SetField(ref _status, value)) OnPropertyChanged(nameof(StatusText));
        }
    }
    public string StatusText => Status switch
    {
        InvoiceRecognitionStatus.Pending => "待识别",
        InvoiceRecognitionStatus.Recognizing => "识别中",
        InvoiceRecognitionStatus.Completed => "已完成",
        InvoiceRecognitionStatus.Failed => "失败",
        InvoiceRecognitionStatus.Cancelled => "已取消",
        _ => "未知"
    };
    public float Confidence
    {
        get => _confidence;
        set
        {
            if (SetField(ref _confidence, value)) OnPropertyChanged(nameof(ConfidenceText));
        }
    }
    public string ConfidenceText => Confidence <= 0 ? "—" : $"{Confidence:P0}";
    public string InvoiceCode { get => _invoiceCode; set => SetField(ref _invoiceCode, value); }
    public string InvoiceNumber { get => _invoiceNumber; set => SetField(ref _invoiceNumber, value); }
    public string InvoiceDate { get => _invoiceDate; set => SetField(ref _invoiceDate, value); }
    public string BuyerName { get => _buyerName; set => SetField(ref _buyerName, value); }
    public string BuyerTaxId { get => _buyerTaxId; set => SetField(ref _buyerTaxId, value); }
    public string SellerName { get => _sellerName; set => SetField(ref _sellerName, value); }
    public string SellerTaxId { get => _sellerTaxId; set => SetField(ref _sellerTaxId, value); }
    public string AmountWithoutTax { get => _amountWithoutTax; set => SetField(ref _amountWithoutTax, value); }
    public string TaxAmount { get => _taxAmount; set => SetField(ref _taxAmount, value); }
    public string TotalAmount { get => _totalAmount; set => SetField(ref _totalAmount, value); }
    public string RawText { get => _rawText; set => SetField(ref _rawText, value); }

    public void Apply(OcrResult result)
    {
        Confidence = result.Confidence;
        InvoiceCode = result.InvoiceCode;
        InvoiceNumber = result.InvoiceNumber;
        InvoiceDate = result.InvoiceDate;
        BuyerName = result.BuyerName;
        BuyerTaxId = result.BuyerTaxId;
        SellerName = result.SellerName;
        SellerTaxId = result.SellerTaxId;
        AmountWithoutTax = result.AmountWithoutTax;
        TaxAmount = result.TaxAmount;
        TotalAmount = result.TotalAmount;
        RawText = result.RawText;
        ErrorMessage = string.Empty;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public enum InvoiceRecognitionStatus
{
    Pending,
    Recognizing,
    Completed,
    Failed,
    Cancelled
}
