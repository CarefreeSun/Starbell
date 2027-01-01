using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace Starbell {
internal partial class Animator {
    internal Raster CheckRaster {get{return host.Check?renderer:null;}}
}
public static partial class Tests {
    static void CheckSuitSequence(Host h,string path){
        var work=new Rect(-1820,70,2170,1020);
        var route=new FlightPath(new Point(-1430,476),new Vector(1800,-320),work,180,225,3);
        var initial=SuitPhase.At(route.At(.091));
        var locked=SuitPhase.At(route.At(.24));
        var ignition=SuitPhase.At(route.At(.375));
        var thrust=route.At(.84);var brake=route.At(route.Duration-.15);
        var end=route.At(route.Duration);
        Expect(initial.Chest>initial.Boots&&initial.Arms==0&&initial.Fins==0&&initial.Burn==0&&
            locked.Arms==1&&locked.Helm<1&&locked.Burn==0,"flight ordered plate engagement before ignition");
        Expect(ignition.Fins==1&&ignition.Burn>.6&&thrust.VX>route.At(.40).VX*3&&
            thrust.VX>1100&&new AirView(thrust).Turn==1,"flight accelerates under power after ignition");
        Expect(Math.Abs(brake.VX)<1&&brake.VY>0&&brake.VY<route.At(route.Duration-.31).VY&&
            SuitPhase.At(brake).Burn>.55&&new AirView(brake).Turn<.01,"flight rotates jet bells for final descent");
        Expect(end.Position.Y==work.Bottom-225&&Math.Abs(end.VY)<1&&SuitPhase.At(end).Boots==1,
            "flight touchdown at work area floor before unlocking armor");
        var fold=SuitPhase.At(end.Stop(.229,false));var bare=SuitPhase.At(end.Stop(.61,false));
        Expect(fold.Burn==0&&fold.Fins<.1&&fold.Helm<fold.Arms&&fold.Boots==1&&fold.Chest==1&&
            bare.Chest+bare.Arms+bare.Helm+bare.Boots+bare.Fins==0,"flight post-landing reverse latch sequence");
        foreach(double time in new[]{.062,.18,.331,.736}){
            var f=route.At(time);var prior=SuitPhase.At(f);
            bool monotone=true;
            for(int i=0;i<38;i++){
                var now=SuitPhase.At(f.Stop(.01*i,true));
                monotone&=now.Chest<=prior.Chest&&now.Boots<=prior.Boots&&now.Arms<=prior.Arms&&
                    now.Helm<=prior.Helm&&now.Fins<=prior.Fins&&now.Burn<=prior.Burn;
                prior=now;
            }
            Expect(monotone&&prior.Chest+prior.Fins+prior.Boots+prior.Helm+prior.Arms+prior.Burn==0,
                "flight catching at "+time+"s never deploys additional plates");
        }
        var missing=new List<string>();
        var r=new Raster(216);
        var plate=new UniformGrid{Rows=3,Columns=9,Background=Theme.B("#192E47")};
        var frames=new[]{.093,.171,.257,.362,.757,route.Duration-.188,route.Duration+.105,route.Duration+.319,route.Duration+.538};
        for(int skin=0;skin<3;skin++){
            foreach(double t in frames){
                if(t<route.Duration)h.Player.AirPicture(r,skin,route.At(t));
                else h.Player.LandingPicture(r,skin,end,t-route.Duration);
                r.Publish();plate.Children.Add(Theme.Picture(r.Bitmap.Clone(),250,200));
            }
            for(int i=0;i<=128;i++){
                double t=i*.05;
                Animator.Paint(r,h.Player.Get(skin,Pose.Stand),Act.Armor,t,t,5,1);
                var cut=Clipping(r);if(cut!="")missing.Add("hover "+skin+"@"+i+cut);
            }
            for(int i=0;i<=40;i++){
                h.Player.LandingPicture(r,skin,end,.017*i);
                var cut=Clipping(r);if(cut!="")missing.Add("fold "+skin+"@"+i+cut);
            }
        }
        Render(plate,Path.Combine(path,"armor-sequence.png"),1800,750);
        Expect(missing.Count==0,"flight all 510 hover and stow frames in bounds "+String.Join(" ",missing.Take(14)));
    }
    static void CheckCatches(Host h,string path){
        var a=h.Player;var p=h.Pet;var d=h.D;
        int skin=d.Look,mode=d.ThrowMode;
        bool feedback=d.TouchFeedback;
        h.PreviewWork=new Rect(0,0,2360,970);
        var cuts=new List<string>();
        var panel=new UniformGrid{Columns=6,Rows=3,Background=Theme.B("#E0F2F4")};
        Action<int> launch=style=>{
            a.Begin(Act.Idle,true);d.ThrowMode=style;
            p.Left=281;p.Top=377;
            a.Tick(.25);a.PreviewFrame();
            FlightDrag(h,new Vector(1760,-293),0);
            a.Tick(style==3?.773:.241);a.PreviewFrame();
        };
        Func<double,double,Point> grab=(u,v)=>{
            var local=new Point(p.Width*u,p.Height*v);
            var pos=local+new Vector(p.Left,p.Top);
            h.Press(pos,local,2010);
            return pos;
        };
        for(int i=0;i<3;i++){
            d.Look=i;
            for(int style=1;style<=3;style++){
                launch(style);
                if(style==3)panel.Children.Add(Theme.Picture(a.PreviewFrame(),260,208));
                var origin=new Point(p.Left,p.Top);
                grab(i==0?.56:i==1?.49:.54,i==0?.293:i==1?.52:.813);
                h.EndPress(true,false,2026);
                double last=0;
                foreach(var time in new[]{.027,.058,.109,.17,.218,.272,.318,.401,.49,.606}){
                    a.Tick(time-last);last=time;
                    var shot=a.PreviewFrame();
                    string cut=Clipping(a.CheckRaster);
                    if(cut!="")cuts.Add(i+"/"+style+"@"+time+cut);
                    if(style==3&&new[]{.058,.109,.218,.401,.606}.Contains(time))
                        panel.Children.Add(Theme.Picture(shot,260,208));
                    if(time==.109)Expect(a.Catching&&a.PreviewMotion.Mouth<-.4&&!a.Flying&&
                        Math.Abs(a.PreviewMotion.Knees)<15,"flight surprised suspended catch "+i+"/"+style);
                    if(time==.401)Expect(a.PreviewMotion.Mouth>.34&&a.PreviewMotion.Blush>.1,
                        "flight relieved expression after catch "+i+"/"+style);
                }
                a.Tick(.085);
                Expect(!a.Catching&&a.Current==Act.Idle&&origin==new Point(p.Left,p.Top)&&
                    h.Quick==null&&d.X==origin.X&&d.Y==origin.Y,"flight stationary catch retained at pointer "+i+"/"+style);
            }
        }
        Render(panel,Path.Combine(path,"catch-poses.png"),1248,780);
        Expect(cuts.Count==0,"flight 90 catch frames without clipping "+String.Join(" ",cuts.Take(16)));
        launch(3);
        var cursor=grab(.47,.173);
        for(int i=1;i<=7;i++){
            h.TrackPress(cursor+new Vector(18*i,0),2010+16*i);
            a.Tick(.016);a.PreviewFrame();
        }
        var grabbed=a.PreviewMotion;
        Expect(a.Current==Act.Carry&&a.Catching&&grabbed.Mouth<-.39&&grabbed.PinWeight==1&&
            (grabbed.Grip.Pin-Raster.OnCanvas(.47,.173)).Length<.01,
            "flight catch into live drag keeps the pin and startle");
        h.EndPress(true,false,2122);
        Expect(a.Flying&&!a.Catching&&!a.WakeVisible&&h.Quick==null,"flight immediately rethrow from catch");
        a.InterruptWalk();
        Expect(!a.Catching&&a.Air.Style==FlightStyle.Auto,"flight non-pointer stop has no catch response");
        d.TouchFeedback=false;
        launch(2);grab(.5,.21);h.EndPress(true,false,2032);a.Tick(.116);a.PreviewFrame();
        Expect(!a.Flying&&a.PreviewMotion.Mouth==0&&h.Quick==null,"flight optional catch expression disabled");
        d.TouchFeedback=feedback;d.Look=skin;d.ThrowMode=mode;h.PreviewWork=null;a.Begin(Act.Idle,true);
    }
}
}
