using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace ScreenMark.Studio;

// Reference sizes are in logical points. Every symbol uses the same 24-unit canvas
// so a minus sign, circle, and pencil keep their relative weights at any DPI.
internal static class PicoTheme
{
    static readonly ResourceDictionary Theme = new()
    {
        Source = new Uri("/ScreenMark.Studio;component/PicoControls.xaml", UriKind.Relative)
    };
    internal static Style Style(string name) => (Style)Theme[name];
    internal static SolidColorBrush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
    internal static readonly Brush Ink = Paint("#EFEFF1"), Muted = Paint("#B2B2B6"),
        Accent = Paint("#007AFF"), Gold = Paint("#D4AF79"), Green = Paint("#4CD964"),
        Edge = Paint("#36FFFFFF"), Divider = Paint("#24FFFFFF"), Surface = Paint("#F51D1D1E"),
        Over = Paint("#26FFFFFF"), Pane = Paint("#28282A");
    internal static readonly FontFamily Typeface = new("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
    internal static readonly string[] Colors = ["#FFFF3B30", "#FF0A84FF", "#FF34C759", "#FFFFCC00", "#FFAF52DE"];
    internal static readonly (string Key, string En, string Zh)[] Tools = [
        ("V","Select","选择"), ("F","Pen","画笔"), ("H","Highlight","荧光笔"), ("L","Line","直线"),
        ("A","Arrow","箭头"), ("R","Rectangle","矩形"), ("C","Ellipse","椭圆"), ("M","Mosaic","马赛克"),
        ("B","Blur","模糊"), ("N","Number","编号"), ("T","Text","文字"), ("E","Erase","橡皮")
    ];

    internal static DropShadowEffect Shadow(double blur = 12, double depth = 3, double opacity = .32)
        => new() { Color = System.Windows.Media.Colors.Black, BlurRadius = blur, ShadowDepth = depth,
            Direction = 270, Opacity = opacity, RenderingBias = RenderingBias.Quality };

    internal static Border Panel(UIElement child, double radius = 21, double horizontal = 10, double vertical = 6)
        => new() { Background = Surface, BorderBrush = Edge, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(radius), Padding = new Thickness(horizontal, vertical, horizontal, vertical),
            Child = child, SnapsToDevicePixels = true, UseLayoutRounding = true };

    internal static Border Rule(double height = 20) => new()
    {
        Width = 1, Height = height, Background = Divider, Margin = new Thickness(5, 0, 5, 0),
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };

    internal static Button Button(string label, FrameworkElement visual, Action handler, string? hint = null)
    {
        var button = new Button { Content = label, Tag = visual, ToolTip = hint ?? label, Style = Style("IconButton") };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => handler();
        return button;
    }

    internal static Button Icon(string key, string label, Action handler, Brush? color = null,
        double size = 17, string? hint = null) => Button(label, Symbol(key, color, size), handler, hint);

    internal static Button Caption(string label, Action handler, Brush? background = null, string? icon = null)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        if (icon != null)
        {
            var symbol = Symbol(icon, Ink, 15);
            symbol.Margin = new Thickness(0,0,5,0);
            stack.Children.Add(symbol);
        }
        stack.Children.Add(new TextBlock { Text = label, FontFamily = Typeface, FontWeight = FontWeights.Medium,
            FontSize = 12, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        var button = Button(label, stack, handler);
        button.Width = double.NaN;
        button.Padding = new Thickness(11, 0, 11, 0);
        button.Background = background ?? Over;
        return button;
    }

    internal static Ellipse Swatch(string? value, bool selected, double diameter = 17)
    {
        Brush brush = value == null
            ? new LinearGradientBrush(new GradientStopCollection {
                new(Paint("#FF496F").Color,0), new(Paint("#FF9825").Color,.3), new(Paint("#FFE440").Color,.5),
                new(Paint("#58DDE2").Color,.72), new(Paint("#BD6AFF").Color,1) }, 45)
            : DocumentRenderer.Brush(value);
        return new Ellipse { Width = diameter, Height = diameter, Fill = brush,
            Stroke = selected ? Brushes.White : Paint("#33000000"), StrokeThickness = selected ? 2.2 : .8 };
    }

    static string Shape(string name) => name switch
    {
        "grip" => "M3 8H21 M3 12H21 M3 16H21",
        "V" => "M5 2 L19 15 H13 L16 21 13 22 10 15 5 19Z",
        "F" => "M2 15 C9 8 15 1 16 4 C18 7 5 17 8 20 C11 23 17 11 20 13 C22 15 16 20 19 21 L22 19",
        "H" => "M4 16 L15 3 Q17 1 19 3 L21 5 Q23 7 21 9 L9 20 3 21Z M6 14 L11 18 M3 23H21",
        "L" => "M4 20L20 4",
        "A" => "M4 20L20 4 M7 4H20V17",
        "R" => "M5 4H19 Q22 4 22 7V17 Q22 20 19 20H5 Q2 20 2 17V7 Q2 4 5 4Z",
        "C" => "M12 2 A10 10 0 1 0 12.01 2Z",
        "M" => "M3 3H21V21H3Z M12 3V21 M3 12H21",
        "B" => "M12 2 A6.3 6.3 0 1 0 12.01 2Z M7.5 9.5 A6.3 6.3 0 1 0 7.51 9.5Z M16.5 9.5 A6.3 6.3 0 1 0 16.51 9.5Z",
        "N" => "M12 2 A10 10 0 1 0 12.01 2Z M10 10L12.5 8V16",
        "T" => "M2 8V6 Q2 4 4 4H20 Q22 4 22 6V8 M2 16V18Q2 20 4 20H20 Q22 20 22 18V16 M1 12H3 M21 12H23 M8 9H16 M12 9V16 M9.5 16H14.5",
        "E" => "M3 13L14 2Q15 1 16.5 2.5L22 8Q23 9 22 10L11 21Q10 22 8.5 21L3 15Q2 14 3 13Z M6 10L14 18",
        "pin" => "M8 3H16M9 3V9L5 14V15H19V14L15 9V3 M12 15V22",
        "hang" or "clothesline" => "M9.3 6A2.8 2.8 0 1 1 13.2 8.5Q12 9 12 10.5L2 17Q.5 19 3 19H21Q23.5 19 22 17L12 10.5",
        "qr" => "M2 7V2H7 M17 2H22V7 M22 17V22H17 M7 22H2V17 M6 6H10V10H6Z M14 6H18V10H14Z M6 14H10V18H6Z M14 14H15V16H18V18 M14 18H14.2 M18 13H18.2",
        "crop" or "capture" => "M5 2V17Q5 19 7 19H22 M2 5H17Q19 5 19 7V22",
        "fullScreen" => "M5 6H7L9 3H15L17 6H20Q23 6 23 9V17Q23 20 20 20H4Q1 20 1 17V9Q1 6 4 6Z M12 8.5A4.3 4.3 0 1 0 12.01 8.5Z M19 9H19.1",
        "save" => "M12 2V16 M6 10L12 16 18 10 M3 20H21",
        "copy" => "M10 3H17L21 7V15H17 M6 8H12L16 12V21H4V8Z M12 8V12H16 M17 3V7H21",
        "check" or "apply" => "M3 12L9 18L21 5",
        "cancel" or "close" => "M5 5L19 19 M19 5L5 19",
        "undo" => "M9 5L3 11L9 17 M4 11H15A5 5 0 0 1 15 21H11",
        "redo" => "M15 5L21 11L15 17 M20 11H9A5 5 0 0 0 9 21H13",
        "clear" => "M3 5H21 M9 5V2H15V5 M5 5L6 20Q6 22 8 22H16Q18 22 18 20L19 5 M10 9V18 M14 9V18",
        "delete" => "M9 5H22V19H9L2 12Z M12 9L18 15 M18 9L12 15",
        "minus" or "sizeDown" => "M5 12H19",
        "plus" or "sizeUp" => "M5 12H19 M12 5V19",
        "zoomIn" => "M10 2A8 8 0 1 0 10.01 2Z M16 16L22 22 M6 10H14M10 6V14",
        "zoomOut" => "M10 2A8 8 0 1 0 10.01 2Z M16 16L22 22 M6 10H14",
        "magnifier" => "M10 2A8 8 0 1 0 10.01 2Z M16 16L22 22",
        "highlight" => "M12 2V5 M2 12H5 M5 5L7 7 M19 5L17 7 M5 19L7 17 M10 10L21 14L16 16L14 21Z",
        "spotlight" => "M12 2A10 10 0 1 0 12.01 2Z M12 7A5 5 0 1 0 12.01 7Z",
        "laser" => "M3 19L13 9L16 12L6 22Z M17 7L22 2 M16 4V2 M20 8H22",
        "togglePassthrough" => "M4 18A10 10 0 1 1 22 12 M8 16A6 6 0 1 1 18 11 M12 12L14 22L16 18L20 17Z",
        "whiteboard" => "M4 17L2 6Q2 4 4 4L16 2Q18 2 18 5 M9 8H20Q22 8 22 10V19Q22 21 20 21H9Q7 21 7 19V10Q7 8 9 8Z",
        "recordRegion" => "M12 2A10 10 0 1 0 12.01 2Z",
        "guide" => "M12 2A10 10 0 1 0 12.01 2Z M9 9A3 3 0 1 1 13 12Q12 12.5 12 14 M12 17H12.1",
        "preferences" => "M10 2H14L14.7 4.8L16.4 5.5L19 4.2L21.8 7L20.5 9.6L21.2 11.3L23 12V15L20.5 15.7L19.7 17.4L20.6 19.3L18 21.7L15.6 20.5L14 21L13.5 23H10L9.3 20.7L7.6 20L5 21.2L2.3 18.5L3.6 16L3 14.3L1 13.5V10L3.3 9.3L4 7.6L2.9 5.5L5.6 2.9L8 4.2L9.5 3.8Z M12 8.4A4 4 0 1 0 12.01 8.4Z",
        "beautify" => "M3 19L14 8L17 11L6 22Z M11 11L14 14 M6 2V8M3 5H9 M19 1V7M16 4H22 M19 15V21M16 18H22",
        "keystrokes" => "M3 5H21Q23 5 23 7V17Q23 19 21 19H3Q1 19 1 17V7Q1 5 3 5Z M5 9H5.3 M9 9H9.3 M13 9H13.3 M17 9H17.3 M5 12H5.3 M9 12H9.3 M13 12H13.3 M17 12H17.3 M8 15H16",
        "left" => "M15 5L8 12L15 19", "right" => "M9 5L16 12L9 19",
        "up" => "M5 15L12 8L19 15", "down" => "M5 9L12 16L19 9",
        "more" => "M4 12H4.01 M12 12H12.01 M20 12H20.01",
        "folder" => "M2 6Q2 4 4 4H9L11 6H20Q22 6 22 8V18Q22 20 20 20H4Q2 20 2 18Z M3 10H21",
        "collect" => "M7 3L2 6V11L6 10V21H18V10L22 11V6L17 3Q12 9 7 3Z",
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown PicoPeg symbol")
    };

    internal static FrameworkElement Symbol(string name, Brush? color = null, double size = 17)
    {
        var canvas = new Canvas { Width = 24, Height = 24, IsHitTestVisible = false };
        if (name == "dismiss")
        {
            canvas.Children.Add(new Ellipse { Width = 24, Height = 24, Fill = Ink });
            name = "close";
            color = Surface;
            size = 14;
            canvas.Children.Add(new Path { Data = Geometry.Parse("M8.5 8.5L15.5 15.5 M8.5 15.5L15.5 8.5"),
                Stroke = color, StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        }
        else
        {
            var ink = color ?? name switch { "hang" or "clothesline" => Gold, "recordRegion" => Paint("#FF514A"),
                "check" => Green, "grip" => Paint("#929296"), _ => Ink };
            var geometry = Geometry.Parse(Shape(name));
            geometry.Freeze();
            canvas.Children.Add(new Path { Data = geometry, Stroke = ink, Fill = name == "V" ? ink : null,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, StrokeThickness = name == "more" ? 3.6 : name == "V" ? 1.1 : 1.95 });
            if (name == "recordRegion")
            {
                var dot = new Ellipse { Width = 12, Height = 12, Fill = ink };
                Canvas.SetLeft(dot, 6); Canvas.SetTop(dot, 6); canvas.Children.Add(dot);
            }
        }
        return new Viewbox { Width = size, Height = size, Child = canvas, VerticalAlignment = VerticalAlignment.Center };
    }
}
