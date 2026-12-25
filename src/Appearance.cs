using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietLogin {
internal sealed partial class Dashboard {
    static readonly string ThemeFile=Path.Combine(App.Home,"appearance.local");
    static readonly string[] Palette={
        "224139:CEE1FF",
        "396258:D7F3FF",
        "415957:ADC2DC",
        "637973:A3BAD6",
        "758982:97B1CE",
        "11004030:22A0CCFF",
        "192E2C:EAF3FF",
        "338A70:8ACFFF",
        "E0E9E6:2B415E",
        "C7E4D9:668BBD",
        "11694A:F1F7FF",
        "F5F8F7:0C172B",
        "D8E4E0:2C4362",
        "526C65:B4CAE4",
        "D3DFDB:354965",
        "3D514D:BFD5F1",
        "0F4135:FFFFFF",
        "CCFFFFFF:80203453",
        "41685E:D4E5FA",
        "009C68:0869CC",
        "10664B:E5F1FF",
        "E4F8EF:163D47",
        "00986A:62E4C3",
        "EAF2FF:213960",
        "427CDA:92BBFF",
        "20654E:D7E9FF",
        "FAFDFC:223B5B",
        "CDDFD9:3B5877",
        "13966B:74CFE7",
        "008459:78CBFF",
        "EEF2F1:2B405A",
        "EBF7F1:253F5C",
        "087955:80CFFF",
        "607C72:9AB9DA",
        "F3F8F6:0D1B31",
        "C7D4D1:4D637E",
        "37534B:D3E2F5",
        "506B62:ADC9E4",
        "758B84:98B2CC",
        "42B791:5DDAB6",
        "00A36A:04A884",
        "869A96:A3B5CC",
        "00AF73:58E5AC",
        "ECA243:FFBE73",
        "21C386:4CA8FF",
        "008862:1863D2",
        "00A36D:1D72D4",
        "1A1EAD75:345F98D6"
    };
    string selection;
    BitmapImage moon;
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
    void InitTheme() {
        using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("Night.png"))
            moon=Decode(stream);
        Get<ImageBrush>("Thumb").ImageSource=moon;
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
        } catch(Exception) { App.Log("无法加载本地外观，已恢复窗边月色"); }
        Apply("night",15,false);
    }
    void PlaceImage() {
        var image=Get<Image>("Artwork");
        var src=(BitmapSource)image.Source;
        double width=selection=="night"?736:Math.Min(736,Math.Max(452,211.0*src.PixelWidth/src.PixelHeight));
        double scale=Math.Max(width/src.PixelWidth,211.0/src.PixelHeight);
        image.Width=scale*src.PixelWidth;
        image.Height=scale*src.PixelHeight;
        double fraction=Get<Slider>("Position").Value/100;
        Canvas.SetLeft(image,736-width-Math.Max(0,image.Width-width)*fraction);
        Canvas.SetTop(image,Math.Min(0,211-image.Height)*fraction);
    }
    internal void Apply(string choice,int focus,bool save) {
        bool mint=choice=="mint";
        bool custom=!mint && choice!="night";
        var source=custom?LocalImage(choice):moon;
        selection=choice;
        changing=true;
        Get<Slider>("Position").Value=focus;
        changing=false;
        foreach(var pair in Palette) {
            string[] colors=pair.Split(':');
            var value=colors[mint?0:1];
            // GradientStop.Color uses a Color, while the other resources are brushes.
            string key="P"+colors[0];
            var brush=Paint("#"+value);
            if(colors[0]=="21C386" || colors[0]=="008862") Window.Resources[key]=brush.Color;
            else Window.Resources[key]=brush;
        }
        Window.Resources["Surface"]=Paint(mint?"#FFFFFF":"#14243D");
        Window.Resources["Secondary"]=Paint(mint?"#FFFFFF":"#A823385A");
        Get<Canvas>("Night").Visibility=mint?Visibility.Collapsed:Visibility.Visible;
        Get<Canvas>("Mint").Visibility=mint?Visibility.Visible:Visibility.Collapsed;
        var art=Get<Image>("Artwork");
        art.Source=source;
        art.OpacityMask=custom ? new LinearGradientBrush(Colors.Transparent,Colors.Black,
            new Point(0,0),new Point(0.28,0)) : null;
        PlaceImage();
        Get<Grid>("PositionRow").Visibility=mint?Visibility.Hidden:Visibility.Visible;
        Text("ThemeStatus").Text="当前使用  "+(mint?"薄荷绿":custom?Path.GetFileName(choice):"窗边月色");
        foreach(string id in new[]{"ChooseNight","ChooseMint","ChooseFile"}) {
            var btn=Button(id);
            bool selected=id==(mint?"ChooseMint":custom?"ChooseFile":"ChooseNight");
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
