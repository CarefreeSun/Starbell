using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Starbell {
internal enum Act { Idle, Blink, Breathe, Walk, Wave, Sleep, Read, Custom, Pat, Wink, Leap, Bow, Ponder, Doze, Chase, Breeze, Armor, Land, Look, Sway, Nod, Glimmer, Carry, Flight }
internal partial class Animator {
    Host host;
    Data D {get{return host.D;}}
    Raster renderer;
    Dictionary<int,Rig> rigs=new Dictionary<int,Rig>();
    Rig custom;
    Random random=new Random();
    Stopwatch watch=new Stopwatch();
    double last,elapsed,clock,autoAt,blinkAt,blinkTime=20,fade=1;
    int direction=1;
    double origin,range=1,transition=.18,screenCorrection,dp=1;
    uint[] before;
    Motion lastPose,fromPose;
    bool mixing;
    public Act Current {get;private set;}
    public bool Moving {get{return Current==Act.Walk;}}
    public bool Sleeping {get{return Current==Act.Sleep;}}
    int steps=Gait.Steps;
    double rate=1;
    public Animator(Host owner){
        host=owner;
        if(owner.Check)random=new Random(8823);
        var pet=owner.Pet;
        if(owner.Check)return;
        pet.IsVisibleChanged+=(s,e)=>{
            CompositionTarget.Rendering-=OnRendering;
            if(pet.IsVisible){last=watch.Elapsed.TotalSeconds;CompositionTarget.Rendering+=OnRendering;}
            else{host.Reactions.ClearPulse();linked=Cue.None;blendSignal=false;if(Flying)InterruptWalk();}
        };
        watch.Start();
    }
    public Rig Get(int skin,Pose pose){
        if(pose==Pose.Custom)return custom;
        int key=skin*10+(int)pose;
        Rig r;
        if(!rigs.TryGetValue(key,out r)){
            var baseRig=pose==Pose.Wave?Get(skin,Pose.Stand):null;
            r=new Rig(skin,pose,baseRig);rigs.Add(key,r);
        }
        return r;
    }
    static Pose For(Act act){
        return act==Act.Walk?Pose.Walk:act==Act.Sleep?Pose.Sleep:act==Act.Wave?Pose.Wave:act==Act.Read?Pose.Read:act==Act.Custom?Pose.Custom:Pose.Stand;
    }
    public void Preload(int skin){
        if(host.Check)return;
        foreach(var p in new[]{Pose.Stand,Pose.Wave,Pose.Sleep,Pose.Walk}){
            var kind=p;
            host.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{if(skin==D.Look&&!host.quitting)Get(skin,kind);}));
        }
    }
    public void Select(){
        custom=null;
        Act next=Act.Idle;
        if(File.Exists(Host.Custom(D.Look,D.Posture))){
            custom=new Rig(D.Look,Pose.Custom,null,(BitmapSource)host.Avatar.Source);next=Act.Custom;
        }else if(D.Posture=="special")next=D.Look==0?Act.Wave:D.Look==1?Act.Read:Act.Sleep;
        Begin(next,true);Preload(D.Look);
    }
    double? goal;
    double breath;
    bool PlanWalk(){
        var area=host.Work();var p=host.Pet;
        origin=p.Left;
        var source=PresentationSource.FromVisual(p);
        dp=source==null?1:source.CompositionTarget.TransformToDevice.M11;
        double left=origin-area.Left,right=area.Right-p.Width-origin;
        if(area.Width<=p.Width)return false;
        double stride=p.Height*Gait.Stride/Raster.Height;
        double delta=goal.HasValue?goal.Value-origin:(right>left?1:-1)*stride*(Gait.Steps-1);
        delta=Math.Max(-left,Math.Min(right,delta));
        double distance=Math.Abs(delta);
        if(distance<stride*.27||distance>stride*25.5)return false;
        direction=delta>=0?1:-1;
        // Choose a step count once. Never restart the turn halfway through a route.
        steps=Math.Max(2,Math.Min(26,(int)Math.Round(distance/stride)+1));
        range=distance/(stride*(steps-1));
        return true;
    }
    public void Begin(Act action,bool force=false,Trigger source=Trigger.Manual){
        Act prev=Current;Trigger prior=trigger;
        if(action==Act.Flight&&flight==null)return;
        // A pointer catch can pass into the live drag spring. A reminder,
        // skin change or ordinary interruption must not play that reaction.
        if(caught.Caught&&!(prev==Act.Flight&&action==Act.Land||
                prev==Act.Land&&action==Act.Carry&&clock-caughtAt<.38||
                prev==Act.Carry&&action==Act.Land&&clock-caughtAt<.38))
            caught=default(FlightFrame);
        bool changingRig=(prev==Act.Flight||action==Act.Flight)&&air.Style==FlightStyle.Panic;
        bool handoff=prev==Act.Carry&&action==Act.Flight||
            prev==Act.Flight&&action==Act.Land&&(air.Phase>=.9999||caught.Caught);
        if(prev==Act.Flight&&action!=Act.Flight)EndFlight();
        if(action!=Act.Flight&&!(prev==Act.Flight&&action==Act.Land&&air.Phase>=.9999))air=default(FlightFrame);
        if(action!=Act.Carry&&action!=Act.Land&&action!=Act.Flight)resumeSleep=false;
        if(action==Act.Read&&D.Look!=1)action=Act.Idle;
        if(action==Act.Idle&&custom!=null)action=Act.Custom;
        if(action==Act.Walk&&prev==Act.Walk)return;
        if(action==Act.Walk&&!PlanWalk()){action=Act.Idle;source=Trigger.Manual;}
        goal=null;
        bool interrupted=prev>=Act.Pat&&elapsed<Gestures.Duration(prev)-.08;
        mixing=!force&&!changingRig&&For(prev)==Pose.Stand&&For(action)==Pose.Stand&&
            (interrupted||prev==Act.Breathe||prev==Act.Blink||action==Act.Carry||action==Act.Glimmer)&&prev!=Act.Armor;
        if(handoff){
            // These two transitions share joints. A second, frozen sprite
            // behind them causes a visible double face on a fast release.
            mixing=false;fromPose=lastPose;before=null;fade=1;
        }
        else if(mixing){fromPose=lastPose;before=null;fade=0;}
        else if(renderer!=null&&(force||For(prev)!=For(action)||interrupted)){
            before=(uint[])renderer.Pixels.Clone();fade=0;
        }
        if(prev==Act.Walk&&action!=Act.Walk){
            lastWalk=clock;previousStop=origin;
            D.X=host.Pet.Left;host.Save();
            if(prior==Trigger.Avoid||prior==Trigger.Manual)home=D.X;
        }
        transition=prev==Act.Carry&&action==Act.Land?.155:action==Act.Sleep?.33:(action==Act.Walk||prev==Act.Walk)?.096:interrupted?.115:.18;
        if(prev==Act.Flight||action==Act.Flight)transition=changingRig?.079:.115;
        screenCorrection=0;Current=action;trigger=source;elapsed=0;
        rate=source==Trigger.Ambient?Between(.93,1.055)*(Pace<0?.92:1):
             source==Trigger.Stroll?Between(.94,1.07)*(Pace<0?.95:1):1;
        if(action==Act.Blink)blinkTime=0;
        else if(force||For(prev)!=For(action))blinkTime=20;
        blinkAt=clock+Between(2.2,6.1);
        Timers(action,prior);
        if(prev==Act.Flight&&action!=Act.Flight)host.Save();
        if(prev==Act.Flight||action==Act.Flight)host.QuickStatus();
        if(host.Panel!=null)host.Panel.MotionStatus();
        if(!host.Check&&!inTick)Draw();
    }
    public void InterruptWalk(){if(Moving)Begin(Act.Idle);else if(Flying)Begin(Act.Land);}
    bool inTick;
    void OnRendering(object sender,EventArgs e){
        double now=watch.Elapsed.TotalSeconds;
        double duration=now-last;
        if(host.quitting){last=now;return;}
        bool quick=Moving||Current>=Act.Pat||Current==Act.Wave||blinkTime<.31||fade<1||
            (linked==Cue.None?clock<trackUntil:linkedTime<1.75&&Pace>=0);
        double refresh=quick?.010:(D.PauseMotion||Sleeping||D.Timer!=null||Pace<0?.048:.030);
        if(duration<refresh)return;
        last=now;
        if(duration>1.2){Rest(5);if(Autonomous)Begin(Act.Idle);}
        inTick=true;
        try{Tick(Flying?Math.Min(3,duration):Math.Min(.064,duration));}finally{inTick=false;}
        Draw();
    }
    public void Tick(double dt){
        int pace=Pace;
        breath+=dt*(pace<0?.78:pace>0?1.08:1);
        clock+=dt;elapsed+=dt*rate;blinkTime+=dt;fade+=dt/transition;
        Attention(dt);
        bool responding=UpdateLinked(dt);
        if(!responding&&TryGlimmer(dt))return;
        if(Current==Act.Carry)suspension.Advance(dt);
        if(Flying){AdvanceFlight();return;}
        if(clock>=blinkAt&&!Sleeping){
            blinkTime=0;blinkAt=clock+(pace<0?1.55:pace>0?.88:1)*(random.Next(9)==0?.38:Between(2.1,6.4));
        }
        if(Autonomous){
            bool stop=D.PauseMotion||D.Timer!=null||host.Talking||host.MenuOpen||host.Bubble!=null||
                host.Panel!=null&&host.Panel.IsActive;
            stop|=trigger==Trigger.Hover?(!D.HoverGlow||pace<0):Moving?(!D.Roam||host.Pet.IsMouseOver||PointerAhead()):
                (!D.IdleGestures||Current==Act.Armor&&!D.RareArmor);
            if(stop){Begin(Act.Idle);return;}
        }
        if(Current>=Act.Pat&&elapsed>=Gestures.Duration(Current)){FinishAction();return;}
        if(Current==Act.Idle&&Decide(responding))return;
        if(Moving){
            var gait=Gait.At(elapsed,range,steps);
            D.X=origin+direction*gait.Travel*host.Pet.Height/Raster.Height;
            double whole=Math.Round(D.X*dp)/dp;
            host.Pet.Left=whole;
            screenCorrection=(D.X-whole)*Raster.Height/host.Pet.Height;
        }
        if((Moving&&elapsed>=Gait.DurationFor(steps))||(Current==Act.Blink&&elapsed>.31)||(Current==Act.Breathe&&elapsed>3.2)
          ||(Current==Act.Wave&&elapsed>2.2&&!(D.Look==0&&D.Posture=="special"&&custom==null)))Begin(Act.Idle);
    }
    internal static Motion Sample(Act act,double time,double age,double blinkAge,int dir,Point? spark=null){
        var f=new Motion{Time=time};
        if(act==Act.Glimmer)f.SparkStart=spark??new Point(512+dir*184,182);
        if(act==Act.Wave)f.Wave=Raster.Smooth(age/.20);
        if(act==Act.Breathe)f.Breath=Math.Sin(age*Math.PI/3.2);
        if(blinkAge>=0&&blinkAge<.28)
            f.Blink=Raster.Smooth(blinkAge/.095)*Raster.Smooth((.275-blinkAge)/.145);
        f.Drop=act==Act.Sleep?0:act==Act.Wave?-.60*Math.Exp(-age*5)*Math.Sin(age*13):0;
        if(act>=Act.Pat&&act<Act.Carry)Gestures.PoseAt(ref f,act,age,dir);
        return f;
    }
    internal static void Paint(Raster r,Rig rig,Act act,double time,double age,double blink,int dir,double scale=1){
        if(act==Act.Walk){r.WalkFrame(rig.Side,age,dir,time,scale);return;}
        var f=Sample(act,time,age,blink,dir);
        PaintPose(r,rig,act,time,age,dir,f);
    }
    static void PaintPose(Raster r,Rig rig,Act act,double time,double age,int dir,Motion f,FlightFrame air=default(FlightFrame),Rig resting=null,double raised=1){
        if(act==Act.Flight&&air.Style==FlightStyle.Panic)AirPanic.Hand(r,air);
        if(act==Act.Wave){
            double phase=age*9.9+.1*Math.Sin(age*4.1);
            double amp=f.Wave*(.86+.14*Math.Sin(2.86*age));
            r.HandAngle((-.052+.227*Math.Sin(phase))*amp,.30*amp*Math.Sin(phase-.65));
        }
        bool covered=act==Act.Flight&&air.Style==FlightStyle.Armor&&air.Age>=SuitPhase.Locked&&Raster.Imported==null;
        r.Draw(rig,f,resting,raised,covered);
        if((act>=Act.Pat&&act!=Act.Look&&act!=Act.Nod)||f.Blush>0||f.Mouth!=0||f.Signal!=Cue.None)r.Accents(act,age,dir,air);
        if(act==Act.Sleep)r.Dream(time);
        if(act==Act.Wave)r.Sparkles(age);
    }
    void Draw(){
        int width=Math.Max(144,Math.Min(568,(int)(D.Size*2.0+7)/8*8));
        if(renderer==null||renderer.Bitmap.PixelWidth!=width){
            renderer=new Raster(width);host.Sprite.Source=renderer.Bitmap;fade=1;before=null;
        }
        renderer.ScreenCorrection=screenCorrection;
        var rig=Flying&&air.Style==FlightStyle.Panic?PanicRig(D.Look):Get(D.Look,For(Current));
        if(Moving)renderer.WalkFrame(rig.Side,elapsed,direction,clock,range,steps);
        else{
            var pose=Sample(Current,breath,elapsed,blinkTime,direction,trigger==Trigger.Hover?glowStart:(Point?)null);
            if(Current==Act.Carry)suspension.Pose(ref pose,elapsed);
            else if(Current==Act.Land)suspension.Landing(ref pose,elapsed);
            if(Flying){
                AirPose(ref pose,air);
                ReleaseGrip(ref pose,air);
            }
            else if(rig.Kind==Pose.Stand)AddAttention(ref pose);
            if(Current==Act.Land&&air.Style!=FlightStyle.Auto){
                ImpactArt.Landing(ref pose,air,elapsed);
                if(elapsed<.068)pose.ContinueFrom(fromPose,elapsed/.068);
            }
            if(Current==Act.Idle)ApplyLinked(ref pose);
            if(mixing&&fade<1)pose.ContinueFrom(fromPose,fade);
            lastPose=pose;
            if(Flying)PaintAir(renderer,D.Look,rig,pose,air);
            else if(Catching)PaintCatch(rig,pose);
            else PaintPose(renderer,rig,Current,breath,elapsed,direction,pose,air);
        }
        var frame=renderer.Pixels;
        if(fade<1&&before!=null){
            int f=(int)(256*Raster.Smooth(fade));
            for(int i=0;i<frame.Length;i++)frame[i]=Raster.Transition(before[i],frame[i],f);
        }else before=null;
        renderer.Publish();
    }
}
}
