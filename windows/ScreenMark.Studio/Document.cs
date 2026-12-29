namespace ScreenMark.Studio;

public readonly record struct PixelPoint(double X, double Y);
public sealed record Mark(string Tool, PixelPoint[] Points, string Color, double Width, string Text = "", double FontSize = 0)
{
    public Mark Transform(double dx, double dy, double sx = 1, double sy = 1)
    {
        var a = Points[0];
        return this with
        {
            FontSize = FontSize * (sx + sy) / 2,
            Width = Tool is "T" or "N" ? Width * (sx + sy) / 2 : Width,
            Points = Points.Select(p => new PixelPoint(a.X + (p.X - a.X) * sx + dx, a.Y + (p.Y - a.Y) * sy + dy)).ToArray()
        };
    }
    public bool Hit(PixelPoint p)
    {
        var minX = Points.Min(q => q.X) - Width - 8;
        var maxX = Points.Max(q => q.X) + Width + 8;
        var minY = Points.Min(q => q.Y) - Width - 8;
        var maxY = Points.Max(q => q.Y) + Width + 8;
        return p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY;
    }
}
public sealed record Document(Mark[] Marks)
{
    public Document Add(Mark mark) => new([.. Marks, mark]);
    public Document Replace(int index, Mark mark) => new(Marks.Select((m, i) => i == index ? mark : m).ToArray());
    public Document Remove(int index) => new(Marks.Where((_, i) => i != index).ToArray());
}
public static class PrivacyPixels
{
    // BGRA buffer is replaced in-place. No unredacted layer is returned.
    public static void Apply(byte[] pixels, int width, int height, int x, int y, int w, int h, bool blur, int strength = 12)
    {
        if (width <= 0 || height <= 0 || pixels.Length != checked(width * height * 4)) throw new ArgumentException("Invalid image buffer");
        int x0 = Math.Clamp(x, 0, width), y0 = Math.Clamp(y, 0, height), x1 = Math.Clamp(x + w, 0, width), y1 = Math.Clamp(y + h, 0, height);
        if (x1 <= x0 || y1 <= y0) return;
        strength = Math.Clamp(strength, 2, 64);
        if (!blur)
        {
            // Blocks don't overlap. Read one complete block before overwriting it.
            Span<int> sums = stackalloc int[4];
            for (int by = y0; by < y1; by += strength) for (int bx = x0; bx < x1; bx += strength)
            {
                int right = Math.Min(x1, bx + strength), bottom = Math.Min(y1, by + strength);
                sums.Clear();
                for (int yy = by; yy < bottom; yy++) for (int xx = bx; xx < right; xx++) for (int c = 0; c < 4; c++) sums[c] += pixels[(yy * width + xx) * 4 + c];
                int count = (right - bx) * (bottom - by);
                for (int c = 0; c < 4; c++) sums[c] /= count;
                for (int yy = by; yy < bottom; yy++) for (int xx = bx; xx < right; xx++) for (int c = 0; c < 4; c++) pixels[(yy * width + xx) * 4 + c] = (byte)sums[c];
            }
            return;
        }
        // Separable Gaussian kernel, bounded to the selected region.
        double sigma = strength / 3.0;
        double[] weights = Enumerable.Range(-strength, strength * 2 + 1).Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
        // Each pass reads one unmodified scanline, including for the vertical pass.
        var line = new byte[Math.Max(x1 - x0, y1 - y0) * 4];
        for (int yPos = y0; yPos < y1; yPos++) BlurLine((yPos * width + x0) * 4, x1 - x0, 4);
        for (int xPos = x0; xPos < x1; xPos++) BlurLine((y0 * width + xPos) * 4, y1 - y0, width * 4);

        void BlurLine(int start, int length, int step)
        {
            for (int i = 0; i < length; i++)
                pixels.AsSpan(start + i * step, 4).CopyTo(line.AsSpan(i * 4));
            for (int i = 0; i < length; i++)
            {
                double b = 0, g = 0, r = 0, a = 0, total = 0;
                int end = Math.Min(length - 1, i + strength);
                for (int j = Math.Max(0, i - strength); j <= end; j++)
                {
                    double weight = weights[j - i + strength];
                    total += weight;
                    b += line[j * 4] * weight;
                    g += line[j * 4 + 1] * weight;
                    r += line[j * 4 + 2] * weight;
                    a += line[j * 4 + 3] * weight;
                }
                int offset = start + i * step;
                pixels[offset] = (byte)(b / total);
                pixels[offset + 1] = (byte)(g / total);
                pixels[offset + 2] = (byte)(r / total);
                pixels[offset + 3] = (byte)(a / total);
            }
        }
    }
}
public sealed record Preferences(double Width = 4, string Color = "#FFFF4500", double Padding = 48, double Radius = 16, double Shadow = .32, string Background = "#FF4854A8", double Magnification = 2, double SpotlightRadius = 140, double LensSize = 360, double CursorSize = 50, bool ShowControls = true, double HighlighterWidth = 22, double TextFontSize = 28, string PassthroughModifier = "disabled", int BoardTone = 0, int BoardPattern = 0)
{
    internal static readonly string[] BoardColors = ["Black", "White", "#FF16332A", "#FFFFF3D6"];
    internal static readonly string[] Patterns = ["none", "dots", "grid"];
    public Preferences Validate() => this with
    {
        BoardTone = Math.Clamp(BoardTone, 0, BoardColors.Length - 1),
        BoardPattern = Math.Clamp(BoardPattern, 0, Patterns.Length - 1),
        HighlighterWidth = double.IsFinite(HighlighterWidth) ? Math.Clamp(HighlighterWidth, 8, 64) : 22,
        TextFontSize = double.IsFinite(TextFontSize) ? Math.Clamp(TextFontSize, 14, 72) : 28,
        PassthroughModifier = PassthroughModifier == "shift" ? "shift" : "disabled",
        LensSize = double.IsFinite(LensSize) ? Math.Clamp(LensSize, 120, 520) : 360,
        CursorSize = double.IsFinite(CursorSize) ? Math.Clamp(CursorSize, 24, 180) : 50,
        Width = double.IsFinite(Width) ? Math.Clamp(Width, 1, 64) : 4,
        Padding = double.IsFinite(Padding) ? Math.Clamp(Padding, 0, 300) : 48,
        Radius = double.IsFinite(Radius) ? Math.Clamp(Radius, 0, 150) : 16,
        Shadow = double.IsFinite(Shadow) ? Math.Clamp(Shadow, 0, 1) : .32,
        Magnification = double.IsFinite(Magnification) ? Math.Clamp(Magnification, 1, 8) : 2,
        SpotlightRadius = double.IsFinite(SpotlightRadius) ? Math.Clamp(SpotlightRadius, 30, 500) : 140
    };
}
public static class EffectOrder
{
    public static readonly string[] Keys = ["guide", "keystrokes", "magnifier", "spotlight", "highlight", "laser", "draw", "whiteboard"];
    public static string? Top(IEnumerable<string> keys) => Keys.FirstOrDefault(keys.Contains);
}
