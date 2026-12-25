using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;

namespace QuietLogin {
internal static partial class App {
#if TEST
    static readonly string Name="QuietLoginTest-"+Guid.NewGuid().ToString("N");
    internal static readonly string RunPath=@"Software\"+Name;
    internal static readonly string Home=Path.Combine(Path.GetTempPath(),Name);
#else
    const string Name="WeChatQuietLogin";
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static readonly string Home=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
#endif
    internal static readonly string Installed=Assembly.GetExecutingAssembly().Location;
    internal static readonly string LogDir=Path.Combine(Home,"logs");
    internal static readonly string LogPath=Path.Combine(LogDir,"status.log");
    static readonly string Command="\""+Installed+"\" --startup";
    static Settings config=new Settings();
    static readonly object logLock=new object();
    internal static bool Log(string message) {
        lock(logLock) {
            try {
                Directory.CreateDirectory(LogDir);
                if(File.Exists(LogPath) && new FileInfo(LogPath).Length>=262144) {
                    string backup=Path.Combine(LogDir,"status.previous.log");
                    if(File.Exists(backup)) File.Replace(LogPath,backup,null);
                    else File.Move(LogPath,backup);
                }
                File.AppendAllText(LogPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+message+Environment.NewLine,System.Text.Encoding.UTF8);
                return true;
            } catch(Exception) { return false; }
        }
    }
    internal static bool OwnCommand(string command) {
        if(String.Equals(command,Command,StringComparison.OrdinalIgnoreCase)) return true;
        const string suffix="\" --startup";
        if(command==null || !command.StartsWith("\"") || !command.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
            || command.Length<=suffix.Length+1) return false;
        string path=command.Substring(1,command.Length-1-suffix.Length);
        return path.IndexOf('"')<0 && path.EndsWith(@"\WeChatQuietLogin.exe",StringComparison.OrdinalIgnoreCase);
    }
    static int Setup(bool enable) {
        if(enable && Command.Length>260) { Log("自启动路径过长，请移到较短路径"); return 5; }
        using(var key=Registry.CurrentUser.CreateSubKey(RunPath)) {
            object current=key.GetValue(Name);
            if(current!=null && !OwnCommand(current as string)) {
                Log("同名启动项与本工具不匹配，已保留原值"); return 5;
            }
            if(!enable) {
                key.DeleteValue(Name,false);
                StopTask();
                Log("已移除辅助工具自启动");
                return 0;
            }
            key.SetValue(Name,Command,RegistryValueKind.String);
            if(key.GetValue(Name) as string!=Command) { Log("启动项写入验证失败"); return 5; }
            Log("已启用自启动，直接运行当前目录的程序");
            return 0;
        }
    }
    static Point? Locate(Desktop.Window w,out string method,out string details) {
        method="UIA";
        details="";
        var p=Desktop.AccessibleButton(w);
        if(p.HasValue) return p;
        method="图像";
        using(var bmp=Desktop.Capture(w.Handle,w.Size)) {
            if(bmp==null) { details="窗口截图失败"; return null; }
            double score;
            string reason;
            p=Vision.Find(bmp,out score,out reason);
            details=reason+"，文字相似度 "+score.ToString("0.000");
            return p;
        }
    }
    static int DryRun(bool panel) {
        bool exists;
        var ids=Client.Processes(out exists);
        Log((Client.Installed(config.WechatPath)!=null?"已找到微信安装路径":"未定位微信安装路径")+
            " · "+(exists?"微信正在运行":"微信未启动")+" · "+ids.Count+" 个进程通过签名验证");
        var wins=Desktop.Windows(ids);
        if(wins.Count==0) Log(!exists?"未发现微信进程":ids.Count==0?"无法验证微信进程路径或签名":"没有符合条件的窗口，请确认登录页未最小化");
        int result=!exists?10:ids.Count==0?11:wins.Count==0?12:13;
        bool main=wins.Exists(x=>x.Main && x.Visible);
        int candidates=wins.FindAll(x=>!x.Main).Count;
        foreach(var w in wins) {
            string state="检测到主窗口特征";
            if(!w.Main) {
                string method,details;
                Point? p=Locate(w,out method,out details);
                state=p.HasValue ? "找到登录按钮 · "+method+" "+details+" 客户区坐标 ("+p.Value.X+", "+p.Value.Y+")" :
                    "未识别到登录按钮，"+details;
                if(p.HasValue) result=14;
            }
            Log(state+"  窗口 "+w.Size.Width+"×"+w.Size.Height+(w.Visible?"":"（隐藏）"));
        }
        if(main || (wins.Count>0 && candidates==0)) result=15;
        else if(candidates>1) result=16;
        if(result==16) Log("存在多个候选窗口，自动登录将暂停点击");
        return panel ? result : 0;
    }
    internal sealed class Stable {
        IntPtr previous;
        Point location;
        string mode;
        Size size;
        public bool Confirm(Desktop.Window w,Point p,string method) {
            bool ok=previous==w.Handle && size==w.Size && mode==method &&
                Math.Abs(p.X-location.X)<=3 && Math.Abs(p.Y-location.Y)<=3;
            previous=w.Handle; size=w.Size; location=p; mode=method;
            return ok;
        }
        public void Reset() { previous=IntPtr.Zero; }
    }
    static bool verified;
    static List<Desktop.Window> Scan(out bool exists) {
        var ids=Client.Processes(out exists);
        verified=ids.Count>0;
        return Desktop.Windows(ids);
    }
    internal delegate List<Desktop.Window> Scanner(out bool exists);
    internal static int Run(EventWaitHandle stop, int timeout=300, int poll=950, Scanner scan=null) {
        if(scan==null) scan=Scan;
        Log("开始等待微信");
        var clock=Stopwatch.StartNew();
        bool attemptedLaunch=false,everSeen=false,waiting=false;
        int clicks=0,mainSamples=0;
        string lastState="";
        double lastClick=-100;
        var stable=new Stable();
        IntPtr clicked=IntPtr.Zero;
        while(clock.Elapsed.TotalSeconds<timeout && !stop.WaitOne(0)) {
            bool exists;
            var wins=scan(out exists);
            everSeen|=exists;
            if(config.AutoLaunch && !everSeen && !attemptedLaunch && clock.Elapsed.TotalSeconds>=config.LaunchDelay) {
                attemptedLaunch=true;
                try { Client.Launch(config.WechatPath); } catch(Exception e) { Log("启动微信失败 "+e.GetType().Name); }
            }
            var candidates=wins.FindAll(x=>!x.Main);
            bool main=wins.Exists(x=>x.Main && (x.Visible || clock.Elapsed.TotalSeconds>=12));
            if(main && (candidates.Count==0 || waiting)) {
                if(++mainSamples>=2) { Log("连续检测到微信主窗口特征，退出"); return 0; }
            } else mainSamples=0;
            bool matched=false;
            string state=!exists ? "等待微信进程" : !verified ? "无法验证进程路径或签名" :
                main ? "正在确认主界面" : waiting || clicks>=config.MaxClicks ? "已点击，等待主界面或手机确认" :
                candidates.Count>1 ? "发现多个候选窗口，暂停点击" : "等待符合条件的登录页";
            if(candidates.Count==1 && !wins.Exists(x=>x.Main && x.Visible) && !waiting && clicks<config.MaxClicks) {
                var w=candidates[0];
                string method,details;
                var p=Locate(w,out method,out details);
                state=p.HasValue ? "找到登录按钮 "+method : "未匹配登录按钮，"+details;
                if(p.HasValue && (clicks==0 || clicked==w.Handle)) {
                    matched=true;
                    if(stable.Confirm(w,p.Value,method) && clock.Elapsed.TotalSeconds-lastClick>=config.Retry) {
                        if(stop.WaitOne(0)) break;
                        if(!Desktop.Click(w,p.Value)) { Log("消息发送失败，停止操作"); return 3; }
                        clicked=w.Handle;
                        lastClick=clock.Elapsed.TotalSeconds;
                        clicks++;
                        stable.Reset();
                        Log(method+" 识别，已发送第 "+clicks+" 次登录点击，等待主界面");
                    }
                }
            }
            if(state!=lastState) { Log(state); lastState=state; }
            if(!matched) {
                stable.Reset();
                if(clicks>0 && !waiting) {
                    waiting=true;
                    Log("不再发送点击，等待微信主界面");
                } // never click a confirmation or a new dialog
            }
            if(stop.WaitOne(waiting ? 1500 : poll)) break;
        }
        Log(stop.WaitOne(0) ? "已停用，退出" : "等待超时，未确认主界面。最后状态为 "+lastState+"，已点击 "+clicks+" 次");
        return 2;
    }
    internal static readonly string MutexName=@"Local\"+Name+".Instance";
    [STAThread]
    public static int Main(string[] args) {
        if(args.Length==0 || args[0]=="--panel") return Dashboard.Show();
        if(args[0]=="--uninstall") return Dashboard.ConfirmUninstall(null);
        // UI Automation runs on an MTA thread, isolated from the control panel.
        int code=1;
        var worker=new Thread(delegate() { code=Worker(args[0]); });
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start(); worker.Join();
        return code;
    }
    internal static int Worker(string option) {
        try {
            bool test=option=="--dry-run" || option=="--test-ui";
            if(option=="--disable") return Setup(false);
            if(option!="--startup" && option!="--manual" && !test && option!="--enable") return 4;
            if(!Log(test?"开始安全测试，不启动微信、不执行点击":option=="--enable"?"检查自启动设置":option=="--manual"?"开始手动登录任务":"开始静默登录任务")) return 6;
            try { config=Settings.Load(Home); }
            catch(InvalidDataException ex) { Log("config.json 配置错误，已停止。"+ex.Message); return 7; }
            if(option=="--enable") return Setup(true);
            bool first;
            using(var singleton=new Mutex(false,MutexName,out first)) {
                if(!first) { Log("已有实例在运行，跳过本次操作"); return option=="--startup"?0:8; }
                using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\"+Name+".Stop"))
                using(var deadline=new Timer(delegate(object state) { Log("达到硬超时，退出"); Environment.Exit(2); },
                    null,test?30000:(config.Timeout+15)*1000,Timeout.Infinite)) {
                    Desktop.SetDpi();
                    Vision.LoadTemplate(Path.Combine(Home,"templates","login.png"));
                    int rc=test ? DryRun(option=="--test-ui") : Run(stop,config.Timeout);
                    return stop.WaitOne(0) && option=="--manual" ? 9 : rc;
                }
            }
        } catch(Exception e) { Log("异常退出 "+e.GetType().Name); return 1; }
    }
}
}
