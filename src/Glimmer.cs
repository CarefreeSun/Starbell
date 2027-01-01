using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Starbell {
public partial class Host {
    internal bool Pressing {get{return drag;}}
}
internal partial class Animator {
    Point glowStart;
    Point? dwell;
    double dwellTime,awayTime,nextGlow;
    bool visited;
    bool TryGlimmer(double dt){
        if(!D.HoverGlow||Current!=Act.Idle||D.PauseMotion||Pace<0||D.Timer!=null||
            host.Pressing||host.MenuOpen||host.Talking||host.Bubble!=null||host.BusySampling||
            host.Panel!=null&&host.Panel.IsActive||dt>.12){
            dwell=null;dwellTime=awayTime=0;return false;
        }
        var pet=host.Pet;
        bool over=host.Check?PreviewPointer.HasValue:pet.IsMouseOver;
        Point pos=!over?new Point(-1,-1):host.Check?PreviewPointer.Value:Mouse.GetPosition(pet);
        double u=pos.X/pet.Width,v=pos.Y/pet.Height;
        if(u<.23||u>.77||v<.07||v>.31){
            dwell=null;dwellTime=0;
            if((awayTime+=dt)>.4)visited=false;
            return false;
        }
        awayTime=0;
        if(visited||clock<nextGlow)return false;
        if(!dwell.HasValue||(pos-dwell.Value).Length>Math.Max(5,.038*pet.Width)){
            dwell=pos;dwellTime=0;return false;
        }
        if((dwellTime+=dt)<.82)return false;
        visited=true;nextGlow=clock+8;
        glowStart=Raster.OnCanvas(u,v);
        direction=u<.5?-1:1;
        Begin(Act.Glimmer,false,Trigger.Hover);
        return true;
    }
}

// All three costumes use the same continuous flight curve. Gaze, head,
// shoulder and loose strands sample progressively earlier points on the curve.
internal static class Glimmer {
    static Point Curve(Point a,Point b,Point c,Point d,double u){
        u=Math.Max(0,Math.Min(1,u));
        double v=1-u;
        return new Point(v*v*v*a.X+3*v*v*u*b.X+3*v*u*u*c.X+u*u*u*d.X,
                         v*v*v*a.Y+3*v*v*u*b.Y+3*v*u*u*c.Y+u*u*u*d.Y);
    }
    internal static Point Flight(Point origin,double t,int side){
        var a=new Point((origin.X-512)*side,origin.Y);
        Point p;
        if(t<.88)p=Curve(a,new Point(a.X+130,a.Y-124),new Point(536,429),new Point(455,270),t/.88);
        else if(t<2.02)p=Curve(new Point(455,270),new Point(350,64),new Point(-364,-82),new Point(-450,212),(t-.88)/1.14);
        else p=Curve(new Point(-450,212),new Point(-531,489),new Point(-240,396),new Point(-389,40),(t-2.02)/1.08);
        return new Point(512+side*p.X,p.Y);
    }
    internal static void Pose(ref Motion f,double t,int side){
        Point eye=Flight(f.SparkStart,t-.05,side),head=Flight(f.SparkStart,t-.16,side),weight=Flight(f.SparkStart,t-.31,side);
        double k=Gestures.Hold(t,.02,.35,2.58,3.21);
        double tip=Gestures.Hold(t,0,.23,.34,.64);
        double settle=Gestures.Hold(t,2.47,2.73,2.77,3.19);
        f.Gaze=21*k*Math.Tanh((eye.X-512)/317);
        f.GazeY=13*k*Math.Tanh((eye.Y-420)/237);
        f.Turn=side*.074*tip+k*.000216*(head.X-512);
        f.Lean=k*.074*(weight.X-512);
        f.Nod=k*.053*(head.Y-415)+17*tip+21*settle;
        f.Wind=k*.16*(weight.X-head.X);
        f.Knees=15*tip+14*settle;
        f.Lift=k*.055*(weight.X-512);
        f.Breath=.57*k;f.Blush=.74*k;
        f.LeftEye=f.RightEye=1.28*(Gestures.Hold(t,.06,.18,.36,.57)+Gestures.Hold(t,2.49,2.67,2.86,3.10));
        f.Mouth=.67*tip-.41*Gestures.Hold(t,.52,.81,1.46,1.87)+.71*Gestures.Hold(t,2.1,2.55,2.86,3.16);
    }
}
internal sealed partial class Raster {
    void DrawGlimmer(DrawingContext c,double t,int side){
        int look=rig.Skin;
        string tone=look==1?"#FF92B3":look==2?"#83CBFF":"#62F4C9";
        string dark=look==1?"#BA5278":look==2?"#4860AF":"#197F78";
        // Sparse drifting sparks follow the head of the trail with a slight fall.
        for(int i=11;i>0;i--){
            double at=t-i*.042;
            if(at<=0)continue;
            var tail=Glimmer.Flight(pose.SparkStart,at,side);
            double intensity=1-i/12.0;
            double x=tail.X+14*Math.Sin(i*2.6+3*t),y=tail.Y+i*i*.35;
            c.PushOpacity(intensity);
            Shine(c,x,y,20+20*intensity,tone);
            if(i%3==1)Spark(c,x,y,.25+.17*intensity,.54*t+i,look==1?"#FFE0A0":"#F8FFDD");
            else c.DrawEllipse(Brushes.White,null,new Point(x,y),7,7);
            c.Pop();
        }
        var p=Glimmer.Flight(pose.SparkStart,t,side);
        double size=.92+.1*Math.Sin(t*9.4);
        Place(c,p.X,p.Y,.16*Math.Sin(t*6),size);
        Shine(c,0,0,115,tone);
        if(look==0)Butterfly(c,0,0,t,.88,tone);
        else if(look==1){
            for(int j=0;j<5;j++){
                Place(c,0,0,t*1.9+j*Math.PI*.4);
                Path(c,"M0,4 C-37,-16 -30,-54 -8,-62 L0,-52 8,-62 C30,-54 37,-16 0,4Z",
                    "#FFFDF3|#FFB5CE|#F9789C",dark,4);
                c.Pop();
            }
            c.DrawEllipse(Ink("#FFE180"),Edge("#FFFCE3",4),new Point(),14,14);
        }else{
            Place(c,0,0,t*1.5);
            Path(c,"M0,-75 L18,-21 52,-34 30,0 52,34 18,21 0,75 -18,21 -52,34 -30,0 -52,-34 -18,-21Z",
                "#DAFDFF|#7CC4FF|#8976FD",dark,5);
            Path(c,"M0,-45 L12,-9 31,0 12,9 0,45 -12,9 -31,0 -12,-9Z","#FFFFF4");
            c.Pop();
        }
        c.Pop();
    }
}
}
