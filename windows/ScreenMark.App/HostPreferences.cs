using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenMark.Core;
using ScreenMark.Studio;
using ScreenMark.Recording;
using Preferences = ScreenMark.Studio.Preferences;

namespace ScreenMark.App;

sealed class HostPreferences : Window
{
    public ComboBox Command { get; }
    public TextBox Key { get; }
    public CheckBox Startup { get; }
    public CheckBox Toolbar { get; }
    public ComboBox LanguageChoice { get; }
    public Button Save { get; }
    public CheckBox AutoSave { get; }
    public CheckBox AutoEdit { get; }
    public CheckBox AutoCopy { get; }
    public TextBox Screenshots { get; }
    public TextBox Recordings { get; }
    readonly CheckBox controls, held, systemAudio, microphone, cursor;
    readonly ComboBox board, pattern, fps;
    readonly TextBox ink, backdrop;
    readonly Dictionary<string, Slider> sliders = new();
    readonly List<Button> tabs = new();
    readonly List<StackPanel> pages = new();
    readonly ScrollViewer viewport = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly WrapPanel header = new() { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6,11,6,11) };
    readonly Preferences drawing;

    public HostPreferences(Settings settings, IEnumerable<string> commands, Preferences? preferences = null,
        RecordingController.Options? recording = null, int initial = 0)
    {
        drawing = preferences ?? new();
        recording ??= new();
        Title = Ui.T("PicoPeg 偏好设置", "PicoPeg Preferences");
        Width = Math.Min(700, SystemParameters.WorkArea.Width - 24);
        viewport.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = PicoTheme.Style("ScrollThumb");
        Height = Math.Min(716, SystemParameters.WorkArea.Height - 30);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = PicoTheme.Typeface; FontSize = 13;
        Foreground = PicoTheme.Ink; Background = Brushes.Transparent;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        var root = new DockPanel();
        Content = new Border { BorderThickness = new Thickness(1), BorderBrush = PicoTheme.Paint("#58585B"),
            CornerRadius = new CornerRadius(14), Background = PicoTheme.Pane, Child = root };
        var top = new Border { Background = PicoTheme.Paint("#323234"), CornerRadius = new CornerRadius(13,13,0,0),
            BorderThickness = new Thickness(0,0,0,1), BorderBrush = PicoTheme.Divider, Child = header };
        top.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(18,12,18,14) };
        var cancel = PicoTheme.Caption(Ui.T("取消","Cancel"), Close);
        Save = PicoTheme.Caption(Ui.T("保存偏好", "Save preferences"), () => { }, PicoTheme.Accent);
        Save.IsDefault = true;
        cancel.Margin = new Thickness(0,0,8,0);
        footer.Children.Add(cancel); footer.Children.Add(Save);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        root.Children.Add(viewport);
        KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape && !e.Handled) { e.Handled = true; Close(); } };

        var page = Page("preferences", Ui.T("通用","General"));
        var section = Group(page, Ui.T("常规行为","General behavior"));
        LanguageChoice = Choice(new[] { Ui.T("跟随系统","System"), "简体中文", "English" }, 0);
        LanguageChoice.DisplayMemberPath = "Label"; LanguageChoice.SelectedValuePath = "Id";
        LanguageChoice.ItemsSource = new[] { new { Id="auto", Label=Ui.T("跟随系统","System") },
            new { Id="zh", Label="简体中文" }, new { Id="en", Label="English" } };
        LanguageChoice.SelectedValue = settings.Language;
        if (LanguageChoice.SelectedIndex < 0) LanguageChoice.SelectedIndex = 0;
        Row(section, Ui.T("界面语言（重启生效）", "Language (restart to apply)"), LanguageChoice);
        Startup = Toggle(section, Ui.T("开机自动启动 PicoPeg", "Launch PicoPeg at login"), settings.LaunchAtLogin);
        Toolbar = Toggle(section, Ui.T("启动时显示悬浮工具条", "Show floating toolbar on launch"), settings.ToolbarVisible);
        AutoEdit = Toggle(section, Ui.T("框选截图后自动选中画笔", "Select the pen after capture"), settings.AutoEditCapture);
        section = Group(page, Ui.T("标注截图保存", "Screenshots"));
        AutoSave = Toggle(section, Ui.T("截图后自动保存 PNG", "Automatically save a PNG after capture"), settings.AutoSaveScreenshots);
        Screenshots = Folder(section, settings.ScreenshotDirectory);
        section = Group(page, Ui.T("区域录屏", "Region recording"));
        systemAudio = Toggle(section, Ui.T("默认录制系统声音", "Record system audio by default"), recording.SystemAudio);
        microphone = Toggle(section, Ui.T("默认录制麦克风", "Record microphone by default"), recording.Microphone);
        cursor = Toggle(section, Ui.T("录制中显示鼠标指针", "Include mouse cursor"), recording.Cursor);
        AutoCopy = Toggle(section, Ui.T("录屏结束后自动复制视频到剪贴板", "Copy video to clipboard after recording"), settings.RecordingAutoCopy);
        fps = Choice(new[] { "15", "30", "60" }, recording.Fps == 60 ? 2 : recording.Fps == 15 ? 0 : 1);
        fps.Width = 76;
        Row(section, Ui.T("录制帧率 (FPS)", "Frame rate (FPS)"), fps);
        Recordings = Folder(section, settings.RecordingDirectory);

        page = Page("H", Ui.T("屏幕标注", "Drawing"));
        section = Group(page, Ui.T("画笔与文字", "Strokes and text"));
        Number(section, "width", Ui.T("画笔粗细", "Pen width"), drawing.Width, 1, 64);
        Number(section, "highlight", Ui.T("荧光笔粗细", "Highlighter width"), drawing.HighlighterWidth, 8, 64);
        Number(section, "text", Ui.T("文字字号", "Text size"), drawing.TextFontSize, 14, 72);
        ink = Field(drawing.Color, 202);
        Row(section, Ui.T("画笔颜色", "Pen color"), ink);
        controls = Toggle(section, Ui.T("进入标注时显示绘制工具", "Show controls when drawing"), drawing.ShowControls);
        held = Toggle(section, Ui.T("按住 Shift 临时穿透鼠标", "Hold Shift for temporary passthrough"), drawing.PassthroughModifier == "shift");
        section = Group(page, Ui.T("截图美化", "Image styling"));
        Number(section, "pad", Ui.T("留白", "Padding"), drawing.Padding, 0, 300);
        Number(section, "radius", Ui.T("圆角", "Corner radius"), drawing.Radius, 0, 150);
        Number(section, "shadow", Ui.T("阴影透明度", "Shadow opacity"), drawing.Shadow, 0, 1, .01);
        backdrop = Field(drawing.Background, 202);
        Row(section, Ui.T("背景颜色", "Background color"), backdrop);

        page = Page("highlight", Ui.T("光标与放大镜", "Cursor & lens"));
        section = Group(page, Ui.T("演示效果", "Presentation effects"));
        Number(section, "cursor", Ui.T("光圈直径", "Cursor diameter"), drawing.CursorSize, 24, 180);
        Number(section, "spot", Ui.T("聚光灯半径", "Spotlight radius"), drawing.SpotlightRadius, 24, 500);
        Number(section, "mag", Ui.T("放大倍率", "Magnification"), drawing.Magnification, 1, 8, .25);
        Number(section, "lens", Ui.T("镜片直径", "Lens diameter"), drawing.LensSize, 120, 520);

        page = Page("whiteboard", Ui.T("白板", "Whiteboard"));
        section = Group(page, Ui.T("新建白板", "New whiteboards"));
        board = Choice(Ui.Chinese ? new[] {"黑色","白色","绿色","米色"} : new[] {"Black","White","Green","Cream"}, drawing.BoardTone);
        pattern = Choice(Ui.Chinese ? new[] {"无","点阵","网格"} : new[] {"None","Dots","Grid"}, drawing.BoardPattern);
        Row(section,Ui.T("背景颜色", "Background"),board); Row(section,Ui.T("纹理","Pattern"),pattern);
        var boardPreview = new Border { Height = 172, Margin = new Thickness(0,18,0,0), CornerRadius = new CornerRadius(8) };
        void UpdateBoard() => boardPreview.Background = new ImageBrush(CanvasBitmap.Create(640,172,
            Preferences.BoardColors[board.SelectedIndex], Preferences.Patterns[pattern.SelectedIndex]));
        board.SelectionChanged += (_,_) => UpdateBoard(); pattern.SelectionChanged += (_,_) => UpdateBoard();
        UpdateBoard(); page.Children.Add(boardPreview);

        page = Page("keystrokes", Ui.T("快捷键", "Shortcuts"));
        section = Group(page, Ui.T("全局快捷键", "Global shortcuts"));
        Command = new ComboBox { Style = PicoTheme.Style("Choice"), Width = 228, DisplayMemberPath = "Label", SelectedValuePath = "Id",
            ItemsSource = commands.Select(id => new { Id=id, Label=Ui.Action(id) }).ToArray(), SelectedIndex = 0 };
        Row(section, Ui.T("操作", "Action"), Command);
        Key = Field("", 228);
        void Update() => Key.Text = Command.SelectedValue is string action && settings.Shortcuts.TryGetValue(action, out var binding) ? binding.ToString() : "";
        Command.SelectionChanged += (_,_) => Update(); Update();
        Row(section, Ui.T("按键组合", "Key combination"), Key);
        page.Children.Add(new TextBlock { Text = Ui.T("例如 Ctrl+Alt+2 或 Ctrl+Shift+F8。留空即可停用。", "Use Ctrl+Alt+2 or Ctrl+Shift+F8. Leave blank to disable."),
            Foreground = PicoTheme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10,10,10,0) });
        section = Group(page, Ui.T("截图与标注", "Capture and drawing"));
        foreach (var item in new[] { ("取消", "Cancel", "Esc"), ("复制截图","Copy capture","Enter / Ctrl+C"), ("保存截图","Save capture","Ctrl+S"),
            ("显隐工具","Toggle controls","Ctrl+F10"), ("鼠标穿透","Mouse passthrough","Ctrl+F11"), ("撤销 / 重做","Undo / Redo","Ctrl+Z / Ctrl+Y") })
            Row(section, Ui.T(item.Item1,item.Item2), new TextBlock { Text = item.Item3, Foreground = PicoTheme.Muted, VerticalAlignment = VerticalAlignment.Center });
        SelectTab(initial);
    }

    internal void SelectTab(int index)
    {
        viewport.Content = pages[index]; viewport.ScrollToTop();
        for (int i=0; i<tabs.Count; i++) tabs[i].Background = i == index ? PicoTheme.Accent : PicoTheme.Paint("#242426");
    }

    StackPanel Page(string icon, string name)
    {
        int index = pages.Count;
        var tab = PicoTheme.Caption(name, () => SelectTab(index), icon:icon);
        tab.Margin = new Thickness(3,1,3,1);
        var page = new StackPanel { Margin = new Thickness(20,0,20,0) };
        header.Children.Add(tab); pages.Add(page); tabs.Add(tab);
        return page;
    }
    static StackPanel Group(StackPanel page, string title)
    {
        page.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = PicoTheme.Ink, Margin = new Thickness(10,17,10,9) });
        var panel = new StackPanel { Margin = new Thickness(10,0,10,0) };
        page.Children.Add(new Border { Background = PicoTheme.Paint("#2C2C2E"), BorderBrush = PicoTheme.Paint("#48484A"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Child = panel });
        return panel;
    }
    static void Row(StackPanel section, string label, FrameworkElement input)
    {
        if (section.Children.Count > 0) section.Children.Add(new Border { Background = PicoTheme.Paint("#3C3C3E"), Height = 1 });
        var row = new DockPanel { MinHeight = 36, Margin = new Thickness(0,1,0,1) };
        input.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(input, label);
        DockPanel.SetDock(input, Dock.Right); row.Children.Add(input);
        row.Children.Add(new TextBlock { Text = label, Foreground = PicoTheme.Ink, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,3,8,3) });
        section.Children.Add(row);
    }
    static ComboBox Choice(string[] choices, int selected) => new() { ItemsSource = choices, Width = 145,
        SelectedIndex = Math.Clamp(selected,0,choices.Length-1), Style = PicoTheme.Style("Choice") };
    static CheckBox Toggle(StackPanel group, string label, bool value)
    {
        var toggle = new CheckBox { Style = PicoTheme.Style("Switch"), IsChecked = value, Content = label };
        Row(group,label,toggle); return toggle;
    }
    static TextBox Field(string text, double width) => new() { Text = text, Width = width,
        Background = PicoTheme.Paint("#39393B"), Foreground = PicoTheme.Ink, CaretBrush = Brushes.White,
        BorderThickness = new Thickness(1), BorderBrush = PicoTheme.Edge, Padding = new Thickness(6,4,6,4),
        VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Right };
    TextBox Folder(StackPanel group, string value)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var field = Field(value, Math.Min(320, Width * .4));
        var container = new Grid();
        var placeholder = new TextBlock { Text = Ui.T("默认目录", "Default folder"),
            Foreground = PicoTheme.Muted, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6,0,6,0) };
        void UpdatePlaceholder() => placeholder.Visibility = field.Text.Length == 0 && !field.IsKeyboardFocused
            ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += (_,_) => UpdatePlaceholder();
        field.IsKeyboardFocusedChanged += (_,_) => UpdatePlaceholder();
        UpdatePlaceholder();
        container.Children.Add(field); container.Children.Add(placeholder);
        field.ToolTip = Ui.T("留空使用默认目录", "Leave blank for the default folder");
        var choose = PicoTheme.Caption(Ui.T("选择目录…", "Choose…"), () =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Ui.T("选择保存目录","Choose output folder"), AddToRecent = false };
            if (System.IO.Directory.Exists(field.Text)) dialog.InitialDirectory = field.Text;
            if (dialog.ShowDialog(this) == true) field.Text = dialog.FolderName;
        });
        choose.Margin = new Thickness(8,0,0,0);
        row.Children.Add(container); row.Children.Add(choose);
        Row(group, Ui.T("保存目录","Save folder"), row);
        return field;
    }
    void Number(StackPanel group, string key, string label, double value, double min, double max, double step = 1)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var slider = new Slider { Width = 155, Minimum = min, Maximum = max, Value = value, TickFrequency = step,
            IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Style = PicoTheme.Style("OpacitySlider") };
        AutomationProperties.SetName(slider, label);
        var text = new TextBlock { Width = 52, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Foreground = PicoTheme.Ink };
        void Changed() => text.Text = slider.Value.ToString("0.##");
        slider.ValueChanged += (_,_) => Changed(); Changed();
        row.Children.Add(slider); row.Children.Add(text);
        sliders[key] = slider;
        Row(group,label,row);
    }
    internal Preferences ReadDrawing()
    {
        _ = DocumentRenderer.Brush(ink.Text.Trim());
        _ = DocumentRenderer.Brush(backdrop.Text.Trim());
        return (drawing with
        {
            Width = sliders["width"].Value, HighlighterWidth = sliders["highlight"].Value, TextFontSize = sliders["text"].Value,
            Color = ink.Text.Trim(), Padding = sliders["pad"].Value, Radius = sliders["radius"].Value,
            Shadow = sliders["shadow"].Value, Background = backdrop.Text.Trim(), Magnification = sliders["mag"].Value,
            SpotlightRadius = sliders["spot"].Value, LensSize = sliders["lens"].Value, CursorSize = sliders["cursor"].Value,
            ShowControls = controls.IsChecked == true, PassthroughModifier = held.IsChecked == true ? "shift" : "disabled",
            BoardTone = board.SelectedIndex, BoardPattern = pattern.SelectedIndex
        }).Validate();
    }
    internal RecordingController.Options ReadRecording() => new(systemAudio.IsChecked == true, microphone.IsChecked == true,
        cursor.IsChecked == true, int.Parse((string)fps.SelectedItem));
}
