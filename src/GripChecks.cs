using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;

namespace Starbell {
public static partial class Tests {
    static Motion PullAt(Grip grip,double vx,double vy,double duration,int fps){
        var model=new Suspension();model.Reset(grip);
        for(int i=0;i<(int)Math.Round(duration*fps);i++){
            model.Feed(vx/fps,vy/fps);model.Advance(1.0/fps);
        }
        var motion=new Motion();model.Pose(ref motion,duration);
        return motion;
    }
    // Detect opaque body pixels cut by the fixed desktop window, before
    // decorative accents or the synthetic pointer have been composited.
    static string Clipping(Raster r){
        int w=r.Bitmap.PixelWidth,h=r.Bitmap.PixelHeight;
        var b=r.Pixels;string result="";
        for(int i=0;i<w;i++){
            if(b[i]>>24>127){result+="T";break;}
        }
        for(int i=b.Length-w;i<b.Length;i++){
            if(b[i]>>24>127){result+="B";break;}
        }
        for(int i=0;i<h;i++){
            if(b[i*w]>>24>127){result+="L";break;}
        }
        for(int i=0;i<h;i++){
            if(b[(i+1)*w-1]>>24>127){result+="R";break;}
        }
        return result;
    }
    static void CheckGrips(Host h,string path){
        var d=h.D;var a=h.Player;var p=h.Pet;
        var sites=new[]{new Point(.47,.15),new Point(.606,.34),new Point(.632,.55),
            new Point(.50,.55),new Point(.568,.885),new Point(.817,.484)};
        var zones=new[]{GripZone.Crown,GripZone.Cheek,GripZone.Sleeve,GripZone.Waist,GripZone.Foot,GripZone.Fringe};
        bool idle=d.IdleGestures,roam=d.Roam;
        d.Roam=d.IdleGestures=d.PauseMotion=false;d.FollowPointer=true;
        var sheet=new UniformGrid{Rows=3,Columns=6,Background=Theme.B("#EAF3F7")};
        double worst=0;
        var clipped=new System.Collections.Generic.List<string>();
        for(int skin=0;skin<3;skin++){
            var rig=a.Get(skin,Pose.Stand);var r=new Raster(240);
            for(int col=0;col<sites.Length;col++){
                Point site=sites[col];
                r.Draw(rig,new Motion{Time=1.47,Lean=11,Nod=5,Turn=.046});
                var g=Grip.At(site.X,site.Y,r);
                Expect(g.Zone==zones[col],"grip "+skin+" "+zones[col]);
                var m=new Suspension();m.Reset(g);
                for(int j=1;j<=114;j++){
                    double t=j/60.0;
                    m.Feed((j<30?3.8:j<53?-4.2:0)/60,Math.Sin(t*8)*.059);
                    m.Advance(1.0/60);
                    if(j!=1&&j!=6&&j!=18&&j!=30&&j!=52&&j!=71&&j!=114)continue;
                    var f=new Motion{Time=t+1.47};m.Pose(ref f,t);
                    r.Draw(rig,f);
                    string edges=Clipping(r);
                    if(edges.Length!=0)clipped.Add(skin+" "+zones[col]+" "+j+" "+edges);
                    worst=Math.Max(worst,(r.SourceAt(g.Pin)-g.Material).Length);
                }
                a.PreviewPointer=new Point(site.X*p.Width,site.Y*p.Height);
                h.Change(skin);a.Tick(.4);a.PreviewFrame();
                a.PickUp(site.X,site.Y);
                for(int j=0;j<30;j++){a.Pull(p.Width*.023,0);a.Tick(1.0/60);}
                sheet.Children.Add(Theme.Picture(a.PreviewFrame(),250,200));
                a.PutDown();a.Tick(.8);
            }
            var eye=new Raster(240);
            eye.Draw(rig,new Motion{Gaze=-22,GazeY=-13});var left=(uint[])eye.Pixels.Clone();
            eye.Draw(rig,new Motion{Gaze=22,GazeY=13});
            int changed=left.Where((color,i)=>color!=eye.Pixels[i]).Count();
            Expect(changed>150&&changed<850,"visible eye motion confined to eyes "+skin);
            eye.Draw(rig,new Motion{Gaze=-22,Blink=1});left=(uint[])eye.Pixels.Clone();
            eye.Draw(rig,new Motion{Gaze=22,Blink=1});
            Expect(left.SequenceEqual(eye.Pixels),"closed eyelids remain stationary "+skin);
        }
        Render(sheet,Path.Combine(path,"grips.png"),1200,750);
        Expect(clipped.Count==0,"no clipped silhouette in drag sweep "+String.Join(", ",clipped));
        Expect(worst<.01,"pin error below 0.01 artwork pixels, measured "+worst.ToString("F5"));
        var top=PullAt(Grip.At(.5,.15),4,0,.5,30);
        var low=PullAt(Grip.At(.568,.885),4,0,.5,30);
        var middle=PullAt(Grip.At(.50,.55),4,0,.5,30);
        Expect(top.Angle>.11&&low.Angle<-.1&&Math.Abs(middle.Angle)<top.Angle,"upper and lower holds trail the pointer in opposite arcs");
        Expect(Math.Abs(top.Angle-PullAt(Grip.At(.5,.15),4,0,.5,120).Angle)<.003,"grip rotation matches at 30 and 120 fps");
        var l=PullAt(Grip.At(.40,.33),0,0,.48,60);var rgt=PullAt(Grip.At(.60,.33),0,0,.48,60);
        Expect(l.LeftEye>1&&l.RightEye==0&&rgt.RightEye>1&&rgt.LeftEye==0&&l.Turn*rgt.Turn<0,"mirrored cheek wink and tilt");
        var waist=PullAt(Grip.At(.5,.55),0,0,.5,60);
        Expect(waist.Tuck>40&&waist.Mouth>0&&waist.LeftEye>1&&low.Mouth<0&&low.Kick<0,"waist laugh and free knee reflex");
        var sleeve=PullAt(Grip.At(.64,.56),0,0,.47,60);
        Expect(sleeve.Reach>15&&sleeve.Turn>0&&sleeve.Grip.Zone==GripZone.Sleeve,"sleeve raises towards pin");
        h.Change(0);a.PreviewPointer=new Point(p.Width*.5,p.Height*.313);a.Tick(1);
        a.PreviewPointer=new Point(4*p.Width,.313*p.Height);a.Tick(.06);
        var gaze=new Motion();a.AddAttention(ref gaze);
        Expect(gaze.Gaze>11&&gaze.Lean<5,"eyes lead head outside window");
        a.Tick(.6);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(gaze.Gaze>20&&gaze.Lean>14,"distant right pointer followed");
        a.PreviewPointer=new Point(-2*p.Width,-2*p.Height);a.Tick(.55);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(gaze.Gaze<-12&&gaze.GazeY<-8,"negative desktop coordinates above left");
        a.PreviewPointer=new Point(.50*p.Width,5*p.Height);a.Tick(1);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(Math.Abs(gaze.Gaze)<.1&&gaze.GazeY>12,"vertical tracking from below");
        d.FollowPointer=false;a.Tick(1);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(Math.Abs(gaze.GazeY)<.1,"tracking toggle ignores pointer");
        d.FollowPointer=true;d.PauseMotion=true;a.Tick(1);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(Math.Abs(gaze.GazeY)<.1,"pause suspends gaze");
        d.PauseMotion=false;a.PickUp(.5,.14);a.Tick(.65);gaze=new Motion();a.AddAttention(ref gaze);
        Expect(gaze.GazeY<-9&&gaze.Lean==0,"held gaze targets pin without moving support");
        a.PutDown();a.Tick(.9);
        // Hold through an animated head turn before crossing the drag threshold.
        a.PreviewPointer=new Point(-3*p.Width,.15*p.Height);a.Tick(.5);a.PreviewFrame();
        Point local=new Point(.602*p.Width,.334*p.Height);
        var press=new Point(p.Left+local.X,p.Top+local.Y);
        var mark=a.GripAt(.602,.334);
        h.Press(press,local);
        a.PreviewPointer=local;a.Tick(.24);a.PreviewFrame();
        double error=0;
        for(int j=1;j<=24;j++){
            var cursor=press+new Vector(50*Math.Sin(j*.23),-30*Math.Sin(j*.31));
            h.TrackPress(cursor);a.Tick(1.0/60);a.PreviewFrame();
            double x=(cursor.X-p.Left)/p.Width,y=(cursor.Y-p.Top)/p.Height;
            error=Math.Max(error,(a.GripAt(x,y).Material-mark.Material).Length);
        }
        Expect(error<.01,"press captures original point through delayed pickup and window moves");
        h.EndPress(false,true);a.Tick(.85);
        a.PreviewPointer=null;d.IdleGestures=idle;d.Roam=roam;
        h.Change(0);
    }
}
}