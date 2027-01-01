using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
internal partial class Animator {
    // Headless preview uses the desktop renderer, including expression blending and DPI alignment.
    internal void PreviewTrip(double delta){
        goal=host.Pet.Left+delta;
        Begin(Act.Walk);
    }
    internal BitmapSource PreviewFrame(){
        Draw();return renderer.Bitmap.Clone();
    }
}
internal static partial class Demo {
    internal static void Movement(Host h,string path){
        const int width=1104,height=348,fps=30;
        var raw=new byte[width*height*4];
        var players=new Animator[3];
        var turns=new[]{Act.Look,Act.Sway,Act.Nod};
        var skinActs=new[]{Act.Breeze,Act.Look,Act.Pat};
        var distances=new[]{2,5,8};
        double origin=h.Work().Left+Math.Max(100,(h.Work().Width-168)/2);
        double[] positions={origin,origin,origin};
        h.D.Roam=h.D.IdleGestures=false;
        h.D.Size=168;h.Pet.Width=168;h.Pet.Height=210;
        double step=h.Pet.Height*Gait.Stride/Raster.Height;
        for(int i=0;i<3;i++){
            h.D.Look=i;h.Pet.Left=origin;
            h.Player=players[i]=new Animator(h);
            players[i].Begin(Act.Idle);
        }
        using(var stream=File.Create(Path.Combine(path,"Movement.bgra"))){
            for(int frame=0;frame<fps*15;frame++){
                double time=frame/(double)fps;
                var v=new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
                using(var c=v.RenderOpen()){
                    c.DrawRectangle(Theme.B("#122F40"),null,new Rect(0,0,width,height));
                    string heading=time<4.5?"待机动作":time<10.4?"按距离调整步数":"停步与互动";
                    Text(c,"星铃  /  "+heading,136,12,17,"#EEFFFB");
                    Text(c,"原皮    ·    春日手信    ·    末光",width-150,14,14,"#9FDED0");
                    for(int i=0;i<3;i++){
                        int mid=184+368*i,sign=i==1?-1:1;
                        var p=h.Player=players[i];h.D.Look=i;
                        h.D.X=h.Pet.Left=positions[i];double travel=sign*step*distances[i];
                        if(frame==12)p.Begin(turns[i]);
                        if(frame==135)p.PreviewTrip(travel);
                        if(frame==135+(int)(fps*(Gait.DurationFor(distances[i]+1)+.58)))p.Begin(skinActs[i]);
                        if(frame==318&&i==0)p.React(.57,.35);
                        if(frame==356&&i==1)p.React(.43,.58);
                        if(frame==374&&i==2)p.React(.48,.85);
                        if(frame==376&&i==0)p.Begin(Act.Bow);
                        p.Tick(1.0/fps);positions[i]=h.Pet.Left;
                        var pic=p.PreviewFrame();
                        double x=mid+positions[i]-origin-travel*.5;
                        c.DrawRoundedRectangle(Theme.B(new[]{"#E0F5F0","#FFF1E4","#EAF0FF"}[i]),null,new Rect(mid-176,48,352,288),14,14);
                        c.DrawLine(EdgeLine,new Point(mid-151,280),new Point(mid+151,280));
                        c.DrawEllipse(Theme.B("#1F28394A"),null,new Point(x,280),39,3.5);
                        c.DrawImage(pic,new Rect(x-84,74,168,210));
                        string caption=p.Moving?(distances[i]+1)+" 步  ·  "+(i==0?"小步挪位":i==1?"短途散步":"连续走动"):Gestures.Names[(int)p.Current];
                        Text(c,Host.Styles[i]+"   /   "+caption,mid,296,15,Theme.Ink);
                    }
                }
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bmp.Render(v);bmp.CopyPixels(raw,width*4,0);stream.Write(raw,0,raw.Length);
                if(frame==180||frame==48){
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var f=File.Create(Path.Combine(path,frame==48?"motion-idle.png":"motion-walk.png")))png.Save(f);
                }
            }
        }
    }
    static readonly Pen EdgeLine=new Pen(Theme.B("#353B5460"),1);
}
}