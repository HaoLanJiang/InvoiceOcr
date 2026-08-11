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
        var lineItem = ExtractLineItem(text);
        return new OcrResult
        {
            Confidence = confidence,
            RawText = rawText.Trim(),
            InvoiceType = FirstGroup(text, InvoiceTypeRegex()),
            InvoiceCode = FirstGroup(text, InvoiceCodeRegex()),
            InvoiceNumber = FirstGroup(text, InvoiceNumberRegex()),
            InvoiceDate = NormalizeDate(FirstGroup(text, InvoiceDateRegex())),
            BuyerName = parties.BuyerName,
            BuyerTaxId = parties.BuyerTaxId,
            SellerName = parties.SellerName,
            SellerTaxId = parties.SellerTaxId,
            ItemName = lineItem.ItemName,
            Specification = lineItem.Specification,
            Unit = lineItem.Unit,
            Quantity = lineItem.Quantity,
            UnitPrice = lineItem.UnitPrice,
            AmountWithoutTax = amounts.AmountWithoutTax,
            TaxRate = lineItem.TaxRate,
            TaxAmount = amounts.TaxAmount,
            TotalAmount = amounts.TotalAmount,
            Remarks = FirstGroup(text, RemarksRegex()),
            Issuer = FirstGroup(text, IssuerRegex())
        };
    }

    private static string Normalize(string value) => value.Replace('\r', '\n').Replace("：", ":").Replace("￥", "¥").Replace("，", ",");

    private static (string BuyerName, string BuyerTaxId, string SellerName, string SellerTaxId) ExtractParties(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var names = PartyNameRegex().Matches(text)
            .Select(match => CleanPartyValue(match.Groups[1].Value))
            .Where(value => value.Length > 0)
            .Distinct()
            .ToList();
        var taxIds = TaxIdRegex().Matches(text)
            .Select(match => Regex.Replace(match.Groups[1].Value, @"\s+", string.Empty))
            .Where(value => value.Length >= 15)
            .Distinct()
            .ToList();
        var buyerName = names.FirstOrDefault() ?? string.Empty;
        var sellerName = names.Count > 1 ? names[^1] : string.Empty;
        var buyerTaxId = taxIds.FirstOrDefault() ?? string.Empty;
        var sellerTaxId = taxIds.Count > 1 ? taxIds[^1] : string.Empty;
        var section = string.Empty;
        foreach (var line in lines)
        {
            if (line.Contains("购买方") || line.Contains("购方")) section = "buyer";
            if (line.Contains("销售方") || line.Contains("销方")) section = "seller";
            var name = FirstGroup(line, PartyNameRegex());
            var taxId = FirstGroup(line, TaxIdRegex());
            if (section == "buyer")
            {
                if (buyerName.Length == 0 && name.Length > 0) buyerName = CleanPartyValue(name);
                if (buyerTaxId.Length == 0 && taxId.Length > 0) buyerTaxId = Regex.Replace(taxId, @"\s+", string.Empty);
            }
            else if (section == "seller")
            {
                if (sellerName.Length == 0 && name.Length > 0) sellerName = CleanPartyValue(name);
                if (sellerTaxId.Length == 0 && taxId.Length > 0) sellerTaxId = Regex.Replace(taxId, @"\s+", string.Empty);
            }
        }
        return (buyerName, buyerTaxId, sellerName, sellerTaxId);
    }

    private static LineItemFields ExtractLineItem(string text)
    {
        var labeled = new LineItemFields(
            FirstGroup(text, ItemNameRegex()), FirstGroup(text, SpecificationRegex()), FirstGroup(text, UnitRegex()),
            FirstGroup(text, QuantityRegex()), FirstGroup(text, UnitPriceRegex()), FirstGroup(text, TaxRateRegex()));
        if (labeled.ItemName.Length > 0 || labeled.Specification.Length > 0) return labeled;

        var lines = text.Split('\n').Select(line => line.TrimEnd()).ToArray();
        var headers = new[] { "项目名称", "规格型号", "单位", "数量", "单价", "金额", "税率/征收率", "税额" };
        for (var headerLineIndex = 0; headerLineIndex < lines.Length; headerLineIndex++)
        {
            var headerLine = lines[headerLineIndex];
            var positions = headers.Select(header => headerLine.IndexOf(header, StringComparison.Ordinal)).ToArray();
            if (positions.Count(position => position >= 0) < 4) continue;

            var columnValues = headers.ToDictionary(header => header, _ => new List<string>());
            for (var rowIndex = headerLineIndex + 1; rowIndex < lines.Length; rowIndex++)
            {
                var dataLine = lines[rowIndex];
                if (dataLine.Contains("合计") || dataLine.Contains("价税合计")) break;
                if (string.IsNullOrWhiteSpace(dataLine)) continue;
                for (var columnIndex = 0; columnIndex < headers.Length; columnIndex++)
                {
                    var start = positions[columnIndex];
                    if (start < 0 || start >= dataLine.Length) continue;
                    var end = positions.Skip(columnIndex + 1).FirstOrDefault(position => position > start);
                    if (end <= start || end > dataLine.Length) end = dataLine.Length;
                    var value = dataLine[start..end].Trim();
                    if (value.Length > 0) columnValues[headers[columnIndex]].Add(value);
                }
            }

            return new LineItemFields(
                JoinColumn(columnValues["项目名称"]), JoinColumn(columnValues["规格型号"]), JoinColumn(columnValues["单位"]),
                JoinColumn(columnValues["数量"]), JoinColumn(columnValues["单价"]),
                JoinColumn(columnValues["税率/征收率"]));
        }

        var fallbackTaxRate = FirstGroup(text, PercentageRegex());
        return labeled with { TaxRate = fallbackTaxRate };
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
    private static string CleanPartyValue(string value) => Regex.Replace(value.Trim(), @"\s{2,}.*$", string.Empty).Trim();
    private static string JoinColumn(IEnumerable<string> values) => string.Join(" ", values).Trim();
    private static string NormalizeDate(string value)
    {
        if (value.Length == 0) return value;
        var digits = Regex.Matches(value, @"\d+").Select(match => match.Value).ToArray();
        return digits.Length >= 3 && int.TryParse(digits[0], out var year) && int.TryParse(digits[1], out var month) && int.TryParse(digits[2], out var day)
            ? $"{year:0000}-{month:00}-{day:00}" : value;
    }

    [GeneratedRegex(@"((?:增值税)?电子发票\s*[（(<〈]?\s*(?:普通发票|专用发票)\s*[）)>〉]?)", RegexOptions.IgnoreCase)] private static partial Regex InvoiceTypeRegex();
    [GeneratedRegex(@"(?:发票代码|票据代码)\s*:?\s*([0-9]{10,12})", RegexOptions.IgnoreCase)] private static partial Regex InvoiceCodeRegex();
    [GeneratedRegex(@"(?:发票号码|票据号码)\s*:?\s*([0-9]{8,20})", RegexOptions.IgnoreCase)] private static partial Regex InvoiceNumberRegex();
    [GeneratedRegex(@"(?:开票日期|日期)\s*:?\s*([0-9]{4}\s*[年./-]\s*[0-9]{1,2}\s*[月./-]\s*[0-9]{1,2}\s*日?)", RegexOptions.IgnoreCase)] private static partial Regex InvoiceDateRegex();
    [GeneratedRegex(@"(?<!项目)(?:名称|名\s*称)\s*:?\s*(.*?)(?=(?:购买方|销售方|(?<!项目)名称|名\s*称|纳税人识别号|统一社会信用代码|税号|$))", RegexOptions.IgnoreCase | RegexOptions.Multiline)] private static partial Regex PartyNameRegex();
    [GeneratedRegex(@"(?:纳税人识别号|统一社会信用代码|税号)\s*:?\s*((?:[0-9A-Z]\s*){15,20})", RegexOptions.IgnoreCase)] private static partial Regex TaxIdRegex();
    [GeneratedRegex(@"(?:项目名称|货物或应税劳务、服务名称)\s*[:：]\s*([^\n]{2,80})", RegexOptions.IgnoreCase)] private static partial Regex ItemNameRegex();
    [GeneratedRegex(@"规格型号\s*[:：]\s*([^\s\n]{1,50})", RegexOptions.IgnoreCase)] private static partial Regex SpecificationRegex();
    [GeneratedRegex(@"单位\s*[:：]\s*([^\s\n]{1,10})", RegexOptions.IgnoreCase)] private static partial Regex UnitRegex();
    [GeneratedRegex(@"数量\s*[:：]\s*(-?[0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase)] private static partial Regex QuantityRegex();
    [GeneratedRegex(@"单价\s*[:：]\s*(-?[0-9][0-9,]*(?:\.[0-9]+)?)", RegexOptions.IgnoreCase)] private static partial Regex UnitPriceRegex();
    [GeneratedRegex(@"(?:税率/征收率|税率|征收率)\s*:?\s*([0-9]+(?:\.[0-9]+)?%)", RegexOptions.IgnoreCase)] private static partial Regex TaxRateRegex();
    [GeneratedRegex(@"价税合计[^\n]{0,80}?(?:小写)?\s*:?\s*¥?\s*(-?[0-9][0-9,]*\.[0-9]{2})", RegexOptions.IgnoreCase)] private static partial Regex TotalAmountRegex();
    [GeneratedRegex(@"(?:合\s*计|金额合计)[^\n]{0,80}?¥?\s*(-?[0-9][0-9,]*\.[0-9]{2})[^\n]{0,40}?¥?\s*(-?[0-9][0-9,]*\.[0-9]{2})", RegexOptions.IgnoreCase)] private static partial Regex SubtotalRegex();
    [GeneratedRegex(@"¥\s*(-?[0-9][0-9,]*\.[0-9]{2})")] private static partial Regex MoneyRegex();
    [GeneratedRegex(@"备注\s*:?\s*([\s\S]*?)(?:开票人|$)", RegexOptions.IgnoreCase)] private static partial Regex RemarksRegex();
    [GeneratedRegex(@"开票人\s*:?\s*([^\s\n]{1,20})", RegexOptions.IgnoreCase)] private static partial Regex IssuerRegex();
    [GeneratedRegex(@"([0-9]+(?:\.[0-9]+)?%)")] private static partial Regex PercentageRegex();

    private sealed record LineItemFields(string ItemName, string Specification, string Unit, string Quantity, string UnitPrice, string TaxRate);
}
