using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace QuietLogin {
internal static class Vision {
    internal static bool Position(Point p,Size s) {
        return Math.Abs(p.X-s.Width/2)<=s.Width*0.12 && p.Y>=s.Height*0.46 && p.Y<=s.Height*0.91;
    }
    // Compare the white glyphs separately from the green shape; button width can vary.
    sealed class Glyph {
        internal double Ratio,Norm;
        internal double[] Data=new double[56*14];
        internal double Score(Glyph other) {
            if(Math.Abs(Math.Log(Ratio/other.Ratio))>0.18) return 0;
            double dot=0;
            for(int i=0;i<Data.Length;i++) dot+=Data[i]*other.Data[i];
            return dot/(Norm*other.Norm);
        }
    }
    static int[] Pixels(Bitmap b) {
        int[] pixels=new int[b.Width*b.Height];
        var data=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
        finally { b.UnlockBits(data); }
        return pixels;
    }
    static int Ink(int color) {
        int r=(color>>16)&255,g=(color>>8)&255,b=color&255;
        return Math.Max(0,Math.Min(r,Math.Min(g,b))-80);
    }
    static Glyph Read(int[] img,int stride,Rectangle area) {
        int left=area.Right,top=area.Bottom,right=-1,bottom=-1;
        for(int y=area.Top;y<area.Bottom;y++)
        for(int x=area.Left;x<area.Right;x++) {
            if(Ink(img[y*stride+x])<55) continue;
            left=Math.Min(left,x); right=Math.Max(right,x);
            top=Math.Min(top,y); bottom=Math.Max(bottom,y);
        }
        int w=right-left+1,h=bottom-top+1;
        if(w<10 || h<6 || Math.Abs(left+right-area.Left-area.Right)>area.Width*0.22 ||
            Math.Abs(top+bottom-area.Top-area.Bottom)>area.Height*0.45) return null;
        var glyph=new Glyph { Ratio=(double)w/h };
        // Area resampling averages anti-aliased strokes at different DPI settings.
        for(int v=0;v<14*4;v++)
        for(int u=0;u<56*4;u++) {
            int x=left+(2*u+1)*w/(56*8),y=top+(2*v+1)*h/(14*8);
            glyph.Data[(v/4)*56+u/4]+=Ink(img[y*stride+x]);
        }
        foreach(double d in glyph.Data) glyph.Norm+=d*d;
        glyph.Norm=Math.Sqrt(glyph.Norm);
        return glyph.Norm>0 ? glyph : null;
    }
    static readonly List<Glyph> Rejected=new List<Glyph>();
    static readonly Lazy<List<Glyph>> Reference=new Lazy<List<Glyph>>(BuildReference);
    static List<Glyph> BuildReference() {
        var list=new List<Glyph>();
        using(var stream=typeof(Vision).Assembly.GetManifestResourceStream("login.png"))
        using(var b=new Bitmap(stream)) {
            list.Add(Read(Pixels(b),b.Width,new Rectangle(22,6,130,25)));
        }
        foreach(string name in new[]{"进入微信","登录","登入","進入微信","登錄","Log In","Log in","Enter WeChat","退出微信","打开微信","关闭微信","重启微信","安装微信","更新微信","取消","确定","确认","注册"})
        foreach(int height in new[]{13,14,16,17,18,20,21,24,25,26,28,35,42}) {
            using(var b=new Bitmap(320,64))
            using(var g=Graphics.FromImage(b))
            using(var font=new Font(name[0]<128?"Segoe UI":"Microsoft YaHei UI",height,GraphicsUnit.Pixel))
            using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                g.Clear(Color.Black);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.DrawString(name,font,Brushes.White,new RectangleF(0,0,b.Width,b.Height),format);
                var glyph=Read(Pixels(b),b.Width,new Rectangle(Point.Empty,b.Size));
                if(glyph!=null) (Desktop.Allowed(name)?list:Rejected).Add(glyph);
            }
        }
        return list;
    }
    static bool Green(int color) {
        int r=(color>>16)&255,g=(color>>8)&255,b=color&255;
        return g>=120 && g-r>=72 && g-b>=30 && b>=40 && b-r>=20;
    }
    static Glyph custom;
    static Glyph ButtonText(int[] pixels,int stride,int l,int t,int width,int height) {
        return Read(pixels,stride,new Rectangle(l+width/10,t+height/8,width-2*(width/10),height-2*(height/8)));
    }
    internal static bool LoadTemplate(string path) {
        custom=null;
        if(!System.IO.File.Exists(path)) return false;
        try {
            if(new System.IO.FileInfo(path).Length<=1048576)
            using(var b=new Bitmap(path)) {
                int w=b.Width,h=b.Height;
                if(b.RawFormat.Guid==ImageFormat.Png.Guid && w>=50 && w<=1200 && h>=15 && h<=300 && w>=2.3*h && w<=8*h) {
                    var pixels=Pixels(b);
                    if(Array.FindAll(pixels,Green).Length>=0.65*w*h) {
                        var glyph=ButtonText(pixels,w,0,0,w,h);
                        if(glyph!=null && Reference.Value.Count>0 && !Rejected.Exists(x=>glyph.Score(x)>=0.89)) {
                            custom=glyph;
                            App.Log("已加载 templates/login.png 外部登录按钮样本");
                            return true;
                        }
                    }
                }
            }
        } catch(Exception) {}
        App.Log("忽略无效的 templates/login.png，请检查图片格式、裁剪边界和文字。继续使用内置识别");
        return false;
    }
    static void Add(int index,bool[] mask,int[] queue,ref int count) {
        if(mask[index]) { mask[index]=false; queue[count++]=index; }
    }
    internal static Point? Find(Bitmap image,out double best) {
        string reason;
        return Find(image,out best,out reason);
    }
    internal static Point? Find(Bitmap image,out double best,out string reason) {
        reason="未找到符合布局的绿色按钮";
        best=0;
        int w=image.Width,h=image.Height;
        var pixels=Pixels(image);
        var mask=new bool[pixels.Length];
        for(int i=(int)(h*0.36)*w;i<pixels.Length;i++) mask[i]=Green(pixels[i]);
        var queue=new int[pixels.Length];
        string source="";
        Point? match=null;
        for(int start=0;start<mask.Length;start++) {
            if(!mask[start]) continue;
            int count=0,l=w,r=0,t=h,b=0;
            Add(start,mask,queue,ref count);
            for(int j=0;j<count;j++) {
                int i=queue[j],x=i%w,y=i/w;
                l=Math.Min(l,x); r=Math.Max(r,x); t=Math.Min(t,y); b=Math.Max(b,y);
                if(x>0) Add(i-1,mask,queue,ref count);
                if(x+1<w) Add(i+1,mask,queue,ref count);
                if(y>0) Add(i-w,mask,queue,ref count);
                if(y+1<h) Add(i+w,mask,queue,ref count);
            }
            int width=r-l+1,height=b-t+1;
            var center=new Point((l+r)/2,(t+b)/2);
            if(!Position(center,image.Size) || width<w*0.30 || width>w*0.94 ||
                height<h*0.045 || height>h*0.18 || width<2.3*height || width>8*height ||
                count<0.72*width*height) continue;
            var glyph=ButtonText(pixels,w,l,t,width,height);
            reason="按钮文字不清晰";
            if(glyph==null) continue;
            double score=0;
            foreach(var reference in Reference.Value)
                if(reference!=null) score=Math.Max(score,glyph.Score(reference));
            double supplied=custom==null ? 0 : glyph.Score(custom);
            if(supplied>=0.86) score=Math.Max(score,supplied);
            best=Math.Max(best,score);
            if(score<0.81) { reason="按钮文字不匹配"; continue; }
            if(Rejected.Exists(other=>glyph.Score(other)>=score-0.02)) { reason="排除相似的非登录按钮"; continue; }
            if(match.HasValue) { reason="识别到多个可能的登录按钮"; return null; }
            match=center;
            source=score==supplied ? "外部样本" : "内置样本";
        }
        if(match.HasValue) reason=source;
        return match;
    }
}
}
