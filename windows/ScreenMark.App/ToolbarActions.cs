using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenMark.Studio;

namespace ScreenMark.App;

sealed partial class MainToolbar
{
    readonly StudioController? studio;
    readonly IReadOnlyDictionary<string, Action> commands;
    readonly Dictionary<string, Button> drawingButtons = new();
    readonly List<(Button Button, string? Value)> palette = new();
    readonly TextBlock thickness = new() { FontSize = 12, FontWeight = FontWeights.SemiBold,
        Foreground = PicoTheme.Ink, TextAlignment = TextAlignment.Center, Width = 23, VerticalAlignment = VerticalAlignment.Center };
    readonly Popup extra = new() { AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Top,
        PopupAnimation = PopupAnimation.Fade, VerticalOffset = -6 };
    bool hiddenByEditor;
    EditorWindow? Editor => drawing as EditorWindow;

    void BuildToolbar()
    {
        FontFamily = PicoTheme.Typeface;
        void Run(Action action)
        {
            try { action(); }
            catch (Exception error) { MessageBox.Show(error.Message, "PicoPeg"); }
        }
        void Main(string key, string? symbol = null)
        {
            if (!commands.ContainsKey(key)) return;
            var button = PicoTheme.Icon(symbol ?? key, Ui.Action(key), () => Run(commands[key]), hint: Hint(key));
            buttons[key] = button;
            row.Children.Add(button);
        }

        foreach (var (key, en, zh) in PicoTheme.Tools)
        {
            var button = PicoTheme.Icon(key, Ui.T(zh, en), () => Run(() =>
            {
                if (Editor == null) commands["draw"]();
                Editor?.ChooseTool(key);
                Editor?.RestoreDrawingFocus();
            }), hint: $"{Ui.T(zh, en)} ({key})");
            drawingButtons[key] = button;
            row.Children.Add(button);
        }
        row.Children.Add(PicoTheme.Rule(22));
        var swatchRow = new StackPanel { Orientation = Orientation.Horizontal };
        var names = Ui.Chinese ? new[] { "红色", "蓝色", "绿色", "黄色", "紫色", "渐变" }
                               : new[] { "Red", "Blue", "Green", "Yellow", "Purple", "Gradient" };
        for (int i = 0; i < names.Length; i++)
        {
            string? value = i < PicoTheme.Colors.Length ? PicoTheme.Colors[i] : null;
            var dot = PicoTheme.Button(names[i], PicoTheme.Swatch(value, false), () => Run(() =>
            {
                string current = Editor?.CurrentColor ?? studio?.CurrentPreferences.Color ?? "";
                string picked = value ?? StrokeStyles.Next(current);
                if (Editor != null) Editor.ChooseColor(picked);
                else if (studio != null) studio.SavePreferences(studio.CurrentPreferences with { Color = picked });
                Editor?.RestoreDrawingFocus();
                RefreshButtons();
            }));
            dot.Width = 25;
            palette.Add((dot, value));
            swatchRow.Children.Add(dot);
        }
        row.Children.Add(swatchRow);
        row.Children.Add(PicoTheme.Rule(22));
        var adjust = new StackPanel { Orientation = Orientation.Horizontal };
        void SizeButton(string key, int sign)
        {
            adjust.Children.Add(PicoTheme.Icon(key, Ui.Action(key), () => Run(() =>
            {
                if (Editor != null) Editor.SetStrokeWidth(Editor.CurrentWidth + sign);
                else if (studio != null && !studio.TryExecutePresentationCommand(key))
                    studio.SavePreferences(studio.CurrentPreferences with { Width = studio.CurrentPreferences.Width + sign });
                else if (studio == null && commands.TryGetValue(key, out var command)) command();
                Editor?.RestoreDrawingFocus();
                RefreshButtons();
            }), hint: Hint(key)));
        }
        SizeButton("sizeDown", -1);
        adjust.Children.Add(thickness);
        SizeButton("sizeUp", 1);
        row.Children.Add(adjust);
        row.Children.Add(PicoTheme.Rule(22));
        var more = PicoTheme.Icon("more", Ui.T("更多工具", "More tools"), () => extra.IsOpen = !extra.IsOpen);
        extra.PlacementTarget = more;
        extra.Opened += (_, _) => more.Background = PicoTheme.Over;
        extra.Closed += (_, _) => more.Background = Brushes.Transparent;
        more.PreviewMouseLeftButtonDown += (_, args) =>
        {
            if (!extra.IsOpen) return;
            extra.IsOpen = false;
            args.Handled = true;
        };
        row.Children.Add(more);
        Main("togglePassthrough");
        Main("whiteboard");
        row.Children.Add(PicoTheme.Rule(22));
        foreach (var (action, zh, en) in new[] { ("undo", "撤销", "Undo"), ("redo", "重做", "Redo"), ("clear", "清空", "Clear") })
        {
            var button = PicoTheme.Icon(action, Ui.T(zh,en), () => { Editor?.RunAction(action); Editor?.RestoreDrawingFocus(); });
            drawingButtons[action] = button;
            row.Children.Add(button);
        }
        Main("fullScreen"); Main("capture"); Main("recordRegion"); Main("clothesline"); Main("guide"); Main("preferences");
        row.Children.Add(PicoTheme.Icon("dismiss", Ui.T("退出标注或隐藏工具条", "Leave drawing or hide toolbar"), () =>
        {
            if (Editor != null) { commands["draw"](); return; }
            settings.ToolbarVisible = false; Hide(); SaveSafely();
        }));
        extra.Child = MorePanel(Run);
        IsVisibleChanged += (_, _) => { if (!IsVisible) extra.IsOpen = false; };
        Closed += (_, _) => extra.IsOpen = false;
    }

    FrameworkElement MorePanel(Action<Action> run)
    {
        var stack = new StackPanel();
        var menu = PicoTheme.Panel(stack, 12, 5, 5);
        menu.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape) { args.Handled = true; extra.IsOpen = false; }
        };
        foreach (var key in new[] { "draw", "highlight", "laser", "spotlight", "magnifier", "keystrokes",
            "toggleControls", "copy", "save", "pin", "hang" })
        {
            bool output = key is "copy" or "save" or "pin" or "hang";
            if (!output && !commands.ContainsKey(key)) continue;
            var line = new DockPanel { Width = 215 };
            string icon = key == "draw" ? "F" : key == "toggleControls" ? "grip" : key;
            var symbol = PicoTheme.Symbol(icon, size: 15);
            symbol.Margin = new Thickness(4,0,10,0);
            line.Children.Add(symbol);
            var check = new TextBlock { Foreground = PicoTheme.Muted, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(check, Dock.Right);
            line.Children.Add(check);
            line.Children.Add(new TextBlock { Text = Ui.Action(key), Foreground = PicoTheme.Ink,
                FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var button = PicoTheme.Button(Ui.Action(key), line, () =>
            {
                extra.IsOpen = false;
                run(() => { if (output) Editor?.RunAction(key); else commands[key](); });
            });
            button.Width = 228;
            button.Height = 30;
            extra.Opened += (_, _) =>
            {
                button.Visibility = output && Editor == null ? Visibility.Collapsed : Visibility.Visible;
                check.Text = settings.Shortcuts.TryGetValue(key, out var hotkey) ? hotkey.ToString() : key == "toggleControls" ? "Ctrl+F10" : "";
                button.Background = !output && active(key) ? PicoTheme.Accent : Brushes.Transparent;
            };
            stack.Children.Add(button);
        }
        return menu;
    }

    void EditorChanged()
    {
        if (Editor == null || closed) return;
        if (!Editor.ControlsVisible && IsVisible) { hiddenByEditor = true; Hide(); }
        else if (Editor.ControlsVisible && hiddenByEditor && settings.ToolbarVisible && suspended == 0 && !busy())
        { hiddenByEditor = false; Show(); }
        RefreshButtons();
    }

    void RefreshButtons()
    {
        foreach (var pair in buttons)
        {
            string hint = Hint(pair.Key);
            if (!Equals(pair.Value.ToolTip, hint)) pair.Value.ToolTip = hint;
            bool on = pair.Key == "togglePassthrough" ? Editor?.Passthrough == true : active(pair.Key);
            pair.Value.Background = on ? PicoTheme.Accent : Brushes.Transparent;
            pair.Value.IsEnabled = pair.Key switch
            {
                "recordRegion" => !busy(),
                "togglePassthrough" => Editor != null,
                _ => true
            };
        }
        var editor = Editor;
        foreach (var (key, button) in drawingButtons)
        {
            button.Background = editor?.CurrentTool == key ? PicoTheme.Accent : Brushes.Transparent;
            button.IsEnabled = key switch
            {
                "undo" => editor?.HasUndo == true,
                "redo" => editor?.HasRedo == true,
                "clear" => editor?.HasMarks == true,
                _ => true
            };
        }
        var brush = editor?.CurrentColor ?? studio?.CurrentPreferences.Color ?? PicoTheme.Colors[0];
        foreach (var (button, value) in palette)
        {
            bool selected = value == null ? brush.Contains('|') : brush == value ||
                (value == PicoTheme.Colors[0] && brush == "#FFFF4500");
            var dot = (System.Windows.Shapes.Ellipse)button.Tag;
            if (selected == (dot.StrokeThickness > 1)) continue;
            dot.Stroke = selected ? Brushes.White : Brushes.Transparent;
            dot.StrokeThickness = selected ? 2.2 : 0;
            dot.Effect = selected ? new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 7,
                ShadowDepth = 0, Opacity = .8, Color = (dot.Fill as SolidColorBrush)?.Color ?? Colors.White } : null;
        }
        thickness.Text = (editor?.CurrentWidth ?? studio?.CurrentPreferences.Width ?? 5).ToString("0.#");
    }

    internal void ReturnToScreen()
    {
        if (closed || !IsVisible) return;
        ClampCurrentPosition();
        var area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        ParkAtBottom(area);
        settings.ToolbarX = settings.ToolbarY = null;
        SaveSafely();
    }
}
