using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenMark.Studio;

// The region overlay, photo editor and desktop canvas operate on the same document.
// Only their window placement and available output destinations differ.
internal partial class EditorWindow
{
    internal Border ToolbarSurface { get; }
    internal Canvas DrawingSurface => surface;
    internal TextBlock StatusView => outputStatus;
    internal bool EditingText => text.IsVisible;
    internal string CurrentTool => tool;
    internal string CurrentColor => color;
    internal double CurrentWidth => width;
    internal bool HasUndo => history.CanUndo;
    internal bool HasRedo => history.CanRedo;
    internal bool HasMarks => history.Current.Marks.Length != 0;
    internal string AcceptAction { get; set; } = "copy";
    internal bool Recognizing { get; set; }
    internal event Action? ToolbarChanged;
    internal event Action<string>? RegionAction;
    internal readonly Dictionary<string, Button> Actions = new();
    readonly List<(Button Button, string? Value)> swatches = [];
    readonly StackPanel styleRow = new() { Orientation = Orientation.Horizontal };
    internal StackPanel StyleRow => styleRow;
    bool hosted;

    internal void SetHosted(bool active)
    {
        if (!desktop || hosted == active) return;
        hosted = active;
        UpdateToolbarVisibility();
    }

    void UpdateToolbarVisibility()
    {
        ToolbarSurface.Visibility = hosted || !ControlsVisible ? Visibility.Collapsed : Visibility.Visible;
        ToolbarChanged?.Invoke();
    }

    internal void ChooseTool(string key)
    {
        if (!toolButtons.ContainsKey(key) || Recognizing || output.Busy) return;
        CommitText();
        SelectTool(key);
    }

    internal BitmapSource Flatten()
    {
        CommitText();
        var result = HasMarks ? Render() : source;
        return beautify ? DocumentRenderer.Beautify(result, preferences()) : result;
    }

    internal void ApplyStroke(Preferences value)
    {
        color = value.Color; width = value.Width; RefreshToolbar();
    }
    internal void RestoreDrawingFocus()
    {
        if (!IsVisible || !IsEnabled) return;
        Activate();
        if (text.IsVisible) text.Focus();
    }

    internal void ChooseColor(string value)
    {
        color = value;
        if (text.IsVisible)
        {
            text.Foreground = DocumentRenderer.Brush(value);
            if (editingText != null) editingText = editingText with { Color = value };
        }
        SaveDrawingPreferences();
    }

    internal void RunAction(string key)
    {
        if (Recognizing || output.Busy || output.Done) return;
        switch (key)
        {
            case "undo": CommitText(); history.Undo(); selected = -1; Refresh(); break;
            case "redo": CommitText(); history.Redo(); selected = -1; Refresh(); break;
            case "delete": Delete(); break;
            case "clear":
                CommitText(); selected = -1;
                if (HasMarks) { history.Set(new Document([])); Refresh(); }
                break;
            case "beautify": CommitText(); beautify = !beautify; Refresh(); break;
            case "zoomOut": SetZoom(zoom / 1.25); break;
            case "zoomIn": SetZoom(zoom * 1.25); break;
            case "qr" or "ocr" or "recordRegion": RegionAction?.Invoke(key); break;
            case "cancel" or "copy" or "apply" or "save" or "hang" or "pin": Finish(key); break;
        }
    }

    void BuildEditingActions(WrapPanel bar)
    {
        void Add(string key, string english, string zh, string? symbol = null, string? hint = null)
        {
            string label = T(english, zh);
            var button = key == "ocr"
                ? PicoTheme.Button(label, new Border { CornerRadius = new CornerRadius(4), Background = PicoTheme.Ink,
                    Padding = new Thickness(3,1,3,1), Child = new TextBlock { Text = "OCR", FontSize = 10,
                        FontWeight = FontWeights.Bold, Foreground = PicoTheme.Surface } }, () => RunAction(key), hint)
                : PicoTheme.Icon(symbol ?? key, label, () => RunAction(inline && key == "copy" ? AcceptAction : key), hint: hint);
            if (key == "ocr") button.Width = 36;
            Actions[key] = button;
            bar.Children.Add(button);
        }

        var labels = chinese ? new[] { "红色", "蓝色", "绿色", "黄色", "紫色" }
                             : new[] { "Red", "Blue", "Green", "Yellow", "Purple" };
        for (int i = 0; i < PicoTheme.Colors.Length; i++)
        {
            string value = PicoTheme.Colors[i];
            var dot = PicoTheme.Button(labels[i], PicoTheme.Swatch(value, false), () => ChooseColor(value));
            dot.Width = 25;
            swatches.Add((dot, value));
            styleRow.Children.Add(dot);
        }
        var gradient = PicoTheme.Button(T("Gradient", "渐变"), PicoTheme.Swatch(null, false),
            () => ChooseColor(StrokeStyles.Next(color)));
        gradient.Width = 25;
        swatches.Add((gradient, null));
        styleRow.Children.Add(gradient);
        if (!inline)
        {
            // Additional neutral and legacy colors are still available next to the five favorites.
            var colors = new ComboBox
            {
                Style = PicoTheme.Style("Choice"), Width = 47, Margin = new Thickness(2,0,2,0),
                ToolTip = T("Other ink colors", "其他颜色")
            };
            foreach (var ink in new[] { "#FFFF4500", "#FFFFD700", "#FF32CD32", "#FF00BFFF", "#FFFFFFFF", "#FF000000" })
                colors.Items.Add(ink);
            colors.ItemTemplate = (DataTemplate)Application.LoadComponent(
                new Uri("/ScreenMark.Studio;component/ColorItem.xaml", UriKind.Relative));
            colors.SelectedItem = color;
            colors.SelectionChanged += (_, _) => { if (colors.SelectedItem is string c) ChooseColor(c); };
            ToolbarChanged += () => { if (colors.SelectedItem is string c && c != color) colors.SelectedIndex = -1; };
            styleRow.Children.Add(colors);
        }
        styleRow.Children.Add(PicoTheme.Rule(17));
        styleRow.Children.Add(PicoTheme.Icon("minus", T("Thinner", "减小笔宽"), () => SetStrokeWidth(width - 1)));
        styleRow.Children.Add(widthValue);
        styleRow.Children.Add(PicoTheme.Icon("plus", T("Thicker", "加大笔宽"), () => SetStrokeWidth(width + 1)));
        bar.Children.Add(PicoTheme.Rule());
        if (!inline)
        {
            bar.Children.Add(styleRow);
            bar.Children.Add(PicoTheme.Rule());
        }
        Add("undo","Undo","撤销", hint:T("Undo (Ctrl+Z)", "撤销 (Ctrl+Z)"));
        Add("redo","Redo","重做", hint:T("Redo (Ctrl+Y)", "重做 (Ctrl+Y)"));
        if (!inline)
        {
            Add("delete","Delete","删除");
            Add("clear","Clear","清空");
            if (!desktop)
            {
                Add("zoomOut","Zoom out","缩小");
                Add("zoomIn","Zoom in","放大");
            }
        }
        Add("pin","Pin","贴图");
        Add("hang","Hang","悬挂",hint:T("Hang on clothesline", "挂到晾衣架"));
        if (inline) Add("recordRegion","Record region","区域录屏");
        Add("beautify","Quick Beautify","快速美化");
        if (inline)
        {
            Add("qr","Barcode","二维码");
            Add("ocr","OCR","OCR",hint:T("Recognize text", "识别文字"));
        }
        bar.Children.Add(PicoTheme.Rule(18));
        Add("cancel","Cancel","取消", hint:T("Cancel (Esc)", "取消 (Esc)"));
        Add("save","Save","保存", hint:inline ? T("Save (Ctrl+S)", "保存 (Ctrl+S)") : null);
        if (!inline) Add("apply","Apply","应用");
        Add("copy","Copy","复制", inline ? "check" : "copy",
            inline ? T("Copy (Enter or Ctrl+C)", "复制到剪贴板 (Enter 或 Ctrl+C)") : null);
    }

    void RefreshToolbar()
    {
        if (Actions.Count == 0) return;
        Actions["undo"].IsEnabled = HasUndo;
        Actions["redo"].IsEnabled = HasRedo;
        Actions["beautify"].Background = beautify ? PicoTheme.Accent : Brushes.Transparent;
        if (Actions.TryGetValue("clear", out var clear)) clear.IsEnabled = HasMarks;
        widthValue.Text = width.ToString("0.#");
        foreach (var (button, value) in swatches)
        {
            var dot = (System.Windows.Shapes.Ellipse)button.Tag;
            bool selectedColor = value == null ? color.Contains('|') : value == color || (value == PicoTheme.Colors[0] && color == "#FFFF4500");
            dot.Stroke = selectedColor ? Brushes.White : Brushes.Transparent;
            dot.StrokeThickness = selectedColor ? 2.2 : 0;
        }
        ToolbarChanged?.Invoke();
    }
}
