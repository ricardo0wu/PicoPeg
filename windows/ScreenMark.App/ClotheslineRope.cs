using System;
using System.Windows;
using System.Windows.Media;
using ScreenMark.Studio;

namespace ScreenMark.App;

// Same cubic, travel delay and damping as ClotheslineHangLayout.swift. The
// rope is stationary in the viewport; only the cards use the scroll offset.
sealed class ClotheslineRope : FrameworkElement
{
    internal const double Duration = 2.2, Baseline = 16, CardWidth = 84, Step = 104;
    readonly Pen hemp = new(new LinearGradientBrush(new GradientStopCollection {
        new(PicoTheme.Paint("#DB8B6914").Color, 0), new(PicoTheme.Paint("#D4B896").Color, .25),
        new(PicoTheme.Paint("#E8D4B8").Color, .5), new(PicoTheme.Paint("#C4A574").Color, .75),
        new(PicoTheme.Paint("#DB8B6914").Color, 1) }, 0), 2.2);
    readonly Pen shade = new(PicoTheme.Paint("#30000000"), 3.6);
    readonly Brush nail = new RadialGradientBrush(PicoTheme.Paint("#F2DCBF").Color, PicoTheme.Paint("#B08353").Color)
        { GradientOrigin = new Point(.36, .32) };
    double strength, elapsed;
    internal void Move(double time, double amount)
    {
        elapsed = time; strength = amount; InvalidateVisual();
    }
    internal double Swing(double fraction)
    {
        if (strength == 0 || elapsed <= 0 || elapsed >= Duration) return 0;
        double x = Math.Clamp(fraction, 0, 1);
        double phase = (elapsed - .28 * (strength > 0 ? x : 1-x)) / (Duration - .28);
        if (phase <= 0 || phase >= 1) return 0;
        return strength * (1 - Math.Exp(-22 * phase)) * Math.Pow(1-phase, 2) * Math.Sin(4*Math.PI*phase);
    }
    double Control(double x) => Math.Clamp(Width * .012, 6, 13) * 4 / 3 - 7 * Swing(x);
    internal double Y(double x)
    {
        double t = Math.Clamp(x / Width, 0, 1);
        return Baseline + 3*t*(1-t)*((1-t)*Control(.2) + t*Control(.8));
    }
    protected override void OnRender(DrawingContext dc)
    {
        if (!double.IsFinite(Width) || Width < 1) return;
        var curve = new StreamGeometry();
        using (var ctx = curve.Open())
        {
            ctx.BeginFigure(new Point(0, Baseline), false, false);
            ctx.BezierTo(new Point(Width/3, Baseline + Control(.2)), new Point(2*Width/3, Baseline + Control(.8)),
                new Point(Width, Baseline), true, false);
        }
        dc.PushTransform(new TranslateTransform(0,2));
        dc.DrawGeometry(null, shade, curve);
        dc.Pop();
        dc.DrawGeometry(null, hemp, curve);
        foreach (double x in new[] { 0d, Width })
        {
            dc.DrawEllipse(shade.Brush, null, new Point(x, Baseline + 1.5), 4.5, 4.5);
            dc.DrawEllipse(nail, null, new Point(x, Baseline), 4, 4);
        }
    }
}
