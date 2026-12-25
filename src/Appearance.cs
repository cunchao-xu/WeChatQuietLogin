using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietLogin {
internal sealed partial class Dashboard {
    static readonly string ThemeFile=Path.Combine(App.Home,"appearance.local");
    enum Tone { Mint, Night, Blue, Lavender }
    static readonly string[] Palette={
        "224139:CEE1FF:233559:372D56",
        "396258:D7F3FF:304C82:514576",
        "415957:ADC2DC:46587B:52496E",
        "637973:A3BAD6:667699:6B6384",
        "758982:97B1CE:7184A6:7B7099",
        "11004030:22A0CCFF:155C7CDD:15694BC6",
        "192E2C:EAF3FF:172B53:2D234C",
        "338A70:8ACFFF:587DDC:8466DA",
        "E0E9E6:2B415E:DCE5F7:E5DFF5",
        "C7E4D9:668BBD:B8CAF1:CFC0F0",
        "11694A:F1F7FF:294FAD:5938A7",
        "F5F8F7:0C172B:F3F6FF:F7F5FF",
        "D8E4E0:2C4362:D6E1F6:E4DEF5",
        "526C65:B4CAE4:556992:655885",
        "D3DFDB:354965:D1DBF1:DFD8F0",
        "3D514D:BFD5F1:43577D:514674",
        "0F4135:FFFFFF:172D62:33205F",
        "CCFFFFFF:80203453:E6FFFFFF:E6FFFFFF",
        "41685E:D4E5FA:3E5584:554379",
        "009C68:0869CC:3B5DCD:7044C9",
        "10664B:E5F1FF:3256B4:5935AC",
        "E4F8EF:163D47:E9EFFF:F1EBFF",
        "00986A:62E4C3:4968CE:774ACA",
        "EAF2FF:213960:E0F6FF:EBF2FF",
        "427CDA:92BBFF:1584BC:5177CD",
        "20654E:D7E9FF:3153AC:5C3AAA",
        "FAFDFC:223B5B:F8FAFF:FBF9FF",
        "CDDFD9:3B5877:C9D7F4:D9CFF2",
        "13966B:74CFE7:4568CC:7553CA",
        "008459:78CBFF:355CCF:6D46C6",
        "EEF2F1:2B405A:E9EEFB:F0ECFA",
        "EBF7F1:253F5C:EBF0FF:F1ECFF",
        "087955:80CFFF:375FC0:623CB2",
        "607C72:9AB9DA:5F7098:73658F",
        "F3F8F6:0D1B31:F2F6FF:F7F4FF",
        "C7D4D1:4D637E:C4D0E8:CFC6E6",
        "37534B:D3E2F5:334B74:483A6B",
        "506B62:ADC9E4:50668D:625582",
        "758B84:98B2CC:60749F:74658D",
        "42B791:5DDAB6:5C8AE2:A38AE4",
        "00A36A:04A884:446CDC:8054DD",
        "869A96:A3B5CC:8D9FBB:998FB3",
        "00AF73:58E5AC:13B894:12A685",
        "ECA243:FFBE73:DC8D37:DC8835",
        "1A1EAD75:345F98D6:40457CD1:408B62DE"
    };
    string selection;
    BitmapImage moon,summer,recall,dragon;
    const int LightFocus=3, DragonFocus=0;
    bool changing;

    static SolidColorBrush Paint(string hex) {
        var b=new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
    static BitmapImage Decode(Stream file) {
        var result=new BitmapImage();
        result.BeginInit();
        result.CacheOption=BitmapCacheOption.OnLoad;
        result.StreamSource=file;
        result.DecodePixelWidth=1600;
        result.EndInit();
        result.Freeze();
        return result;
    }
    static BitmapImage LocalImage(string path) {
        if(!System.Text.RegularExpressions.Regex.IsMatch(path,@"^[a-zA-Z]:[\\/].+\.(?i:png|jpe?g|gif)\z") ||
            new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
            throw new IOException("请选择本机磁盘中的 JPG、PNG 或 GIF 文件。");
        using(var s=File.OpenRead(path)) {
            if(s.Length>32*1024*1024) throw new IOException("请选择小于 32 MB 的图片。");
            var decoder=BitmapDecoder.Create(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var frame=decoder.Frames[0];
            if(frame.PixelWidth<60 || frame.PixelHeight<40 || frame.PixelHeight>frame.PixelWidth*3 ||
                (long)frame.PixelWidth*frame.PixelHeight>50000000) throw new IOException("图片尺寸不适合横幅，请换一张。");
        }
        using(var s=File.OpenRead(path)) return Decode(s);
    }
    static BitmapFrame Avatar(string resource) {
        using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream(resource)) {
            var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
            return frames[frames.Count-1];
        }
    }
    static BitmapImage Banner(string resource) {
        using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream(resource))
            return Decode(stream);
    }
    void InitTheme() {
        moon=Banner("Night.png");
        Get<Image>("DragonAvatar").Source=Avatar("Dragon.ico");
        Get<Image>("SummerAvatar").Source=Avatar("Logo.ico");
        Get<Image>("RecallAvatar").Source=Avatar("Recall.ico");
        Get<ImageBrush>("Thumb").ImageSource=moon;
        Bind("ChooseDragon",()=>Apply("dragon",DragonFocus,true));
        Bind("ChooseSummer",()=>Apply("summer",LightFocus,true));
        Bind("ChooseRecall",()=>Apply("recall",LightFocus,true));
        Bind("Themes",delegate {
            var pane=Get<Border>("ThemePane");
            Get<Border>("Full").Visibility=Visibility.Collapsed;
            pane.Visibility=pane.Visibility==Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        });
        Bind("Done",()=>Get<Border>("ThemePane").Visibility=Visibility.Collapsed);
        Bind("ChooseNight",()=>Apply("night",15,true));
        Bind("ChooseMint",()=>Apply("mint",0,true));
        Bind("ChooseFile",delegate {
            var dialog=new Microsoft.Win32.OpenFileDialog {
                Title="选择横幅图片", Filter="本地图片|*.png;*.jpg;*.jpeg;*.gif", CheckFileExists=true
            };
            if(dialog.ShowDialog(Window)==true) Apply(dialog.FileName,30,true);
        });
        Get<Slider>("Position").ValueChanged+=delegate {
            if(changing || selection=="mint") return;
            PlaceImage();
            SaveTheme();
        };
        try {
            if(File.Exists(ThemeFile) && new FileInfo(ThemeFile).Length<=8192) {
                var lines=File.ReadAllLines(ThemeFile);
                int y;
                if(lines.Length==2 && int.TryParse(lines[1],out y)) {
                    Apply(lines[0],y,false);
                    return;
                }
            }
        } catch(Exception) { App.Log("无法加载本地外观，已恢复默认主题「GPT 龙娘」"); }
        Apply("dragon",DragonFocus,false);
    }
    void PlaceImage() {
        var image=Get<Image>("Artwork");
        var src=(BitmapSource)image.Source;
        double width=selection=="recall" ? 592 : (selection=="summer" || selection=="night" || selection=="dragon") ? 736 :
            Math.Min(736,Math.Max(452,211.0*src.PixelWidth/src.PixelHeight));
        double scale=Math.Max(width/src.PixelWidth,211.0/src.PixelHeight);
        image.Width=scale*src.PixelWidth;
        image.Height=scale*src.PixelHeight;
        double fraction=Get<Slider>("Position").Value/100;
        Canvas.SetLeft(image,736-width-Math.Max(0,image.Width-width)*fraction);
        Canvas.SetTop(image,Math.Min(0,211-image.Height)*fraction);
    }
    internal void Apply(string choice,int focus,bool save) {
        string active,name,avatar="SummerAvatar";
        Tone tone;
        BitmapImage source=moon;
        switch(choice) {
            case "dragon":
                active="ChooseDragon"; name="GPT 龙娘"; avatar="DragonAvatar"; tone=Tone.Lavender;
                source=dragon ?? (dragon=Banner("Dragon.png"));
                break;
            case "recall":
                active="ChooseRecall"; name="洛天依·再生"; avatar="RecallAvatar"; tone=Tone.Blue;
                source=recall ?? (recall=Banner("Recall.jpg"));
                break;
            case "summer":
                active="ChooseSummer"; name="海风来信"; tone=Tone.Blue;
                source=summer ?? (summer=Banner("Summer.png"));
                break;
            case "mint":
                active="ChooseMint"; name="薄荷绿"; tone=Tone.Mint;
                break;
            case "night":
                active="ChooseNight"; name="窗边月色"; tone=Tone.Night;
                break;
            default:
                active="ChooseFile"; name=Path.GetFileName(choice); tone=Tone.Night;
                source=LocalImage(choice);
                break;
        }
        bool mint=tone==Tone.Mint, light=tone==Tone.Blue || tone==Tone.Lavender;
        bool isRecall=choice=="recall", custom=active=="ChooseFile";
        Window.Icon=Get<Image>(avatar).Source;
        Get<Image>("Logo").Source=Window.Icon;
        selection=choice;
        changing=true;
        Get<Slider>("Position").Value=focus;
        changing=false;
        foreach(var pair in Palette) {
            string[] colors=pair.Split(':');
            Window.Resources["P"+colors[0]]=Paint("#"+colors[(int)tone]);
        }
        Window.Resources["Surface"]=Paint(mint || light?"#FFFFFF":"#14243D");
        Window.Resources["Secondary"]=Paint(mint || light?"#FFFFFF":"#A823385A");
        Get<Canvas>("Night").Visibility=mint?Visibility.Collapsed:Visibility.Visible;
        Get<Canvas>("Mint").Visibility=mint?Visibility.Visible:Visibility.Collapsed;
        Get<Canvas>("Night").Background=Paint(tone==Tone.Lavender?"#F3EDFF":light?"#EAF1FF":"#0A1734");
        Text("Summary").Margin=new Thickness(0,10,light?64:0,0);
        Get<System.Windows.Shapes.Rectangle>("NightShade").Visibility=light?Visibility.Collapsed:Visibility.Visible;
        var art=Get<Image>("Artwork");
        art.Source=source;
        if(light) {
            var fade=new LinearGradientBrush { StartPoint=new Point(0,isRecall?0.3:0), EndPoint=new Point(1,isRecall?0.56:0) };
            fade.GradientStops.Add(new GradientStop(Colors.Transparent,isRecall?0.12:0.02));
            fade.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb((byte)(isRecall?18:100),0,0,0),isRecall?0.29:0.35));
            fade.GradientStops.Add(new GradientStop(Colors.Black,isRecall?0.53:0.57));
            art.OpacityMask=fade;
        } else art.OpacityMask=custom ? new LinearGradientBrush(Colors.Transparent,Colors.Black,
            new Point(0,0),new Point(0.28,0)) : null;
        PlaceImage();
        Get<Grid>("PositionRow").Visibility=mint?Visibility.Hidden:Visibility.Visible;
        Text("ThemeStatus").Text="当前使用  "+name;
        foreach(string id in new[]{"ChooseDragon","ChooseSummer","ChooseRecall","ChooseNight","ChooseMint","ChooseFile"}) {
            var btn=Button(id);
            bool selected=id==active;
            btn.BorderBrush=Color(selected?"#008459":"#CDDFD9");
            btn.BorderThickness=new Thickness(selected?2:1);
        }
        snapshot=null;
        if(save) { SaveTheme(); Refresh(); }
    }
    void SaveTheme() {
        try {
            File.WriteAllLines(ThemeFile,new[]{selection,((int)Get<Slider>("Position").Value).ToString()});
        } catch(Exception) { Text("ThemeStatus").Text="外观已预览，文件夹不可写，无法保存。"; }
    }
}
}
