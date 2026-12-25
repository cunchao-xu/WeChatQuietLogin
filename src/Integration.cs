using System;
using System.IO;
using Microsoft.Win32;
using System.Threading;
using System.Runtime.InteropServices;

namespace QuietLogin {
internal static partial class App {
    internal const string Title="微信静默登录助手";
#if TEST
    internal static readonly string Registration=RunPath+@"\Uninstall";
    internal static readonly string Shortcut=Path.Combine(Home,Title+".lnk");
#else
    internal const string Registration=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\WeChatQuietLogin";
    internal static readonly string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Title+".lnk");
#endif
    internal enum State { Off, On, Other, Blocked, Broken }
    internal static State StartupState() {
        using(var k=Registry.CurrentUser.OpenSubKey(RunPath)) {
            object v=k==null?null:k.GetValue(Name);
            if(v==null) return State.Off;
            if(!OwnCommand(v as string)) return State.Blocked;
            if(!String.Equals(Command,v as string,StringComparison.OrdinalIgnoreCase)) return State.Other;
#if !TEST
            using(var approval=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run")) {
                var bytes=approval==null?null:approval.GetValue(Name) as byte[];
                if(bytes!=null && bytes.Length>0 && (bytes[0]==3 || bytes[0]==7)) return State.Broken;
            }
#endif
            return State.On;
        }
    }
    internal static bool IsBusy() {
        Mutex handle;
        if(!Mutex.TryOpenExisting(MutexName,out handle)) return false;
        handle.Dispose();
        return true;
    }
    internal static bool StopTask() {
        EventWaitHandle stop;
        if(!EventWaitHandle.TryOpenExisting(@"Local\"+Name+".Stop",out stop)) return false;
        using(stop) return stop.Set();
    }
    static string Link(bool save) {
        var type=Type.GetTypeFromProgID("WScript.Shell",true);
        dynamic shell=Activator.CreateInstance(type);
        try {
            dynamic shortcut=shell.CreateShortcut(Shortcut);
            try {
                if(save) {
                    shortcut.TargetPath=Installed;
                    shortcut.WorkingDirectory=Home;
                    shortcut.Arguments="--panel";
                    shortcut.Description=Title;
                    shortcut.IconLocation=Installed+",0";
                    shortcut.Save();
                }
                return (string)shortcut.TargetPath;
            } finally { Marshal.FinalReleaseComObject(shortcut); }
        } finally { Marshal.FinalReleaseComObject(shell); }
    }
    static bool Same(string x,string y) { return String.Equals(x,y,StringComparison.OrdinalIgnoreCase); }
    internal static State InstallState() {
        using(var key=Registry.CurrentUser.OpenSubKey(Registration)) {
            string path=key==null?null:key.GetValue("HelperPath") as string;
            if(key!=null && (String.IsNullOrEmpty(path) || !Same(key.GetValue("UninstallString") as string,"\""+path+"\" --uninstall")))
                return State.Blocked;
            if(File.Exists(Shortcut)) {
                string target=Link(false);
                if(!Same(target,path??Installed)) return State.Blocked;
                if(key==null) return State.Broken;
            }
            if(key==null) return State.Off;
            if(!Same(path,Installed)) return State.Other;
            return File.Exists(Shortcut)?State.On:State.Broken;
        }
    }
    internal static void Install() {
        var state=InstallState();
        if(state==State.Blocked || state==State.Other) throw new IOException("同名快捷方式或其他安装已存在，请先从原目录卸载。");
        if(state==State.On) return;
        if(!Log("准备安装到当前用户的开始菜单")) throw new IOException("请把程序解压到可写目录。");
        bool existed=File.Exists(Shortcut);
        Directory.CreateDirectory(Path.GetDirectoryName(Shortcut));
        try {
            if(!Same(Link(true),Installed)) throw new IOException("快捷方式验证失败。");
            using(var key=Registry.CurrentUser.CreateSubKey(Registration)) {
                key.SetValue("HelperPath",Installed);
                key.SetValue("UninstallString","\""+Installed+"\" --uninstall");
                key.SetValue("DisplayName",Title);
                key.SetValue("InstallLocation",Home);
                key.SetValue("DisplayIcon",Installed+",0");
                key.SetValue("NoModify",1);
                key.SetValue("NoRepair",1);
            }
        } catch {
            if(!existed && File.Exists(Shortcut) && Same(Link(false),Installed)) File.Delete(Shortcut);
            if(state==State.Off) {
                using(var k=Registry.CurrentUser.OpenSubKey(Registration))
                    if(k!=null && Same(k.GetValue("HelperPath") as string,Installed)) Registry.CurrentUser.DeleteSubKey(Registration,false);
            }
            throw;
        }
        Log("已安装开始菜单快捷方式和 Windows 应用条目，保留原自启动设置");
    }
    internal static void Uninstall() {
        var state=InstallState();
        if(state!=State.On && state!=State.Broken) throw new IOException("没有找到属于当前目录的安装，未删除任何文件。");
        var boot=StartupState();
        if((boot==State.On || boot==State.Broken) && Setup(false)!=0) throw new IOException("未能停用自启动。");
        StopTask();
        if(File.Exists(Shortcut) && Same(Link(false),Installed)) File.Delete(Shortcut);
        Registry.CurrentUser.DeleteSubKey(Registration,false);
        Log("已卸载当前用户的应用条目及快捷方式，保留便携文件与日志");
    }
}
}
