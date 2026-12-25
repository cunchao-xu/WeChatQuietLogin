using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
namespace QuietLogin {
internal static class Desktop {
    delegate bool Callback(IntPtr window, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int X,Y,Right,Bottom; }
    [DllImport("user32")] static extern bool EnumWindows(Callback cb, IntPtr data);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("shcore")] static extern int SetProcessDpiAwareness(int value);
    [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
    internal static void SetDpi() {
        try { if(SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch(EntryPointNotFoundException) {}
        try { SetProcessDpiAwareness(2); } catch(EntryPointNotFoundException) {}
    }
    static Size Client(IntPtr h) {
        Rect r;
        return GetClientRect(h,out r) ? new Size(r.Right,r.Bottom) : Size.Empty;
    }
    internal sealed class Window {
        internal IntPtr Handle;
        internal int Pid;
        internal Size Size;
        internal bool Main, Visible;
    }
    internal static bool LoginSize(Size size,double dpi) {
        double ratio=(double)size.Width/Math.Max(1,size.Height);
        return ratio>=0.52 && ratio<=1.10 && size.Width/dpi>=185 && size.Width/dpi<=550
            && size.Height/dpi>=240 && size.Height/dpi<=740;
    }
    internal static List<Window> Windows(HashSet<int> trusted) {
        var list=new List<Window>();
        EnumWindows(delegate(IntPtr h,IntPtr data) {
            int pid;
            GetWindowThreadProcessId(h,out pid);
            if(!trusted.Contains(pid)) return true;
            var t=new StringBuilder(80);
            GetWindowText(h,t,t.Capacity);
            string title=t.ToString().Trim().ToLowerInvariant();
            if(title!="微信" && title!="wechat" && title!="weixin" && title!="微信测试版" && title!="微信測試版") return true;
            var c=new StringBuilder(128);
            GetClassName(h,c,c.Capacity);
            string cls=c.ToString();
            var size=Client(h);
            double scale=1;
            try { scale=Math.Max(1,GetDpiForWindow(h)/96.0); } catch(EntryPointNotFoundException) {}
            bool main=cls=="WeChatMainWndForPC" || (cls.StartsWith("Qt") && cls.Contains("QWindow") &&
                size.Width/scale>=485 && size.Height/scale>=430 && !LoginSize(size,scale));
            if(main || (IsWindowVisible(h) && IsWindowEnabled(h) && !IsIconic(h) && LoginSize(size,scale)))
                list.Add(new Window {Handle=h,Pid=pid,Size=size,Visible=IsWindowVisible(h),Main=main});
            return true;
        },IntPtr.Zero);
        return list;
    }
    internal static Bitmap Capture(IntPtr h,Size size) {
        // Some renderers report success for PW_CLIENTONLY but return a blank frame.
        // Prefer full-window rendering and crop off the non-client frame.
        Rect r;
        Point origin=Point.Empty;
        if(GetWindowRect(h,out r) && ClientToScreen(h,ref origin)) {
            var bounds=new Size(r.Right-r.X,r.Bottom-r.Y);
            var rect=new Rectangle(origin.X-r.X,origin.Y-r.Y,size.Width,size.Height);
            if(new Rectangle(Point.Empty,bounds).Contains(rect)) {
                using(var full=Render(h,bounds,2)) {
                    if(full!=null && HasContent(full)) return full.Clone(rect,full.PixelFormat);
                }
                using(var legacy=Render(h,bounds,0)) {
                    if(legacy!=null && HasContent(legacy)) return legacy.Clone(rect,legacy.PixelFormat);
                }
            }
        }
        return Render(h,size,3);
    }
    static bool HasContent(Bitmap image) {
        int first=image.GetPixel(0,0).ToArgb();
        for(int y=5;y<image.Height;y+=13)
        for(int x=5;x<image.Width;x+=13)
            if(image.GetPixel(x,y).ToArgb()!=first) return true;
        return false;
    }
    static Bitmap Render(IntPtr h,Size size,uint flags) {
        if(size.Width<=0 || size.Height<=0 || size.Width>2800 || size.Height>3600) return null;
        var bmp=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        bool ok=false;
        try {
            using(var g=Graphics.FromImage(bmp)) {
                IntPtr dc=g.GetHdc();
                try { ok=PrintWindow(h,dc,flags) || PrintWindow(h,dc,flags & 1); }
                finally { g.ReleaseHdc(dc); }
            }
            return ok ? bmp : null;
        } finally { if(!ok) bmp.Dispose(); }
    }
    internal static bool Allowed(string s) {
        s=(s??"").Trim().Replace(" ","").ToLowerInvariant();
        return s=="进入微信" || s=="登录" || s=="進入微信" || s=="登入" ||
            s=="登錄" || s=="login" || s=="enterwechat" || s=="enterweixin";
    }
    internal static Point? AccessibleButton(Window w) {
        try {
            var root=AutomationElement.FromHandle(w.Handle);
            var buttons=root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
            Point? result=null;
            foreach(AutomationElement el in buttons) {
                var info=el.Current;
                if(info.IsOffscreen || !info.IsEnabled || !Allowed(info.Name)) continue;
                var b=info.BoundingRectangle;
                if(b.IsEmpty || b.Width<0.22*w.Size.Width || b.Width>0.96*w.Size.Width
                    || b.Height<0.04*w.Size.Height || b.Height>0.21*w.Size.Height) continue;
                Point p=new Point((int)(b.X+b.Width/2),(int)(b.Y+b.Height/2));
                if(!ScreenToClient(w.Handle,ref p) || !Vision.Position(p,w.Size)) continue;
                if(result.HasValue) return null;
                result=p;
            }
            return result;
        } catch(Exception) { return null; }
    }
    internal static bool Click(Window w,Point p) {
        int pid;
        GetWindowThreadProcessId(w.Handle,out pid);
        if(pid!=w.Pid || !IsWindowVisible(w.Handle) || !IsWindowEnabled(w.Handle) ||
            IsIconic(w.Handle) || Client(w.Handle)!=w.Size || !Vision.Position(p,w.Size)) return false;
        var xy=new IntPtr((p.Y<<16)|(p.X & 65535));
        if(!PostMessage(w.Handle,0x200,IntPtr.Zero,xy)) return false;
        System.Threading.Thread.Sleep(35);
        if(!PostMessage(w.Handle,0x201,new IntPtr(1),xy)) return false;
        System.Threading.Thread.Sleep(55);
        return PostMessage(w.Handle,0x202,IntPtr.Zero,xy);
    }
}
}
