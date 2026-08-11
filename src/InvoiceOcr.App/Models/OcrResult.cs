namespace InvoiceOcr.App.Models;

public sealed record OcrResult
{
    public float Confidence { get; init; }
    public string RawText { get; init; } = string.Empty;
    public string InvoiceType { get; init; } = string.Empty;
    public string InvoiceCode { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public string InvoiceDate { get; init; } = string.Empty;
    public string BuyerName { get; init; } = string.Empty;
    public string BuyerTaxId { get; init; } = string.Empty;
    public string SellerName { get; init; } = string.Empty;
    public string SellerTaxId { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
    public string Specification { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public string Quantity { get; init; } = string.Empty;
    public string UnitPrice { get; init; } = string.Empty;
    public string AmountWithoutTax { get; init; } = string.Empty;
    public string TaxRate { get; init; } = string.Empty;
    public string TaxAmount { get; init; } = string.Empty;
    public string TotalAmount { get; init; } = string.Empty;
    public string Remarks { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
}
