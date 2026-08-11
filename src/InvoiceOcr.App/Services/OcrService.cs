using System.IO;
using InvoiceOcr.App.Models;
using Tesseract;

namespace InvoiceOcr.App.Services;

public sealed class OcrService : IDisposable
{
    private static readonly RelativeImageRegion ElectronicInvoiceRemarksRegion = new(0.055, 0.735, 0.92, 0.15);
    private readonly Lazy<TesseractEngine> _engine = new(CreateEngine, LazyThreadSafetyMode.ExecutionAndPublication);

    public OcrResult Recognize(string documentPath, int? pdfPageIndex, CancellationToken cancellationToken)
    {
        if (DocumentFormatService.GetFormat(documentPath) == SupportedDocumentFormat.Pdf)
        {
            if (pdfPageIndex is null) throw new ArgumentException("识别 PDF 时必须指定页码。", nameof(pdfPageIndex));
            return RecognizePdfPage(documentPath, pdfPageIndex.Value, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var image = Pix.LoadFromFile(documentPath);
        var pageResult = RecognizePage(image, cancellationToken);
        var result = InvoiceTextParser.Parse(pageResult.Text, pageResult.Confidence);
        if (result.Remarks.Length > 0 || result.InvoiceType.Length == 0) return result;

        var enhancedRemarks = TryRecognizeRemarksRegion(documentPath, cancellationToken);
        if (enhancedRemarks.Length == 0) return result;
        var enhancedText = AppendEnhancedRemarks(pageResult.Text, enhancedRemarks);
        return InvoiceTextParser.Parse(enhancedText, pageResult.Confidence);
    }

    private OcrResult RecognizePdfPage(string pdfPath, int pageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var textLayer = PdfTextLayerService.Extract(pdfPath, pageIndex);
            if (textLayer.IsUsable)
            {
                var positionedText = $"--- PDF 页 {pageIndex + 1} ---\n{textLayer.FullText}";
                var nativeText = textLayer.Remarks.Length > 0
                    ? AppendEnhancedRemarks(positionedText, textLayer.Remarks)
                    : positionedText;
                var parsed = InvoiceTextParser.Parse(nativeText, 1f);
                if (!textLayer.LineItem.IsDetected) return parsed;
                return parsed with
                {
                    ItemName = textLayer.LineItem.ItemName.Trim(),
                    Specification = textLayer.LineItem.Specification.Trim(),
                    Unit = textLayer.LineItem.Unit.Trim(),
                    Quantity = textLayer.LineItem.Quantity.Trim(),
                    UnitPrice = textLayer.LineItem.UnitPrice.Trim(),
                    TaxRate = textLayer.LineItem.TaxRate.Trim()
                };
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Damaged or image-only PDFs fall back to rendered-page OCR below.
        }

        var pageImage = PdfRenderService.RenderPage(pdfPath, pageIndex, cancellationToken);
        using var image = Pix.LoadFromMemory(PdfRenderService.EncodePng(pageImage));
        var pageResult = RecognizePage(image, cancellationToken);
        return InvoiceTextParser.Parse($"--- PDF 页 {pageIndex + 1} ---\n{pageResult.Text}", pageResult.Confidence);
    }

    private string TryRecognizeRemarksRegion(string imagePath, CancellationToken cancellationToken)
    {
        try
        {
            var png = ImageOcrPreprocessor.RenderRegionAsPng(imagePath, ElectronicInvoiceRemarksRegion, 3200);
            using var image = Pix.LoadFromMemory(png);
            var sparseText = RecognizePage(image, cancellationToken, PageSegMode.SingleBlock).Text;
            return HasUsefulText(sparseText) ? sparseText.Trim() : string.Empty;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return string.Empty;
        }
    }

    internal static string AppendEnhancedRemarks(string originalText, string enhancedRemarks) =>
        $"{originalText.TrimEnd()}\n\n--- 票面附加区域二次识别 ---\n备注：{enhancedRemarks.Trim()}";

    private static bool HasUsefulText(string value) => value.Count(char.IsLetterOrDigit) >= 4;

    private (string Text, float Confidence) RecognizePage(
        Pix image,
        CancellationToken cancellationToken,
        PageSegMode pageSegMode = PageSegMode.Auto)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var page = _engine.Value.Process(image, pageSegMode);
        var result = (page.GetText() ?? string.Empty, page.GetMeanConfidence());
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static TesseractEngine CreateEngine()
    {
        var tessDataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
        if (!File.Exists(Path.Combine(tessDataPath, "chi_sim.traineddata")) || !File.Exists(Path.Combine(tessDataPath, "eng.traineddata")))
        {
            throw new FileNotFoundException($"OCR 语言模型不完整，请确认目录包含中英文模型：{tessDataPath}");
        }
        var engine = new TesseractEngine(tessDataPath, "chi_sim+eng", EngineMode.LstmOnly);
        engine.SetVariable("preserve_interword_spaces", "1");
        engine.SetVariable("user_defined_dpi", "300");
        return engine;
    }

    public void Dispose()
    {
        if (_engine.IsValueCreated) _engine.Value.Dispose();
    }
}
