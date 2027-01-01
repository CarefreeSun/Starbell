using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
namespace Starbell {
internal static partial class Demo {
    // Re-use the live rig and renderer. WIC encodes each frame with its own adaptive palette.
    static void Frame(BinaryWriter file,BitmapSource pic,bool first){
        var gif=new GifBitmapEncoder();gif.Frames.Add(BitmapFrame.Create(pic));
        byte[] bytes;
        using(var ms=new MemoryStream()){gif.Save(ms);bytes=ms.ToArray();}
        int flags=bytes[10],p=13;
        int colors=(flags&128)!=0?6<<(flags&7):0,table=p;
        p+=colors;
        while(bytes[p]==33){p+=2;while(bytes[p]!=0)p+=1+bytes[p];p++;}
        if(bytes[p]!=44)throw new FormatException("GIF");
        if(first){
            file.Write(System.Text.Encoding.ASCII.GetBytes("GIF89a"));file.Write(bytes,6,4);
            file.Write(new byte[]{0x70,0,0,0x21,0xff,11});
            file.Write(System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"));file.Write(new byte[]{3,1,0,0,0});
        }
        file.Write(new byte[]{33,249,4,4,4,0,0,0});
        file.Write(bytes,p,9);
        if((bytes[p+9]&128)==0){
            file.Write((byte)(128|(flags&7)|(bytes[p+9]&64)));file.Write(bytes,table,colors);
        }else file.Write(bytes[p+9]);
        file.Write(bytes,p+10,bytes.Length-p-11);
    }
    static void Text(DrawingContext c,string value,double x,double y,int size,string tone){
        var label=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(Theme.Font,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),size,Theme.B(tone),1.0);
        c.DrawText(label,new Point(x-label.Width/2,y));
    }
    public static void Export(Host host,string path){
        const int width=1008,height=296;
        int tile=width/3;
        const double size=197.5;
        var r=new[]{new Raster(320),new Raster(288),new Raster(288)};
        var old=new uint[3][];
        Act last=Act.Idle;double began=0,transition=.18;
        int legFrames=(int)Math.Round(Gait.Duration*25);
        int firstStop=100+legFrames,back=firstStop+16,secondStop=back+legFrames,rest=secondStop+16;
        using(var walkFile=new BinaryWriter(File.Create(Path.Combine(path,"Walk.gif"))))
        using(var file=new BinaryWriter(File.Create(Path.Combine(path,"Starbell.gif")))){
            for(int frame=0;frame<rest+94;frame++){
                double t=frame/25.0;
                Act action=t<1.8?Act.Idle:t<4?Act.Wave:frame<firstStop?Act.Walk:frame<back?Act.Idle:frame<secondStop?Act.Walk:frame<rest?Act.Idle:frame<rest+75?Act.Sleep:Act.Idle;
                if(action!=last){
                    for(int i=0;i<3;i++)old[i]=(uint[])r[i].Pixels.Clone();
                    transition=action==Act.Sleep?.33:(last==Act.Walk||action==Act.Walk)?.063:.18;
                    began=t;last=action;
                }
                double age=t-began;
                var visual=new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                using(var c=visual.RenderOpen()){
                    c.DrawRectangle(Theme.B("#163442"),null,new Rect(0,0,width,height));
                    Text(c,"星铃  /  "+(action==Act.Walk?"散步":action==Act.Wave?"招手":action==Act.Sleep?"晚安":"呼吸与眨眼"),width/2,10,17,"#D7FFF3");
                    for(int i=0;i<3;i++){
                        int mid=tile/2+i*tile;
                        string bg=new[]{"#DBF1EC","#F8F0E3","#E5EEFF"}[i];
                        c.DrawRoundedRectangle(Theme.B(bg),null,new Rect(mid-164,45,328,242),14,14);
                        Text(c,Host.Styles[i],mid,256,15,Theme.Ink);
                        Pose p=action==Act.Wave?Pose.Wave:action==Act.Sleep?Pose.Sleep:action==Act.Walk?Pose.Walk:Pose.Stand;
                        var rig=host.Player.Get(i,p);
                        double blink=t-(t<4?.62+i*.20:5.3+i*.59);
                        int dir=(i==1?-1:1)*(frame>=back?-1:1);
                        PaintFrame(r[i],rig,action,t+i*.14,age,blink,dir,old[i],transition);
                        double travel=action==Act.Walk?Gait.At(age).Travel:frame<100?0:Gait.Distance;
                        double x=(travel-Gait.Distance*.5)*dir*size/Raster.Height;
                        double floor=244;
                        var dots=Theme.B("#5083999A");
                        c.DrawLine(new Pen(dots,1),new Point(mid-148,floor),new Point(mid+148,floor));
                        for(int m=-5;m<=5;m++)c.DrawEllipse(dots,null,new Point(mid+m*Gait.Stride*size/Raster.Height,floor),1.6,1.6);
                        c.DrawEllipse(Theme.B("#1524455A"),null,new Point(mid+x,floor),35,3);
                        c.DrawImage(r[i].Bitmap,new Rect(mid-.4*size+x,floor-1595*size/Raster.Height,size*.8,size));
                    }
                }
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
                Frame(file,bmp,frame==0);
                if(frame>=99 && frame<rest-1)Frame(walkFile,bmp,frame==99);
                if(frame==back+32 || frame==rest+44){
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var f=File.Create(Path.Combine(path,frame==back+32?"stride.png":"sleep.png")))png.Save(f);
                }
            }
            file.Write((byte)59);walkFile.Write((byte)59);
        }
    }
    static void PaintFrame(Raster r,Rig rig,Act act,double time,double age,double blink,int dir,uint[] prev,double transition){
        Animator.Paint(r,rig,act,time,age,blink,dir);
        double x=Raster.Smooth(age/transition);
        if(x<1&&prev!=null)for(int k=0;k<prev.Length;k++)r.Pixels[k]=Raster.Lerp(prev[k],r.Pixels[k],(int)(256*x));
        r.Publish();
    }
}
}