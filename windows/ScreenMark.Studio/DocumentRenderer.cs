using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace ScreenMark.Studio;

internal static class DocumentRenderer
{
    static FormattedText Label(Mark mark, Brush brush) => new(mark.Text, CultureInfo.CurrentUICulture,
        FlowDirection.LeftToRight, new Typeface("Segoe UI"),
        mark.Tool == "N" ? 20 : mark.FontSize > 0 ? mark.FontSize : Math.Max(14, mark.Width * 5),
        mark.Tool == "N" ? Brushes.White : brush, 1);

    internal static bool HitTest(Mark mark, PixelPoint point)
    {
        if (mark.Tool != "T") return mark.Hit(point);
        // A text mark stores its origin only. Use the same multiline metrics that draw its glyphs.
        var origin = mark.Points[0];
        var text = Label(mark, Brushes.Black);
        const double gap = 3;
        return point.X >= origin.X - gap && point.X <= origin.X + text.Width + gap &&
               point.Y >= origin.Y - gap && point.Y <= origin.Y + text.Height + gap;
    }

    internal static Brush Brush(string color)
    {
        var stops = color.Split('|');
        return stops.Length == 2 ? new LinearGradientBrush((Color)ColorConverter.ConvertFromString(stops[0]), (Color)ColorConverter.ConvertFromString(stops[1]), 45) : new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }
    // Keep the preview as drawing commands. Only output and beautification need a
    // flattened bitmap. The transparent rectangle preserves the native canvas extent.
    internal static ImageSource Preview(BitmapSource source, Document document, bool annotationsOnly)
    {
        if (document.Marks.Length == 0) return annotationsOnly ? Empty : source;
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open()) Paint(dc, source, document, annotationsOnly);
        return new DrawingImage(drawing);
    }

    static readonly BitmapSource Empty = TransparentPixel();
    static BitmapSource TransparentPixel()
    {
        var pixel = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4);
        pixel.Freeze();
        return pixel;
    }

    internal static BitmapSource Render(BitmapSource source, Document document, bool annotationsOnly = false)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) Paint(dc, source, document, annotationsOnly);
        var result = new RenderTargetBitmap(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    static void Paint(DrawingContext dc, BitmapSource source, Document document, bool annotationsOnly)
    {
        var canvas = new Rect(0, 0, source.PixelWidth, source.PixelHeight);
        var bounds = new RectangleGeometry(canvas);
        dc.PushClip(bounds);
        dc.DrawRectangle(Brushes.Transparent, null, canvas);
        if (document.Marks.Any(m => m.Tool is "M" or "B"))
            PaintRedacted(dc, source, document, annotationsOnly, bounds);
        else if (!annotationsOnly)
            dc.DrawImage(source, canvas);
        foreach (var m in document.Marks)
            if (m.Tool is not ("M" or "B")) Draw(dc, m);
        dc.Pop();
    }

    static void PaintRedacted(DrawingContext dc, BitmapSource source, Document document,
        bool annotationsOnly, RectangleGeometry canvas)
    {
        // Perform overlapping redactions in document order. The crop includes all
        // affected pixels, but a desktop export must never expose the gaps.
        var masks = new List<(Mark Mark, Int32Rect Area)>();
        var crop = Rect.Empty;
        var clip = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var m in document.Marks)
        {
            if (m.Tool is not ("M" or "B") || m.Points.Length == 0) continue;
            var a = m.Points[0];
            var b = m.Points[^1];
            int left = Math.Clamp((int)Math.Min(a.X, b.X), 0, source.PixelWidth);
            int top = Math.Clamp((int)Math.Min(a.Y, b.Y), 0, source.PixelHeight);
            int right = Math.Clamp((int)Math.Ceiling(Math.Max(a.X, b.X)), 0, source.PixelWidth);
            int bottom = Math.Clamp((int)Math.Ceiling(Math.Max(a.Y, b.Y)), 0, source.PixelHeight);
            if (left >= right || top >= bottom) continue;
            var rect = new Rect(left, top, right - left, bottom - top);
            crop.Union(rect);
            clip.Children.Add(new RectangleGeometry(rect));
            masks.Add((m, new Int32Rect(left, top, right - left, bottom - top)));
        }
        if (crop.IsEmpty)
        {
            if (!annotationsOnly) dc.DrawImage(source, canvas.Rect);
            return;
        }
        int x = (int)crop.X, y = (int)crop.Y, width = (int)crop.Width, height = (int)crop.Height;
        int stride = checked(width * 4);
        var pixels = new byte[checked(stride * height)];
        BitmapSource bgra = source.Format == PixelFormats.Bgra32
            ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        bgra.CopyPixels(new Int32Rect(x, y, width, height), pixels, stride, 0);
        foreach (var (mark, area) in masks)
            PrivacyPixels.Apply(pixels, width, height, area.X - x, area.Y - y, area.Width, area.Height,
                mark.Tool == "B", (int)Math.Max(4, mark.Width * 3));
        var patch = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        patch.Freeze();
        if (annotationsOnly)
            dc.PushClip(clip);
        else
        {
            // Exclude the original even for partially transparent screenshots.
            dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, canvas, new RectangleGeometry(crop)));
            dc.DrawImage(source, canvas.Rect);
            dc.Pop();
        }
        dc.DrawImage(patch, crop);
        if (annotationsOnly) dc.Pop();
    }
    internal static void Draw(DrawingContext dc, Mark m)
    {
        if (m.Points.Length == 0) return;
        Point P(PixelPoint p) => new(p.X, p.Y);
        var a = P(m.Points[0]);
        var b = P(m.Points[^1]);
        var brush = Brush(m.Color);
        if (brush is LinearGradientBrush gradient) { gradient.MappingMode = BrushMappingMode.Absolute; gradient.StartPoint = new Point(m.Points.Min(p => p.X), m.Points.Min(p => p.Y)); gradient.EndPoint = new Point(m.Points.Max(p => p.X) + 1, m.Points.Max(p => p.Y) + 1); }
        var pen = new Pen(brush, m.Width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        var rect = new Rect(a, b);
        dc.PushOpacity(m.Tool == "H" ? .4 : 1);
        switch (m.Tool)
        {
            case "R":
                dc.DrawRectangle(null, pen, rect);
                break;
            case "C":
                dc.DrawEllipse(null, pen, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2), rect.Width / 2, rect.Height / 2);
                break;
            case "L":
            case "A":
                dc.DrawLine(pen, a, b);
                if (m.Tool == "A")
                {
                    double angle = Math.Atan2(b.Y - a.Y, b.X - a.X), size = Math.Max(12, m.Width * 4);
                    dc.DrawLine(pen, b, new Point(b.X - size * Math.Cos(angle - .5), b.Y - size * Math.Sin(angle - .5)));
                    dc.DrawLine(pen, b, new Point(b.X - size * Math.Cos(angle + .5), b.Y - size * Math.Sin(angle + .5)));
                }
                break;
            case "T":
            case "N":
                if (m.Tool == "N") dc.DrawEllipse(brush, null, a, 18, 18);
                var text = Label(m, brush);
                dc.DrawText(text, m.Tool == "N" ? new Point(a.X - text.Width / 2, a.Y - text.Height / 2) : a);
                break;
            default:
                if (m.Points.Length == 1) dc.DrawEllipse(brush, null, a, m.Width / 2, m.Width / 2);
                else
                {
                    var path = new StreamGeometry();
                    using (var geometry = path.Open())
                    {
                        geometry.BeginFigure(a, isFilled: false, isClosed: false);
                        for (int i = 1; i < m.Points.Length; i++) geometry.LineTo(P(m.Points[i]), true, false);
                    }
                    path.Freeze();
                    pen.LineJoin = PenLineJoin.Round;
                    dc.DrawGeometry(null, pen, path);
                }
                break;
        }
        dc.Pop();
    }
    internal static BitmapSource Beautify(BitmapSource source, Preferences p)
    {
        int pad = (int)p.Padding, w = source.PixelWidth + pad * 2, h = source.PixelHeight + pad * 2;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var background = Brush(p.Background);
            if (background is SolidColorBrush solid)
                background = new LinearGradientBrush(solid.Color, Colors.Black, 45);
            dc.DrawRectangle(background, null, new Rect(0, 0, w, h));
            for (int i = 12; i > 0; i--)
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(p.Shadow * 10), 0, 0, 0)), null, new Rect(pad - i, pad - i + 8, source.PixelWidth + i * 2, source.PixelHeight + i * 2), p.Radius + i, p.Radius + i);
            }
            dc.PushClip(new RectangleGeometry(new Rect(pad, pad, source.PixelWidth, source.PixelHeight), p.Radius, p.Radius));
            dc.DrawImage(source, new Rect(pad, pad, source.PixelWidth, source.PixelHeight));
            dc.Pop();
        }
        var result = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }
}
