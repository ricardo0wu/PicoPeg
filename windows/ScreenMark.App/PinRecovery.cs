using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenMark.Studio;

namespace ScreenMark.App;

// The last pin may be a 4K render target. Keep it available immediately,
// then retain only a lossless, in-memory copy. No screenshot goes to disk.
sealed class PinRecovery
{
    BitmapSource? original;
    byte[]? png;
    int generation;
    internal bool HasImage => original != null || png != null;

    internal async Task RememberAsync(BitmapSource image)
    {
        int ticket = ++generation;
        original = image;
        png = null;
        if (!image.IsFrozen || (long)image.PixelWidth * image.PixelHeight < 256 * 256) return;

        // Coalesce Close All before doing any encoding on a worker.
        await Dispatcher.Yield(DispatcherPriority.Background);
        if (ticket != generation) return;
        try
        {
            var bytes = await Task.Run(() =>
            {
                using var stream = new MemoryStream();
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(stream);
                return stream.ToArray();
            });
            if (ticket != generation) return;
            png = bytes;
            original = null;
        }
        catch (Exception) { /* Keep the source available if WIC cannot encode it. */ }
        finally { ImageLifetime.Released(image.PixelWidth, image.PixelHeight); }
    }

    internal async Task<BitmapSource?> RestoreAsync()
    {
        if (png is not { } bytes) return original;
        int ticket = generation;
        var restored = await Task.Run(() =>
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        });
        return ticket == generation ? restored : null;
    }
}
