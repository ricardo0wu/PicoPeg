using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenMark.Core;
using ScreenMark.Studio;
namespace ScreenMark.App;
sealed class Selection : Window {
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] static extern nint WindowFromPoint(POINT p);
 [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint flags);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int attribute,out RECT rectangle,int size);
 [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out RECT r);
 [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int hgt,uint flags);
 struct POINT {public int X,Y;} struct RECT{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor,nint parameter);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
 delegate bool WindowVisitor(nint h,nint parameter);
 PixelRect? At(POINT point){PixelRect? found=null;var own=new WindowInteropHelper(this).Handle;EnumWindows((h,_)=>{if(h==own||!IsWindowVisible(h)||!GetWindowRect(h,out var r))return true;if(point.X<r.Left||point.X>=r.Right||point.Y<r.Top||point.Y>=r.Bottom)return true;if(DwmGetWindowAttribute(h,9,out var frame,Marshal.SizeOf<RECT>())==0)r=frame;found=new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);return false;},0);return found;}
 bool pendingHover;
 void UpdateSelection(PixelRect? value)
 {
     if (selected == value) return;
     selected = value;
     InvalidateVisual();
 }
 void CheckHover(object? sender, EventArgs args)
 {
     CompositionTarget.Rendering -= CheckHover;
     pendingHover = false;
     if (!IsVisible || IsMouseCaptured || !GetCursorPos(out var point)) return;
     UpdateSelection(hovered = At(point));
 }
 POINT start; PixelRect? selected,hovered; readonly Action<PixelRect> done; readonly bool isolated;
 public Selection(Action<PixelRect> done,bool isolated=false,Action? cancelled=null){bool committed=false;Closed+=(_,_)=>{CompositionTarget.Rendering -= CheckHover;if(!committed)cancelled?.Invoke();};this.done=done;this.isolated=isolated;WindowStyle=WindowStyle.None;AllowsTransparency=true;ResizeMode=ResizeMode.NoResize;Background=PicoTheme.Paint("#01000000");Topmost=true;ShowInTaskbar=false;Cursor=Cursors.Cross;
 if(isolated){Width=480;Height=320;Left=20;Top=20;Topmost=false;ShowActivated=false;selected=new(60,70,300,180);}
 SourceInitialized+=(_,_)=>{if(isolated)return;var r=System.Windows.Forms.SystemInformation.VirtualScreen;SetWindowPos(new WindowInteropHelper(this).Handle,0,r.X,r.Y,r.Width,r.Height,0);};
 MouseLeftButtonDown+=(_,_)=>{GetCursorPos(out start);hovered=At(start);UpdateSelection(null);CaptureMouse();};
 MouseMove += (_, _) =>
 {
     if (IsMouseCaptured)
     {
         if (GetCursorPos(out var p)) UpdateSelection(PixelRect.Between(start.X, start.Y, p.X, p.Y));
     }
     else if (!isolated && !pendingHover)
     {
         pendingHover = true;
         CompositionTarget.Rendering += CheckHover;
     }
 };
 MouseLeftButtonUp+=(_,_)=>{
     if (!IsMouseCaptured) return;
     // Releasing capture can synchronously refresh the hover rectangle. Freeze the actual drag first.
     PixelRect? region = GetCursorPos(out var end) ? PixelRect.OnRelease(start.X,start.Y,end.X,end.Y,hovered) : null;
     ReleaseMouseCapture();
     if (region is not { Width:>2, Height:>2 } r) return;
     committed=true;
     Close();
     Dispatcher.BeginInvoke(()=>done(r),System.Windows.Threading.DispatcherPriority.ContextIdle);
 };
 KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
 MouseRightButtonDown+=(_,_)=>{Hide();GetCursorPos(out var p);var target=GetAncestor(WindowFromPoint(p),2);if(GetWindowRect(target,out var r)){if(DwmGetWindowAttribute(target,9,out var visible,Marshal.SizeOf<RECT>())==0)r=visible;committed=true;Close();Dispatcher.BeginInvoke(()=>done(new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top)),System.Windows.Threading.DispatcherPriority.ContextIdle);}else Show();};
 }
 readonly Brush shade = PicoTheme.Paint("#55000000");
 readonly Pen accent = new(PicoTheme.Paint("#3BB7FF"), 1.5);
 protected override void OnRender(DrawingContext dc)
 {
     base.OnRender(dc);
     var mask = new RectangleGeometry(new Rect(RenderSize));
     if (selected is not {} r)
     {
         dc.DrawGeometry(shade, null, mask);
         return;
     }
     Point Local(int x, int y) => isolated ? new Point(x,y) : PointFromScreen(new Point(x,y));
     var bounds = new Rect(Local(r.X, r.Y), Local(r.X + r.Width, r.Y + r.Height));
     dc.DrawGeometry(shade, null, new CombinedGeometry(GeometryCombineMode.Exclude, mask, new RectangleGeometry(bounds)));
     dc.DrawRectangle(null, accent, bounds);
     var label = new FormattedText($"{r.Width} × {r.Height}  ·  " + Ui.T("拖动框选，Esc 取消", "Drag to select, Esc to cancel"),
         System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
         new Typeface(PicoTheme.Typeface, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal),
         12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
     var point = new Point(Math.Clamp(bounds.Left + 7, 9, Math.Max(9, ActualWidth-label.Width-10)),
         Math.Clamp(bounds.Top > 31 ? bounds.Top-24 : bounds.Top+9, 6, Math.Max(6, ActualHeight-label.Height-8)));
     dc.DrawRoundedRectangle(PicoTheme.Surface, null, new Rect(point.X-7,point.Y-4,label.Width+14,label.Height+8),6,6);
     dc.DrawText(label, point);
 }
}
