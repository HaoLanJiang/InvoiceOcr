using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InvoiceOcr.App.Services;

public static class ImageOcrPreprocessor
{
    public static byte[] RenderRegionAsPng(string imagePath, RelativeImageRegion region, int targetWidth)
    {
        using var stream = File.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var source = decoder.Frames[0];
        var crop = ToPixelRegion(source.PixelWidth, source.PixelHeight, region);
        BitmapSource processed = new CroppedBitmap(source, crop);

        if (processed.PixelWidth < targetWidth)
        {
            var scale = (double)targetWidth / processed.PixelWidth;
            processed = new TransformedBitmap(processed, new ScaleTransform(scale, scale));
        }

        processed = new FormatConvertedBitmap(processed, PixelFormats.Gray8, null, 0);
        processed.Freeze();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(processed));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    internal static Int32Rect ToPixelRegion(int imageWidth, int imageHeight, RelativeImageRegion region)
    {
        if (imageWidth <= 0 || imageHeight <= 0) throw new ArgumentOutOfRangeException(nameof(imageWidth));
        var x = Math.Clamp((int)Math.Round(imageWidth * region.X), 0, imageWidth - 1);
        var y = Math.Clamp((int)Math.Round(imageHeight * region.Y), 0, imageHeight - 1);
        var width = Math.Clamp((int)Math.Round(imageWidth * region.Width), 1, imageWidth - x);
        var height = Math.Clamp((int)Math.Round(imageHeight * region.Height), 1, imageHeight - y);
        return new Int32Rect(x, y, width, height);
    }
}

public readonly record struct RelativeImageRegion(double X, double Y, double Width, double Height);
