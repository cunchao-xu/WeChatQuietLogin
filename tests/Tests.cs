using System;
using System.Drawing;
using System.IO;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
namespace QuietLogin {
internal static class Tests {
    static int failures,checks;
    static void Check(bool condition,string label) {
        checks++;
        if(!condition) { failures++; Console.WriteLine("FAIL "+label); }
    }
    static void Sample(double scale,string label,bool expect,bool dark=false) {
        using(var b=new Bitmap((int)(296*scale),(int)(388*scale)))
        using(var g=Graphics.FromImage(b)) {
            g.Clear(dark?Color.FromArgb(32,32,32):Color.White);
            int x=(int)(60*scale),y=(int)(255*scale),w=(int)(175*scale),h=(int)(37*scale);
            if(label=="original") {
                using(var stream=typeof(Vision).Assembly.GetManifestResourceStream("login.png"))
                using(var img=new Bitmap(stream)) g.DrawImage(img,x,y,w,h);
            } else {
                using(var bg=new SolidBrush(Color.FromArgb(7,193,96)))
                using(var font=new Font(label[0]<128?"Segoe UI":"Microsoft YaHei UI",(float)(14*scale),GraphicsUnit.Pixel))
                using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    g.FillRectangle(bg,x,y,w,h);
                    g.DrawString(label,font,Brushes.White,new RectangleF(x,y,w,h),fmt);
                }
            }
            double score;
            var point=Vision.Find(b,out score);
            Check(point.HasValue==expect && (!expect || (Math.Abs(point.Value.X-x-w/2)<=2*scale && Math.Abs(point.Value.Y-y-h/2)<=2*scale)),
                label+" scale="+scale+" score="+score);
            Console.WriteLine("{0:0.00} {1} {2:0.000}",scale,label,score);
        }
    }
    sealed class Mock : Form {
        public bool Down,Up;
        protected override bool ShowWithoutActivation {get { return true; }}
        protected override void OnMouseDown(MouseEventArgs e) { Down=e.Button==MouseButtons.Left && Math.Abs(e.X-148)<=3 && Math.Abs(e.Y-270)<=3; }
        protected override void OnMouseUp(MouseEventArgs e) { Up=Down && e.Button==MouseButtons.Left; }
        protected override void OnPaint(PaintEventArgs e) {
            using(var stream=typeof(Vision).Assembly.GetManifestResourceStream("login.png"))
            using(var img=new Bitmap(stream)) e.Graphics.DrawImage(img,60,252,175,37);
        }
    }
    static void MockTest() {
        using(var f=new Mock()) {
            f.FormBorderStyle=FormBorderStyle.None;
            f.StartPosition=FormStartPosition.Manual;
            f.Location=new Point(-20000,-20000);
            f.ClientSize=new Size(296,388);
            f.ShowInTaskbar=false;
            f.Text="微信";
            f.Show(); f.Refresh();
            Application.DoEvents();
            var win=Desktop.Windows(new HashSet<int>{Process.GetCurrentProcess().Id}).Find(w=>w.Handle==f.Handle);
            Check(win!=null,"mock window enumeration");
            if(win==null) return;
            using(var b=Desktop.Capture(f.Handle,win.Size)) {
                double score=0;
                Check(b!=null && Vision.Find(b,out score).HasValue,"PrintWindow client capture");
                Console.WriteLine("CAP "+(b==null?"none":b.Size+" "+b.GetPixel(74,266))+" "+score);
            }
            var stable=new App.Stable();
            var p=new Point(148,270);
            Check(!stable.Confirm(win,p,"UIA"),"first frame");
            Check(!stable.Confirm(win,p,"image"),"mode changed");
            Check(stable.Confirm(win,p,"image"),"same target twice");
            stable.Reset();
            Check(!stable.Confirm(win,p,"image"),"reset");
            Check(Desktop.Click(win,p),"send to mock only");
            Application.DoEvents();
            Check(f.Down && f.Up,"received click");
            f.Hide();
            Check(!Desktop.Click(win,p),"reject hidden");
        }
    }
    static void LocalFiles() {
        Check(App.Log("probe") && File.Exists(Path.Combine(App.Home,"logs","status.log")),"local log");
        string backup=Path.Combine(App.LogDir,"status.previous.log");
        for(int i=0;i<2;i++) {
            File.WriteAllText(App.LogPath,new string((char)('A'+i),270000));
            Check(App.Log("新日志") && File.ReadAllText(backup)[0]=='A'+i &&
                File.ReadAllText(App.LogPath).Contains("新日志"),"log rotation");
        }
        Check(App.OwnCommand("\"C:\\Tools\\WeChatQuietLogin.exe\" --startup"),"moved helper");
        Check(!App.OwnCommand("\"C:\\Tools\\other.exe\" --startup"),"unrelated startup value");
        var config=Path.Combine(App.Home,"config.json");
        Check(Settings.Load(App.Home).MaxClicks==2,"optional settings");
        File.WriteAllText(config,"{\"maxClicks\":3,\"wechatPath\":\"D:/微信/Weixin.exe\",\"autoLaunch\":false,\"retrySeconds\":20}");
        var s=Settings.Load(App.Home);
        Check(!s.AutoLaunch && s.MaxClicks==3 && s.Retry==20 && s.Timeout==300 && s.WechatPath=="D:/微信/Weixin.exe","settings parsed");
        foreach(var bad in new[]{"{","[]","{\"maxClicks\":0}","{\"autoLaunch\":1}","{\"maxClicks\":5}",
            "{\"timeoutSeconds\":20}","{\"wechatPath\":\"D:/other.exe\"}","{\"unk\":1}"}) {
            File.WriteAllText(config,bad);
            Check(App.Main(new[]{"--dry-run"})==7,"reject unsafe config "+bad);
        }
        File.Delete(config);
        var png=Path.Combine(App.Home,"test.png");
        File.WriteAllText(png,"bad");
        Check(!Vision.LoadTemplate(png),"corrupt template");
        using(var b=new Bitmap(175,37))
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Segoe UI",16,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
            g.Clear(Color.FromArgb(7,193,96));
            b.Save(png,System.Drawing.Imaging.ImageFormat.Png);
            Check(!Vision.LoadTemplate(png),"no text template");
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.DrawString("Sign In",font,Brushes.White,new RectangleF(0,0,175,37),fmt);
            b.Save(png,System.Drawing.Imaging.ImageFormat.Png);
            using(var frame=new Bitmap(296,388))
            using(var canvas=Graphics.FromImage(frame)) {
                canvas.DrawImageUnscaled(b,60,255);
                double score;
                string reason;
                Check(!Vision.Find(frame,out score).HasValue,"unrecognized before template");
                Check(Vision.LoadTemplate(png),"external template");
                Check(Vision.Find(frame,out score,out reason).HasValue && reason=="外部样本","user template detection");
                canvas.DrawImageUnscaled(b,60,185);
                Check(!Vision.Find(frame,out score,out reason).HasValue && reason.Contains("多个"),"ambiguous sample");
            }
        }
        File.Delete(png);
        Vision.LoadTemplate(png);
    }
    static void SetupTest() {
        // The TEST target uses a random non-startup subkey and temporary folder.
        try {
            Check(App.Main(new[]{"--enable"})==0,"enable isolated");
            Check(App.Main(new[]{"--enable"})==0,"update isolated");
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(App.RunPath)) {
                Check(App.Installed==typeof(Tests).Assembly.Location && File.Exists(App.Installed) &&
                    (string)key.GetValue(key.GetValueNames()[0])=="\""+App.Installed+"\" --startup","in-place startup command");
            }
            Check(App.Main(new[]{"--disable"})==0,"disable isolated");
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(App.RunPath))
                Check(key.ValueCount==0,"startup removed");
        } finally {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(App.RunPath,false);

        }
    }
    static void PanelTest() {
        try {
            var ui=new Dashboard();
            var root=ui.Get<System.Windows.Controls.Grid>("Root");
            var button=new Func<string,System.Windows.Controls.Button>(name=>ui.Get<System.Windows.Controls.Button>(name));
            Action<string> click=name=>button(name).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(button("Test").IsEnabled && button("Login").IsEnabled,"panel actions");
            const string defaultName="GPT 龙娘";
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains(defaultName),"default theme is GPT dragon");
            Check(ui.Window.Icon!=null && ui.Window.Icon==ui.Get<System.Windows.Controls.Image>("Logo").Source,"app and panel share avatar");
            Check(ui.Get<System.Windows.Controls.Image>("DragonAvatar").Source==ui.Window.Icon,"skin preview avatar");
            Check(App.StartupState()==App.State.Off && App.InstallState()==App.State.Off,"portable state");
            App.Install();
            Check(App.InstallState()==App.State.On && File.Exists(App.Shortcut),"shortcut and uninstall entry");
            Check(App.StartupState()==App.State.Off,"install does not enable auto start");
            click("Boot");
            Check(App.StartupState()==App.State.On,"switch on");
            click("Boot");
            Check(App.StartupState()==App.State.Off && App.InstallState()==App.State.On,"switch off independently");
            click("Boot");
            App.Uninstall();
            Check(!File.Exists(App.Shortcut) && App.InstallState()==App.State.Off && App.StartupState()==App.State.Off,"uninstall");
            Check(File.Exists(App.LogPath) && File.Exists(App.Installed),"preserve data");
            ui=new Dashboard();
            click("Logs");
            Check(ui.Get<System.Windows.Controls.TextBox>("LogText").Text.Contains("已卸载"),"log display");
            click("History");
            Check(ui.Get<System.Windows.Controls.TextBox>("LogText").Text.StartsWith("B"),"backup log");
            click("Back");
            Check(ui.Get<System.Windows.Controls.Border>("Full").Visibility==System.Windows.Visibility.Collapsed,"return");
            File.WriteAllText(App.LogPath,"");
            App.Log("启动安全测试，不操作微信");
            App.Log("已验证微信进程签名");
            App.Log("找到候选窗口  442 × 581");
            App.Log("找到登录按钮 · 内置样本，文字相似度 0.886");
            App.Log("测试完成，本次未点击");
            ui=new Dashboard();
            root=ui.Get<System.Windows.Controls.Grid>("Root");
            root.Measure(new System.Windows.Size(810,682));
            root.Arrange(new System.Windows.Rect(0,0,810,682));
            root.UpdateLayout();
            Check(root.ActualHeight==682 && button("Test").ActualWidth>=130,"panel layout");
            var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1215,1023,144,144,System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(root);
            var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using(var stream=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PanelPreview.png"))) encoder.Save(stream);
            click("Themes");
            Check(ui.Get<System.Windows.Controls.Border>("ThemePane").Visibility==System.Windows.Visibility.Visible,"appearance panel");
            root.UpdateLayout();
            var theme=new System.Windows.Media.Imaging.RenderTargetBitmap(1215,1023,144,144,System.Windows.Media.PixelFormats.Pbgra32);
            theme.Render(root);
            var themeEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
            themeEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(theme));
            using(var stream=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ThemePreview.png"))) themeEncoder.Save(stream);
            click("ChooseSummer");
            Check(ui.Get<System.Windows.Controls.Image>("SummerAvatar").Source==ui.Window.Icon,"Summer avatar");
            var summerIcon=ui.Window.Icon;
            var summerArt=ui.Get<System.Windows.Controls.Image>("Artwork").Source;
            click("ChooseDragon");
            var dragonArt=ui.Get<System.Windows.Controls.Image>("Artwork").Source;
            Check(dragonArt!=null && dragonArt!=summerArt,"Dragon banner");
            Check(ui.Window.Icon!=summerIcon && ui.Get<System.Windows.Controls.Image>("DragonAvatar").Source==ui.Window.Icon,"Dragon avatar");
            Check(ui.Get<System.Windows.Controls.Image>("Logo").Source==ui.Window.Icon,"Dragon panel icon");
            click("ChooseRecall");
            Check(ui.Window.Icon!=summerIcon && ui.Get<System.Windows.Controls.Image>("RecallAvatar").Source==ui.Window.Icon,"Recall avatar");
            Check(ui.Get<System.Windows.Controls.Image>("Artwork").Source!=summerArt,"Recall banner");
            Check(ui.Get<System.Windows.Controls.Image>("Logo").Source==ui.Window.Icon,"Recall panel icon");
            Check(ui.Get<System.Windows.Controls.Image>("Artwork").Source!=dragonArt,"distinct Dragon and Recall banners");
            click("ChooseDragon");
            ui.Get<System.Windows.Controls.Slider>("Position").Value=23;
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains("GPT 龙娘") &&
                ui.Get<System.Windows.Controls.Slider>("Position").Value==23,"persist Dragon theme and framing");
            click("ChooseRecall");
            ui.Get<System.Windows.Controls.Slider>("Position").Value=37;
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains("洛天依·再生") &&
                ui.Get<System.Windows.Controls.Slider>("Position").Value==37,"persist Recall theme and framing");
            click("ChooseMint");
            Check(ui.Get<System.Windows.Controls.Image>("SummerAvatar").Source==ui.Window.Icon,"mint avatar");
            Check(ui.Get<System.Windows.Controls.Canvas>("Mint").Visibility==System.Windows.Visibility.Visible,"mint theme");
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.Canvas>("Night").Visibility==System.Windows.Visibility.Collapsed,"persist theme");
            click("ChooseNight");
            Check(ui.Get<System.Windows.Controls.Canvas>("Night").Visibility==System.Windows.Visibility.Visible,"restore night theme");
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains("窗边月色"),"original night theme");
            click("ChooseSummer");
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains("海风来信"),"persist Summer");
            string custom=Path.Combine(App.Home,"wallpaper.png");
            using(var stream=typeof(Tests).Assembly.GetManifestResourceStream("Night.png"))
            using(var file=File.Create(custom)) stream.CopyTo(file);
            ui.Apply(custom,30,true);
            ui.Get<System.Windows.Controls.Slider>("Position").Value=60;
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains("wallpaper.png") &&
                ui.Get<System.Windows.Controls.Slider>("Position").Value==60,"remember custom image and framing");
            File.Delete(custom);
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains(defaultName),"missing image fallback");
            Check(ui.Get<System.Windows.Controls.Image>("DragonAvatar").Source==ui.Window.Icon,"missing image restores dragon icon");
            string themePath=Path.Combine(App.Home,"appearance.local");
            File.WriteAllLines(themePath,new[]{"recall","37"});
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.Image>("RecallAvatar").Source==ui.Window.Icon &&
                ui.Get<System.Windows.Controls.Slider>("Position").Value==37,"existing Recall preference");
            File.Delete(themePath);
            ui=new Dashboard();
            Check(ui.Get<System.Windows.Controls.TextBlock>("ThemeStatus").Text.Contains(defaultName) &&
                ui.Get<System.Windows.Controls.Slider>("Position").Value==0,"reset to GPT dragon");
        } finally {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(App.Registration,false);
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(App.RunPath,false);
            if(File.Exists(App.Shortcut)) File.Delete(App.Shortcut);
        }
    }
    static void FlowTest() {
        using(var f=new Mock())
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset)) {
            f.FormBorderStyle=FormBorderStyle.None;
            f.StartPosition=FormStartPosition.Manual;
            f.Location=new Point(-20000,-20000);
            f.ClientSize=new Size(296,388);
            f.ShowInTaskbar=false;
            f.Text="微信";
            f.Show(); f.Refresh();
            int pid=Process.GetCurrentProcess().Id, result=-1;
            bool done=false;
            int scans=0;
            var worker=new Thread(delegate() {
                result=App.Run(stop,6,100,delegate(out bool exists) {
                    exists=true;
                    scans++;
                    if(scans==1) return new List<Desktop.Window>();
                    if(done) return new List<Desktop.Window>{new Desktop.Window {Main=true,Visible=true}};
                    return Desktop.Windows(new HashSet<int>{pid});
                });
            });
            worker.IsBackground=true;
            worker.Start();
            var timer=Stopwatch.StartNew();
            while(worker.IsAlive && timer.ElapsedMilliseconds<8000) {
                Application.DoEvents();
                if(f.Up) done=true;
                Thread.Sleep(10);
            }
            stop.Set();
            Console.WriteLine("FLOW done={0} result={1} scans={2}",done,result,scans);
            Check(done && result==0 && scans>=5,"mock automatic discovery, click and exit");
        }
    }
    [STAThread]
    public static int Main() {
        Desktop.SetDpi();
        foreach(double s in new[]{1.0,1.25,1.5,1.75,2.0,2.5,3.0}) {
            Check(Desktop.LoginSize(new Size((int)(296*s),(int)(388*s)),s),"DPI "+s);
            Sample(s,"original",true,s>=2);
            Sample(s,"登录",true);
            Sample(s,"Log In",true,true);
            foreach(string text in new[]{"取消登录","发送","确认","切换账号","添加朋友","退出微信","同意","打开微信","重新登录","Delete","Sign Up"," "}) Sample(s,text,false);
        }
        Check(Desktop.Allowed("Log in") && Desktop.Allowed("进入微信") && !Desktop.Allowed("取消登录"),"allowed");
        LocalFiles();
        MockTest();
        SetupTest();
        FlowTest();
        PanelTest();
        bool first;
        using(var m=new Mutex(false,App.MutexName,out first)) {
            Check(first && App.Main(new[]{"--dry-run"})==8,"single instance");
        }
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset)) {
            Check(App.Run(stop,0,1)==2,"timeout without querying live desktop");
            stop.Set();
            Check(App.Run(stop)==2,"stop without querying live desktop");
        }
        Console.WriteLine("{0} checks, {1} failures",checks,failures);
        string log=System.IO.Path.Combine(App.Home,"status.log");
        if(System.IO.File.Exists(log)) System.IO.File.Delete(log);
        File.Delete(Path.Combine(App.LogDir,"status.previous.log"));
        File.Delete(App.LogPath);
        Directory.Delete(App.LogDir);
        Directory.Delete(App.Home);
        return failures;
    }
}
}
