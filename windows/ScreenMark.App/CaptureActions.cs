using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
namespace ScreenMark.App;
sealed class CaptureActions : Window
{
    readonly WrapPanel bar = new();
    bool closing, outputBusy;
    void Dismiss()
    {
        if (closing) return;
        closing = true;
        Close();
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        closing = true;
        base.OnClosing(e);
        if (e.Cancel) closing = false;
    }

    public CaptureActions(BitmapSource image, Func<BitmapSource, string, bool> act, Action edit)
    {
        Title = "ScreenMark";
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Width = Math.Min(600, Math.Max(280, SystemParameters.WorkArea.Width - 30));
        SizeToContent = SizeToContent.Height;
        Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 33, 43));
        Foreground = System.Windows.Media.Brushes.White;
        var panel = new StackPanel { Margin = new Thickness(10) };
        panel.Children.Add(new Image { Source = image, MaxWidth = 550, MaxHeight = 300 });
        panel.Children.Add(bar);
        void Add(string title, Action action, bool dismiss = true)
        {
            var button = new Button
            {
                Content = title, Foreground = System.Windows.Media.Brushes.White,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(43, 54, 70)),
                BorderThickness = new Thickness(0), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(3)
            };
            button.Click += (_, _) =>
            {
                if (closing || outputBusy) return;
                if (dismiss) Dismiss();
                action();
            };
            bar.Children.Add(button);
        }
        void Output(string action)
        {
            // A save dialog deactivates the popup. Keep the original image alive until the host accepts it.
            outputBusy = true;
            try
            {
                Hide();
                if (act(image, action)) Dismiss();
            }
            finally
            {
                if (!closing)
                {
                    Show();
                    Activate();
                }
                outputBusy = false;
            }
        }
        Add(Ui.T("编辑", "Edit"), edit);
        foreach (var action in new[] { "copy", "save", "pin", "hang" })
            Add(Ui.Action(action), () => Output(action), dismiss: false);
        void Notify(string text, string title) => System.Windows.MessageBox.Show(this, text, title);
        void CopyText(string text) => System.Windows.Clipboard.SetText(text);
        Add(Ui.T("二维码", "Barcode"), async () => await RecognizeAsync(
            () => Task.FromResult(ReadBarcode(image)), false, CopyText, Notify), dismiss: false);
        Add("OCR", async () => await RecognizeAsync(
            () => ReadOcrAsync(image), true, CopyText, Notify), dismiss: false);
        Content = panel;
        Deactivated += (_, _) => { if (!outputBusy) Dismiss(); };
        KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Dismiss(); };
    }

    internal async Task RecognizeAsync(Func<Task<string?>> read, bool ocr, Action<string> copy, Action<string, string> notify)
    {
        if (closing || outputBusy) return;
        outputBusy = true;
        bar.IsEnabled = false;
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
            notify(text, ocr ? "ScreenMark OCR" : Title);
            Dismiss();
        }
        catch (Exception error)
        {
            if (!closing) notify(error.Message, Title);
        }
        finally
        {
            outputBusy = false;
            bar.IsEnabled = true;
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
