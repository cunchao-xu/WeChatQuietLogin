using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace QuietLogin {
internal static class Client {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileData { public uint Size; public string Path; public IntPtr File,Subject; }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData {
        public uint Size;
        public IntPtr Policy,Sip;
        public uint Ui,Revocation,Choice;
        public IntPtr Info;
        public uint Action;
        public IntPtr State,Url;
        public uint Flags,Context;
        public IntPtr Settings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
    static bool Verify(string path) {
        var file=new FileData {Size=(uint)Marshal.SizeOf(typeof(FileData)),Path=path};
        var data=new TrustData {Size=(uint)Marshal.SizeOf(typeof(TrustData)),Ui=2,Choice=1,Flags=0x1000};
        var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        data.Info=Marshal.AllocHGlobal((int)file.Size);
        Marshal.StructureToPtr(file,data.Info,false);
        try {
            if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0) return false;
            using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path))) {
                string name=cert.GetNameInfo(X509NameType.SimpleName,false);
                return name.StartsWith("Tencent ",StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("深圳市腾讯",StringComparison.Ordinal);
            }
        } finally {
            Marshal.DestroyStructure(data.Info,typeof(FileData));
            Marshal.FreeHGlobal(data.Info);
        }
    }
    static readonly Dictionary<string,DateTime> known=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
    internal static bool Trusted(string path) {
        try {
            string name=Path.GetFileName(path).ToLowerInvariant();
            if((name!="weixin.exe" && name!="wechat.exe") || !File.Exists(path)) return false;
            DateTime stamp=File.GetLastWriteTimeUtc(path),old;
            if(known.TryGetValue(path,out old) && old==stamp) return true;
            if(!Verify(path)) return false;
            known[path]=stamp;
            return true;
        } catch(Exception) { return false; }
    }
    static readonly int Session=Process.GetCurrentProcess().SessionId;
    internal static HashSet<int> Processes(out bool exists) {
        var ids=new HashSet<int>();
        exists=false;
        foreach(string name in new[]{"Weixin","WeChat"})
        foreach(var p in Process.GetProcessesByName(name))
        using(p) {
            try {
                if(p.SessionId!=Session) continue;
                exists=true;
                if(Trusted(p.MainModule.FileName)) ids.Add(p.Id);
            } catch(Exception) { }
        }
        return ids;
    }
    static IEnumerable<string> Paths() {
        foreach(string name in new[]{"Weixin","WeChat"}) {
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            foreach(string key in new[]{@"SOFTWARE\Tencent\",@"SOFTWARE\WOW6432Node\Tencent\"}) {
                string path=null;
                try {
                    using(var sub=hive.OpenSubKey(key+name))
                        if(sub!=null) path=sub.GetValue("InstallPath") as string;
                } catch(Exception) {}
                if(!String.IsNullOrWhiteSpace(path)) {
                    path=path.Trim('"');
                    yield return path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?path:Path.Combine(path,name+".exe");
                }
            }
            foreach(string root in new[]{"ProgramFiles","ProgramFiles(x86)","LocalAppData"}) {
                string dir=Environment.GetEnvironmentVariable(root);
                if(!String.IsNullOrEmpty(dir)) yield return Path.Combine(dir,"Tencent",name,name+".exe");
            }
        }
    }
    internal static string Installed(string preferred) {
        if(!String.IsNullOrEmpty(preferred)) return Trusted(preferred) ? preferred : null;
        foreach(var path in Paths())
            if(Path.IsPathRooted(path) && !path.StartsWith(@"\\") && Trusted(path)) return path;
        return null;
    }
    internal static void Launch(string preferred) {
        string exe=Installed(preferred);
        if(exe==null) { App.Log(preferred=="" ? "未找到可验证的微信安装路径，继续等待" : "指定的微信文件不存在或签名校验失败，跳过启动"); return; }
        bool exists;
        Processes(out exists);
        if(exists) return;
        using(Process.Start(new ProcessStartInfo(exe) { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(exe) })) {}
        App.Log("已请求启动微信一次");
    }
}
}
