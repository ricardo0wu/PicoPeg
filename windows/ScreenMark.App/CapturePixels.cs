using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace ScreenMark.App;

internal static class CapturePixels
{
    internal static BitmapSource Read(Rectangle bounds)
    {
        using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        return FromBitmap(bitmap);
    }

    internal static BitmapSource FromBitmap(Bitmap bitmap)
    {
        // GDI screen pixels have no meaningful alpha channel. BitmapSource.Create
        // copies them before UnlockBits, so the GDI bitmap can be disposed immediately.
        var bounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try
        {
            if (data.Stride <= 0) throw new InvalidOperationException("Expected a top-down screen buffer.");
            var image = BitmapSource.Create(bounds.Width, bounds.Height, 96, 96, PixelFormats.Bgr32,
                null, data.Scan0, checked(data.Stride * bounds.Height), data.Stride);
            image.Freeze();
            return image;
        }
        finally { bitmap.UnlockBits(data); }
    }
}
