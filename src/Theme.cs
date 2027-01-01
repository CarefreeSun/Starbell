using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.IO;

namespace Starbell {
public class Theme : Window {
    public const string Ink="#183344",Muted="#566E7C",Green="#087666",Tint="#DCF4ED",Paper="#F5F8F9",Line="#DCE7E9";
    public static Brush B(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(s);b.Freeze();return b;}
    public static FontFamily Font=new FontFamily("Microsoft YaHei UI");
    static ControlTemplate buttonTemplate=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
        <Border Name='Frame' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' CornerRadius='9' Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='Opacity' Value='0.77'/><Setter TargetName='Frame' Property='BorderBrush' Value='#62C2AA'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='Frame' Property='Opacity' Value='0.55'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Opacity' Value='0.48'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate>");
    static ControlTemplate inputTemplate=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
        <Border Name='Frame' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' CornerRadius='8'>
        <ScrollViewer Name='PART_ContentHost' /></Border>
        <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#279883'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>");
    public static TextBlock T(string s,double size=14,string color=Ink,bool bold=false){
        return new TextBlock{Text=s,Foreground=B(color),FontSize=size,FontFamily=Font,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    public static Button Btn(string s,Action a,int mode=0){
        string[] bg={"#EDF3F4",Green,Tint,"#FFEEEE","#183849","#FFFFFF"};
        string[] fg={Ink,"White",Green,"#AC3F40","#DAF6F1",Ink};
        var b=new Button{Content=s,Background=B(bg[mode]),Foreground=B(fg[mode]),FontSize=13,FontFamily=Font,Padding=new Thickness(13,8,13,8),Margin=new Thickness(0,0,7,0),Cursor=Cursors.Hand,Template=buttonTemplate,BorderThickness=new Thickness(1),BorderBrush=B(mode==5?Line:bg[mode]),MinHeight=34};
        b.Click+=(o,e)=>a();return b;
    }
    public static TextBox Input(string value="",double h=37,double w=double.NaN){
        var t=new TextBox{Text=value??"",Height=h,Width=w,Padding=new Thickness(10,6,10,6),FontSize=14,Foreground=B(Ink),BorderBrush=B("#CFDEE2"),BorderThickness=new Thickness(1),FontFamily=Font,VerticalContentAlignment=h>46?VerticalAlignment.Top:VerticalAlignment.Center,Template=inputTemplate,MaxLength=100000};
        if(h>46){t.TextWrapping=TextWrapping.Wrap;t.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;t.AcceptsReturn=true;}
        return t;
    }
    public static StackPanel Stack(params UIElement[] items){
        var p=new StackPanel();foreach(var i in items)if(i!=null)p.Children.Add(i);return p;
    }
    public static StackPanel Row(params UIElement[] items){var r=Stack(items);r.Orientation=Orientation.Horizontal;return r;}
    public static T Gap<T>(T e,double top=10,double right=0,double bottom=0,double left=0) where T:FrameworkElement{e.Margin=new Thickness(left,top,right,bottom);return e;}
    public static Border Card(UIElement body,string bg="White",double pad=17,double radius=14){
        return new Border{Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Child=body,BorderThickness=new Thickness(1),BorderBrush=B(bg=="White"?Line:bg)};
    }
    public static DockPanel Pair(UIElement left,UIElement right){
        var d=new DockPanel();DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(left);return d;
    }
    public static Image Picture(BitmapSource bitmap,double h,double w=double.NaN){
        var img=new Image{Source=bitmap,Stretch=Stretch.Uniform,Height=h,Width=w};
        RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);return img;
    }
    internal static bool HasArt(string path){
#if STANDALONE
        return typeof(Host).Assembly.GetManifestResourceInfo("Starbell.Art."+Path.GetFileName(path))!=null;
#else
        return File.Exists(path);
#endif
    }
    internal static Stream OpenPic(string path){
#if STANDALONE
        if(String.Equals(Path.GetDirectoryName(path),Path.Combine(Data.Root,"art"),StringComparison.OrdinalIgnoreCase)){
            var asset=typeof(Host).Assembly.GetManifestResourceStream("Starbell.Art."+Path.GetFileName(path));
            if(asset==null)throw new FileNotFoundException("缺少内置立绘",path);
            return asset;
        }
#endif
        return File.OpenRead(path);
    }
    public static BitmapSource ReadPic(string path){
        using(var f=OpenPic(path)){
            var pic=new BitmapImage();pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;pic.StreamSource=f;pic.DecodePixelHeight=900;pic.EndInit();pic.Freeze();return pic;
        }
    }
}
}
