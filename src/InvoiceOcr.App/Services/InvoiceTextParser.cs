using System.Text.RegularExpressions;
using InvoiceOcr.App.Models;

namespace InvoiceOcr.App.Services;

public static partial class InvoiceTextParser
{
    public static OcrResult Parse(string rawText, float confidence)
    {
        var text = Normalize(rawText);
        var parties = ExtractParties(text);
        var amounts = ExtractAmounts(text);
        return new OcrResult(confidence, rawText.Trim(), FirstGroup(text, InvoiceCodeRegex()),
            FirstGroup(text, InvoiceNumberRegex()), NormalizeDate(FirstGroup(text, InvoiceDateRegex())),
            parties.BuyerName, parties.BuyerTaxId, parties.SellerName, parties.SellerTaxId,
            amounts.AmountWithoutTax, amounts.TaxAmount, amounts.TotalAmount);
    }

    private static string Normalize(string value) => value.Replace('\r', '\n').Replace("：", ":").Replace("￥", "¥").Replace("，", ",");

    private static (string BuyerName, string BuyerTaxId, string SellerName, string SellerTaxId) ExtractParties(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var buyerName = string.Empty; var buyerTaxId = string.Empty; var sellerName = string.Empty; var sellerTaxId = string.Empty;
        var section = string.Empty;
        foreach (var line in lines)
        {
            if (line.Contains("购买方") || line.Contains("购方")) section = "buyer";
            if (line.Contains("销售方") || line.Contains("销方")) section = "seller";
            var name = FirstGroup(line, PartyNameRegex());
            var taxId = FirstGroup(line, TaxIdRegex());
            if (section == "buyer")
            {
                if (buyerName.Length == 0 && name.Length > 0) buyerName = name;
                if (buyerTaxId.Length == 0 && taxId.Length > 0) buyerTaxId = taxId;
            }
            else if (section == "seller")
            {
                if (sellerName.Length == 0 && name.Length > 0) sellerName = name;
                if (sellerTaxId.Length == 0 && taxId.Length > 0) sellerTaxId = taxId;
            }
        }
        var taxIds = TaxIdRegex().Matches(text).Select(match => match.Groups[1].Value.Trim()).Distinct().ToList();
        if (buyerTaxId.Length == 0 && taxIds.Count > 0) buyerTaxId = taxIds[0];
        if (sellerTaxId.Length == 0 && taxIds.Count > 1) sellerTaxId = taxIds[^1];
        return (buyerName, buyerTaxId, sellerName, sellerTaxId);
    }

    private static (string AmountWithoutTax, string TaxAmount, string TotalAmount) ExtractAmounts(string text)
    {
        var total = FirstGroup(text, TotalAmountRegex());
        var subtotalMatch = SubtotalRegex().Match(text);
        var amountWithoutTax = subtotalMatch.Success ? CleanAmount(subtotalMatch.Groups[1].Value) : string.Empty;
        var taxAmount = subtotalMatch.Success ? CleanAmount(subtotalMatch.Groups[2].Value) : string.Empty;
        if (total.Length == 0)
        {
            total = MoneyRegex().Matches(text).Select(match => CleanAmount(match.Groups[1].Value)).LastOrDefault() ?? string.Empty;
        }
        return (amountWithoutTax, taxAmount, CleanAmount(total));
    }

    private static string FirstGroup(string text, Regex regex)
    {
        var match = regex.Match(text);
        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }
    private static string CleanAmount(string value) => value.Replace(",", string.Empty).Trim();
    private static string NormalizeDate(string value)
    {
        if (value.Length == 0) return value;
        var digits = Regex.Matches(value, @"\d+").Select(match => match.Value).ToArray();
        return digits.Length >= 3 && int.TryParse(digits[0], out var year) && int.TryParse(digits[1], out var month) && int.TryParse(digits[2], out var day)
            ? $"{year:0000}-{month:00}-{day:00}" : value;
    }

    [GeneratedRegex(@"(?:发票代码|票据代码)\s*:?\s*([0-9]{10,12})", RegexOptions.IgnoreCase)] private static partial Regex InvoiceCodeRegex();
    [GeneratedRegex(@"(?:发票号码|票据号码)\s*:?\s*([0-9]{8,20})", RegexOptions.IgnoreCase)] private static partial Regex InvoiceNumberRegex();
    [GeneratedRegex(@"(?:开票日期|日期)\s*:?\s*([0-9]{4}\s*[年./-]\s*[0-9]{1,2}\s*[月./-]\s*[0-9]{1,2}\s*日?)", RegexOptions.IgnoreCase)] private static partial Regex InvoiceDateRegex();
    [GeneratedRegex(@"(?:名称|名\s*称)\s*:?\s*([^\n]{2,60})", RegexOptions.IgnoreCase)] private static partial Regex PartyNameRegex();
    [GeneratedRegex(@"(?:纳税人识别号|统一社会信用代码|税号)\s*:?\s*([0-9A-Z]{15,20})", RegexOptions.IgnoreCase)] private static partial Regex TaxIdRegex();
    [GeneratedRegex(@"价税合计[^\n]{0,80}?(?:小写)?\s*:?\s*¥?\s*([0-9][0-9,]*\.[0-9]{2})", RegexOptions.IgnoreCase)] private static partial Regex TotalAmountRegex();
    [GeneratedRegex(@"(?:合\s*计|金额合计)[^\n]{0,80}?¥?\s*([0-9][0-9,]*\.[0-9]{2})[^\n]{0,40}?¥?\s*([0-9][0-9,]*\.[0-9]{2})", RegexOptions.IgnoreCase)] private static partial Regex SubtotalRegex();
    [GeneratedRegex(@"¥\s*([0-9][0-9,]*\.[0-9]{2})")] private static partial Regex MoneyRegex();
}
