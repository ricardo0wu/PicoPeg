using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenMark.Studio;

namespace ScreenMark.App;

sealed class Pin : Window
{
    readonly Border photo = new() { BorderThickness = new Thickness(.75), BorderBrush = PicoTheme.Paint("#28000000"),
        CornerRadius = new CornerRadius(10), Effect = PicoTheme.Shadow(15, 4, .3) };
    readonly Border actions, opacityBar;
    readonly TextBlock percent = new() { Width = 38, FontSize = 11, FontWeight = FontWeights.SemiBold,
        Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
    readonly Slider alpha = new() { Minimum = .1, Maximum = 1, Value = 1, Width = 115, IsMoveToPointEnabled = true,
        VerticalAlignment = VerticalAlignment.Center, SmallChange = .05, LargeChange = .1 };
    readonly StudioController studio;
    readonly Func<BitmapSource,string,bool> complete;
    readonly Thumb grip;
    const double Gutter = 14;
    bool closed;
    CaptureActions? editor;
    public BitmapSource Source { get; private set; }

    public Pin(BitmapSource image, StudioController studio, Func<BitmapSource,string,bool> complete)
    {
        this.studio = studio; this.complete = complete;
        Source = image; Title = "PicoPeg";
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        Topmost = true; AllowsTransparency = true; ShowInTaskbar = false; Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = PicoTheme.Typeface;
        var root = new Grid { Margin = new Thickness(Gutter) };
        var view = new Grid { Background = Brushes.Transparent };
        view.Children.Add(photo);
        view.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2) { Edit(); return; }
            if (e.LeftButton == MouseButtonState.Pressed)
                try { DragMove(); } catch (InvalidOperationException) { }
        };
        view.MouseWheel += (_, e) => { ResizePhoto((Width - 2*Gutter) * (e.Delta > 0 ? 1.1 : 1/1.1)); e.Handled = true; };
        root.Children.Add(view);
        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (string key in new[] { "copy", "save", "hang", "close" })
        {
            var button = PicoTheme.Icon(key, key == "close" ? Ui.T("关闭贴图", "Close pin") : Ui.Action(key),
                () => Output(key), key == "hang" ? PicoTheme.Gold : Brushes.White, 15);
            button.Width = 23; button.Height = 22;
            strip.Children.Add(button);
        }
        actions = PicoTheme.Panel(strip, 14, 3, 1);
        actions.Background = PicoTheme.Paint("#A328282A");
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        actions.VerticalAlignment = VerticalAlignment.Top;
        actions.Margin = new Thickness(6);
        root.Children.Add(actions);
        alpha.Style = PicoTheme.Style("OpacitySlider");
        alpha.ToolTip = Ui.T("透明度", "Opacity");
        alpha.ValueChanged += (_, _) => { photo.Opacity = alpha.Value; percent.Text = alpha.Value.ToString("0%"); };
        percent.Text = "100%";
        var opacity = new StackPanel { Orientation = Orientation.Horizontal };
        opacity.Children.Add(alpha); opacity.Children.Add(percent);
        opacityBar = PicoTheme.Panel(opacity, 11, 8, 1);
        opacityBar.Background = actions.Background;
        opacityBar.HorizontalAlignment = HorizontalAlignment.Center;
        opacityBar.VerticalAlignment = VerticalAlignment.Bottom;
        opacityBar.Margin = new Thickness(0,0,0,7);
        root.Children.Add(opacityBar);
        grip = new Thumb { Style = PicoTheme.Style("Corner"), Width = 16, Height = 16,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.SizeNWSE };
        grip.DragDelta += (_, e) => ResizePhoto(Width - 2*Gutter + e.HorizontalChange);
        root.Children.Add(grip);
        Content = root;
        root.MouseEnter += (_, _) => ShowControls(true);
        root.MouseLeave += (_, _) => { if (!IsMouseCaptureWithin) ShowControls(false); };
        root.LostMouseCapture += (_, _) => ShowControls(root.IsMouseOver);
        SizeChanged += (_, _) => ShowControls(root.IsMouseOver);
        ShowControls(false);
        int maxWidth = Math.Min(740, image.PixelWidth);
        ResizePhoto(Math.Min(maxWidth, 520d * image.PixelWidth / image.PixelHeight));
        RenderPhoto();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.C or Key.S)
            { Output(e.Key == Key.C ? "copy" : "save"); e.Handled = true; }
        };
        var menu = new ContextMenu();
        void Add(string title, Action action)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Add(Ui.T("重新标注", "Annotate"), Edit);
        foreach (var action in new[] { "copy", "save", "hang" }) Add(Ui.Action(action), () => Output(action));
        menu.Items.Add(new Separator());
        foreach (double value in new[] { 1d, .75, .5, .25 })
            Add(Ui.T("透明度", "Opacity") + " " + value.ToString("0%"), () => alpha.Value = value);
        ContextMenu = menu;
        Closed += (_, _) => { closed = true; editor?.Close(); photo.Background = null; };
    }

    internal void ShowControls(bool visible)
    {
        grip.Visibility = actions.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        opacityBar.Visibility = visible && Width >= 215 && Height >= 105 ? Visibility.Visible : Visibility.Collapsed;
    }

    void ResizePhoto(double value)
    {
        double ratio = (double)Source.PixelHeight / Source.PixelWidth;
        double limit = Math.Min(SystemParameters.WorkArea.Width - 2*Gutter, (SystemParameters.WorkArea.Height - 2*Gutter) / ratio);
        double width = Math.Clamp(value, Math.Min(135, limit), limit);
        Width = Math.Max(130, width) + 2*Gutter;
        Height = Math.Max(56, width * ratio) + 2*Gutter;
    }

    void RenderPhoto()
    {
        photo.Background = new ImageBrush(Source) { Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
    }

    void Output(string action)
    {
        if (action == "close" || (complete(Source, action) && action == "hang")) Close();
    }

    internal void Edit()
    {
        if (editor != null) { editor.Activate(); return; }
        Point a = photo.PointToScreen(new Point()), b = photo.PointToScreen(new Point(photo.ActualWidth, photo.ActualHeight));
        var bounds = System.Drawing.Rectangle.FromLTRB((int)a.X, (int)a.Y, (int)b.X, (int)b.Y);
        bool replaced = false;
        editor = new CaptureActions(Source, (next, action) =>
        {
            if (action == "apply")
            {
                Source = next; ResizePhoto(Width - 2*Gutter); RenderPhoto(); return true;
            }
            return replaced = complete(next, action);
        }, bounds, studio, editing: true, reannotate: true);
        editor.Closed += (_, _) =>
        {
            editor = null;
            if (closed) return;
            if (replaced) Close();
            else Show();
        };
        Hide();
        try { editor.Show(); editor.Activate(); }
        catch { editor?.Close(); if (!closed) Show(); throw; }
    }
}
