using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Starbell {
internal partial class Animator {
    // Use the actual ending velocity and ground response, keeping the live
    // suspension state of the desktop controller untouched.
    internal Motion LandingPicture(Raster r,int skin,FlightFrame arrival,double t){
        var joint=new Suspension();
        joint.Impact(arrival);
        var m=Sample(Act.Land,arrival.Age+t,t,8,arrival.Side);
        joint.Landing(ref m,t);
        ImpactArt.Landing(ref m,arrival,t);
        if(t<.068){
            var incoming=Sample(Act.Flight,arrival.Age,arrival.Age,8,arrival.Side);
            AirPose(ref incoming,arrival);
            m.ContinueFrom(incoming,t/.068);
        }
        PaintPose(r,Get(skin,Pose.Stand),Act.Land,arrival.Age+t,t,arrival.Side,m,arrival);
        return m;
    }
}
public static partial class Tests {
    static double FindContact(FlightPath path,HitKind hit){
        // Sample at a rate unrelated to the integrator. Recover the precise
        // collision time even when no rendered frame fell on that instant.
        for(double time=0;time<path.Duration;time+=1.0/53){
            var f=path.At(time);
            if(f.Hit==hit&&f.Reacting)return time-f.HitAge;
        }
        throw new InvalidOperationException("Missing flight contact "+hit+" / "+path.Style);
    }
    // Sweep real contacts at sub-frame intervals. A second collision and
    // touchdown can both interrupt the first rebound before it settles.
    static bool SmoothContact(FlightPath route,double age){
        var first=route.At(age+.00001);
        double length=Math.Min(.32,Math.Min(first.Remaining,first.UntilHit));
        var seed=new Motion{Lean=7,Mouth=.3,LeftEye=.14,RightEye=.22,Knees=6};
        var previous=seed;
        double peak=0;
        for(int i=0;i<=320;i++){
            var current=route.At(age+.00001+length*i/320);
            double amount=ImpactArt.Response(current);
            peak=Math.Max(peak,amount);
            var m=seed;
            ImpactArt.Edge(ref m,current);
            if(Math.Abs(previous.LeftEye-m.LeftEye)>.085||Math.Abs(previous.RightEye-m.RightEye)>.085||
                Math.Abs(previous.Mouth-m.Mouth)>.085||Math.Abs(previous.Lean-m.Lean)>4||
                Math.Abs(previous.Knees-m.Knees)>5)return false;
            previous=m;
        }
        return peak>.18&&ImpactArt.Response(first)<.001&&Math.Abs(previous.Lean-seed.Lean)<.001&&
            Math.Abs(previous.LeftEye-seed.LeftEye)<.001&&Math.Abs(previous.Knees-seed.Knees)<.001;
    }
    static void CheckImpactStrength(Host h,string path){
        // Vary release velocity and height. No forced severity or landing
        // values, including a small rebound that ends close to the floor.
        var area=new Rect(0,0,2600,1190);
        const double width=180,height=225;
        double right=area.Right-width,floor=area.Bottom-height;
        var contacts=new[]{HitKind.Right,HitKind.Ceiling,HitKind.Floor};
        var labels=new[]{"撞墙","碰顶","弹起","惊慌落地","滑翔落地","装甲着陆"};
        var times=new[]{.125,.076,.060,.148,.148,.148};
        var sheet=new UniformGrid{Columns=6,Rows=3,Background=Theme.B("#E9F3F5")};
        var r=new Raster(224);
        var cuts=new List<string>();
        var force=new double[3,6];
        var bend=new double[3,6];
        var mouth=new double[3,6];
        for(int row=0;row<3;row++){
            var routes=new[]{
                new FlightPath(new Point(right-25,475),new Vector(new[]{370,910,1920}[row],-400),area,width,height,1),
                new FlightPath(new Point(1200,97),new Vector(450,new[]{-341,-985,-2060}[row]),area,width,height,1),
                new FlightPath(new Point(1200,floor-35),new Vector(445,new[]{485,1050,1990}[row]),area,width,height,1),
                new FlightPath(new Point(1200,floor-new[]{26,75,615}[row]),
                    new[]{new Vector(445,446),new Vector(740,-165),new Vector(1240,-575)}[row],area,width,height,1),
                new FlightPath(new Point(1200,floor-new[]{5,198,785}[row]),new Vector(630,-180),area,width,height,2),
                new FlightPath(new Point(1200,190),
                    new[]{new Vector(550,0),new Vector(1300,-160),new Vector(1520,1500)}[row],area,width,height,3)
            };
            for(int col=0;col<routes.Length;col++){
                var route=routes[col];
                bool edge=col<3;
                double age=edge?FindContact(route,contacts[col]):route.Duration;
                var frame=route.At(age+(edge?times[col]:0));
                force[row,col]=edge?frame.Severity:frame.LandingForce;
                var m=new Motion();
                if(edge){
                    Expect(SmoothContact(route,age),"flight smooth response "+frame.Hit+" / "+row);
                    ImpactArt.Edge(ref m,frame);
                }
                for(int skin=0;skin<3;skin++){
                    if(edge)h.Player.AirPicture(r,skin,frame);
                    else m=h.Player.LandingPicture(r,skin,frame,times[col]);
                    string cut=Clipping(r);
                    if(cut!="")cuts.Add(skin+"/"+col+"@"+row+cut);
                    if(skin!=col%3)continue;
                    r.Publish();
                    string label=labels[col]+"  "+Math.Round(force[row,col]*100)+"%";
                    var title=Theme.T(label,14,Theme.Ink,true);
                    title.HorizontalAlignment=HorizontalAlignment.Center;
                    sheet.Children.Add(Theme.Stack(Theme.Picture(r.Bitmap.Clone(),240,192),title));
                }
                bend[row,col]=col==0?Math.Abs(m.Lean):m.Knees;
                mouth[row,col]=m.Mouth;
                if(!edge&&row==0)Expect(m.LeftEye<.32&&m.RightEye<.32&&m.Mouth>0&&m.Knees<20,
                    "flight gentle arrival stays open-eyed "+frame.Style);
            }
        }
        Render(sheet,Path.Combine(path,"impact-strength.png"),1152,816);
        Expect(cuts.Count==0,"flight 54 impact intensity frames without clipped edges "+String.Join(" ",cuts));
        for(int col=0;col<labels.Length;col++){
            Expect(force[0,col]+.12<force[1,col]&&force[1,col]+.12<force[2,col]&&
                bend[0,col]+2<bend[1,col]&&bend[1,col]+2<bend[2,col]&&mouth[2,col]<mouth[0,col]-.14,
                "flight light/medium/heavy force, posture and expression "+labels[col]);
        }
        var corner=new FlightPath(new Point(right-14,floor-55),new Vector(650,850),area,width,height,1);
        double wall=FindContact(corner,HitKind.Right),ground=FindContact(corner,HitKind.Floor);
        Expect(ground>wall&&ground-wall<.10&&SmoothContact(corner,wall)&&SmoothContact(corner,ground),
            "flight short wall rebound fades before floor reaction");
    }
    static void CheckImpacts(Host h,string path){
        if(!h.Check)throw new InvalidOperationException();
        var work=new Rect(-1360,-64,1360,900);
        const double width=180,height=225;
        double left=work.Left,right=work.Right-width,top=work.Top,bottom=work.Bottom-height;
        double mid=(left+right)*.5;
        var hits=new[]{HitKind.Left,HitKind.Right,HitKind.Ceiling,HitKind.Floor};
        var paths=new[]{
            new FlightPath(new Point(left+106,top+321),new Vector(-1350,-125),work,width,height,1),
            new FlightPath(new Point(right-106,top+321),new Vector(1350,-125),work,width,height,1),
            new FlightPath(new Point(mid,top+94),new Vector(315,-1430),work,width,height,1),
            new FlightPath(new Point(mid,bottom-90),new Vector(334,1492),work,width,height,1)
        };
        var at=new double[4];
        for(int col=0;col<hits.Length;col++){
            var route=paths[col];
            double age=at[col]=FindContact(route,hits[col]);
            var before=route.At(age-.021);var hit=route.At(age+.00001);
            var react=route.At(age+.138);var after=route.At(age+.345);
            bool horizontal=col<2;
            double normal=col==0||col==2?-1:1;
            double boundary=col==0?left:col==1?right:col==2?top:bottom;
            double impact=normal*(horizontal?before.VX:before.VY);
            double bounce=normal*(horizontal?hit.VX:hit.VY);
            Expect(!before.Reacting&&before.UntilHit>0&&before.UntilHit<.04&&
                hit.Hit==hits[col]&&hit.Reacting&&hit.Severity>0&&hit.Severity<=1&&
                impact>0&&bounce<0&&-bounce<impact&&
                Math.Abs((horizontal?hit.Position.X:hit.Position.Y)-boundary)<.05,
                "flight detects "+hits[col]+" at the surface and damps the reflected velocity");
            var face=new Motion();ImpactArt.Edge(ref face,react);
            bool response=horizontal?(normal*face.Gaze>0&&normal*(face.RightEye-face.LeftEye)>.03):
                col==2?face.GazeY<0&&face.LeftEye>.85:face.GazeY>0&&face.Mouth<-.65;
            Expect(react.Reacting&&Math.Abs(react.HitAge-.138)<.001&&response&&!after.Reacting,
                "flight distinct temporary reaction "+hits[col]);
        }
        foreach(int style in new[]{2,3}){
            var route=new FlightPath(new Point(right-85,top+338),new Vector(1850,-210),work,width,height,style);
            double rightHit=FindContact(route,HitKind.Right);
            var redirected=route.At(rightHit+.06);
            Expect(redirected.VX<0&&redirected.Position.X<right&&redirected.Reacting&&redirected.Side<0,
                "flight changes facing on rebound "+route.Style);
        }
        var arrivals=new FlightFrame[3];
        for(int i=0;i<3;i++){
            var route=new FlightPath(new Point(mid,top+335),new Vector(810,-295),work,width,height,i+1);
            arrivals[i]=route.At(route.Duration);
            Expect(arrivals[i].Phase==1&&arrivals[i].Hit==HitKind.None,
                "flight unobstructed touchdown does not fake a wall contact "+route.Style);
        }

        var grid=new UniformGrid{Columns=7,Rows=3,Background=Theme.B("#E9F3F5")};
        var labels=new[]{"撞左侧","撞右侧","碰顶","底边弹起","惊慌落地","滑翔落地","装甲着陆"};
        var r=new Raster(224);
        var cuts=new List<string>();
        int samples=0;
        for(int skin=0;skin<3;skin++){
            for(int col=0;col<labels.Length;col++){
                bool edge=col<4;
                var times=edge?new[]{.005,.037,.075,.115,.138,.177,.217,.261,.308}:
                    new[]{.008,.065,.102,.14,.17,.206,.258,.306,.375,.432,.485,.543,.648};
                int key=new[]{4,4,3,4,4,5,7}[col];
                for(int i=0;i<times.Length;i++){
                    var t=times[i];
                    if(edge)h.Player.AirPicture(r,skin,paths[col].At(at[col]+t));
                    else{
                        var m=h.Player.LandingPicture(r,skin,arrivals[col-4],t);
                        if(i==key&&skin==0){
                            bool distinct=col==4?m.Mouth<0&&m.Knees>30:col==5?
                                m.Mouth>0&&m.LeftEye>1&&m.RightEye>1:
                                m.Mouth>0&&Math.Abs(m.LeftEye-m.RightEye)>.8;
                            Expect(distinct,"flight distinct landing expression "+arrivals[col-4].Style);
                        }
                    }
                    samples++;
                    string cut=Clipping(r);
                    if(cut!="")cuts.Add(skin+"/"+col+"@"+t+cut);
                    if(i!=key)continue;
                    r.Publish();
                    var title=Theme.T(labels[col],14,Theme.Ink,true);
                    title.HorizontalAlignment=HorizontalAlignment.Center;
                    grid.Children.Add(Theme.Stack(Theme.Picture(r.Bitmap.Clone(),240,192),title));
                }
            }
        }
        Render(grid,Path.Combine(path,"impacts.png"),1344,816);
        Expect(cuts.Count==0,"flight "+samples+" collision and touchdown frames without clipped edges "+String.Join(" ",cuts));
        CheckImpactStrength(h,path);
    }
}
}
