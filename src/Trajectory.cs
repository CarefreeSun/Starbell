using System;
using System.Collections.Generic;
using System.Windows;

namespace Starbell {
internal enum HitKind { None, Left, Right, Ceiling, Floor }

internal enum FlightStyle { Auto, Panic, Glide, Armor }
internal struct FlightFrame {
    internal FlightStyle Style;
    internal Point Position;
    internal HitKind Hit;
    internal double HitAge,Severity,Remaining,UntilHit,NextSeverity,LandingForce;
    // Momentum seen in the torso lags a bounce. Never feed this back into
    // the physical path or the velocity used to measure a contact.
    internal double BodyVX,BodyVY,AX,AY;
    internal bool Retracting,Caught,ShowCatch;
    internal double RetractAge;
    internal bool Reacting {get{return !Retracting&&Hit!=HitKind.None&&HitAge<.32;}}
    internal FlightFrame Stop(double elapsed,bool caught){
        var copy=this;
        copy.Retracting=true;copy.Caught=caught;copy.RetractAge=elapsed;
        return copy;
    }
    internal double Age,Phase,Power,VX,VY;
    internal int Side;
}

// The trajectory is evaluated in the releasing monitor's working area.
// Fixed-size physics steps isolate collisions from rendering and UI stalls.
internal sealed class FlightPath {
    const double step=1.0/240;
    readonly List<FlightFrame> frames=new List<FlightFrame>(480);
    internal double Duration {get{return (frames.Count-1)*step;}}
    internal FlightStyle Style {get;private set;}
    internal readonly Rect Work;
    internal static FlightStyle Choose(int choice,Vector velocity,double power){
        if(choice>=1&&choice<=3)return (FlightStyle)choice;
        if(power>=.66)return FlightStyle.Armor;
        return velocity.Y< -Math.Abs(velocity.X)*.58?FlightStyle.Glide:FlightStyle.Panic;
    }
    static double Clamp(double n,double min,double max){return Math.Max(min,Math.Min(max,n));}
    // Use an eased displacement so both speed and acceleration are zero
    // at the end of braking. Integrating deltas preserves wall deflections.
    static double Travel(double t){
        t=Clamp(t,0,1);
        return t*t*t*(10+t*(6*t-15));
    }
    static double Coast(double t){
        double remaining=Clamp(1-t,0,1);
        return 1-remaining*remaining*remaining;
    }
    internal FlightPath(Point start,Vector velocity,Rect work,double width,double height,int choice){
        Work=work;
        double left=work.Left,top=work.Top;
        double right=Math.Max(left,work.Right-width),floor=Math.Max(top,work.Bottom-height);
        start=new Point(Clamp(start.X,left,right),Clamp(start.Y,top,floor));
        // Changing the release threshold must not steal the panic animation
        // by making every ordinary fling a powered flight.
        double speed=velocity.Length;
        double power=Clamp((speed-530)/1580,0,1);
        Style=Choose(choice,velocity,power);
        int side=velocity.X<0?-1:1;
        // Keep the original direction but limit travel on very fast mice.
        if(speed>0)velocity*=Math.Min(speed,1040+power*1080)/speed;
        bool armor=Style==FlightStyle.Armor,glide=Style==FlightStyle.Glide;
        double g=Math.Max(glide?1650:2630,(floor-top)*(glide?1.35:1.97));
        double vx=velocity.X*(glide?.78:.89);
        double vy=velocity.Y*.68;
        if(glide)vy=Math.Min(-665,vy-176);
        else if(vy<=230)vy=Math.Min(-770-138*power,vy-365);
        double x=start.X,y=start.Y;
        var point=new FlightFrame{Side=side,Power=power,Style=Style};
        double ax=velocity.X*.55;
        double arch=Math.Max(0,Math.Min(112+power*72,(y-top)*.87)-velocity.Y*(velocity.Y<0?.15:.037));
        double steerX=1,steerY=1,priorS=0,priorH=0;
        int bankAt=(int)Math.Round((.83+.14*power)/step);
        double descentStart=bankAt*step;
        double drop=0;
        int duration=720;
        int impact=-1000;
        bool bounced=false;
        if(armor){vx=ax*.113*3/.425;vy=-arch*3/descentStart;}
        for(int i=0;i<=720;i++){
            HitKind hit=HitKind.None;
            double impulse=0;
            bool done=armor&&i==duration;
            if(i>0){
                if(armor){
                    // Retain the hand's initial impulse while the plates lock.
                    // The main acceleration starts with the ignition flare.
                    double time=i*step;
                    double s=.113*Coast(time/.425)+.887*Travel((time-SuitPhase.Ignition)/
                        (descentStart+.49-SuitPhase.Ignition));
                    vx=steerX*ax*(s-priorS)/step;
                    priorS=s;x+=vx*step;
                    if(i<=bankAt){
                        double h=Coast(time/descentStart);
                        vy=-steerY*arch*(h-priorH)/step;
                        priorH=h;y+=vy*step;
                    }else{
                        double u=(i-bankAt)/(double)(duration-bankAt);
                        double next=floor-drop*(1-Travel(u));
                        vy=(next-y)/step;y=next;
                    }
                }else{
                    x+=vx*step;vx*=Math.Exp(-(glide?1.17:1.32)*step);
                    y+=vy*step+.5*g*step*step;vy+=g*step;
                }
                if(x<left||x>right){
                    hit=x<left?HitKind.Left:HitKind.Right;
                    impulse=Math.Abs(vx);
                    double bounce=.32+.22*Gestures.Ease(impulse,165,1380);
                    x=Clamp(x,left,right);vx*=-bounce;steerX*=-bounce;
                }
                if(y<top){
                    if(Math.Abs(vy)>impulse){hit=HitKind.Ceiling;impulse=Math.Abs(vy);}
                    y=top;vy=Math.Abs(vy)*.4;steerY*=-.4;
                }
                if(armor&&i==bankAt){
                    // Plan the final descent from the real apex, including
                    // any head bump. The soles meet the work area at rest.
                    drop=Math.Max(0,floor-y);
                    duration=bankAt+(int)Math.Round(Math.Min(1.65,.605+drop/1975)/step);
                }
                if(y>=floor&&vy>0&&(!armor||i<=bankAt)){
                    y=floor;
                    if(!armor&&(i*step>.34||bounced||floor-top<26||vy<=420))done=true;
                    else{
                        if(vy>impulse){hit=HitKind.Floor;impulse=vy;}
                        if(armor){vy*=-.37;steerY*=-.37;}
                        else{
                            vy=-Math.Min(Math.Sqrt(2*g*(floor-top)),vy*(.32+.16*Gestures.Ease(vy,420,1500)));
                            vx*=.78;bounced=true;
                        }
                    }
                }
            }
            if(hit!=HitKind.None&&impulse>90&&(i-impact>13||impulse>point.Severity*1500)){
                point.Hit=hit;point.Severity=Clamp(impulse/1300,0,1);impact=i;
            }
            point.HitAge=step*(i-impact);
            if(Math.Abs(vx)>1)point.Side=vx<0?-1:1;
            point.Position=new Point(Clamp(x,left,right),Clamp(y,top,floor));
            point.VX=vx;point.VY=vy;
            double follow=i==0?1:1-Math.Exp(-step/.042);
            point.BodyVX+=follow*(vx-point.BodyVX);
            point.BodyVY+=follow*(vy-point.BodyVY);
            frames.Add(point);
            if(done)break;
        }
        var brake=frames[Math.Max(0,frames.Count-49)];
        double approach=Math.Sqrt(brake.VX*brake.VX+brake.VY*brake.VY);
        double force=Clamp(armor?.105+.53*power+.255*Math.Tanh(approach/820):(Math.Abs(point.VY)-280)/1460,0,1);
        double until=10,nextForce=0;
        for(int i=frames.Count-1;i>=0;i--){
            var f=frames[i];f.UntilHit=until;f.NextSeverity=nextForce;f.LandingForce=force;
            if(armor){
                // Measure steering over a short arc of the planned path.
                // A triangular window smooths the rebound impulse without
                // changing the physical collision or the release position.
                const int span=18;
                var past=frames[Math.Max(0,i-span)].Position;
                var future=frames[Math.Min(frames.Count-1,i+span)].Position;
                var accel=((future-f.Position)-(f.Position-past))/(step*step*span*span);
                f.AX=accel.X;f.AY=accel.Y;
            }
            frames[i]=f;
            if(f.HitAge==0)nextForce=f.Severity;
            until=f.HitAge==0?step:until+step;
        }
    }
    internal FlightFrame At(double seconds){
        double age=Clamp(seconds,0,Duration);
        int n=Math.Min(frames.Count-2,(int)(age/step));
        var f=frames[n];var next=frames[n+1];
        double t=age/step-n;
        f.Position+=(next.Position-f.Position)*t;
        if(age>=Duration)f=next;
        else{
            f.BodyVX+=(next.BodyVX-f.BodyVX)*t;f.BodyVY+=(next.BodyVY-f.BodyVY)*t;
            f.AX+=(next.AX-f.AX)*t;f.AY+=(next.AY-f.AY)*t;
            if(next.HitAge!=0){
                f.VX+=(next.VX-f.VX)*t;f.VY+=(next.VY-f.VY)*t;
            }
            f.HitAge+=step*t;f.UntilHit-=step*t;
        }
        f.Age=age;f.Phase=age/Duration;f.Remaining=Duration-age;
        return f;
    }
}
}
