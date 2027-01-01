using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal partial class Animator {
    FlightPath flight;
    FlightFrame air;
    FlightFrame caught;
    Grip catchGrip;
    double caughtAt;
    internal bool Catching {get{return caught.Caught&&clock-caughtAt<(Current==Act.Carry?.38:.68);}}
    internal void CatchFlight(Grip grip){
        if(!Flying)return;
        caught=air.Stop(0,true);
        caughtAt=clock;catchGrip=grip;
        direction=grip.Side;
        Begin(Act.Land);
    }
    void PaintCatch(Rig rig,Motion pose){
        double age=clock-caughtAt;
        var frame=caught.Stop(age,true);
        bool held=Current==Act.Carry;
        if(D.TouchFeedback)CatchArt.Pose(ref pose,frame,catchGrip,age,held);
        if(!held&&age<.078)pose.ContinueFrom(fromPose,age/.078);
        lastPose=pose;
        frame.ShowCatch=D.TouchFeedback;
        PaintPose(renderer,rig,Current,breath,elapsed,direction,pose,frame);
        // Carry the actual airborne view into the turn at the pointer.
        // The flight path and its external trail have already stopped.
        if(age<.106&&frame.Style!=FlightStyle.Armor){
            var view=new AirView(frame);
            if(view.Turn>.012)renderer.AirSide(Get(D.Look,Pose.Walk).Side,frame,view,pose.Angle);
        }
    }
    readonly Rig[] lifted=new Rig[3];
    internal bool Flying {get{return Current==Act.Flight;}}
    internal static readonly string[] Flights={"自动选择","惊慌扑腾","乘风滑翔","装甲飞行"};
    internal string FlightName {get{return Flights[(int)air.Style];}}
    internal FlightFrame Air {get{return air;}}
    Rig PanicRig(int skin){
        return lifted[skin]??(lifted[skin]=new Rig(Get(skin,Pose.Stand),Get(skin,Pose.Wave)));
    }
    internal bool Launch(Vector velocity,Rect area){
        var p=host.Pet;
        if(Current!=Act.Carry||custom!=null||area.Width<=p.Width||area.Height<=p.Height)return false;
        suspension.Release();
        flight=new FlightPath(new Point(p.Left,p.Top),velocity,area,p.Width,p.Height,D.ThrowMode);
        air=flight.At(0);direction=air.Side;
        p.Left=air.Position.X;p.Top=air.Position.Y;
        if(!host.Check)last=watch.Elapsed.TotalSeconds;
        Begin(Act.Flight);
        return true;
    }
    void AdvanceFlight(){
        air=flight.At(elapsed);
        host.Pet.Left=air.Position.X;host.Pet.Top=air.Position.Y;
        if(elapsed>=flight.Duration){
            double over=elapsed-flight.Duration;
            direction=air.Side;
            Begin(Act.Land);
            elapsed=Math.Min(.055,over);
        }else if(air.Style==FlightStyle.Armor)ShowWake();
    }
    void EndFlight(){
        HideWake();
        suspension.Impact(air);
        D.X=host.Pet.Left;D.Y=host.Pet.Top;
        UserPlaced();
        flight=null;
    }
    void ReleaseGrip(ref Motion pose,FlightFrame a){
        // Unwind the suspension about the actual held point. The pin moves
        // into the waist as weight leaves it, with matching angular velocity.
        if(a.Age>=.145||fromPose.Grip.Zone==GripZone.None)return;
        double t=a.Age/.145;
        double mix=Raster.Smooth(t);
        var source=fromPose.Grip;
        var waist=new Point(512,734);
        pose.ContinueFrom(fromPose,t);
        pose.Angle+=Math.Max(-2,Math.Min(2,suspension.AngularSpeed))*a.Age*(1-t)*(1-t);
        pose.Grip=new Grip{Zone=t<.65?source.Zone:GripZone.Waist,
            Material=source.Material+mix*(waist-source.Material),Pin=source.Pin+mix*(waist-source.Pin)};
        pose.PinWeight=fromPose.PinWeight*(1-mix)+.001*mix;
    }
    static void AirPose(ref Motion f,FlightFrame a){
        if(a.Style!=FlightStyle.Armor){a.VX=a.BodyVX;a.VY=a.BodyVY;}
        if(a.Style==FlightStyle.Panic)AirPanic.Pose(ref f,a);
        else if(a.Style==FlightStyle.Armor)AirArmor.Pose(ref f,a);
        else GlidePose(ref f,a);
        // Eyes start the turn. Brace briefly before a wall and extend the
        // feet progressively as the ground comes into reach.
        double look=Gestures.Ease(a.Age,0,.067)*Gestures.Ease(a.Remaining,.024,.17);
        double brace=(1-Gestures.Ease(a.UntilHit,0,.122))*(.3+.7*a.NextSeverity);
        if(a.Reacting)brace=Math.Max(brace,(1-Gestures.Ease(a.HitAge,0,.055))*(.3+.7*a.Severity));
        double extend=Gestures.Ease(a.Remaining,0,.142);
        brace*=extend;
        f.Gaze+=look*5*Math.Tanh(a.BodyVX/315);
        f.Tuck+=brace*22;f.Bend+=brace*10;
        f.Turn+=.045*Math.Tanh(a.BodyVX/500)*look;
        f.Carry*=extend;f.Lift*=extend;
        if(a.Style!=FlightStyle.Armor)f.Angle*=.77+.23*extend;
        f.Nod+=(1-extend)*8*a.LandingForce;
        if(a.Reacting)ImpactArt.Edge(ref f,a);
    }
    static void GlidePose(ref Motion f,FlightFrame a){
        double p=a.Phase,t=a.Age;
        double hold=Gestures.Hold(p,0,.14,.81,1),drift=Math.Sin(5.2*t);
        double bank=Math.Tanh(a.VX/480),fall=Math.Tanh(a.VY/690);
        var waist=new Point(512,728);
        f.Grip=new Grip{Pin=waist,Material=waist,Zone=GripZone.Waist};
        f.PinWeight=.001;f.Angle=hold*(.121*bank+.047*drift);
        f.Turn=-.46*f.Angle+.036*hold*drift;
        f.Wind=-hold*(46*bank+13*Math.Sin(6*t-.47));f.Carry=hold;
        f.Swing=bank;f.Kick=.65*Math.Cos(7*t+.23);f.Tuck=24-14*fall;
        f.Lift=hold*32*Math.Sin(6.1*t+.27);f.Bend=hold*10;
        f.Knees=hold*(9-6*fall);f.Nod=hold*(12*fall-7*drift);
        f.Gaze=hold*15*bank;f.GazeY=hold*(8*fall-4);
        f.LeftShoulder=-13*hold;f.RightWrist=24*hold;f.RightElbow=19*hold;
        f.Blush=.62*hold;f.Mouth=.71*hold;
        f.LeftEye=f.RightEye=1.28*Gestures.Hold(p,.13,.25,.49,.71);
    }
}
internal sealed partial class Raster {
    // The glider sheds a short arc of motes. They drift opposite its travel
    // and fade before they reach the window boundary.
    void GlideArt(DrawingContext c,FlightFrame a){
        double t=a.Age,k=Gestures.Hold(a.Phase,.02,.17,.77,.99);
        if(k<.01)return;
        int skin=rig.Skin;
        for(int d=-1;d<=1;d+=2){
            Place(c,512+d*332,724+25*Math.Sin(5*t+d),d*(.14*Math.Sin(6*t)-.12),d,1);
            c.PushOpacity(.78*k);
            for(int i=0;i<3;i++){
                double flap=.5+.5*Math.Sin(8*t+i*.34);
                Place(c,16*i,63*i,(-.52+.23*flap)+.35*i,k*(1-i*.15));
                Path(c,"M0,25 C35,-44 122,-42 193,-129 Q195,7 0,25Z",pearl[skin]+"|"+gems[skin],deep[skin],6);
                Path(c,"M22,14 Q139,-24 175,-93 Q142,-17 22,14Z","#FFFFFF");
                c.Pop();
            }
            c.Pop();c.Pop();
            for(int i=0;i<5;i++){
                double p=(t*1.25+.194*i+(d<0?.17:0))%1;
                double trail=d*a.VX<0?1:.6;
                double x=512+d*(361+126*p),y=775+p*423+59*Math.Sin(i*4.1+4*t);
                double s=k*Math.Sin(p*Math.PI)*trail;
                Shine(c,x,y,54*s,"#855CEADC");Spark(c,x,y,.7*s,3*t+i,gems[skin]);
            }
        }
    }
}
}
