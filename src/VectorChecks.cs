using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;

namespace Starbell {
public static partial class Tests {
    static void CheckThrusters(Host h,string path){
        var work=new Rect(-1240,-130,2560,1410);
        var start=new Point(-1030,361);
        var fast=new FlightPath(start,new Vector(2040,-171),work,192,240,3);
        var slow=new FlightPath(start,new Vector(609,-171),work,192,240,3);
        var up=new FlightPath(start,new Vector(0,-1570),work,192,240,3);
        var bounce=new FlightPath(new Point(714,695),new Vector(2050,-188),work,192,240,3);
        var wall=FindContact(bounce,HitKind.Right);
        var rapid=fast.At(.821);var easy=slow.At(.821);
        var speed=new AirView(rapid);var drift=new AirView(easy);
        Expect(speed.Pitch>drift.Pitch+.15&&AirArmor.Burn(rapid)>AirArmor.Burn(easy)+.12,
            "flight speed changes profile pitch and fuel flow");
        double vertical=0,asymmetry=0;
        for(double t=0;t<up.Duration;t+=.006){
            var f=up.At(t);var view=new AirView(f);
            vertical=Math.Max(vertical,view.Turn+Math.Abs(view.Pitch));
            double burn=AirArmor.Burn(f);
            var l=new VectorJet(f,view,0,burn);var right=new VectorJet(f,view,1,burn);
            asymmetry=Math.Max(asymmetry,Math.Abs(l.Angle+right.Angle)+Math.Abs(l.Power-right.Power));
        }
        Expect(vertical<.0001&&asymmetry<.0001&&JetWake.Bounds(up,up.At(.8),192,240).IsEmpty,
            "flight straight vertical launch stays upright with symmetric thrust");
        var descent=fast.At(fast.Duration-.192);var settle=fast.At(fast.Duration);
        var descentView=new AirView(descent);
        var port=new VectorJet(descent,descentView,0,AirArmor.Burn(descent));
        var starboard=new VectorJet(descent,descentView,1,AirArmor.Burn(descent));
        Expect(port.Angle>.13&&starboard.Angle<-.13&&port.Power>.52&&
            AirArmor.Burn(settle)<.13&&Math.Abs(descentView.Pitch)<.025,
            "flight brakes with downward, outward thrust then idles at rest");
        var before=bounce.At(wall-.25);var contact=bounce.At(wall);var after=bounce.At(wall+.314);
        Expect(before.Side!=after.Side&&new AirView(contact).Turn==0&&new AirView(before).Turn>.5&&
            new AirView(after).Turn>.47&&AirArmor.Burn(contact)<AirArmor.Burn(after)*.62,
            "flight banks through front view and restores power facing away from wall");
        double jump=0;
        foreach(var route in new[]{fast,slow,up,bounce}){
            double last=0;
            for(double t=0;t<route.Duration;t+=.002){
                var frame=route.At(t);var view=new AirView(frame);
                jump=Math.Max(jump,Math.Abs(frame.Side*view.Turn-last));
                last=frame.Side*view.Turn;
            }
        }
        Expect(jump<.05,"flight steering continuity at 2ms intervals, maximum yaw change "+jump.ToString("F4"));
        var brake=AirArmor.Brace(settle);
        Expect(brake>.5&&brake==AirArmor.Brace(settle.Stop(0,false))&&
            AirArmor.Brace(settle.Stop(.4,false))==0&&AirArmor.Brace(rapid.Stop(.1,true))==0,
            "flight planted stance held on touchdown and suppressed on catch");
        Expect(SuitPhase.At(rapid).Helm==1&&SuitPhase.At(rapid.Stop(.147,true)).Helm==0&&
            SuitPhase.At(settle.Stop(.126,false)).Helm==1,"flight helmet opens for a catch but stays locked through landing");
        var plate=new UniformGrid{Columns=8,Rows=3,Background=Theme.B("#15263D")};
        var r0=new Raster(288);
        Action<FlightPath,int,double[]> row=(track,skin,stamps)=>{
            foreach(double stamp in stamps){
                h.Player.AirPicture(r0,skin,track.At(stamp));r0.Publish();
                plate.Children.Add(Theme.Picture(r0.Bitmap.Clone(),265,212));
            }
        };
        row(fast,0,new[]{.29,.372,.413,.434,.451,.47,.55,.82});
        row(bounce,1,new[]{-.24,-.147,-.10,-.042,.056,.176,.213,.325}.Select(dt=>wall+dt).ToArray());
        row(fast,2,new[]{1.041,1.10,1.147,1.21,1.32,fast.Duration-.34,fast.Duration-.19,fast.Duration});
        Render(plate,Path.Combine(path,"steering.png"),1696,795);
        var cuts=new List<string>();
        var r=new Raster(200);
        int count=0;
        foreach(var route in new[]{fast,slow,up,bounce}){
            for(int i=0;i<=100;i++){
                double age=.226+(route.Duration-.226)*i/100;
                var f=route.At(age);
                h.Player.AirPicture(r,i%3,f);
                string cut=Clipping(r);
                if(cut!="")cuts.Add((count/101)+"@"+i+cut);
                count++;
            }
        }
        Expect(cuts.Count==0,"flight "+count+" powered turns, vertical thrust and braking frames in bounds "+
            String.Join(" ",cuts.Take(20)));
    }
}
}
