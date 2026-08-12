using System.IO;
using System.Windows.Media.Imaging;

namespace InvoiceOcr.App.Services;

public static class ImageLoadService
{
    public static BitmapSource LoadBitmap(string imagePath)
    {
        using var stream = File.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
