using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;

namespace Starbell {
internal partial class Animator {
    internal FlightPath PreviewRoute {get{return host.Check?flight:null;}}
    internal Motion PreviewMotion {get{return lastPose;}}
}
public static partial class Tests {
    static void CheckHandoffs(Host h,string path){
        var p=h.Pet;var a=h.Player;var d=h.D;
        var workspace=new Rect(-1680,-120,1510,1130);
        h.PreviewWork=workspace;
        var poses=new UniformGrid{Rows=3,Columns=9,Background=Theme.B("#EAF3F5")};
        int old=d.Look,mode=d.ThrowMode;
        for(int style=1;style<=3;style++){
            a.Begin(Act.Idle,true);d.ThrowMode=style;d.Look=style-1;
            p.Left=workspace.Right-p.Width-504;p.Top=workspace.Top+456;
            a.Tick(.30);a.PreviewFrame();
            var pin=new Point(p.Width*.49,p.Height*.171);
            var down=pin+new Vector(p.Left,p.Top);
            h.Press(down,pin,50);
            for(int n=1;n<=14;n++){
                h.TrackPress(down+new Vector(2*n+21*Math.Max(n-8,0),-2*n),50+16*n);
                a.Tick(.016);a.PreviewFrame();
            }
            var hold=a.PreviewMotion;
            h.EndPress(true,false,274);
            var route=a.PreviewRoute;
            Expect(a.Flying&&route!=null,"flight moving grip transfers to launch "+style);
            double wall=FindContact(route,HitKind.Right);
            var keys=new[]{0,.072,.115,.216,wall+.055,wall+.19,route.Duration-.14,route.Duration-.001,route.Duration+.117};
            double before=0;
            foreach(double age in keys){
                if(age>before)a.Tick(age-before);
                var img=a.PreviewFrame();before=age;
                if(age==0){
                    var now=a.PreviewMotion;
                    Expect(Math.Abs(hold.Angle)>.005&&Math.Abs(hold.Angle-now.Angle)<.00001&&
                        hold.Grip.Pin==now.Grip.Pin&&Math.Abs(hold.Kick-now.Kick)<.00001,
                        "flight preserves the pivot, rotation and leg phase at release "+style);
                }
                poses.Children.Add(Theme.Picture(img,215,172));
            }
            Expect(a.Current==Act.Land,"flight passes from brake to planted feet "+style);
            double last=0,largest=0;
            for(double t=0;t<route.Duration+.004;t+=.004){
                var f=route.At(t);
                double turn=new AirView(f).Turn;
                largest=Math.Max(largest,Math.Abs(turn-last));last=turn;
            }
            Expect(largest<.06&&last==0&&new AirView(route.At(wall)).Turn<.002,
                "flight turn continuity through contact "+style);
        }
        Render(poses,Path.Combine(path,"flight-sequence.png"),1548,645);
        d.ThrowMode=mode;d.Look=old;h.PreviewWork=null;
        a.Begin(Act.Idle,true);
        CheckJetWake(h,path);
    }
    static void CheckJetWake(Host h,string path){
        var grid=new UniformGrid{Columns=1,Rows=3,Background=Theme.B("#102337")};
        const int width=232,height=290;
        // When released against the ceiling the suit turns to brace before
        // its jets can open. The wake must then reconnect on the way down.
        var nearTop=new FlightPath(new Point(200,84),new Vector(1380,-315),new Rect(0,0,1600,900),width,height,3);
        double headHit=FindContact(nearTop,HitKind.Ceiling);
        Expect(JetWake.Bounds(nearTop,nearTop.At(headHit),width,height).IsEmpty&&
            !JetWake.Bounds(nearTop,nearTop.At(headHit+.408),width,height).IsEmpty,
            "flight early ceiling strike delays ignition until the suit turns out");
        for(int i=0;i<3;i++){
            var area=new Rect(-1920,-150,1920,1060);
            var route=new FlightPath(new Point(-1388,240),new Vector(i==1?-1750:1880,-115),area,width,height,3);
            int dir=i==1?-1:1;
            var f=route.At(i==1?.629:.713);
            var box=JetWake.Bounds(route,f,width,height);
            Expect(!box.IsEmpty&&area.Contains(box)&&JetWake.Bounds(route,route.At(route.Duration),width,height).IsEmpty,
                "flight exhaust respects monitor and stops on touchdown "+i);
            var visual=new DrawingVisual();
            var pet=new Raster(384);
            h.Player.AirPicture(pet,i,f);pet.Publish();
            var bmp=new RenderTargetBitmap(680,304,96,96,PixelFormats.Pbgra32);
            using(var c=visual.RenderOpen()){
                c.PushTransform(new TranslateTransform((dir>0?408:40)-f.Position.X,7-f.Position.Y));
                JetWake.Paint(c,route,f,i,width,height);
                c.Pop();
            }
            bmp.Render(visual);
            var pixels=new uint[680*304];bmp.CopyPixels(pixels,680*4,0);
            int outside=0;
            for(int y=0;y<304;y++)for(int x=0;x<680;x++)
                if((dir>0?x<408:x>=272)&&(pixels[y*680+x]>>24)>30)outside++;
            Expect(outside>260,"flight luminous wake extends beyond the sprite "+i+" / "+outside);
            using(var c=visual.RenderOpen()){
                c.DrawImage(pet.Bitmap,new Rect(dir>0?408:40,7,width,height));
            }
            bmp.Render(visual);
            grid.Children.Add(Theme.Picture(bmp,304,680));
        }
        Render(grid,Path.Combine(path,"jet-glow.png"),680,912);
    }
}
}
