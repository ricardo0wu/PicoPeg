using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenMark.Core;
using ScreenMark.Studio;
using Screen = System.Windows.Forms.Screen;

namespace ScreenMark.App;

sealed class Shelf : Window
{
    record Layout(double Left, double Top, bool Collapsed);
    readonly Store store;
    readonly Action<string> edit;
    readonly Dictionary<string, MediaElement> videos = new();
    readonly ClotheslineRope rope = new() { Height = 42, IsHitTestVisible = false };
    readonly Canvas strip = new() { Height = 138 };
    readonly ScrollViewer scroll;
    readonly StackPanel actions = new();
    readonly Grid root = new();
    readonly DispatcherTimer breeze = new(DispatcherPriority.Background);
    readonly System.Diagnostics.Stopwatch clock = new();
    readonly List<Grid> cards = new();
    readonly Dictionary<string, Grid> cardsByPath = new(StringComparer.OrdinalIgnoreCase);
    readonly Random random = new();
    readonly Border side;
    readonly string layoutPath;
    string? moving;
    bool cancelled, collapsed, havePosition, dragging;
    double strength;

    public Shelf(Store store, Action<string> edit)
    {
        this.store = store; this.edit = edit;
        Title = Ui.T("PicoPeg · 晾衣架","PicoPeg · Clothesline");
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false;
        Width = 720; Height = 152; FontFamily = PicoTheme.Typeface;
        layoutPath = Path.Combine(store.RootPath, "shelf-layout.json");
        try
        {
            if (File.Exists(layoutPath) && System.Text.Json.JsonSerializer.Deserialize<Layout>(File.ReadAllText(layoutPath)) is {} saved
                && double.IsFinite(saved.Left) && double.IsFinite(saved.Top))
            { Left = saved.Left; Top = saved.Top; collapsed = saved.Collapsed; havePosition = true; }
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException) { }
        var line = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(10, 12, 0, 0) };
        rope.HorizontalAlignment = HorizontalAlignment.Left;
        rope.VerticalAlignment = VerticalAlignment.Top;
        line.Children.Add(rope);
        var drag = new Border { Height = 36, Background = PicoTheme.Paint("#01000000"), Cursor = Cursors.SizeAll,
            VerticalAlignment = VerticalAlignment.Top };
        drag.MouseLeftButtonDown += DragWindow;
        line.Children.Add(drag);
        scroll = new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = null, Focusable = false };
        scroll.ScrollChanged += (_, _) => PlaceCards();
        scroll.PreviewMouseWheel += (_, e) => { scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta * .7); e.Handled = true; };
        line.Children.Add(scroll);
        root.Children.Add(line);
        side = PicoTheme.Panel(actions, 12, 5, 4);
        side.VerticalAlignment = VerticalAlignment.Top; side.HorizontalAlignment = HorizontalAlignment.Right;
        side.Margin = new Thickness(0,16,10,0);
        root.Children.Add(side); Content = root;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && moving == null) Close();
            if (e.Key == Key.Left) scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - ClotheslineRope.Step);
            if (e.Key == Key.Right) scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + ClotheslineRope.Step);
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && moving != null) { cancelled = true; e.Handled = true; } };
        Loaded += (_, _) => { FitScreen(); Schedule(); };
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(FitScreen);
        IsVisibleChanged += (_, _) => Schedule();
        breeze.Tick += (_, _) => Animate();
        Closed += (_, _) =>
        {
            breeze.Stop(); ReleaseVideos();
            strip.Children.Clear(); cards.Clear(); cardsByPath.Clear();
            try { AtomicJson.Write(layoutPath, new Layout(Left, Top, collapsed)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        };
        Refresh();
    }

    void DragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        dragging = true;
        try { DragMove(); }
        catch (InvalidOperationException) { }
        finally { dragging = false; havePosition = true; FitScreen(); }
    }

    void FitScreen()
    {
        if (!IsLoaded) return;
        var screen = havePosition ? Screen.FromHandle(new WindowInteropHelper(this).Handle)
                                  : Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        var area = screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        rope.Width = screen.Bounds.Width / (2 * sx);
        scroll.Width = rope.Width;
        strip.Width = Math.Max(rope.Width, 140 + Math.Max(0, cards.Count-1) * ClotheslineRope.Step);
        Width = collapsed ? 208 : rope.Width + (Ui.Chinese ? 122 : 144);
        Height = collapsed ? 60 : 154;
        ((Grid)rope.Parent).Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        double left = havePosition ? Left : (screen.Bounds.Left + screen.Bounds.Width / 4d) / sx - 10;
        double top = havePosition ? Top : area.Top / sy + 4;
        Left = Math.Clamp(left, area.Left/sx, Math.Max(area.Left/sx, area.Right/sx-Width));
        Top = Math.Clamp(top, area.Top/sy, Math.Max(area.Top/sy, area.Bottom/sy-Height));
        PlaceCards();
    }

    void Schedule(double spent = 0)
    {
        breeze.Stop(); clock.Reset();
        rope.Move(0,0); PlaceCards();
        if (!IsVisible || collapsed || cards.Count == 0 || !SystemParameters.ClientAreaAnimation) return;
        breeze.Interval = TimeSpan.FromSeconds(5 + random.NextDouble() - spent);
        breeze.Start();
    }
    void Animate()
    {
        if (!clock.IsRunning)
        {
            if (IsMouseOver || moving != null || dragging) { Schedule(); return; }
            strength = (random.Next(2) == 0 ? -1 : 1) * (.8 + random.NextDouble() * .2);
            breeze.Interval = TimeSpan.FromSeconds(1d/30);
            clock.Start();
        }
        double t = clock.Elapsed.TotalSeconds;
        if (t >= ClotheslineRope.Duration || moving != null || dragging || IsMouseOver) { Schedule(Math.Min(t, ClotheslineRope.Duration)); return; }
        rope.Move(t, strength);
        PlaceCards();
    }
    void PlaceCards()
    {
        if (!double.IsFinite(rope.Width)) return;
        for (int i=0; i<cards.Count; i++)
        {
            double x = strip.Width / 2 + (i - (cards.Count-1)/2d) * ClotheslineRope.Step;
            double visibleX = x - scroll.HorizontalOffset;
            var card = cards[i];
            // Motion should not trigger another measure/arrange pass on every frame.
            var transforms = ((TransformGroup)card.RenderTransform).Children;
            var offset = (TranslateTransform)transforms[1];
            offset.X = x - ClotheslineRope.CardWidth / 2;
            if (visibleX < -ClotheslineRope.CardWidth || visibleX > rope.Width + ClotheslineRope.CardWidth) continue;
            offset.Y = rope.Y(visibleX) - 9;
            ((RotateTransform)transforms[0]).Angle = (i%2 == 0 ? -2.2 : 2.1) + 6*rope.Swing(visibleX/rope.Width);
        }
    }
    void Remove(string path)
    {
        var position=store.Items.IndexOf(path);
        if(videos.Remove(path,out var video)){video.Stop();video.Close();video.Source=null;}
        store.Remove(path);
        try {if (store.IsManaged(path) && File.Exists(path))
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);}
        catch
        {
            store.Items.Insert(Math.Clamp(position,0,store.Items.Count),path);
            store.Save();
            if (cardsByPath.Remove(path, out var old)) strip.Children.Remove(old);
            Refresh();
            throw;
        }

    }
    void ReleaseVideos()
    {
        foreach (var video in videos.Values) { video.Stop(); video.Close(); video.Source = null; }
        videos.Clear();
    }
    void Run(Action action)
    {
        try { action(); }
        catch (Exception error) { MessageBox.Show(error.Message, "PicoPeg"); }
    }

    void Controls()
    {
        actions.Children.Clear();
        double width = collapsed ? 178 : Ui.Chinese ? 78 : 100;
        var row = new DockPanel { Width = width };
        var grip = new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeAll,
            Child = PicoTheme.Symbol("grip", size:12), Width = 19, Height = 20 };
        grip.MouseLeftButtonDown += DragWindow;
        row.Children.Add(grip);
        var toggle = PicoTheme.Icon(collapsed ? "down" : "up", collapsed ? Ui.T("展开", "Expand") : Ui.T("折叠", "Collapse"),
            () => { collapsed = !collapsed; Controls(); FitScreen(); Schedule(); }, PicoTheme.Gold, 12);
        toggle.Width = toggle.Height = 18;
        toggle.Background = PicoTheme.Paint("#383526");
        DockPanel.SetDock(toggle, Dock.Right); row.Children.Add(toggle);
        var close = PicoTheme.Icon("close", Ui.T("隐藏晾衣架", "Hide clothesline"), Close, PicoTheme.Muted, 12);
        close.Width = close.Height = 18;
        DockPanel.SetDock(close, Dock.Right); row.Children.Add(close);
        var label = new TextBlock { Text = collapsed ? Ui.T($"晾衣架 ({cards.Count})", $"Clothesline ({cards.Count})") : "",
            FontSize = 12, Foreground = PicoTheme.Ink, VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center, Cursor = Cursors.SizeAll, Background = Brushes.Transparent };
        label.MouseLeftButtonDown += DragWindow;
        row.Children.Add(label);
        actions.Children.Add(row);
        if (collapsed) return;
        void ActionButton(string title, string icon, Brush background, Action action)
        {
            var button = PicoTheme.Caption(title, () => Run(action), background, icon);
            button.Margin = new Thickness(0,4,0,0);
            button.Width = width; button.Height = 23; button.Padding = new Thickness(1);
            button.IsEnabled = store.Items.Count > 0;
            actions.Children.Add(button);
        }
        ActionButton(Ui.T("全部复制", "Copy all"), "copy", PicoTheme.Paint("#474749"), () =>
        {
            var list = new System.Collections.Specialized.StringCollection();
            list.AddRange(store.Items.ToArray()); Clipboard.SetFileDropList(list);
        });
        ActionButton(Ui.T($"收衣服 ({cards.Count})", $"Collect ({cards.Count})"), "collect", PicoTheme.Paint("#594F45"), () =>
        {
            try { foreach (var path in store.Items.ToArray()) Remove(path); }
            finally { Refresh(); }
        });
    }

    public void Refresh()
    {
        if (cards.Count == 0) strip.Children.Clear(); // empty-state label
        var remaining = new HashSet<string>(store.Items, StringComparer.OrdinalIgnoreCase);
        foreach (string path in cardsByPath.Keys.Where(key => !remaining.Contains(key)).ToArray())
        {
            strip.Children.Remove(cardsByPath[path]);
            cardsByPath.Remove(path);
            if (videos.Remove(path, out var video)) { video.Stop(); video.Close(); video.Source = null; }
        }
        cards.Clear();
        foreach (var path in store.Items)
        {
            if (!cardsByPath.TryGetValue(path, out var card))
            {
                card = MakeCard(path);
                cardsByPath.Add(path, card);
                strip.Children.Add(card);
            }
            cards.Add(card);
        }
        if (cards.Count == 0)
        {
            var empty = PicoTheme.Panel(new TextBlock { Text = Ui.T("暂无挂起的截图或视频", "No screenshots or recordings yet"),
                FontSize = 12, Foreground = PicoTheme.Ink }, 9, 10, 6);
            strip.Children.Add(empty); Canvas.SetTop(empty, 44); Canvas.SetLeft(empty, 28);
        }
        Controls(); FitScreen(); Schedule();
    }

    static Grid Peg()
    {
        var peg = new Grid { Width = 18, Height = 20, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        foreach (var (alignment, hex) in new[] { (HorizontalAlignment.Left,"#D4A270"), (HorizontalAlignment.Right,"#B98A58") })
            peg.Children.Add(new Border { Background = PicoTheme.Paint(hex), HorizontalAlignment = alignment, Width = 9.2, CornerRadius = new CornerRadius(1.5) });
        peg.Children.Add(new Border { Width = 14, Height = 3, Background = PicoTheme.Paint("#9D856E"), CornerRadius = new CornerRadius(.6) });
        return peg;
    }

    Grid MakeCard(string path)
    {
        var card = new Grid { Width = ClotheslineRope.CardWidth, Height = 91, AllowDrop = true, Cursor = Cursors.Hand,
            RenderTransform = new TransformGroup { Children = { new RotateTransform(0, 42, 9), new TranslateTransform() } } };
        var picture = new Grid { ClipToBounds = true };
        var paper = new Border { Padding = new Thickness(4, 3, 4, 11), Background = PicoTheme.Paint("#FAF7F2"),
            CornerRadius = new CornerRadius(3), Child = picture, Margin = new Thickness(0, 18, 0, 0),
            Effect = PicoTheme.Shadow(9, 3, .38) };
        card.Children.Add(paper);
        card.Children.Add(Peg());
        bool isImage = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        if (isImage)
        {
            var preview = new Image { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
            preview.Loaded += async (_, _) =>
            {
                if (preview.Source != null) return;
                try { preview.Source = await ImageFiles.PreviewAsync(path, 192, 192, () => preview.IsLoaded); }
                catch (Exception) { if (preview.IsLoaded) picture.Children.Add(PicoTheme.Symbol("fullScreen", Brushes.SlateGray)); }
            };
            string placeholder = Ui.T("预览原图", "Preview original");
            var hover = new ToolTip { Content = placeholder, Padding = new Thickness(4) };
            int request = 0;
            hover.Opened += async (_, _) =>
            {
                int ticket = ++request;
                bool Wanted() => ticket == request && hover.IsOpen && preview.IsLoaded;
                try
                {
                    var dpi = VisualTreeHelper.GetDpi(preview);
                    var image = await ImageFiles.PreviewAsync(path, (int)Math.Ceiling(800 * dpi.DpiScaleX),
                        (int)Math.Ceiling(600 * dpi.DpiScaleY), Wanted);
                    if (image == null || !Wanted()) return;
                    var full = new Image { Source = image, MaxWidth = 800, MaxHeight = 600, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(full, BitmapScalingMode.HighQuality);
                    hover.Content = full;
                }
                catch (Exception) { if (Wanted()) hover.Content = Ui.T("原图不可用", "Original unavailable"); }
            };
            hover.Closed += (_, _) =>
            {
                request++;
                if (hover.Content is Image { Source: BitmapSource bitmap }) ImageLifetime.Released(bitmap.PixelWidth, bitmap.PixelHeight);
                hover.Content = placeholder;
            };
            preview.ToolTip = hover;
            picture.Children.Add(preview);
        }
        else
        {
            picture.Background = Brushes.Black;
            var video = new MediaElement { Source = new Uri(path), Stretch = Stretch.UniformToFill,
                IsMuted = true, Volume = 0, LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close };
            videos[path] = video;
            var duration = new TextBlock { Foreground = Brushes.White, FontSize = 9, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3),
                Effect = PicoTheme.Shadow(2,1,.7) };
            video.Loaded += (_, _) => video.Play();
            video.MediaOpened += (_, _) =>
            {
                video.Pause();
                if (video.NaturalDuration.HasTimeSpan)
                {
                    var time = video.NaturalDuration.TimeSpan;
                    duration.Text = $"{(int)time.TotalMinutes}:{time.Seconds:00}";
                }
            };
            video.Unloaded += (_, _) => video.Close();
            picture.Children.Add(video);
            picture.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0 0 L11 6 L0 12Z"),
                Fill = Brushes.White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
            picture.Children.Add(duration);
        }
        var menu = new ContextMenu();
        void Menu(string title, Action action)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => Run(action);
            menu.Items.Add(item);
        }
        Menu(isImage ? Ui.T("编辑截图", "Edit screenshot") : Ui.T("播放视频", "Play video"), () => edit(path));
        Menu(Ui.T("向左移", "Move left"), () => { int i = store.Items.IndexOf(path); if (i>0) { store.Move(i, i-1); Refresh(); } });
        Menu(Ui.T("收衣服", "Collect"), () => { Remove(path); Refresh(); });
        card.ContextMenu = menu;
        Point? start = null;
        card.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { start = null; Run(() => edit(path)); e.Handled = true; return; }
            start = e.GetPosition(card); card.CaptureMouse();
        };
        card.MouseLeftButtonUp += (_, _) => { start = null; card.ReleaseMouseCapture(); };
        card.MouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || start is not Point origin ||
                (e.GetPosition(card) - origin).Length <= SystemParameters.MinimumHorizontalDragDistance) return;
            start = null; card.ReleaseMouseCapture(); moving = path; cancelled = false;
            card.Opacity = .72;
            try { DragDrop.DoDragDrop(card, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy | DragDropEffects.Move); }
            finally { moving = null; card.Opacity = 1; }
        };
        card.QueryContinueDrag += (_, e) => { if (e.EscapePressed) { cancelled = true; e.Action = DragAction.Cancel; e.Handled = true; } };
        card.DragOver += (_, e) =>
        {
            if (moving == null) return;
            e.Effects = DragDropEffects.Move; e.Handled = true;
            paper.Background = PicoTheme.Paint("#9DD8FF");
        };
        card.DragLeave += (_, _) => paper.Background = PicoTheme.Paint("#FAF7F2");
        card.Drop += (_, e) =>
        {
            paper.Background = PicoTheme.Paint("#FAF7F2");
            if (moving == null || cancelled || moving == path) return;
            Run(() => { store.Move(store.Items.IndexOf(moving), store.Items.IndexOf(path)); Refresh(); });
            e.Effects = DragDropEffects.Move; e.Handled = true;
        };
        return card;
    }
}
