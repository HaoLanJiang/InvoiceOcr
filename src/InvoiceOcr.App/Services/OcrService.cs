using System.IO;
using InvoiceOcr.App.Models;
using Tesseract;

namespace InvoiceOcr.App.Services;

public sealed class OcrService : IDisposable
{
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
        return InvoiceTextParser.Parse(pageResult.Text, pageResult.Confidence);
    }

    private OcrResult RecognizePdfPage(string pdfPath, int pageIndex, CancellationToken cancellationToken)
    {
        var pageImage = PdfRenderService.RenderPage(pdfPath, pageIndex, cancellationToken);
        using var image = Pix.LoadFromMemory(PdfRenderService.EncodePng(pageImage));
        var pageResult = RecognizePage(image, cancellationToken);
        return InvoiceTextParser.Parse($"--- PDF 页 {pageIndex + 1} ---\n{pageResult.Text}", pageResult.Confidence);
    }

    private (string Text, float Confidence) RecognizePage(Pix image, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var page = _engine.Value.Process(image, PageSegMode.Auto);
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
