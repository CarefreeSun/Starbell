using System;
using System.Windows;

namespace Starbell {
internal enum Trigger { Manual, Ambient, Stroll, Avoid, Hover }
internal partial class Animator {
    Trigger trigger;
    bool Autonomous {get{return trigger!=Trigger.Manual;}}
    internal int Pace {get{
        if(D.ActivityLevel<0||host.Tempo<0)return -1;
        return D.ActivityLevel>0||host.Tempo>0?1:0;
    }}
    internal string Mode {get{return D.PauseMotion?"已暂停":D.Timer!=null?"专注中":Pace<0?"安静":Pace>0?"活泼":"自然";}}
    double gestureAt,restUntil,roamAfter,avoidBy,avoidFrom,avoidY,previousStop=double.NaN,home=double.NaN;
    double lastWalk=-1000,priorLarge=-1000,lastArmor=-1000,lastPointerCheck;
    Act latest=Act.Idle,earlier=Act.Idle;
    int untilArmor=5;
    double Between(double low,double high){return low+(high-low)*random.NextDouble();}
    void ScheduleGesture(){
        gestureAt=clock+(Pace<0?Between(65,118):Pace>0?Between(9,17):Between(15,31));
    }
    void ResetAuto(){
        autoAt=clock+(Pace<0?Between(245,405):Pace>0?Between(31,59):Between(53,97));
    }
    void Rest(double duration){restUntil=Math.Max(restUntil,clock+duration);}
    internal void UserPlaced(){
        home=host.Pet.Left;previousStop=double.NaN;
        avoidBy=0;roamAfter=clock+75;
        Rest(6);ResetAuto();ScheduleGesture();
    }
    internal void ResetAdaptation(){
        if(Autonomous&&(Moving||Pace<0&&Large(Current)))Begin(Act.Idle);
        avoidBy=0;ResetAuto();ScheduleGesture();
        if(host.Panel!=null)host.Panel.MotionStatus();
    }
    internal void StopOptional(){
        if(Autonomous&&(D.PauseMotion||(trigger==Trigger.Hover?!D.HoverGlow:Moving?!D.Roam:!D.IdleGestures||Current==Act.Armor&&!D.RareArmor)))Begin(Act.Idle);
        if(!D.Roam||D.PauseMotion)avoidBy=0;
        ScheduleGesture();ResetAuto();Rest(3);
    }
    internal void ProposeAvoidance(double left,double top){
        if(D.PauseMotion||!D.Roam||D.Timer!=null||clock<roamAfter||!host.Protect||clock-lastWalk<15)return;
        // The image is usable for a short time while the current pose finishes.
        avoidBy=clock+12;avoidFrom=left;avoidY=top;
    }
    internal void GoTo(double target){StartTrip(target,Trigger.Avoid);}
    bool StartTrip(double target,Trigger cause){
        var p=host.Pet;
        if(Moving||Math.Abs(p.Left-target)<Math.Max(3,p.Width*.052))return false;
        if(cause==Trigger.Stroll&&clock-lastWalk<115&&Math.Abs(target-previousStop)<p.Width*.22)return false;
        goal=target;Begin(Act.Walk,false,cause);return Moving;
    }
    // Ordinary walks stay near the last place the user chose. Never default to the
    // side with the most space: that made every trip converge on screen centre.
    double Wander(){
        var p=host.Pet;var a=host.Work();double x=p.Left,w=p.Width;
        if(double.IsNaN(home)||home<a.Left-w||home>a.Right)home=x;
        double limit=w*(Pace<0?.92:Pace>0?2.45:1.76);
        if(host.Active&&D.Avoid){
            double proposed=host.Protect?host.Destination(true):x;
            return Math.Abs(proposed-home)<=limit?proposed:x;
        }
        double min=Math.Max(a.Left+3,home-limit),max=Math.Min(a.Right-w-3,home+limit);
        var pointer=host.PointerPosition();
        if(pointer.Y>=p.Top-w*.12&&pointer.Y<=p.Top+p.Height+w*.12){
            if(pointer.X<x)min=Math.Max(min,pointer.X+w*.16);
            else if(pointer.X>x+w)max=Math.Min(max,pointer.X-w*1.16);
            else return x;
        }
        if(min>=max)return x;
        int sign=random.Next(2)==0?1:-1;
        for(int n=0;n<8;n++){
            double dest=Math.Max(min,Math.Min(max,x+sign*w*Between(.38,Pace<0?.64:1.19)));
            if(Math.Abs(dest-x)>.32*w&&!(clock-lastWalk<115&&Math.Abs(dest-previousStop)<w*.22))return dest;
            sign=-sign;
        }
        return x;
    }
    bool PointerAhead(){
        if(clock<lastPointerCheck+.095)return false;
        lastPointerCheck=clock;
        var p=host.Pet;var pointer=host.PointerPosition();
        if(pointer.Y<p.Top-9||pointer.Y>p.Top+p.Height+9)return false;
        double near=(pointer.X-p.Left-p.Width*.5)*direction;
        return near>=0&&near<p.Width*.61;
    }
    static readonly Act[] gentle={Act.Look,Act.Nod,Act.Doze,Act.Ponder};
    static readonly Act[] lively={Act.Wink,Act.Sway,Act.Bow,Act.Chase,Act.Leap,Act.Breeze};
    static bool Large(Act a){
        return a==Act.Breeze||a==Act.Chase||a==Act.Leap||a==Act.Armor;
    }
    Act Pick(){
        // Weight quiet motions more heavily when reading. Keep a two-action memory,
        // and put a real time gap between particle-heavy actions.
        if(D.RareArmor&&Pace>=0&&--untilArmor<=0&&clock-lastArmor>120&&clock-priorLarge>28){
            untilArmor=random.Next(6,10);return Act.Armor;
        }
        var group=Pace<0||random.NextDouble()<(Pace>0?.32:.55)?gentle:lively;
        var start=random.Next(group.Length);
        for(int i=0;i<group.Length;i++){
            Act a=group[(start+i)%group.Length];
            if(a==latest||a==earlier)continue;
            if(Large(a)&&clock-priorLarge<(Pace>0?26:45))continue;
            if(a==Act.Doze&&random.Next(3)!=0)continue;
            return a;
        }
        foreach(Act a in gentle)if(a!=latest&&a!=earlier)return a;
        return Act.Nod;
    }
    bool BlockAuto {get{return D.PauseMotion||D.Timer!=null||host.Blocked||host.MenuOpen||
        (host.Panel!=null&&host.Panel.IsActive);}}
    bool Decide(bool responding=false){
        if(BlockAuto){
            Rest(D.Timer!=null?10:4);
            if(D.Timer!=null||D.PauseMotion)avoidBy=0;
            return false;
        }
        if(clock<restUntil||host.BusySampling)return false;
        if(D.Roam&&clock>=roamAfter){
            if(avoidBy>clock){
                avoidBy=0;
                if(host.Pet.Left==avoidFrom&&host.Pet.Top==avoidY&&host.Protect&&StartTrip(host.Destination(false),Trigger.Avoid))return true;
            }
            if(!responding&&clock>=autoAt){
                ResetAuto();
                if(StartTrip(Wander(),Trigger.Stroll))return true;
            }
        }
        if(responding||!D.IdleGestures||clock<gestureAt)return false;
        Act next=Pick();
        earlier=latest;latest=next;
        direction=random.Next(2)==0?1:-1;
        Begin(next,false,Trigger.Ambient);
        return true;
    }
    void FinishAction(){
        if(Current==Act.Land&&resumeSleep){Begin(Act.Sleep);return;}
        if(D.Posture=="special"||custom!=null)Select();
        else Begin(Act.Idle);
    }
    void Timers(Act action,Trigger previous){
        if(action==Act.Armor)lastArmor=clock;
        if(Large(action))priorLarge=clock;
        if(action==Act.Idle&&previous!=Trigger.Manual){
            ScheduleGesture();
            if(previous!=Trigger.Ambient)ResetAuto();
            Rest(previous==Trigger.Ambient?6:9);
        }else if(trigger==Trigger.Manual){
            ResetAuto();ScheduleGesture();avoidBy=0;
            Rest(4);
        }
    }
    // Preview inputs are in the same DIPs as the pet window. Live tracking
    // only polls the local cursor position, independently of screen analysis.
    internal Point? PreviewPointer;
    double glanceAt,glanceEnd,aimX,aimY,gazeX,gazeY,neckX,neckY,trackUntil;
    double lastMoveAt;
    Point? stillPoint;
    void Attention(double dt){
        double x=0,y=0,bodyWeight=1;
        bool tracking=false;
        bool idle=Current==Act.Idle||Current==Act.Blink||Current==Act.Breathe;
        if((idle||Current==Act.Carry)&&!D.PauseMotion&&D.Timer==null&&!host.MenuOpen&&host.Bubble==null&&!host.Talking){
            if(D.FollowPointer&&(!host.Check||PreviewPointer.HasValue||Current==Act.Carry)){
                var p=host.Pet;
                if(Current==Act.Carry){
                    // While captured, look at the held part in body coordinates.
                    Point q=suspension.HeldPoint;
                    x=(q.X-512)/Raster.Width;y=(q.Y-435)/Raster.Width;
                }else{
                    Point point=host.Check?PreviewPointer.Value:host.PointerPosition();
                    if(!host.Check){point.X-=p.Left;point.Y-=p.Top;}
                    tracking=true;
                    if(!stillPoint.HasValue||(point-stillPoint.Value).LengthSquared>9){
                        stillPoint=point;lastMoveAt=clock;trackUntil=clock+.28;
                    }
                    x=point.X/p.Width-.50;
                    y=(point.Y-.313*p.Height)/p.Width;
                    // A parked cursor in another window should not hold the
                    // neck at full extension. Near targets retain attention.
                    double rest=Raster.Smooth((Math.Sqrt(x*x+y*y)-.76)/1.16)*
                        Raster.Smooth((clock-lastMoveAt-1.6)/1.65);
                    bodyWeight=1-.76*rest;
                    double interest=1-.81*rest;
                    double distance=Math.Sqrt(x*x+y*y+.29*.29);
                    x=interest*x/distance;y=interest*y/distance;
                }
                // A small soft centre avoids jitter near the eyes. Distant
                // targets retain their direction, including across monitors.
                if(Current==Act.Carry){
                    double scale=1/Math.Sqrt(x*x+y*y+.135*.135);
                    x*=scale;y*=scale;
                }
                glanceAt=clock+4;glanceEnd=0;
            }else if(idle&&D.IdleGestures&&!BlockAuto){
                if(clock>=glanceAt){
                    glanceAt=clock+Between(4.6,10.6)*(Pace<0?2:1);
                    glanceEnd=clock+Between(.75,1.9);
                    aimX=Between(.28,.67)*(random.Next(2)==0?-1:1);aimY=Between(-.42,.35);
                }
                if(clock<glanceEnd){x=aimX;y=aimY;}
            }
        }
        if(!tracking)stillPoint=null;
        double eyes=1-Math.Exp(-dt*16),neck=1-Math.Exp(-dt*4.4);
        gazeX+=(x-gazeX)*eyes;gazeY+=(y-gazeY)*eyes;
        neckX+=(bodyWeight*gazeX-neckX)*neck;neckY+=(bodyWeight*gazeY-neckY)*neck;
    }
    internal void AddAttention(ref Motion m){
        m.Gaze+=22*gazeX;m.GazeY+=13*gazeY;
        if(Current==Act.Carry)return;
        m.Turn+=.071*neckX;m.Nod+=16*neckY;m.Lean+=18*neckX;
        m.Wind+=(neckX-gazeX)*15;
    }
}
}
