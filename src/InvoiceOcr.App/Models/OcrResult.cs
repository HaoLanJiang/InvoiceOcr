namespace InvoiceOcr.App.Models;

public sealed record OcrResult(
    float Confidence,
    string RawText,
    string InvoiceCode,
    string InvoiceNumber,
    string InvoiceDate,
    string BuyerName,
    string BuyerTaxId,
    string SellerName,
    string SellerTaxId,
    string AmountWithoutTax,
    string TaxAmount,
    string TotalAmount);
