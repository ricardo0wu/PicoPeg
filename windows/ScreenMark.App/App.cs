using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ScreenMark.Studio;
using ScreenMark.Recording;
namespace ScreenMark.App;
public sealed class App : System.Windows.Application
{
    readonly Mutex singleton = new(false, "Local\\ScreenMark.Windows" + (DataPaths.IsolatedRoot is {} isolated ? "."+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(isolated.ToUpperInvariant()))) : ""));
    System.Windows.Forms.NotifyIcon? tray;
    System.Drawing.Icon? trayIcon;
    readonly Dictionary<string,Hotkey> hotkeys=new();
    readonly Dictionary<string,Action> commands=new();
    ScreenMark.Core.Settings settings = new();
    string SettingsPath => Path.Combine(directory, "settings.json");
    MainToolbar? toolbar;
    EffectEscape? escape;
    StudioController? studio;
    RecordingController? recording;
    readonly System.Windows.Threading.DispatcherTimer captureDelay = new() { Interval = TimeSpan.FromSeconds(3) };
    string directory = DataPaths.Media;
    [STAThread] public static void Main() { var app = new App(); app.Run(); }
    protected override void OnStartup(StartupEventArgs e)
    {
        // On Parallels ARM the virtual D3D driver retains large layered-window
        // textures after close. Keep hardware acceleration on other systems.
        if (System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64)
        {
            try
            {
                if (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS",
                        "SystemProductName", null) is string model && model.StartsWith("Parallels", StringComparison.OrdinalIgnoreCase))
                    System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            }
            catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        }
        base.OnStartup(e);
        Resources[typeof(ToolTip)] = PicoTheme.Style("Hint");
        if(e.Args.Length==2 && e.Args[0]=="--self-test"){ShutdownMode=ShutdownMode.OnExplicitShutdown;SelfTest.Run(this,Path.GetFullPath(e.Args[1]));return;}
        bool lifecycle=e.Args.Length==2&&e.Args[0]=="--lifecycle-test";
        if(lifecycle){directory=Path.GetFullPath(e.Args[1]);}
        bool acquired;try{acquired=singleton.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
        if (!acquired && !lifecycle) { Shutdown(); return; }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Directory.CreateDirectory(directory);
        if(File.Exists(SettingsPath)) { try { settings = System.Text.Json.JsonSerializer.Deserialize<ScreenMark.Core.Settings>(File.ReadAllText(SettingsPath)) ?? new(); } catch(System.Text.Json.JsonException) {} }
        bool chinese = settings.Language=="zh" || (settings.Language=="auto" && System.Globalization.CultureInfo.CurrentUICulture.Name.StartsWith("zh"));
        Ui.Chinese=chinese;
        studio = new(chinese); studio.BoardOutput=HandleOutput; recording = new(chinese);
        commands["capture"]=Capture;commands["preferences"]=ConfigureHost;commands["toolbar"]=ToggleToolbar;
        commands["fullScreen"]=()=>CaptureRegion(System.Windows.Forms.SystemInformation.VirtualScreen);
        commands["recordRegion"]=RecordRegion;
        commands["stopRecording"]=()=>recording.Stop();
        commands["clothesline"]=ShowShelf;
        commands["restorePin"]=RestorePin;
        foreach(var effect in new[]{"highlight","laser","spotlight","magnifier","whiteboard","guide","draw","keystrokes"}){var key=effect;commands[key]=()=>ToggleEffect(key);}
        foreach(var command in new[]{"sizeUp","sizeDown","toggleControls","togglePassthrough"}){var key=command;commands[key]=()=>ExecutePresentationCommand(key);}
        foreach(var binding in (lifecycle?new Dictionary<string,ScreenMark.Core.Shortcut>():settings.Shortcuts)){if(commands.TryGetValue(binding.Key,out var command))try{hotkeys[binding.Key]=new(binding.Value.Modifiers,binding.Value.Key,command);}catch(Exception error){System.Windows.MessageBox.Show(binding.Key+": "+error.Message);}}
        if (!lifecycle)
        {
            escape = new(() => studio.HasEffects, studio.DismissTop);
            studio.EffectsChanged += escape.OnEffectsChanged;
        }
        toolbar = new(settings, commands, studio.IsActive, () => recording.IsBusy,
            () => ScreenMark.Core.AtomicJson.Write(SettingsPath, settings), ExecutePresentationCommand, studio.DismissTop, studio);
        recording.BusyChanged += toolbar.UpdateState;
        if (settings.ToolbarVisible) toolbar.Show();
        var menu = new System.Windows.Forms.ContextMenuStrip();
        void InvokeCommand(Action action)
        {
            try { action(); }
            catch (Exception error) { System.Windows.MessageBox.Show(error.Message, "PicoPeg"); }
        }
        System.Windows.Forms.ToolStripItem Add(string label, Action action) =>
            menu.Items.Add(label, null, (_, _) => Dispatcher.Invoke(() => InvokeCommand(action)));
        string CaptureLabel() => Ui.Action("capture") + (settings.Shortcuts.TryGetValue("capture", out var key) ? " · " + key : "");
        var captureItem = Add(CaptureLabel(), Capture);
        var desktopItem = Add(chinese ? "全桌面截图" : "Capture entire desktop", commands["fullScreen"]);
        captureDelay.Tick += (_, _) =>
        {
            captureDelay.Stop();
            if (!quitting) InvokeCommand(Capture);
        };
        var delayItem = Add(chinese ? "延时截图（3秒）" : "Capture after 3 seconds", captureDelay.Start);
        Add(chinese ? "编辑剪贴板图片" : "Edit clipboard image", () =>
        {
            if (System.Windows.Clipboard.GetImage() is {} image) studio.EditWithResult(image, HandleOutput);
            else System.Windows.MessageBox.Show(Ui.T("剪贴板中没有图片，请先复制一张图片。", "Copy an image to the clipboard first."), "PicoPeg");
        });
        Add(chinese ? "打开图片" : "Open image", () => {var dialog=new Microsoft.Win32.OpenFileDialog{Title=Ui.T("打开图像","Open image"),Filter=Ui.T("图像|*.png;*.jpg;*.jpeg;*.bmp","Images|*.png;*.jpg;*.jpeg;*.bmp")};PrepareDialog(dialog);if(dialog.ShowDialog()==true){var image=ImageFiles.Load(dialog.FileName);studio.EditWithResult(image,HandleOutput);}});
        Add(chinese ? "帮助" : "Help", () => System.Windows.MessageBox.Show(Ui.T($"PicoPeg 小木夹\n{CaptureLabel()}。拖动框选，单击吸附窗口，Esc 取消。\n贴图双击再次编辑，右键调整透明度或挂架。\n晾衣架拖动排序或拖出文件；悬停查看原图。\n绘制时 Ctrl+F10 显隐工具，Ctrl+F11 锁定穿透，Ctrl+加减调节。\nShift 按住临时穿透；松键或失焦恢复。\n隐藏工具或穿透时可从浮条、托盘或恢复控件找回。\nEsc 不会停止录屏。",$"PicoPeg\n{CaptureLabel()}. Drag to select, click to snap, Esc to cancel.\nDouble-click a pin to edit; its menu offers opacity and hanging.\nDrag shelf cards to reorder or export; hover for the full source.\nWhile drawing: Ctrl+F10 tools, Ctrl+F11 locked passthrough, Ctrl+plus/minus size.\nHold Shift for temporary passthrough; release or focus loss restores input.\nRestore tools/input through the floating bar, tray or recovery controls.\nEsc never stops recording."),"PicoPeg"));
        foreach (var effect in new[] { "highlight", "laser", "spotlight", "magnifier", "whiteboard", "guide", "draw", "keystrokes" })
        {
            var effectItem = (System.Windows.Forms.ToolStripMenuItem)Add(Ui.Action(effect), commands[effect]);
            menu.Opening += (_, _) => effectItem.Checked = studio.IsActive(effect);
        }
        foreach(var command in new[]{"sizeDown","sizeUp","toggleControls","togglePassthrough"}){var key=command;Add(Ui.Hint(key),commands[key]);}
        var recordRegionItem = Add(chinese ? "录制区域" : "Record region", RecordRegion);
        var recordDesktopItem = Add(chinese ? "录制整个桌面" : "Record desktop", () => { if (!recording.IsBusy) StartRecording(System.Windows.Forms.SystemInformation.VirtualScreen); });
        var closePinsItem = Add(chinese ? "关闭全部贴图" : "Close all pins",()=>{foreach(var pin in pins.ToArray())pin.Close();});
        var restorePinItem = Add(chinese ? "恢复贴图" : "Restore last pin", commands["restorePin"]);
        var togglePinsItem = Add(chinese ? "显示/隐藏贴图" : "Show/hide pins",()=>{foreach(var pin in pins){if(pin.IsVisible)pin.Hide();else pin.Show();}});
        Add(chinese ? "晾衣架" : "Clothesline", ShowShelf);
        var stopItem = Add(chinese ? "停止录制" : "Stop recording", () => recording.Stop());
        Add(chinese ? "演示设置" : "Presentation settings", () => ConfigureSection(1));
        var recordSettingsItem = Add(chinese ? "录屏设置" : "Recording settings", ConfigureHost);
        Add(chinese ? "快捷键设置" : "Shortcut settings", () => ConfigureSection(4));
        Add(chinese ? "显示/隐藏工具条" : "Show/hide toolbar",ToggleToolbar);
        Add(chinese ? "退出" : "Quit", Quit);
        menu.Opening += (_, _) =>
        {
            bool selecting = Windows.OfType<Selection>().Any(window => window.IsVisible);
            captureItem.Text = CaptureLabel();
            captureItem.Enabled = desktopItem.Enabled = !selecting;
            delayItem.Enabled = !selecting && !captureDelay.IsEnabled;
            recordRegionItem.Enabled = recordDesktopItem.Enabled = !selecting && !recording.IsBusy;
            recordSettingsItem.Enabled = !recording.IsBusy;
            stopItem.Enabled = recording.CanStop;
            closePinsItem.Enabled = togglePinsItem.Enabled = pins.Count > 0;
            restorePinItem.Enabled = lastPin.HasImage;
        };
        trayIcon = LoadTrayIcon();
        tray = new() { Text = Ui.T("PicoPeg 小木夹", "PicoPeg"), Icon = trayIcon, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(() =>
        {
            if (!settings.ToolbarVisible) ToggleToolbar();
            else toolbar?.ReturnToScreen();
        });
        if(lifecycle)Dispatcher.BeginInvoke(new Action(()=>LifecycleTest(directory)));
    }

    internal static System.Drawing.Icon LoadTrayIcon()
    {
        using var icons = typeof(App).Assembly.GetManifestResourceStream("PicoPeg.ico")
            ?? throw new InvalidDataException("Missing PicoPeg.ico");
        using var icon = new System.Drawing.Icon(icons, System.Windows.Forms.SystemInformation.SmallIconSize);
        return (System.Drawing.Icon)icon.Clone();
    }

    void ToggleEffect(string key)
    {
        if (key != "draw" || studio!.IsActive(key)) { studio!.Toggle(key); return; }
        var before = Windows.Cast<Window>().ToHashSet();
        studio.Toggle(key);
        // The desktop editor is created synchronously. Its recovery controls are owned windows.
        var canvas = Windows.Cast<Window>().FirstOrDefault(w => !before.Contains(w) && w.Owner == null && w.Topmost && w.AllowsTransparency);
        if (canvas != null) toolbar?.TrackDrawing(canvas);
    }
    bool ExecutePresentationCommand(string key)
    {
        bool handled = studio!.TryExecutePresentationCommand(key);
        if (handled) { toolbar?.UpdateState(); toolbar?.RefreshDrawingOrder(); }
        return handled;
    }

    async void LifecycleTest(string root){var log=new System.Text.StringBuilder();try{
        var image=new System.Windows.Media.Imaging.RenderTargetBitmap(320,180,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Freeze();
        SelfTest.CheckTray(tray!.ContextMenuStrip!, hasPin:false, canRestore:false);
        for(int round=0;round<3;round++){
            commands["clothesline"]();shelf!.Close();
            foreach(var action in new[]{"pin","hang"}){
                var popup=new CaptureActions(image,HandleOutput);popup.Show();popup.Activate();await System.Threading.Tasks.Task.Delay(150);
                var button=popup.ActionButton(action);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await System.Threading.Tasks.Task.Delay(150);
                if(action=="pin"&&!pins.Any(p=>p.IsVisible))throw new InvalidOperationException("Pin missing");
                if(action=="hang"&&shelf?.IsVisible!=true)throw new InvalidOperationException("Shelf missing");
                if(action=="pin")SelfTest.CheckTray(tray.ContextMenuStrip!, hasPin:true, canRestore:round>0);
                log.AppendLine("PASS production popup click "+action+" round="+round);
            }
            foreach(var pin in pins.ToArray())pin.Close();shelf?.Close();
            if(tray?.Visible!=true||toolbar?.IsVisible!=true)throw new InvalidOperationException("Resident UI lost");
            SelfTest.CheckTray(tray.ContextMenuStrip!, hasPin:false, canRestore:true);
            log.AppendLine("PASS resident tray/toolbar after content close and context-sensitive pin commands");
        }
        if(new ScreenMark.Core.Store(root).Items.Count!=3)throw new InvalidOperationException("Restart persistence missing");
        log.AppendLine("PASS persisted shelf reload");
    }catch(Exception error){log.AppendLine("FAIL "+error);}finally{File.WriteAllText(Path.Combine(root,"lifecycle.txt"),log.ToString());toolbar?.CloseForExit();Shutdown(log.ToString().Contains("FAIL")?1:0);}}
    bool quitting;
    async void Quit()
    {
        if (quitting) return;
        quitting = true;
        captureDelay.Stop();
        try
        {
            if (recording != null) await recording.StopForExitAsync();
            toolbar?.CloseForExit();
            Shutdown();
        }
        catch (Exception error)
        {
            quitting = false;
            System.Windows.MessageBox.Show(error.Message, "PicoPeg");
        }
    }
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e){toolbar?.CloseForExit();base.OnSessionEnding(e);}
    void ToggleToolbar(){settings.ToolbarVisible=!settings.ToolbarVisible;toolbar?.ApplyVisibility(settings.ToolbarVisible);ScreenMark.Core.AtomicJson.Write(SettingsPath,settings);}
    // A new explicit capture supersedes the timer and must not stack selection overlays.
    bool BeginSelectionRequest()
    {
        captureDelay.Stop();
        if (quitting) return false;
        if (Windows.OfType<CaptureActions>().FirstOrDefault() is { } capture)
        {
            if (capture.IsVisible) capture.Activate();
            return false;
        }
        if (Windows.OfType<Selection>().FirstOrDefault(window => window.IsVisible) is not { } active) return true;
        active.Activate();
        return false;
    }
    void RecordRegion(){if(recording!.IsBusy || !BeginSelectionRequest())return;var hidden=toolbar?.Suspend();try{new Selection(r=>{try{StartRecording(new(r.X,r.Y,r.Width,r.Height));}catch(Exception error){System.Windows.MessageBox.Show(error.Message,"PicoPeg");}finally{hidden?.Dispose();}},cancelled:()=>hidden?.Dispose()).Show();}catch{hidden?.Dispose();throw;}}
    void StartRecording(System.Drawing.Rectangle region){if(recording!.IsBusy || !BeginSelectionRequest())return;var hidden=toolbar?.Suspend();try{recording.Start(region,RecordingDirectory,path=>{try{RecordingCompleted(path);}finally{hidden?.Dispose();}},error=>{hidden?.Dispose();System.Windows.MessageBox.Show(error,"PicoPeg");},()=>hidden?.Dispose());}catch{hidden?.Dispose();throw;}}
    string RecordingDirectory => DataPaths.OutputDirectory(settings.RecordingDirectory);
    void RecordingCompleted(string path) {try{store ??= new(directory);store.Add(path);if(!quitting)ShowShelf();var files=new System.Collections.Specialized.StringCollection{path};if(settings.RecordingAutoCopy)System.Windows.Clipboard.SetFileDropList(files);}catch(Exception error){System.Windows.MessageBox.Show(error.Message,"PicoPeg");}}
    void ConfigureHost() => ConfigureSection(0);
    void ConfigureSection(int tab) {
        if (Windows.OfType<HostPreferences>().FirstOrDefault() is { } existing)
        {
            existing.SelectTab(tab); existing.Activate(); return;
        }
        bool registered;
        try { registered=LoginStartup.Enabled(); }
        catch(Exception error) { System.Windows.MessageBox.Show(error.Message,"PicoPeg");return; }
        settings.LaunchAtLogin=registered;
        var initialDrawing = studio!.CurrentPreferences;
        var initialRecording = recording!.CurrentOptions;
        var window=new HostPreferences(settings,commands.Keys,initialDrawing,initialRecording,tab);var command=window.Command;var key=window.Key;var startup=window.Startup;var language=window.LanguageChoice;var visible=window.Toolbar;var save=window.Save;
        save.Click+=(_,_)=>{var id=(string)command.SelectedValue;var old=settings.Shortcuts.GetValueOrDefault(id);var hadOld=settings.Shortcuts.ContainsKey(id);var original=System.Text.Json.JsonSerializer.Serialize(settings);bool saved=false;try{
            var nextDrawing = window.ReadDrawing();
            var nextRecording = window.ReadRecording();
            ScreenMark.Core.Shortcut? next=string.IsNullOrWhiteSpace(key.Text)?null:ScreenMark.Core.Shortcut.Parse(key.Text);
            if(next!=null && settings.Shortcuts.Any(pair=>pair.Key!=id && pair.Value==next.Value))throw new InvalidOperationException(Ui.T("快捷键重复","Duplicate shortcut"));
            if(hotkeys.Remove(id,out var previous))previous.Dispose();
            try{if(next is {} shortcut)hotkeys[id]=new(shortcut.Modifiers,shortcut.Key,commands[id]);}catch{if(hadOld)hotkeys[id]=new(old.Modifiers,old.Key,commands[id]);throw;}
            if(next is {} value)settings.Shortcuts[id]=value;else settings.Shortcuts.Remove(id);
            settings.ToolbarVisible=visible.IsChecked==true;toolbar?.ApplyVisibility(settings.ToolbarVisible);settings.LaunchAtLogin=startup.IsChecked==true;settings.Language=(string)language.SelectedValue;settings.AutoSaveScreenshots=window.AutoSave.IsChecked==true;settings.AutoEditCapture=window.AutoEdit.IsChecked==true;settings.RecordingAutoCopy=window.AutoCopy.IsChecked==true;settings.ScreenshotDirectory=window.Screenshots.Text.Trim();settings.RecordingDirectory=window.Recordings.Text.Trim();foreach(var folder in new[]{settings.ScreenshotDirectory,settings.RecordingDirectory})if(folder.Length>0&&!Path.IsPathFullyQualified(folder))throw new InvalidOperationException(Ui.T("请填写绝对目录路径","Use an absolute folder path"));
            DataPaths.OutputDirectory(settings.ScreenshotDirectory);
            DataPaths.OutputDirectory(settings.RecordingDirectory);
            ScreenMark.Core.AtomicJson.Write(SettingsPath,settings);saved=true;toolbar?.UpdateState();
            if (initialDrawing != nextDrawing) studio.ApplyPreferences(nextDrawing);
            if (initialRecording != nextRecording) recording.ApplyOptions(nextRecording);
            if (registered != settings.LaunchAtLogin) LoginStartup.Set(settings.LaunchAtLogin);
            window.Close();
        }catch(Exception error){var restored=System.Text.Json.JsonSerializer.Deserialize<ScreenMark.Core.Settings>(original)!;foreach(var property in typeof(ScreenMark.Core.Settings).GetProperties())if(property.CanWrite)property.SetValue(settings,property.GetValue(restored));toolbar?.ApplyVisibility(settings.ToolbarVisible);if(hotkeys.Remove(id,out var failed))failed.Dispose();try{if(hadOld)hotkeys[id]=new(old.Modifiers,old.Key,commands[id]);if(saved) {
            ScreenMark.Core.AtomicJson.Write(SettingsPath,settings);
            if(studio.CurrentPreferences != initialDrawing) studio.ApplyPreferences(initialDrawing);
            if(recording.CurrentOptions != initialRecording) recording.ApplyOptions(initialRecording);
        }}catch(Exception rollback){System.Windows.MessageBox.Show(rollback.Message,"PicoPeg restore");}System.Windows.MessageBox.Show(error.Message,"PicoPeg");}};window.ShowDialog();toolbar?.UpdateState();
    }
    ScreenMark.Core.Store? store;
    Shelf? shelf;
    void ShowShelf() { if(shelf!=null){shelf.Refresh();shelf.Show();shelf.Activate();return;} store ??= new(directory); shelf = new Shelf(store, path => { if (path.EndsWith(".png")) studio!.EditWithResult(ImageFiles.Load(path),HandleOutput); else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); });shelf.Closed+=(_,_)=>shelf=null;shelf.Show(); }
    static void PrepareDialog(Microsoft.Win32.FileDialog dialog)
    {
        if (DataPaths.IsolatedRoot is not { } root) return;
        dialog.InitialDirectory = root;
        dialog.AddToRecent = false;
    }
    void Capture() {
        if (!BeginSelectionRequest()) return;
        var suspension=studio!.SuspendForCapture();
        var toolbarLease=toolbar?.Suspend();
        try {new Selection(r=>{try{CaptureRegion(new(r.X,r.Y,r.Width,r.Height));}catch(Exception error){System.Windows.MessageBox.Show(error.Message);}finally{suspension.Dispose();toolbarLease?.Dispose();}},cancelled:()=>{suspension.Dispose();toolbarLease?.Dispose();}).Show();}
        catch{suspension.Dispose();toolbarLease?.Dispose();throw;}
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmFlush();
    void CaptureRegion(System.Drawing.Rectangle bounds)
    {
        if (!BeginSelectionRequest()) return;
        using var suspension=studio!.SuspendForCapture();
        using var toolbarLease=toolbar?.Suspend();
        DwmFlush();
        bounds=System.Drawing.Rectangle.Intersect(bounds,System.Windows.Forms.SystemInformation.VirtualScreen);
        if(bounds.Width<=0||bounds.Height<=0)throw new InvalidOperationException("Selected region is outside the desktop.");
        var image = CapturePixels.Read(bounds);
        if(settings.AutoSaveScreenshots){try{var folder=DataPaths.OutputDirectory(settings.ScreenshotDirectory);Directory.CreateDirectory(folder);OutputFiles.Save(image,Path.Combine(folder,"PicoPeg-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".png"));}catch(Exception error){System.Windows.MessageBox.Show(error.Message,"PicoPeg");}}
        var popup = new CaptureActions(image, HandleOutput, bounds, studio,
            recording!.IsBusy ? null : () => StartRecording(bounds), settings.AutoEditCapture);
        // Keep floating tools out of the editor, including during Save As and retry.
        var hideBar = toolbar?.Suspend();
        var hideEffects = studio.SuspendForCapture();
        void Restore() { hideEffects.Dispose(); hideBar?.Dispose(); }
        popup.Closed += (_, _) => Restore();
        try { popup.Show(); popup.Activate(); }
        catch { Restore(); throw; }
    }
    readonly List<Pin> pins = new();
    readonly PinRecovery lastPin = new();
    bool restoringPin;
    async void RestorePin()
    {
        if (restoringPin || quitting) return;
        restoringPin = true;
        try
        {
            var image = await lastPin.RestoreAsync();
            if (image != null && !quitting) ShowPin(image);
        }
        catch (Exception error) { if (!quitting) System.Windows.MessageBox.Show(error.Message, "PicoPeg"); }
        finally { restoringPin = false; }
    }
    void ShowPin(BitmapSource image)
    {
        var pin=new Pin(image,studio!,HandleOutput);
        pins.Add(pin);
        pin.Closed += (sender, args) =>
        {
            pins.Remove(pin);
            if (!quitting) _ = lastPin.RememberAsync(pin.Source);
        };
        pin.Show();
    }
    bool HandleOutput(BitmapSource result,string action){try{return TryHandleResult(result,action);}catch(Exception error){System.Windows.MessageBox.Show(error.Message,"PicoPeg");return false;}}
    bool TryHandleResult(BitmapSource result, string action) {
        if(action=="cancel")return false;
        if(action=="copy") { System.Windows.Clipboard.SetImage(result); return true; }
        if(action=="pin" || action=="apply") { ShowPin(result);return true; }
        if(action=="save")return OutputFiles.SaveSelected(result,()=>{var dialog=new Microsoft.Win32.SaveFileDialog{Title=Ui.T("保存图像","Save image"),Filter=Ui.T("PNG 图像|*.png","PNG image|*.png"),FileName="PicoPeg.png"};PrepareDialog(dialog);return dialog.ShowDialog()==true?dialog.FileName:null;});
        if(action=="hang"){store??=new(directory);OutputFiles.Hang(result,store);try{ShowShelf();}catch(Exception error){System.Windows.MessageBox.Show(error.Message,"PicoPeg");}return true;}

        return false;
    }
    protected override void OnExit(ExitEventArgs e) { toolbar?.CloseForExit(); escape?.Dispose(); foreach(var key in hotkeys.Values)key.Dispose(); tray?.Dispose(); trayIcon?.Dispose(); recording?.Dispose(); studio?.Dispose(); singleton.Dispose(); base.OnExit(e); }
}
