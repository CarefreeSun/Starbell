using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Starbell {
public partial class Host {
    internal Rect? PreviewWork;
    internal bool CheckDeferredRelease(){
        if(!Check||!drag)throw new InvalidOperationException();
        WaitForButtonUp();
        WaitForButtonUp();
        EndPress(true,false,1136);
        return pendingRelease==null&&Player.Flying;
    }
}
internal partial class Animator {
    internal void AirPicture(Raster r,int skin,FlightFrame sample){
        var rig=sample.Style==FlightStyle.Panic?PanicRig(skin):Get(skin,Pose.Stand);
        var m=Sample(Act.Flight,sample.Age,sample.Age,8,sample.Side);
        AirPose(ref m,sample);
        PaintAir(r,skin,rig,m,sample);
    }
    internal void VerifyRendering(bool enabled){
        if(!host.Check)throw new InvalidOperationException();
        if(enabled){watch.Restart();last=0;CompositionTarget.Rendering+=OnRendering;}
        else{CompositionTarget.Rendering-=OnRendering;watch.Stop();}
    }
}
public static partial class Tests {
    static void CheckThrowArt(Host h,string folder){
        CheckProfileTravel(h,folder);
        var grid=new UniformGrid{Rows=3,Columns=3,Background=Theme.B("#E5F2F3")};
        var roll=new UniformGrid{Rows=3,Columns=7,Background=Theme.B("#EFF4F7")};
        var r=new Raster(224);
        var cuts=new List<string>();
        for(int skin=0;skin<3;skin++){
            for(int style=1;style<=3;style++){
                foreach(int sign in new[]{1,-1}){
                    var v=new Vector(sign*(style==3?2160:1150),style==2?-913:-368);
                    var path=new FlightPath(new Point(895,387),v,new Rect(0,0,1920,1080),172,215,style);
                    for(int n=0;n<=40;n++){
                        var frame=path.At(path.Duration*n/40.0);
                        h.Player.AirPicture(r,skin,frame);
                        string cut=Clipping(r);
                        if(cut!="")cuts.Add(skin+"/"+style+"/"+sign+"@"+n+cut);
                        if(sign<0)continue;
                        if(n==(style==1?10:style==2?14:13)){
                            r.Publish();grid.Children.Add(Theme.Picture(r.Bitmap.Clone(),280,224));
                        }
                        if(skin==0&&new[]{3,6,10,16,21,32,36}.Contains(n)){
                            r.Publish();roll.Children.Add(Theme.Picture(r.Bitmap.Clone(),235,188));
                        }
                    }
                }
            }
        }
        Render(grid,Path.Combine(folder,"throw-skins.png"),672,840);
        Render(roll,Path.Combine(folder,"throw-phases.png"),1316,705);
        Expect(cuts.Count==0,"flight all 738 rendered frames on three skins remain in bounds "+String.Join(" ",cuts.Take(40)));
    }
    static void CheckProfileTravel(Host h,string folder){
        var r=new Raster(272);
        var grid=new UniformGrid{Columns=6,Rows=3,Background=Theme.B("#EAF3F5")};
        var cuts=new List<string>();
        for(int skin=0;skin<3;skin++)for(int style=1;style<=3;style++){
            var work=new Rect(-2048,0,4096,1750);
            var velocity=new Vector(1930,-815);
            var right=new FlightPath(new Point(0,590),velocity,work,176,220,style);
            var left=new FlightPath(new Point(0,590),new Vector(-velocity.X,velocity.Y),work,176,220,style);
            double cruise=style==3?.646:.269;
            h.Player.AirPicture(r,skin,right.At(cruise));
            var forward=(uint[])r.Pixels.Clone();
            h.Player.AirPicture(r,skin,left.At(cruise));
            int w=r.Bitmap.PixelWidth,asymmetric=0,content=0;
            for(int k=0;k<forward.Length;k++){
                if(forward[k]>>24>100)content++;
                if(Math.Abs((int)(forward[k]>>24)-(int)(r.Pixels[k+w-1-2*(k%w)]>>24))>24)asymmetric++;
            }
            Expect(content>11000&&asymmetric==0,"flight faces travel direction on skin "+skin+" style "+style+
                " / body pixels "+content+", unmatched "+asymmetric);
            if(style!=1)continue;
            for(int i=0;i<48;i++){
                h.Player.AirPicture(r,skin,right.At(.134+i*.014));
                string cut=Clipping(r);
                if(cut!="")cuts.Add(skin+"@"+i+cut);
                if(i>=24||i%4!=0)continue;
                r.Publish();grid.Children.Add(Theme.Picture(r.Bitmap.Clone(),340,272));
            }
        }
        Render(grid,Path.Combine(folder,"panic-poses.png"),1632,1020);
        Expect(cuts.Count==0,"flight extended kicks in bounds on all three skins "+String.Join(" ",cuts.Take(20)));
    }
    static void FlightDrag(Host h,Vector velocity,int end,bool click=true,bool escape=false){
        var anchor=new Point(h.Pet.Width*.47,h.Pet.Height*.17);
        var start=anchor+new Vector(h.Pet.Left,h.Pet.Top);
        h.Press(start,anchor,1000);
        for(int n=1;n<=6;n++){
            h.TrackPress(start+velocity*(n*.016),1000+n*16);
            h.Player.Tick(.016);
        }
        h.EndPress(click,escape,1096+end);
    }
    static void CheckFlightPaths(){
        var track=new FlickInput();Vector v;
        foreach(int hz in new[]{30,60,125,240,1000}){
            int start=Int32.MaxValue-60;
            track.Start(new Point(7,23),start);
            int ms=0;
            for(int i=1;i<=hz/6;i++){
                ms=(int)Math.Round(1000.0*i/hz);
                track.Add(new Point(7-1.21*ms,23-.56*ms),unchecked(start+ms));
            }
            Expect(track.Release(unchecked(start+ms),180,out v)&&Math.Abs(v.X+1210)<.01&&Math.Abs(v.Y+560)<.01,
                "flight input handles clock rollover and "+hz+" Hz");
        }
        // Velocity selection uses the same desktop movement at every pet size.
        int[] thresholds={360,520,820};
        for(int mode=0;mode<thresholds.Length;mode++){
            foreach(int speed in new[]{thresholds[mode]-5,thresholds[mode]+5}){
                track.Start(new Point(),0);
                for(int ms=20;ms<=100;ms+=20)track.Add(new Point(-speed*ms/1000.0,0),ms);
                bool expected=speed>thresholds[mode];
                bool ok=true;
                foreach(int size in new[]{84,180,400}){
                    bool starts=track.Release(122,size,out v,mode);
                    ok&=starts==expected&&(!starts||Math.Abs(v.X+speed)<.01);
                }
                Expect(ok,"flight sensitivity "+mode+" at "+speed+" DIP/s across sizes");
            }
        }
        track.Start(new Point(),0);
        for(int n=1;n<=6;n++)track.Add(new Point(10*n,0),16*n);
        foreach(int lag in new[]{0,20,40,45,68}){
            Expect(track.Release(96+lag,180,out v)&&Math.Abs(v.X-625)<.01,
                "flight preserves release speed with "+lag+" ms button-up lag");
        }
        Expect(!track.Release(165,180,out v)&&!track.Release(186,180,out v),
            "flight places after grace period or sustained hold");
        track.Add(new Point(60,0),175);track.Add(new Point(61,1),186);
        Expect(!track.Release(186,180,out v),"flight release jitter cannot revive old momentum");
        track.Start(new Point(),0);
        track.Add(new Point(5,0),52);track.Add(new Point(9,0),72);track.Add(new Point(49,0),102);
        Expect(track.Release(135,180,out v)&&v.X>900,"flight detects a short accelerating finish at irregular intervals");
        track.Start(new Point(),0);track.Add(new Point(-50,0),44);
        Expect(track.Release(79,180,out v)&&Math.Abs(v.X+50000.0/44)<.01,
            "flight accepts a coalesced flick with delayed release");
        track.Start(new Point(),0);track.Add(new Point(150,50),28);
        Expect(track.Release(31,180,out v)&&v.X>5000&&v.Y>1700,"flight accepts a fast diagonal coalesced flick");
        track.Start(new Point(),0);track.Add(new Point(260,0),2);
        Expect(!track.Release(5,180,out v),"flight rejects a discontinuity in two milliseconds");
        track.Start(new Point(),0);track.Add(new Point(210,0),18);
        Expect(!track.Release(21,180,out v),"flight rejects an implausible single jump");
        track.Start(new Point(),0);track.Add(new Point(16,0),16);
        Expect(!track.Release(17,180,out v),"flight ignores isolated short pointer motion");
        track.Start(new Point(),0);track.Add(new Point(100,0),32);track.Add(new Point(145,0),64);
        track.Add(new Point(135,0),80);
        Expect(!track.Release(80,180,out v),"flight rejects a terminal reversal even with large net travel");
        track.Start(new Point(),0);track.Add(new Point(95,0),31);track.Add(new Point(154,0),60);
        track.Add(new Point(89,0),88);
        Expect(!track.Release(88,180,out v),"flight rejects last-moment reversal");
        track.Start(new Point(),0);
        for(int i=1;i<=6;i++)track.Add(new Point(i*21,0),i*16);
        track.Add(new Point(129,0),115);track.Add(new Point(130,0),131);
        Expect(!track.Release(131,180,out v),"flight rejects placement after slowing down");
        Expect(FlightPath.Choose(0,new Vector(1020,-140),.2)==FlightStyle.Panic&&
            FlightPath.Choose(0,new Vector(445,-1010),.2)==FlightStyle.Glide&&
            FlightPath.Choose(0,new Vector(-1900,-420),.85)==FlightStyle.Armor,"flight auto chooses by direction and speed");
        foreach(var rect in new[]{new Rect(-1920,-130,1920,1030),new Rect(200,180,850,590),new Rect(0,0,5120,2770)}){
            foreach(int style in new[]{1,2,3}){
                bool safe=true;
                foreach(int size in new[]{84,180,400}){
                    var max=new Point(rect.Right-size,rect.Bottom-size*1.25);
                    foreach(var p in new[]{rect.TopLeft,max,rect.TopLeft+.5*(max-rect.TopLeft)})
                    foreach(var launch in new[]{new Vector(-2900,0),new Vector(1440,-1650),new Vector(0,1230),new Vector(0,-3400),new Vector(2230,2070)}){
                        var flight=new FlightPath(p,launch,rect,size,size*1.25,style);
                        safe&=flight.Duration>0&&flight.Duration<3&&flight.At(0).Position==p;
                        for(double t=0;t<flight.Duration+.03;t+=.013){
                            var q=flight.At(t).Position;
                            safe&=q.X>=rect.Left-.01&&q.Y>=rect.Top-.01&&q.X<=max.X+.01&&q.Y<=max.Y+.01;
                        }
                        safe&=Math.Abs(flight.At(3).Position.Y-max.Y)<.01;
                    }
                }
                Expect(safe,"flight stays inside monitor "+rect.Width+" style "+style);
            }
        }
    }
    static void CheckThrows(Host h,string path){
        if(!h.Check)throw new InvalidOperationException();
        CheckFlightPaths();
        var old=h.D;var prior=h.Player;var oldPanel=h.Panel;var oldQuick=h.Quick;var oldBook=h.Mem;
        var p=h.Pet;var point=new Point(p.Left,p.Top);var size=new Size(p.Width,p.Height);
        var sprite=h.Sprite.Source;
        try{
            var d=h.D=new Data{Size=144,Auto=false,Roam=false,IdleGestures=false,FollowPointer=false,Remember=false,
                KeyFile=Path.Combine(Data.Root,"offline-test-no-key")};
            h.Panel=null;h.Quick=null;h.Mem=null;
            p.Width=d.Size;p.Height=d.Size*1.25;
            var work=h.Work();
            var a=h.Player=new Animator(h);
            Action reset=()=>{
                a.Begin(Act.Idle);
                p.Left=d.X=work.Left+Math.Max(0,(work.Width-p.Width)*.31);
                p.Top=d.Y=work.Top+Math.Max(0,(work.Height-p.Height)*.5);
            };
            reset();
            CheckThrowArt(h,path);
            CheckImpacts(h,path);
            CheckHandoffs(h,path);reset();
            CheckSuitSequence(h,path);
            CheckThrusters(h,path);
            CheckCatches(h,path);reset();
            Expect(Data.Json().Deserialize<Data>("{}").ThrowEnabled,"flight enabled with older settings");
            double home=d.X;
            var fast=new Vector(1590,-119);
            FlightDrag(h,fast,90);
            Expect(a.Current==Act.Land&&Math.Abs(p.Left-home-fast.X*.096)<.01,"flight hold then release keeps precise placement");
            reset();FlightDrag(h,new Vector(458,0),0);
            Expect(a.Current==Act.Land,"flight slow drag remains a placement");
            Expect(Data.Json().Deserialize<Data>("{}").ThrowSensitivity==1,"flight defaults to standard for older settings");
            reset();d.ThrowSensitivity=0;FlightDrag(h,new Vector(442,0),42);
            Expect(a.Flying&&a.Air.Style==FlightStyle.Panic,"flight easy mode dispatches a light toss");
            reset();d.ThrowSensitivity=2;FlightDrag(h,new Vector(715,0),6);
            Expect(!a.Flying&&Data.Load().ThrowSensitivity==2,"flight steady mode saves a careful placement");
            reset();d.ThrowSensitivity=1;
            var local=new Point(51,62);var down=local+new Vector(p.Left,p.Top);
            h.Press(down,local,1000);
            for(int n=1;n<=6;n++)h.TrackPress(down+new Vector(n*10,0),1000+16*n);
            Expect(h.CheckDeferredRelease(),"flight coalesced final move still permits real button-up dispatch");
            a.Tick(.15);a.PreviewFrame();
            a.InterruptWalk();
            Expect(a.Current==Act.Land&&a.Air.Style==FlightStyle.Auto,"flight interruption clears the collision reaction");
            reset();FlightDrag(h,fast,0,false,true);
            Expect(a.Current==Act.Land&&p.Left==home,"flight escape restores origin");
            reset();FlightDrag(h,fast,0,false);
            Expect(!a.Flying,"flight capture loss does not launch");
            reset();d.ThrowEnabled=false;FlightDrag(h,fast,0);
            Expect(!a.Flying&&!Data.Load().ThrowEnabled,"flight toggle off still saves placement");
            reset();d.ThrowEnabled=true;d.DragFeedback=false;FlightDrag(h,fast,0);
            Expect(!a.Flying,"flight respects disabled drag feedback");d.DragFeedback=true;
            foreach(int style in new[]{1,2,3}){
                reset();d.Look=style-1;d.ThrowMode=style;FlightDrag(h,fast,0);
                Expect(a.Flying&&a.Air.Style==(FlightStyle)style&&!h.HasQuickStatus&&h.Quick==null,"flight real drag release dispatch "+style);
                double x=p.Left;
                for(int i=0;i<9;i++){a.Tick(1.0/60);a.PreviewFrame();}
                Expect(a.Flying&&Math.Abs(p.Left-x)>10,"flight leaves the release position "+style);
                for(int i=0;i<300&&a.Flying;i++)a.Tick(1.0/60);
                var saved=Data.Load();
                Expect(a.Current==Act.Land&&saved.ThrowMode==style&&Math.Abs(saved.X-p.Left)<.01&&Math.Abs(saved.Y-p.Top)<.01,
                    "flight landed position and style persist "+style);
                a.Tick(.72);Expect(a.Current==Act.Idle,"flight returns to idle "+style);
            }
            reset();FlightDrag(h,fast,0);a.Tick(.25);a.PreviewFrame();
            var grabbed=new Point(p.Left,p.Top);
            h.Press(grabbed+new Vector(60,62),new Point(60,62));h.EndPress(true);a.Tick(1);
            Expect(h.Quick==null&&!a.Flying&&p.Left==grabbed.X&&p.Top==grabbed.Y,"flight catch stops at cursor without opening quick chat");
            reset();FlightDrag(h,fast,0);a.Tick(.2);
            var plan=new Plan{Title="隔离测试",When=DateTime.Now.AddSeconds(-1).Ticks};d.Plans.Add(plan);
            h.Tick();var stop=new Point(p.Left,p.Top);a.Tick(1);
            Expect(h.Ringing==plan&&p.Left==stop.X&&p.Top==stop.Y&&!a.Flying,"flight stops when a reminder becomes due");
            h.HideBubble();d.Plans.Clear();
            reset();a.Begin(Act.Sleep);FlightDrag(h,fast,0);a.Tick(3);a.Tick(.72);
            Expect(a.Sleeping,"flight landing restores sleep");
            reset();FlightDrag(h,fast,0);a.Tick(.16);h.Resize(164);
            Expect(!a.Flying&&Data.Load().Size==164,"flight stops on resize");
            var args=Environment.GetCommandLineArgs();
            if(args.Contains("--throw-live"))CheckFlightWindow(h);
            if(args.Contains("--throw-preview")||args.Contains("--armor-preview"))
                Demo.Throw(h,path,args.Contains("--armor-preview"));
        }finally{
            h.PreviewWork=null;
            if(h.Ringing!=null)h.HideBubble();
            h.D=old;h.Player=prior;h.Panel=oldPanel;h.Quick=oldQuick;h.Mem=oldBook;
            p.Width=size.Width;p.Height=size.Height;p.Left=point.X;p.Top=point.Y;h.Sprite.Source=sprite;old.Save();
        }
    }
    // Run the real WPF renderer, wall clock, window movement and persistence.
    // The isolated transparent window can neither activate nor take input.
    static void CheckFlightWindow(Host h){
        var a=h.Player;var old=h.Pet;
        var p=h.Pet=new Window{WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,
            AllowsTransparency=true,Opacity=0,IsHitTestVisible=false,Width=164,Height=205,Content=new System.Windows.Controls.Image()};
        var sprite=h.Sprite;h.Sprite=(System.Windows.Controls.Image)p.Content;
        var area=h.Work();
        p.Left=area.Left+54;p.Top=area.Top+150;
        int moves=0;
        p.LocationChanged+=(s,e)=>moves++;
        try{
            p.Show();
            foreach(int style in new[]{1,2,3}){
                p.Left=area.Left+75;p.Top=area.Top+Math.Min(290,(area.Height-205)*.63);
                h.D.Look=style-1;h.D.ThrowMode=style;
                a.Begin(Act.Idle);a.PreviewFrame();
                FlightDrag(h,new Vector(1460,-665),0);
                Expect(a.Flying,"flight WPF launch "+style);
                moves=0;a.VerifyRendering(true);
                bool seen=false,unsafeWake=false;
                int samples=0,activeFrames=0;
                // Poll on the same composition clock as the moving windows.
                // A background timer can starve during a burst of rendering.
                EventHandler observe=(s,e)=>{
                    if(a.Flying)samples++;
                    if(a.WakeVisible){
                        seen=true;
                        activeFrames++;
                        unsafeWake|=!a.WakeSafe;
                    }
                };
                CompositionTarget.Rendering+=observe;
                bool landed;
                try{landed=QuickLive.WaitFor(()=>a.Current==Act.Idle,6);}
                finally{CompositionTarget.Rendering-=observe;a.VerifyRendering(false);}
                Expect(!unsafeWake&&seen==(style==3)&&!a.WakeVisible,"flight WPF exhaust input transparency and cleanup "+style+
                    " / drawn "+activeFrames+" of "+samples+", safe "+a.WakeSafe+", hidden "+!a.WakeVisible+" "+a.WakeError);
                var saved=Data.Load();
                Expect(landed&&moves>4&&!p.IsActive&&Math.Abs(p.Left-saved.X)<1.25&&Math.Abs(p.Top-saved.Y)<1.25,
                    "flight WPF landed, saved and settled "+style+" / window moves "+moves);
            }
            // Reuse the window in the other z-order band, then catch the
            // suit during a burn instead of waiting for a normal landing.
            p.Topmost=true;p.Left=area.Left+66;p.Top=area.Top+Math.Min(330,(area.Height-p.Height)*.73);
            FlightDrag(h,new Vector(1380,0),0);
            a.Tick(.19);a.PreviewFrame();
            Expect(!a.WakeVisible,"flight WPF no external wake while assembling armor");
            a.Tick(.40);a.PreviewFrame();
            Expect(a.WakeVisible&&a.WakeSafe&&!p.IsActive,"flight WPF wake reused safely on a second launch "+
                a.Air.Hit+" / turn "+new AirView(a.Air).Turn+" / visible "+a.WakeVisible+" / safe "+a.WakeSafe+" "+a.WakeError);
            h.Press(new Point(p.Left+80,p.Top+55),new Point(80,55));
            h.EndPress(true);
            Expect(!a.Flying&&!a.WakeVisible&&a.WakeSafe&&h.Quick==null,"flight WPF catch clears wake without opening chat");
        }finally{
            a.VerifyRendering(false);
            p.Close();h.Pet=old;h.Sprite=sprite;
        }
    }
}
}
