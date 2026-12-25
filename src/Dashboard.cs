using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Input;
using System.Diagnostics;
using System.Linq;

namespace QuietLogin {
internal sealed partial class Dashboard {
    internal readonly Window Window;
    readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(700) };
    Process job;
    bool dry,previous,ready,busy,external;
    string snapshot=null;
    App.State boot,install;
    internal T Get<T>(string name) where T:class { return (T)Window.FindName(name); }
    Button Button(string id) { return Get<Button>(id); }
    TextBlock Text(string id) { return Get<TextBlock>(id); }
    SolidColorBrush Color(string hex) {
        var brush=Window.TryFindResource("P"+hex.Substring(1)) as SolidColorBrush;
        return brush ?? Paint(hex);
    }
    static void Error(Window owner,Exception e) {
        App.Log("面板操作失败 "+e.GetType().Name);
        MessageBox.Show(owner,e.Message,App.Title,MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    void Bind(string name,Action click) {
        Button(name).Click+=delegate {
            try { click(); }
            catch(Exception e) { Error(Window,e); }
        };
    }
    internal static int Show() {
        try {
            var ui=new Dashboard();
            ui.Window.ShowDialog();
            return 0;
        } catch(Exception ex) {
            App.Log("面板无法加载 "+ex.GetBaseException().Message);
            MessageBox.Show(ex.GetBaseException().Message,App.Title,MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
    internal Dashboard() {
        using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("Panel.xaml"))
            Window=(Window)XamlReader.Load(stream);
        InitTheme();
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min(area.Width/Window.Width,area.Height/Window.Height));
        Window.Width*=scale; Window.Height*=scale;
        Get<Grid>("TitleBar").MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e) {
            if(e.LeftButton==MouseButtonState.Pressed) Window.DragMove();
        };
        Bind("Close",()=>Window.Close());
        Bind("Min",()=>Window.WindowState=WindowState.Minimized);
        Bind("GitHub",()=>OpenPath("https://github.com/cunchao-xu/WeChatQuietLogin"));
        Bind("Folder",()=>OpenPath(App.Home));
        Bind("LogDir",()=> { Directory.CreateDirectory(App.LogDir); OpenPath(App.LogDir); });
        Bind("Test",()=>Start(true));
        Bind("Login",()=> {
            if(busy) {
                if(App.StopTask()) Text("Summary").Text="正在停止本次任务…";
                else Text("Summary").Text="任务正在切换状态，请稍后重试。";
            } else Start(false);
        });
        Bind("Boot",Toggle);
        Bind("Install",ChangeInstall);
        Bind("Logs",()=>Full(false));
        Bind("Back",()=>Get<Border>("Full").Visibility=Visibility.Collapsed);
        Bind("History",()=>Full(!previous));
        Bind("Open",()=> {
            if(!File.Exists(FileName)) { Text("FileLabel").Text="尚未生成日志，请先运行一键测试。"; return; }
            Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+FileName+"\"");
        });
        Bind("Copy",()=> {
            if(File.Exists(FileName)) {
                Clipboard.SetText(Get<TextBox>("LogText").Text);
                Text("FileLabel").Text="已复制到剪贴板";
            }
        });
        Window.PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
            if(e.Key==Key.Escape && Get<Border>("Full").IsVisible) Get<Border>("Full").Visibility=Visibility.Collapsed;
            else if(e.Key==Key.Escape) Get<Border>("ThemePane").Visibility=Visibility.Collapsed;
        };
        Window.Activated+=delegate { Refresh(); };
        Window.Loaded+=delegate { timer.Start(); };
        Window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if(job==null || dry || job.HasExited) return;
            var choice=MessageBox.Show(Window,"关闭面板后继续本次登录任务吗？\n\n选择“否”会同时停止任务。",App.Title,MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
            if(choice==MessageBoxResult.Cancel) e.Cancel=true;
            else if(choice==MessageBoxResult.No && !App.StopTask() && !job.HasExited) {
                e.Cancel=true;
                Text("Summary").Text="任务正在启动，请稍后点击停止任务。";
            }
        };
        Window.Closed+=delegate { timer.Stop(); if(job!=null) job.Dispose(); };
        timer.Tick+=delegate { Tick(); };
        Refresh();
    }
    static void OpenPath(string dir) {
        Process.Start(new ProcessStartInfo(dir) { UseShellExecute=true });
    }
    static bool Running() {
        int session;
        using(var self=Process.GetCurrentProcess()) session=self.SessionId;
        bool found=false;
        foreach(string name in new[]{"WeChat","Weixin"})
        foreach(var p in Process.GetProcessesByName(name)) using(p) {
            try { if(p.SessionId==session) found=true; } catch(Exception) {}
        }
        return found;
    }
    void Refresh() {
        try {
            boot=App.StartupState();
            bool on=boot==App.State.On;
            Get<Border>("Track").Background=Color(on?"#00A36A":"#C7D4D1");
            Get<System.Windows.Shapes.Ellipse>("Knob").HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
            Text("BootHint").Text=on?"已开启 · 登录后静默运行":boot==App.State.Other?"已指向其他目录":boot==App.State.Blocked?"同名启动项冲突":boot==App.State.Broken?"系统已禁用 · 点击查看":"已关闭 · 登录后不运行";
            Button("Boot").ToolTip=on?"关闭自启动并停止当前任务":"设置登录 Windows 后静默运行";
            install=App.InstallState();
            bool installed=install==App.State.On;
            Button("Install").Content=installed?"卸载":install==App.State.Broken?"修复":"安装";
            Text("InstallTitle").Text=installed?"助手已安装":"安装助手";
            Text("InstallHint").Text=installed?"可从开始菜单打开":install==App.State.Other?"其他目录已安装":install==App.State.Blocked?"同名应用或快捷方式冲突":"添加到 Windows 开始菜单";
            Button("Install").ToolTip=installed?"移除应用条目、快捷方式及当前自启动，保留本文件夹":"原地安装，保留本文件夹，不自动启用自启动";
        } catch(Exception) {
            Text("InstallHint").Text="无法读取系统设置";
        }
        Tick();
    }
    void Toggle() {
        var actual=App.StartupState();
        if(actual!=boot) { Refresh(); return; }
        if(boot==App.State.Broken) {
            MessageBox.Show(Window,"请在 Windows 任务管理器的“启动应用”中启用 WeChatQuietLogin。也可用 02 脚本删除启动项。",App.Title);
            return;
        }
        if(boot==App.State.Other && MessageBox.Show(Window,"将自启动从其他目录改为当前目录？",App.Title,MessageBoxButton.OKCancel)!=MessageBoxResult.OK) return;
        int rc=App.Worker(boot==App.State.On?"--disable":"--enable");
        Refresh();
        if(rc!=0) throw new IOException(Result(rc));
    }
    void ChangeInstall() {
        if(install==App.State.On) ConfirmUninstall(Window);
        else App.Install();
        Refresh();
    }
    internal static int ConfirmUninstall(Window owner) {
        const string ask="卸载此助手并关闭它的自启动？\n\n将移除开始菜单和已安装应用条目，保留程序文件、配置与日志。不会卸载微信。";
        try {
            if(MessageBox.Show(owner,ask,App.Title,MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK) return 0;
            App.Uninstall();
            if(owner==null) MessageBox.Show("已卸载。便携文件和日志已保留。",App.Title);
            return 0;
        } catch(Exception e) { Error(owner,e); return 1; }
    }
    void Start(bool test) {
        if(job!=null || App.IsBusy()) { Tick(); return; }
        job=Process.Start(new ProcessStartInfo(App.Installed,test?"--test-ui":"--manual") {
            WorkingDirectory=App.Home,UseShellExecute=false,CreateNoWindow=true
        });
        dry=test;
        Text("Summary").Text=test?"正在识别微信窗口和登录按钮，不会点击。":"正在执行登录。需要手机确认时，请在微信中完成。";
        Tick();
    }
    internal static string Result(int code) {
        switch(code) {
            case 0: return "已检测到主窗口，任务结束。请以微信显示的登录状态为准。";
            case 2: return "等待超时。请检查登录页面或手机确认提示。";
            case 3: return "无法向目标窗口发送点击，已停止操作。";
            case 5: return "无法设置自启动，请检查启动项冲突和目录长度。";
            case 6: return "日志目录无法写入，请把程序解压到可写目录。";
            case 7: return "配置有误，请根据日志提示修改 config.json。";
            case 8: return "已有任务运行，本次操作已跳过。";
            case 9: return "本次任务已停止，开机自启动设置保持不变。";
            case 10: return "微信未运行。请先打开微信，再在登录页测试。";
            case 11: return "无法验证微信程序签名，请检查安装来源及运行权限。";
            case 12: return "尚未发现可识别的窗口。请恢复微信登录窗口再试。";
            case 13: return "未匹配到登录按钮。请检查页面，或查看日志了解原因。";
            case 14: return "测试通过，已找到登录按钮。本次未点击，可选择立即登录。";
            case 15: return "检测到微信主窗口，可能已登录。本次未点击。";
            case 16: return "找到多个候选窗口。请仅保留一个登录窗口再试。";
            default: return "操作未完成。请查看运行日志。";
        }
    }
    void Tick() {
        if(job!=null && job.HasExited) {
            Text("Summary").Text=Result(job.ExitCode);
            job.Dispose(); job=null;
        }
        bool task=job!=null || App.IsBusy();
        if(!ready || task!=busy) {
            busy=task; ready=true;
            Button("Test").IsEnabled=!task;
            Text("TestText").Text=task && job!=null && dry?"测试中…":"一键测试";
            bool stop=task && (job==null || !dry);
            Text("LoginText").Text=stop?"停止任务":"立即登录";
            Get<System.Windows.Shapes.Path>("Play").Data=Geometry.Parse(stop?"M4,4 H16 V16 H4 Z":"M4,3 L16,10 4,17 Z");
            Button("Login").ToolTip=stop?"仅停止当前任务，保留自启动设置":"真实操作，可能启动微信并点击登录";
            Button("Login").IsEnabled=!task || stop;
            if(task && job==null) { external=true; Text("Summary").Text="后台任务正在运行，可在下方查看进度。"; }
            else if(!task && external) { external=false; Text("Summary").Text="后台任务已结束，请查看下方日志。"; }
        }
        bool running=Running();
        Text("Presence").Text=running?"微信运行中":"微信未启动";
        Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Color(running?"#00AF73":"#869A96");
        ReadLog();
    }
    string FileName { get { return previous?Path.Combine(App.LogDir,"status.previous.log"):App.LogPath; } }
    void Full(bool history) {
        previous=history;
        Get<Border>("Full").Visibility=Visibility.Visible;
        Button("History").Content=history?"返回当前日志":"查看上份日志";
        Button("History").IsEnabled=history || File.Exists(Path.Combine(App.LogDir,"status.previous.log"));
        Text("FileLabel").Text=FileName;
        snapshot=null;
        ReadLog();
    }
    DateTime stamp;
    void ReadLog() {
        try {
            var file=Get<Border>("Full").Visibility==Visibility.Visible ? FileName : App.LogPath;
            var changed=File.GetLastWriteTimeUtc(file);
            if(snapshot==file && changed==stamp) return;
            string raw="";
            if(File.Exists(file)) using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream,Encoding.UTF8)) raw=reader.ReadToEnd();
            if(file==FileName) {
                var box=Get<TextBox>("LogText");
                bool bottom=snapshot==null || box.VerticalOffset+box.ViewportHeight+4>=box.ExtentHeight;
                box.Text=raw.Length==0?"还没有日志。运行一次测试即可生成。":raw;
                if(bottom) box.ScrollToEnd();
            }
            if(file==App.LogPath) {
                var rows=Get<StackPanel>("Events");
                rows.Children.Clear();
                var lines=raw.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
                if(lines.Length==0) {
                    rows.Children.Add(new TextBlock { Text="暂无运行记录",Margin=new Thickness(0,30,0,7),FontSize=15,HorizontalAlignment=HorizontalAlignment.Center,Foreground=Color("#506B62") });
                    rows.Children.Add(new TextBlock { Text="点击上方「一键测试」，这里会显示检测过程。",FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,Foreground=Color("#758B84") });
                }
                foreach(string line in lines.Skip(Math.Max(0,lines.Length-5))) {
                    bool dated=line.Length>20 && line[4]=='-' && line[13]==':';
                    string msg=dated?line.Substring(19).Trim():line;
                    var row=new DockPanel { Height=26, ToolTip=line };
                    row.Children.Add(new TextBlock {Text=dated?line.Substring(11,8):"—",Width=84,FontSize=14,FontFamily=new FontFamily("Consolas"),VerticalAlignment=VerticalAlignment.Center,Foreground=Color("#758982")});
                    bool warning=new[]{"失败","错误","超时","异常","未找到","未匹配","未识别"}.Any(msg.Contains);
                    row.Children.Add(new System.Windows.Shapes.Ellipse {Width=6,Height=6,Fill=Color(warning?"#ECA243":"#42B791"),Margin=new Thickness(0,0,11,0)});
                    row.Children.Add(new TextBlock {Text=msg,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,Foreground=Color("#37534B")});
                    rows.Children.Add(row);
                }
            }
            stamp=changed; snapshot=file;
        } catch(IOException) {} catch(UnauthorizedAccessException) { Text("Summary").Text="无法读取日志，请检查文件夹权限。"; }
    }
}
}
