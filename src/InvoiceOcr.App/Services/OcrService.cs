using System.IO;
using InvoiceOcr.App.Models;
using Tesseract;

namespace InvoiceOcr.App.Services;

public sealed class OcrService : IDisposable
{
    private readonly Lazy<TesseractEngine> _engine = new(CreateEngine, LazyThreadSafetyMode.ExecutionAndPublication);

    public OcrResult Recognize(string imagePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var image = Pix.LoadFromFile(imagePath);
        cancellationToken.ThrowIfCancellationRequested();
        using var page = _engine.Value.Process(image, PageSegMode.Auto);
        var text = page.GetText() ?? string.Empty;
        cancellationToken.ThrowIfCancellationRequested();
        return InvoiceTextParser.Parse(text, page.GetMeanConfidence());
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
