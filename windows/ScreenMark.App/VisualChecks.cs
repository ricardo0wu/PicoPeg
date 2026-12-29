using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenMark.Studio;

namespace ScreenMark.App;

static partial class SelfTest
{
    static async System.Threading.Tasks.Task CheckPinRecovery(StringBuilder report)
    {
        var cache = new PinRecovery();
        if (cache.HasImage || await cache.RestoreAsync() != null) throw new InvalidOperationException("Unexpected pin recovery data");
        var image = new RenderTargetBitmap(800, 480, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawRectangle(Brushes.Red, null, new Rect(0, 0, 120, 120));
        image.Render(visual); image.Freeze();
        var pending = cache.RememberAsync(image);
        if (!cache.HasImage || await cache.RestoreAsync() == null) throw new InvalidOperationException("Missing immediate pin recovery");
        await pending;
        var restored = await cache.RestoreAsync();
        if (restored == null || ReferenceEquals(image, restored) || !restored.IsFrozen ||
            restored.PixelWidth != 800 || restored.PixelHeight != 480)
            throw new InvalidOperationException("Recovery retained the full render surface or changed its size");
        var pixels = new byte[800 * 480 * 4];
        new FormatConvertedBitmap(restored, PixelFormats.Pbgra32, null, 0).CopyPixels(pixels, 800*4, 0);
        if (pixels[2] != 255 || pixels[3] != 255 || pixels[^1] != 0) throw new InvalidOperationException("Recovery lost color or alpha");
        var next = new RenderTargetBitmap(30, 20, 96, 96, PixelFormats.Pbgra32); next.Freeze();
        var stale = cache.RememberAsync(image);
        await cache.RememberAsync(next);
        await stale;
        if ((await cache.RestoreAsync())?.PixelWidth != 30) throw new InvalidOperationException("Stale pin replaced latest close");
        report.AppendLine("PASS in-memory pin recovery releases large surfaces and preserves color, alpha and latest close");
    }

    static void CheckPixelTransfer(StringBuilder report)
    {
        BitmapSource converted;
        using (var test = new System.Drawing.Bitmap(5, 3, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        {
            test.SetPixel(0, 0, System.Drawing.Color.Red);
            test.SetPixel(4, 2, System.Drawing.Color.Blue);
            converted = CapturePixels.FromBitmap(test);
            test.SetPixel(0, 0, System.Drawing.Color.Black);
        }
        if (!converted.IsFrozen || converted is BitmapImage || converted.Format != PixelFormats.Bgr32)
            throw new InvalidOperationException("Capture went through a compressed image instead of a detached pixel buffer");
        var pixels = new byte[5 * 3 * 4];
        converted.CopyPixels(pixels, 20, 0);
        if (converted.PixelWidth != 5 || converted.PixelHeight != 3 || pixels[2] != 255 || pixels[56] != 255 ||
            pixels[0] != 0 || pixels[58] != 0)
            throw new InvalidOperationException("Detached frame has incorrect stride, color order or lifetime");
        report.AppendLine("PASS direct opaque capture buffers, color, orientation and independent lifetime");
    }

    // Render our own native controls on the dispatcher. This fixture never
    // takes a desktop screenshot or reads the user's settings or clipboard.
    static void CheckCapturePreview(HostPreferences prefs, string directory, string language)
    {
        var fixture = new RenderTargetBitmap((int)(prefs.ActualWidth*2), 520, 192, 192, PixelFormats.Pbgra32);
        fixture.Render((FrameworkElement)prefs.Content);
        fixture.Freeze();
        var popup = new CaptureActions(fixture, (_,_) => throw new InvalidOperationException("Unexpected output"),
            record: () => throw new InvalidOperationException("Unexpected recording")) { ShowActivated = false };
        try
        {
            popup.Show(); popup.UpdateLayout();
            popup.ChooseTool("A"); popup.ChooseColor(PicoTheme.Colors[1]);
            popup.AddTestMark(new Mark("A", [new(1010, 424), new(1240, 398)], PicoTheme.Colors[1], 8));
            popup.UpdateLayout();
            Snapshot(popup, Path.Combine(directory, $"in-place-{language}.png"), 2);
        }
        finally { popup.Close(); }
    }

    static void CheckVisualParity(BitmapSource image, string directory, StringBuilder report)
    {
        CheckPixelTransfer(report);
        using (var icon = App.LoadTrayIcon())
        using (var bitmap = icon.ToBitmap())
        {
            if (icon.Width < 16 || bitmap.GetPixel(bitmap.Width/2,bitmap.Height/2).A == 0)
                throw new InvalidOperationException("Empty tray icon");
            bitmap.Save(Path.Combine(directory,"tray-icon.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        var size = new Size(765,42);
        var screen = new Rect(-1440,-150,1440,900);
        foreach (var selection in new[] { new Rect(-1350,-30,300,150), new Rect(-870,590,860,150), screen })
        {
            var at = CaptureActions.PlaceBar(selection,screen,size);
            var bar = new Rect(at,size);
            if (!screen.Contains(bar) || (selection != screen && selection.IntersectsWith(bar)))
                throw new InvalidOperationException("Capture bar overlaps selection or left-hand monitor edge");
        }
        report.AppendLine("PASS embedded tray icon and capture HUD placement above, below and inside the screen");
        var monitor = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
        var location = new System.Drawing.Rectangle(monitor.Left + (monitor.Width-image.PixelWidth)/2,
            monitor.Top + (monitor.Height-image.PixelHeight)/2, image.PixelWidth, image.PixelHeight);
        var liveLayout = new CaptureActions(image, (_,_) => false, location) { ShowActivated=false, Topmost=false };
        try
        {
            liveLayout.Show(); liveLayout.UpdateLayout();
            static Rect Pixels(FrameworkElement element) => new(element.PointToScreen(new Point()),
                element.PointToScreen(new Point(element.ActualWidth,element.ActualHeight)));
            var bounds = Pixels(liveLayout.DrawingSurface);
            var screenPixels = Pixels(liveLayout);
            var tools = Pixels(liveLayout.ToolbarSurface);
            if (Math.Abs(bounds.Left-location.X)>1 || Math.Abs(bounds.Top-location.Y)>1 ||
                Math.Abs(bounds.Width-image.PixelWidth)>1 || Math.Abs(bounds.Height-image.PixelHeight)>1 ||
                Math.Abs(screenPixels.Width-monitor.Width)>1 || Math.Abs(screenPixels.Height-monitor.Height)>1 ||
                !screenPixels.Contains(tools) || bounds.IntersectsWith(tools))
                throw new InvalidOperationException($"Incorrect native capture layout: {bounds}, {screenPixels}, {tools}, expected {location}");
            report.AppendLine($"PASS native monitor {screenPixels.Width} x {screenPixels.Height} and 1:1 in-place pixel placement of a synthetic image");
        }
        finally { liveLayout.Close(); }
        var rope = new ClotheslineRope { Width = 800 };
        if (Math.Abs(rope.Y(400)-25.6) > .01 || rope.Y(0)!=16 || rope.Y(800)!=16)
            throw new InvalidOperationException("Rope geometry");
        rope.Move(.21,.95);
        if (rope.Swing(0)==0 || rope.Swing(1)!=0 || rope.Y(0)!=16 || rope.Y(800)!=16)
            throw new InvalidOperationException("Breeze did not travel from a fixed endpoint");
        rope.Move(2.2,.95);
        if (rope.Swing(.5)!=0) throw new InvalidOperationException("Breeze did not settle");
        report.AppendLine("PASS rope geometry, delayed breeze and still endpoints");

        using var studio = new StudioController(true, new StudioTestInput { Frame = image, Width = 960, Height = 480 });
        var pin = new Pin(image, studio, (_,_) => throw new InvalidOperationException("Unexpected external output"))
            { Topmost = false, ShowActivated = false };
        static void Click(Button button)
        {
            if (!button.IsEnabled) throw new InvalidOperationException("Disabled action " + button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Escape(Window window)
        {
            var key = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            window.RaiseEvent(key);
        }
        try
        {
            Ui.Chinese = true;
            pin.Show(); pin.ShowControls(true); pin.UpdateLayout();
            if (pin.WindowStyle!=WindowStyle.None || !pin.AllowsTransparency) throw new InvalidOperationException("Pin has a title bar");
            Snapshot(pin,Path.Combine(directory,"pin-zh.png"));
            var mark = new Mark("A", [new PixelPoint(23,198), new PixelPoint(249,136)], "#FF0A84FF", 5);
            var original = pin.Source;
            for (int attempt=0; attempt<2; attempt++)
            {
                pin.Edit();
                var capture = Application.Current.Windows.OfType<CaptureActions>().Single();
                capture.UpdateLayout();
                if (capture.WindowStyle != WindowStyle.None || capture.ShowInTaskbar || capture.CurrentTool != "F")
                    throw new InvalidOperationException("Pin editor chrome or default tool");
                capture.ChooseTool("A");
                capture.AddTestMark(mark);
                if (!capture.HasUndo || !capture.HasMarks) throw new InvalidOperationException("Missing inline drawing");
                Click(capture.ActionButton("undo"));
                if (capture.HasMarks || !capture.HasRedo) throw new InvalidOperationException("Undo in capture");
                Click(capture.ActionButton("redo"));
                if (!capture.HasMarks) throw new InvalidOperationException("Redo in capture");
                if (attempt==0) Escape(capture);
                else Click(capture.ActionButton("copy"));
                if (!pin.IsVisible || capture.IsVisible || (attempt==0) != ReferenceEquals(pin.Source,original))
                    throw new InvalidOperationException("Re-annotation cancel or apply did not return to the original pin");
            }
            if (pin.Source.PixelWidth != image.PixelWidth || pin.Source.PixelHeight != image.PixelHeight)
                throw new InvalidOperationException("Pin output dimensions changed");
        }
        finally { pin.Close(); }
        report.AppendLine("PASS frameless pin, edit, undo/redo, Escape retains original, apply updates same pin and native resolution");

        var commands = new Dictionary<string,Action>();
        MainToolbar? host = null;
        commands["draw"] = () =>
        {
            studio.Toggle("draw");
            if (studio.IsActive("draw"))
                host!.TrackDrawing(Application.Current.Windows.OfType<EditorWindow>().Single());
        };
        foreach (var key in new[] { "capture","fullScreen","recordRegion","clothesline","guide","preferences","whiteboard","togglePassthrough" })
            commands[key] = () => throw new InvalidOperationException("Unexpected " + key);
        host = new MainToolbar(new(), commands, studio.IsActive, () => false, () => {}, studio: studio) { ShowActivated=false };
        try
        {
            host.Show(); host.UpdateLayout();
            var row = (WrapPanel)((Border)host.Content).Child;
            var arrow = row.Children.OfType<Button>().Single(b => Equals(b.ToolTip,"箭头 (A)"));
            Click(arrow);
            var editor = Application.Current.Windows.OfType<EditorWindow>().Single();
            if (editor.CurrentTool!="A" || editor.ToolbarSurface.IsVisible || arrow.Background!=PicoTheme.Accent)
                throw new InvalidOperationException("Toolbar did not create one drawing surface with arrow selected");
            editor.AddTestMark(new Mark("A", [new(5,5),new(15,20)], "#FFFF3B30", 3));
            Click(row.Children.OfType<Button>().Single(b=>Equals(b.Content,"撤销")));
            if (editor.HasMarks) throw new InvalidOperationException("Toolbar undo failed");
            Click(row.Children.OfType<Button>().Single(b=>Equals(b.Content,"重做")));
            if (!editor.HasMarks) throw new InvalidOperationException("Toolbar redo failed");
            host.UpdateLayout(); Snapshot(host,Path.Combine(directory,"toolbar-active.png"),2);
            if (!editor.ExecutePresentationCommand("toggleControls") || host.IsVisible) throw new InvalidOperationException("Hosted controls did not hide");
            if (!editor.ExecutePresentationCommand("toggleControls") || !host.IsVisible) throw new InvalidOperationException("Hosted controls did not recover");
            studio.Toggle("draw");
        }
        finally { host.CloseForExit(); Ui.Chinese=false; }
        report.AppendLine("PASS live toolbar arrow, single control strip, undo, redo and Ctrl+F10 hide/restore");
    }
}
