using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace QuietLogin {
internal sealed class Settings {
    internal bool AutoLaunch=true;
    internal string WechatPath="";
    internal int LaunchDelay=25, Timeout=300, MaxClicks=2, Retry=12;

    static int Number(string key, object value, int min, int max) {
        if(!(value is int) || (int)value<min || (int)value>max)
            throw new InvalidDataException(key+" 应为 "+min+" 到 "+max+" 的整数");
        return (int)value;
    }
    internal static Settings Load(string dir) {
        var s=new Settings();
        string path=Path.Combine(dir,"config.json");
        if(!File.Exists(path)) return s;
        if(new FileInfo(path).Length>16384) throw new InvalidDataException("文件超过 16 KB");
        Dictionary<string,object> map;
        try {
            var json=new JavaScriptSerializer {MaxJsonLength=16384, RecursionLimit=4};
            map=json.DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
        } catch(ArgumentException) { throw new InvalidDataException("JSON 语法有误，请检查逗号、引号和路径"); }
          catch(InvalidOperationException) { throw new InvalidDataException("无法解析 JSON"); }
        if(map==null) throw new InvalidDataException("请使用 JSON 对象");
        foreach(var kv in map) {
            switch(kv.Key) {
                case "autoLaunch":
                    if(!(kv.Value is bool)) throw new InvalidDataException("autoLaunch 应为 true 或 false");
                    s.AutoLaunch=(bool)kv.Value; break;
                case "wechatPath":
                    var exe=kv.Value as string;
                    if(exe==null || (exe!="" && (!System.Text.RegularExpressions.Regex.IsMatch(exe,@"^[a-zA-Z]:[\\/]") ||
                        !System.Text.RegularExpressions.Regex.IsMatch(exe,@"[\\/](?i:weixin|wechat)\.exe\z") ||
                        exe.IndexOfAny(Path.GetInvalidPathChars())!=-1)))
                        throw new InvalidDataException("wechatPath 应留空或填写本机微信 EXE 完整路径");
                    s.WechatPath=exe; break;
                case "launchDelaySeconds": s.LaunchDelay=Number(kv.Key,kv.Value,0,300); break;
                case "timeoutSeconds": s.Timeout=Number(kv.Key,kv.Value,15,1800); break;
                case "maxClicks": s.MaxClicks=Number(kv.Key,kv.Value,1,4); break;
                case "retrySeconds": s.Retry=Number(kv.Key,kv.Value,5,120); break;
                default: throw new InvalidDataException("有不支持的配置项，请对照使用说明");
            }
        }
        if(s.AutoLaunch && s.LaunchDelay>=s.Timeout)
            throw new InvalidDataException("launchDelaySeconds 必须小于 timeoutSeconds");
        return s;
    }
}
}
