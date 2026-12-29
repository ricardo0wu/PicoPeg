using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace ScreenMark.App;

static class ImageFiles
{
    // Avoid decoding a whole shelf of 4K images concurrently.
    static readonly SemaphoreSlim decoders = new(2);

    internal static async Task<BitmapImage?> PreviewAsync(string path, int width, int height, Func<bool> wanted)
    {
        await decoders.WaitAsync();
        try
        {
            if (!wanted()) return null;
            var image = await Task.Run(() => Load(path, width, height));
            return wanted() ? image : null;
        }
        finally { decoders.Release(); }
    }

    public static BitmapImage Load(string path, int previewWidth = 0, int previewHeight = 0)
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        if (previewWidth > 0)
        {
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            double x = (double)previewWidth / frame.PixelWidth;
            double y = previewHeight > 0 ? (double)previewHeight / frame.PixelHeight : double.PositiveInfinity;
            if (x < 1 && x <= y) image.DecodePixelWidth = previewWidth;
            else if (y < 1) image.DecodePixelHeight = previewHeight;
            stream.Position = 0;
        }
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
