using System;
using System.Windows;
using System.Windows.Input;

namespace Starbell {
public partial class Host {
    // A captured press may still be a click. Crossing the threshold commits the
    // entire pointer sequence to dragging, even if it finishes at the start.
    bool drag,carried,caughtFlight;
    readonly FlickInput flick=new FlickInput();
    Point pressAt,windowAt,start;
    Grip pressedGrip;
    // PointerPosition samples the live cursor, which may have moved since
    // WPF queued the event. Use the same monotonic clock for every sample.
    static int PointerTime(){
        return unchecked((int)(long)(System.Diagnostics.Stopwatch.GetTimestamp()*
            (1000.0/System.Diagnostics.Stopwatch.Frequency)));
    }
    System.Windows.Threading.DispatcherTimer pendingRelease;
    void WaitForButtonUp(){
        if(pendingRelease!=null)return;
        // WPF can report Released in the last coalesced move, immediately
        // before delivering the actual button-up event. Do not swallow it.
        pendingRelease=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(110)};
        pendingRelease.Tick+=(s,e)=>{
            CancelReleaseTimer();
            if(drag&&Mouse.LeftButton==MouseButtonState.Released)EndPress(false);
        };
        pendingRelease.Start();
    }
    void CancelReleaseTimer(){
        if(pendingRelease!=null){pendingRelease.Stop();pendingRelease=null;}
    }

    void BindDrag(){
        Pet.Focusable=true;
        Pet.Deactivated+=(s,e)=>{if(drag)EndPress(false);};
        Pet.MouseLeftButtonDown+=(s,e)=>{
            if(Talking)Quick.Dismiss();
            if(e.ClickCount==2&&!Player.Flying){EndPress(false);Player.InterruptWalk();Open(0);return;}
            if(Pet.CaptureMouse())Press(PointerPosition(),e.GetPosition(Pet),PointerTime());
        };
        Pet.MouseMove+=(s,e)=>{
            if(!drag)return;
            if(e.LeftButton!=MouseButtonState.Pressed){WaitForButtonUp();return;}
            TrackPress(PointerPosition(),PointerTime());
        };
        Pet.MouseLeftButtonUp+=(s,e)=>{
            if(!drag)return;
            var here=PointerPosition();int now=PointerTime();
            TrackPress(here,now);
            EndPress(true,false,now);
        };
        Pet.LostMouseCapture+=(s,e)=>{if(drag&&!Pet.IsMouseCaptured)EndPress(false);};
        Pet.IsVisibleChanged+=(s,e)=>{if(!Pet.IsVisible)EndPress(false);};
        Pet.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape&&drag){EndPress(false,true);e.Handled=true;}
        };
    }
    internal void Press(Point screen,Point local,int? stamp=null){
        CancelReleaseTimer();
        if(Bubble!=null&&Ringing==null)HideBubble();
        caughtFlight=Player.Flying;
        flick.Start(screen,stamp??PointerTime());
        pressedGrip=Player.GripAt(local.X/Pet.Width,local.Y/Pet.Height);
        drag=true;
        if(caughtFlight)Player.CatchFlight(pressedGrip);
        else Player.InterruptWalk();
        start=local;pressAt=screen;windowAt=new Point(Pet.Left,Pet.Top);
        carried=false;QuickStatus();
    }
    internal void TrackPress(Point screen,int? stamp=null){
        if(!drag)return;
        flick.Add(screen,stamp??PointerTime());
        Vector delta=screen-pressAt;
        if(!carried){
            if(delta.LengthSquared<16)return;
            carried=true;
            if(!Check&&Pet.IsActive)Keyboard.Focus(Pet);
            if(D.DragFeedback)Player.PickUp(pressedGrip);
        }
        var target=windowAt+delta;
        double dx=target.X-Pet.Left,dy=target.Y-Pet.Top;
        if(dx==0&&dy==0)return;
        Player.Pull(dx,dy);
        if(dx!=0)Pet.Left=target.X;
        if(dy!=0)Pet.Top=target.Y;
        if(Bubble!=null)Reposition();
    }
    internal void EndPress(bool allowClick,bool restore=false,int? stamp=null){
        CancelReleaseTimer();
        if(!drag)return;
        drag=false;
        if(Pet.IsMouseCaptured)Pet.ReleaseMouseCapture();
        if(!carried){
            QuickStatus();
            if(allowClick&&!caughtFlight)Touch(start.X/Pet.Width,start.Y/Pet.Height);
            return;
        }
        carried=false;
        if(restore){Pet.Left=windowAt.X;Pet.Top=windowAt.Y;}
        Vector release;
        if(allowClick&&!restore&&D.DragFeedback&&D.ThrowEnabled&&Ringing==null&&Bubble==null&&
            !quitting&&Player.Current==Act.Carry&&flick.Release(stamp??PointerTime(),Pet.Width,out release,D.ThrowSensitivity)
            &&Player.Launch(release,Work()))return;
        QuickStatus();
        D.X=Pet.Left;D.Y=Pet.Top;
        Player.PutDown(restore);Player.UserPlaced();
        Reposition();Save();
    }
}

internal partial class Animator {
    readonly Suspension suspension=new Suspension();
    bool resumeSleep;
    internal Grip GripAt(double x,double y){
        return Grip.At(x,y,For(Current)==Pose.Stand?renderer:null);
    }
    internal void PickUp(double x,double y){PickUp(GripAt(x,y));}
    internal void PickUp(Grip grip){
        if(custom!=null)return;
        resumeSleep=Sleeping||(Current==Act.Land&&resumeSleep);
        suspension.Reset(grip);
        direction=grip.Side;
        Begin(Act.Carry);
    }
    internal void Pull(double dx,double dy){
        if(Current==Act.Carry)suspension.Feed(dx/host.Pet.Width,dy/host.Pet.Height);
    }
    internal void PutDown(bool restore=false){
        if(Current!=Act.Carry)return;
        suspension.Release(restore);
        Begin(Act.Land);
    }
}

// The mouse only supplies displacement. Consume it once per frame, independent
// of WM_MOUSEMOVE rate and of desktop DPI. Spring response continues on a hold.
internal sealed class Suspension {
    Grip grip;
    public Point HeldPoint {get{return grip.Material;}}
    double dx,dy,tilt,tiltSpeed,heave,heaveSpeed,rush,phase,trail,trailSpeed,angle,spin;
    double armX,armY;
    internal double AngularSpeed {get{return spin;}}
    const double velocityRate=16;
    double vx,vy,releaseX,releaseY;
    public void Reset(double x,double y){Reset(Grip.At(x,y));}
    public void Reset(Grip value){
        grip=value;
        // Signed lever from the pin to the centre of mass. A low hold reverses
        // the response: the head now trails the cursor instead of the shoes.
        armX=Math.Tanh((512-grip.Material.X)/246);
        armY=Math.Tanh((708-grip.Material.Y)/385);
        dx=dy=tilt=tiltSpeed=heave=heaveSpeed=rush=phase=trail=trailSpeed=angle=spin=0;
        vx=vy=releaseX=releaseY=0;
    }
    public void Feed(double x,double y){dx+=x;dy+=y;}
    static void Spring(ref double x,ref double v,double target,double omega,double damping,double dt){
        v+=(omega*omega*(target-x)-2*damping*omega*v)*dt;
        x+=v*dt;
    }
    public void Advance(double dt){
        if(dt<=0)return;
        double horizontal=dx/dt,vertical=dy/dt;
        dx=dy=0;
        // Recent pointer velocity in pet widths/heights per second. Unlike the
        // hanging pose this settles quickly when the hand stops or reverses.
        double follow=1-Math.Exp(-velocityRate*dt);
        vx+=(horizontal-vx)*follow;vy+=(vertical-vy)*follow;
        double speed=Math.Sqrt(horizontal*horizontal+vertical*vertical);
        double forward=Math.Tanh(horizontal*.34),up=Math.Tanh(vertical*.38);
        double effort=Raster.Smooth((speed-.32)/4.6);
        // Substep the damped hanger so dropped frames cannot increase its energy.
        double remaining=Math.Min(dt,.2);
        while(remaining>0){
            double step=Math.Min(remaining,1.0/120);
            Spring(ref tilt,ref tiltSpeed,forward,11.0,.49,step);
            Spring(ref heave,ref heaveSpeed,up,14.0,.54,step);
            rush+=(effort-rush)*(1-Math.Exp(-step*(effort>rush?12:5)));
            double torque=armY*forward+.52*armX*(1-up);
            double limit=grip.Zone==GripZone.Foot?.143:grip.Zone==GripZone.Fringe?.122:.195;
            Spring(ref angle,ref spin,limit*Math.Tanh(1.19*torque),9.4+2.4*(1-Math.Abs(armY)),.54,step);
            Spring(ref trail,ref trailSpeed,tilt,12,.68,step);
            phase+=step*(4.65+6.55*rush);
            remaining-=step;
        }
    }
    internal void Release(bool restore=false){
        // Mouse-up can deliver a last displacement between render ticks. Its
        // impulse is the short-interval limit of the velocity filter above.
        releaseX=restore?0:Math.Tanh(.32*(vx+velocityRate*dx));
        releaseY=restore?0:Math.Tanh(.34*(vy+velocityRate*dy));
        dx=dy=0;
    }
    internal void Impact(FlightFrame air){
        releaseX=Math.Tanh(air.VX/480);
        releaseY=air.Style==FlightStyle.Armor?.25:Math.Tanh(Math.Max(0,air.VY)/970);
    }
    static double Rebound(double t){
        if(t<=0)return 0;
        return 1.58*Math.Exp(-3.2*t)*Math.Sin(Math.PI*t/.34);
    }
    internal void Landing(ref Motion f,double t){
        // The feet stay down. The torso carries past its support point and
        // comes back once, with the head and loose ends following in sequence.
        double fade=1-Raster.Smooth((t-.50)/.17);
        double side=Math.Abs(releaseX),down=Math.Max(0,releaseY),up=Math.Max(0,-releaseY);
        double impact=Math.Min(1,down+.55*side);
        double body=Rebound(t)*fade,head=Rebound(t-.043)*fade;
        f.Lean+=45*releaseX*body;
        f.Turn=f.Turn*.65*(1-.92*side)+.075*releaseX*head;
        f.Wind+=releaseX*(32*Rebound(t-.10)*fade-42*body);
        // A gentle placement barely bends the knees. An upward flick delays
        // the load transfer instead of compressing at the same instant.
        f.Knees=f.Knees*(.62+.64*down+.16*side)+up*(-25*body+14*Rebound(t-.18)*fade);
        f.Nod=f.Nod*(.66+.45*impact)+9*releaseY*head;
        f.Blush+=.34*impact*Gestures.Hold(t,0,.12,.17,.56);
    }
    public void Pose(ref Motion f,double t){
        double k=Raster.Smooth(t/.16);
        double start=Gestures.Hold(t,.015,.118,.36,.68);
        double settle=Raster.Smooth((t-.57)/.49);
        double swing=Math.Max(-1,Math.Min(1,tilt));
        double bounce=Math.Max(-1,Math.Min(1,heave));
        double smile=Gestures.Hold((t+.8+.39*(int)grip.Zone)%4.25,2.22,2.54,3.21,3.56)*settle*(1-rush);
        double squint=Raster.Smooth((rush-.57)/.36)*Raster.Smooth((t-.22)/.23);
        double sway=Math.Sin(3.48*t),pedal=Math.Sin(phase),side=grip.Side;
        const double happy=18.0/14;
        f.Grip=grip;f.PinWeight=1;f.Carry=k;f.Swing=swing;f.Rush=rush;f.Surprise=start;
        f.Angle=k*(angle+.013*sway*(1-rush));
        f.Kick=pedal*(.53+.47*rush);
        f.Lean=k*(-18*swing-12*trail);
        f.Turn=k*(-.041*trail+.018*Math.Sin(3.6*t))-.38*f.Angle;
        f.Nod=k*(6*Math.Cos(4.1*t)-12*bounce)-7*start;
        f.Knees=k*(4*Math.Sin(phase*.74)-15*bounce);
        f.Wind=k*(-38*trail-10*Math.Cos(phase-.7));
        f.Blush=k*(.40+.27*rush+.24*smile);
        f.LeftEye=f.RightEye=Math.Max(.93*squint,grip.Zone==GripZone.Crown?smile*happy:0);
        f.Blink=Math.Max(f.Blink,Gestures.Hold(t,.012,.064,.078,.152));
        switch(grip.Zone){
            case GripZone.Crown:
                // The head is supported, the feet take alternating steps in mid-air.
                f.Kick=pedal;f.Tuck=9+9*start;
                f.Nod+=k*(9-9*Math.Sin(phase));
                f.Mouth=-(.96*start+.73*rush*(1-start))+.68*smile+.33*settle*(1-rush);
                break;
            case GripZone.Cheek:
                double wink=happy*Gestures.Hold(t%3.2,.06,.21,1.10,1.44);
                if(side<0)f.LeftEye=Math.Max(wink,f.LeftEye);else f.RightEye=Math.Max(wink,f.RightEye);
                f.Turn+=side*k*(.126+.032*sway);
                f.Lean+=side*k*22;f.Blush=k;f.Mouth=k*(.64+.27*start+.12*sway);
                f.Kick=.52*side+.43*pedal;f.Tuck=16;
                break;
            case GripZone.Sleeve:
                // Raise the held shoulder. Weight shifts to the opposite hip.
                f.Reach=k*(31+10*pedal+7*bounce);
                f.Lean+=side*k*31;f.Turn+=side*k*(.162+.025*sway);
                f.Nod+=k*9;f.Kick=-side*.64+.33*pedal;f.Tuck=32;
                f.Mouth=-.65*start+k*(.42+.33*smile)*(1-start);
                f.LeftEye=f.RightEye=.86*squint;
                break;
            case GripZone.Waist:
                double giggle=Gestures.Hold(t%2.8,.04,.24,.84,1.23);
                f.LeftEye=f.RightEye=Math.Max(happy*giggle,f.LeftEye);
                f.Mouth=k*(.78+.16*Math.Cos(phase*1.7));f.Blush=.93*k;
                f.Nod+=k*(17+8*Math.Sin(phase*2));f.Knees+=k*12;
                f.Tuck=38+11*pedal;f.Kick=.22*pedal;
                f.Turn+=k*.077*sway;
                break;
            case GripZone.Foot:
                // Flex only the free knee. The held heel stays in place.
                f.Kick=-side*(.55+.45*pedal);f.Tuck=31+15*pedal;
                f.Lean+=side*27*k;f.Nod+=k*(27+5*sway);
                f.Turn+=side*k*(.103+.052*pedal);
                f.Mouth=-k*(.60+.34*start+.11*pedal);f.Blush=.84*k;
                f.LeftEye=f.RightEye=.88*squint;break;
            case GripZone.Fringe:
                f.Wind*=.56;
                f.Lean+=side*19*k;f.Turn-=side*k*(.087+.027*pedal);
                f.Tuck=30;f.Kick=.76*pedal;
                f.Mouth=-.8*start+.62*smile-.34*k*(1-smile);
                f.LeftEye=f.RightEye=Math.Max(f.LeftEye,.92*Gestures.Hold(t,.12,.28,.48,.67));
                break;
        }
    }
}
}
