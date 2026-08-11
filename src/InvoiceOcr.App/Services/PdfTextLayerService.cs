using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace InvoiceOcr.App.Services;

public static class PdfTextLayerService
{
    private static readonly PdfRegion RemarksRegion = new(0.045, 0.73, 0.94, 0.16);

    public static PdfTextLayerContent Extract(string pdfPath, int zeroBasedPageIndex)
    {
        using var document = PdfDocument.Open(pdfPath);
        if (zeroBasedPageIndex < 0 || zeroBasedPageIndex >= document.NumberOfPages)
            throw new ArgumentOutOfRangeException(nameof(zeroBasedPageIndex));

        var page = document.GetPage(zeroBasedPageIndex + 1);
        var words = page.GetWords().Where(word => !string.IsNullOrWhiteSpace(word.Text)).ToList();
        var pageWidth = (double)page.Width;
        var pageHeight = (double)page.Height;
        var fullText = BuildPositionedLines(words, pageWidth);
        var remarksWords = words.Where(word => IsInside(word, pageWidth, pageHeight, RemarksRegion)).ToList();
        var remarks = BuildNaturalLines(remarksWords);
        var lineItem = ExtractLineItem(words, pageWidth, pageHeight);
        return new PdfTextLayerContent(fullText, remarks, lineItem, words.Count);
    }

    private static PdfLineItemContent ExtractLineItem(
        IReadOnlyCollection<Word> words,
        double pageWidth,
        double pageHeight)
    {
        var header = words.FirstOrDefault(word => word.Text.Contains("项目名称", StringComparison.Ordinal));
        if (header is null) return PdfLineItemContent.Empty;

        var dataTop = CenterFromTop(header, pageHeight) + 0.008;
        var dataBottom = Math.Min(dataTop + 0.17, 0.70);
        var dataWords = words.Where(word =>
        {
            var centerFromTop = CenterFromTop(word, pageHeight);
            return centerFromTop >= dataTop && centerFromTop <= dataBottom;
        }).ToList();

        string Column(double left, double right) => BuildNaturalLines(dataWords.Where(word =>
        {
            var centerX = (word.BoundingBox.Left + word.BoundingBox.Right) / 2 / pageWidth;
            return centerX >= left && centerX < right;
        }).ToList());

        return new PdfLineItemContent(
            true,
            Column(0.00, 0.19),
            Column(0.19, 0.31),
            Column(0.31, 0.40),
            Column(0.40, 0.51),
            Column(0.51, 0.64),
            Column(0.75, 0.85));
    }

    private static bool IsInside(Word word, double pageWidth, double pageHeight, PdfRegion region)
    {
        var centerX = (word.BoundingBox.Left + word.BoundingBox.Right) / 2 / pageWidth;
        var centerFromTop = 1 - ((word.BoundingBox.Top + word.BoundingBox.Bottom) / 2 / pageHeight);
        return centerX >= region.X && centerX <= region.X + region.Width
            && centerFromTop >= region.Y && centerFromTop <= region.Y + region.Height;
    }

    private static string BuildPositionedLines(IReadOnlyCollection<Word> words, double pageWidth)
    {
        var lines = GroupIntoLines(words);
        var output = new StringBuilder();
        foreach (var line in lines)
        {
            var positioned = new StringBuilder();
            foreach (var word in line.Words.OrderBy(word => word.BoundingBox.Left))
            {
                var column = Math.Max(0, (int)Math.Round(word.BoundingBox.Left / pageWidth * 140));
                if (positioned.Length > 0 && positioned.Length >= column) positioned.Append(' ');
                while (positioned.Length < column) positioned.Append(' ');
                positioned.Append(word.Text);
            }
            output.AppendLine(positioned.ToString().TrimEnd());
        }
        return output.ToString().Trim();
    }

    private static string BuildNaturalLines(IReadOnlyCollection<Word> words) =>
        string.Join("\n", GroupIntoLines(words).Select(line =>
            string.Join(" ", line.Words.OrderBy(word => word.BoundingBox.Left).Select(word => word.Text))));

    private static IReadOnlyList<WordLine> GroupIntoLines(IReadOnlyCollection<Word> words)
    {
        var lines = new List<WordLine>();
        foreach (var word in words.OrderByDescending(word => CenterY(word)))
        {
            var centerY = CenterY(word);
            var line = lines.FirstOrDefault(candidate => Math.Abs(candidate.CenterY - centerY) <= 3.0);
            if (line is null)
            {
                line = new WordLine(centerY);
                lines.Add(line);
            }
            line.Words.Add(word);
        }
        return lines.OrderByDescending(line => line.CenterY).ToList();
    }

    private static double CenterY(Word word) => (word.BoundingBox.Top + word.BoundingBox.Bottom) / 2;

    private static double CenterFromTop(Word word, double pageHeight) => 1 - CenterY(word) / pageHeight;

    private sealed class WordLine(double centerY)
    {
        public double CenterY { get; } = centerY;
        public List<Word> Words { get; } = [];
    }

    private readonly record struct PdfRegion(double X, double Y, double Width, double Height);
}

public sealed record PdfTextLayerContent(
    string FullText,
    string Remarks,
    PdfLineItemContent LineItem,
    int WordCount)
{
    public bool IsUsable => WordCount >= 10 && FullText.Count(char.IsLetterOrDigit) >= 30;
}

public sealed record PdfLineItemContent(
    bool IsDetected,
    string ItemName,
    string Specification,
    string Unit,
    string Quantity,
    string UnitPrice,
    string TaxRate)
{
    public static PdfLineItemContent Empty { get; } = new(false, "", "", "", "", "", "");
}
