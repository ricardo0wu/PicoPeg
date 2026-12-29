using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenMark.Studio;
using Rectangle = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace ScreenMark.App;

// A single non-chrome HWND keeps the captured pixels at their original desktop
// coordinates. The editor, outline and HUD have separate visual trees: the
// exported bitmap comes only from the document, never from this overlay.
sealed class CaptureActions : EditorWindow
{
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);

    readonly Canvas overlay = new() { Background = PicoTheme.Paint("#55000000"), ClipToBounds = true };
    readonly Border outline = new() { BorderThickness = new Thickness(1.5), BorderBrush = PicoTheme.Paint("#3BB7FF"),
        IsHitTestVisible = false, SnapsToDevicePixels = true };
    readonly Border dimensions;
    readonly Border styles;
    readonly Rectangle? bounds;
    readonly Rectangle monitor, desktop;
    readonly (int PixelWidth, int PixelHeight, double DpiX) snapshot;
    bool closing;
    internal Button ActionButton(string key) => Actions[key];

    public CaptureActions(BitmapSource image, Func<BitmapSource, string, bool> act, Rectangle? bounds = null,
        StudioController? studio = null, Action? record = null, bool editing = false, bool reannotate = false)
        : base(image, (bitmap, key) => key == "cancel" || act(bitmap, key), Ui.Chinese,
            () => studio?.CurrentPreferences ?? new Preferences(), persistPreferences: studio == null ? null : studio.SavePreferences,
            testMode: bounds == null || studio?.IsTestSession == true, inline: true)
    {
        this.bounds = bounds;
        snapshot = (image.PixelWidth, image.PixelHeight, image.DpiX);
        Title = "PicoPeg";
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        Topmost = bounds.HasValue && studio?.IsTestSession != true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        if (bounds is Rectangle selection && studio?.IsTestSession != true)
        {
            monitor = Screen.FromRectangle(selection).Bounds;
            desktop = Rectangle.Union(monitor, selection);
            SourceInitialized += (_, _) => SetWindowPos(new WindowInteropHelper(this).Handle, Topmost ? new IntPtr(-1) : IntPtr.Zero,
                desktop.X, desktop.Y, desktop.Width, desktop.Height, 0x10);
        }
        else
        {
            this.bounds = null;
            // Standalone previews use a bounded window over a synthetic document.
            Width = Math.Min(960, SystemParameters.WorkArea.Width);
            Height = Math.Min(460, SystemParameters.WorkArea.Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        dimensions = PicoTheme.Panel(new TextBlock { Text = $"{image.PixelWidth} × {image.PixelHeight}",
            FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }, 6, 7, 3);
        dimensions.IsHitTestVisible = false;
        ToolbarSurface.Effect = PicoTheme.Shadow();
        styles = PicoTheme.Panel(StyleRow, 10, 7, 4);
        styles.Effect = PicoTheme.Shadow();
        StatusView.Background = PicoTheme.Surface;
        StatusView.Foreground = PicoTheme.Ink;
        StatusView.Padding = new Thickness(8,4,8,4);
        StatusView.Visibility = Visibility.Collapsed;
        DrawingSurface.ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(DrawingSurface, BitmapScalingMode.NearestNeighbor);
        foreach (var element in new FrameworkElement[] { DrawingSurface, outline, dimensions, ToolbarSurface, styles, StatusView })
            overlay.Children.Add(element);
        Content = overlay;
        if (record == null) Actions["recordRegion"].Visibility = Visibility.Collapsed;
        if (reannotate)
        {
            var accept = Actions["copy"];
            accept.ToolTip = Ui.T("应用到原贴图 (Enter)", "Apply to original pin (Enter)");
            System.Windows.Automation.AutomationProperties.SetName(accept, Ui.T("应用", "Apply"));
            accept.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) { e.Handled = true; RunAction("apply"); } };
            AcceptAction = "apply";
        }
        RegionAction += key =>
        {
            if (key == "recordRegion") { Close(); record?.Invoke(); }
            else StartRecognition(key == "ocr");
        };
        Loaded += (_, _) => ArrangeCapture();
        SizeChanged += (_, _) => ArrangeCapture();
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(ArrangeCapture);
        DrawingSurface.SizeChanged += (_, _) => ArrangeCapture();
        ToolbarChanged += ArrangeCapture;
        StatusView.IsVisibleChanged += (_, _) => { if (StatusView.IsVisible) ArrangeCapture(); };
        overlay.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource == overlay && !Recognizing && !IsOutputBusy) Close();
        };
        DrawingSurface.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2 || CurrentTool != "V" || HasMarks) return;
            e.Handled = true;
            RunAction(AcceptAction);
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || EditingText || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
            if (Recognizing) { if (e.Key == Key.Escape) Close(); e.Handled = true; return; }
            if ((Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Enter) ||
                (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C)) { e.Handled = true; RunAction(e.Key == Key.Enter ? AcceptAction : "copy"); }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S) { e.Handled = true; RunAction("save"); }
        };
        Closed += (_, _) => closing = true;
        if (editing) ChooseTool("F");
    }

    internal static Point PlaceBar(Rect region, Rect screen, Size bar, double gap = 10)
    {
        double x = region.Right - bar.Width;
        if (x < screen.Left + gap) x = region.Left;
        x = Math.Clamp(x, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - gap - bar.Width));
        double y = region.Bottom + gap;
        if (y + bar.Height > screen.Bottom - gap)
        {
            y = region.Top - gap - bar.Height;
            if (y < screen.Top + gap) y = region.Bottom - bar.Height - gap;
        }
        return new Point(Math.Round(x), Math.Round(Math.Clamp(y, screen.Top + gap,
            Math.Max(screen.Top + gap, screen.Bottom - bar.Height - gap))));
    }

    static void Place(FrameworkElement child, double x, double y)
    {
        Canvas.SetLeft(child, x);
        Canvas.SetTop(child, y);
    }

    void ArrangeCapture()
    {
        if (!IsLoaded || closing || ActualWidth < 1 || ActualHeight < 1) return;
        Rect region, screen;
        if (bounds is Rectangle selection)
        {
            Rect Local(Rectangle r) => new(PointFromScreen(new Point(r.Left, r.Top)), PointFromScreen(new Point(r.Right, r.Bottom)));
            screen = Local(monitor);
            region = Local(selection);
        }
        else
        {
            screen = new Rect(0,0,ActualWidth,ActualHeight);
            var factor = Math.Min(96/Math.Max(96,snapshot.DpiX), Math.Min((ActualWidth - 60) / snapshot.PixelWidth, (ActualHeight - 142) / snapshot.PixelHeight));
            double w = snapshot.PixelWidth * factor, h = snapshot.PixelHeight * factor;
            region = new Rect((ActualWidth - w)/2, (ActualHeight - h)/2 - 20, w, h);
        }
        // Beautify can change the document's dimensions. Fit its preview while
        // retaining the native export size and pointer coordinates of the canvas.
        double scale = Math.Min(region.Width / DrawingSurface.Width, region.Height / DrawingSurface.Height);
        if (DrawingSurface.LayoutTransform is not ScaleTransform old || Math.Abs(old.ScaleX - scale) > .00001)
            DrawingSurface.LayoutTransform = new ScaleTransform(scale, scale);
        Place(DrawingSurface, region.X + (region.Width - DrawingSurface.Width * scale)/2,
            region.Y + (region.Height - DrawingSurface.Height * scale)/2);
        Place(outline, region.Left - 1.5, region.Top - 1.5);
        outline.Width = region.Width + 3; outline.Height = region.Height + 3;
        dimensions.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Place(dimensions, Math.Clamp(region.Left, screen.Left + 4, Math.Max(screen.Left+4, screen.Right-dimensions.DesiredSize.Width-4)),
            region.Top > screen.Top + 32 ? region.Top - 29 : region.Top + 7);
        double available = Math.Max(120, screen.Width - 20);
        ToolbarSurface.MaxWidth = available < 767 ? Math.Min(408, available) : available;
        ToolbarSurface.Measure(new Size(ToolbarSurface.MaxWidth, double.PositiveInfinity));
        styles.Visibility = CurrentTool is "V" or "E" ? Visibility.Collapsed : Visibility.Visible;
        styles.Measure(new Size(screen.Width, double.PositiveInfinity));
        var size = ToolbarSurface.DesiredSize;
        var lineHeight = size.Height + (styles.IsVisible ? styles.DesiredSize.Height + 6 : 0);
        Point pos = PlaceBar(region, screen, new Size(size.Width, lineHeight));
        Place(ToolbarSurface, pos.X, pos.Y);
        Place(styles, pos.X + size.Width - styles.DesiredSize.Width, pos.Y + size.Height + 6);
        StatusView.MaxWidth = Math.Max(100, screen.Width - 32);
        StatusView.Visibility = string.IsNullOrWhiteSpace(StatusView.Text) ? Visibility.Collapsed : Visibility.Visible;
        Place(StatusView, screen.Left + 16, screen.Top + 12);
    }

    async void StartRecognition(bool ocr)
    {
        if (closing || Recognizing) return;
        void Notify(string text, string title) => MessageBox.Show(this, text, title);
        await RecognizeAsync(() =>
        {
            var image = Flatten();
            if (!image.IsFrozen) image = (BitmapSource)image.GetAsFrozen();
            return ocr ? Task.Run(() => ReadOcrAsync(image)) : Task.Run(() => ReadBarcode(image));
        }, ocr, Clipboard.SetText, Notify);
    }

    internal async Task RecognizeAsync(Func<Task<string?>> read, bool ocr, Action<string> copy, Action<string, string> notify)
    {
        if (closing || Recognizing || IsOutputBusy) return;
        Recognizing = true;
        ToolbarSurface.IsEnabled = styles.IsEnabled = DrawingSurface.IsEnabled = false;
        try
        {
            var text = await read();
            if (closing) return;
            if (string.IsNullOrWhiteSpace(text))
            {
                notify(ocr ? Ui.T("未识别到文字", "No text found") : Ui.T("未检测到条码", "No barcode found"), Title);
                return;
            }
            if (ocr) copy(text);
            notify(text, ocr ? "PicoPeg OCR" : Title);
            if (!closing) Close();
        }
        catch (Exception error)
        {
            if (!closing) notify(error.Message, Title);
        }
        finally
        {
            Recognizing = false;
            ToolbarSurface.IsEnabled = styles.IsEnabled = DrawingSurface.IsEnabled = true;
        }
    }

    static string? ReadBarcode(BitmapSource image)
    {
        var gray = new FormatConvertedBitmap(image, System.Windows.Media.PixelFormats.Gray8, null, 0);
        var pixels = new byte[checked(gray.PixelWidth * gray.PixelHeight)];
        gray.CopyPixels(pixels, gray.PixelWidth, 0);
        return ScreenMark.Core.Barcodes.Decode(pixels, gray.PixelWidth, gray.PixelHeight);
    }

    static async Task<string?> ReadOcrAsync(BitmapSource image)
    {
        var temp = Path.Combine(DataPaths.IsolatedRoot ?? Path.GetTempPath(), Guid.NewGuid() + ".png");
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(temp)) encoder.Save(stream);
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(temp);
            using var input = await file.OpenAsync(Windows.Storage.FileAccessMode.Read);
            var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(input);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
            var engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages()
                ?? throw new InvalidOperationException(Ui.T("请在 Windows 设置中安装文字识别语言包。", "Install an OCR language in Windows Settings."));
            return (await engine.RecognizeAsync(bitmap)).Text;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
