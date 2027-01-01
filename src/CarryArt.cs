using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    static readonly string[] carryColor={"#7DF8DD","#FF9DB1","#98C6FF"};
    static readonly string[] carryLight={"#FFFFC3|#58E8CE","#FFF5BF|#FF85AC","#EEFCFF|#74ABFF"};
    const string SurpriseMark="M -32,-54 C -36,-84 32,-85 30,-53 L 17,15 Q 0,29 -18,16 Z";
    const string Dew="M -6,-59 C -2,-66 3,-66 7,-59 C 21,-27 43,-13 41,11 A 41,41 0 0 1 -41,11 C -43,-13 -21,-27 -6,-59 Z";

    void CarryAccents(DrawingContext c,double t){
        int skin=rig.Skin;
        double lift=Smooth(pose.Carry),rush=Smooth((pose.Rush-.12)/.68);
        double start=Smooth(pose.Surprise)*(1-Smooth((t-.45)/.33));
        int side=pose.Grip.Side;
        var region=pose.Grip.Zone;
        double x=512+Math.Max(-50,Math.Min(50,pose.Lean))+6*pulse;
        double y=Math.Max(-65,Math.Min(65,bob+pose.Knees+nod));
        // Keep the punctuation on the opposite side from the hair ornament.
        if(region==GripZone.Cheek||region==GripZone.Waist||region==GripZone.Sleeve||region==GripZone.Fringe)
            start=0;
        if(start>.012){
            double scale=(.65+.47*start)*(1+.10*Math.Sin(17*t));
            c.PushOpacity(start);
            Place(c,x-382,193+y*.55-61*start,-.31+.09*Math.Sin(11*t),scale);
            Path(c,SurpriseMark,carryLight[skin],"#FFFDF9",18);
            Path(c,SurpriseMark,null,"#453451",9);
            c.DrawEllipse(Ink(carryColor[skin]),Edge("#FFFDF9",18),new Point(0,62),19,19);
            c.DrawEllipse(null,Edge("#453451",9),new Point(0,62),19,19);
            c.Pop();
            Spark(c,x-474,190+y*.5-34*start,.55*start,.25,carryColor[skin]);
            c.Pop();
        }
        if(lift<.008)return;

        // Send the response away from the cursor so the hand cannot cover it.
        double beat=t%3.2;
        double pop=lift*Gestures.Hold(beat,.04,.26,.77,1.47);
        if(pop>.01){
            c.PushOpacity(pop);
            if(region==GripZone.Cheek){
                Place(c,x-side*(382+22*beat),301+y-116*beat,-side*(.22+.14*Math.Sin(6*t)),.81+.31*pop);
                Path(c,Heart,"#FFB8BF|#F55D8C","#FFFDF6",16);
                Path(c,Heart,null,"#9C4466",7);
                c.DrawEllipse(Brushes.White,null,new Point(-24,-24),7,5);c.Pop();
            }else if(region==GripZone.Sleeve){
                // A quizzical head tilt and a curled question mark.
                Place(c,x-side*380,239+y-38*pop,side*.20,pop);
                const string curve="M-42,-40 C-38,-103 55,-87 46,-39 C42,-9 4,-15 5,14 M5,55 L5,57";
                Path(c,curve,null,"#FFFDF8",46);Path(c,curve,null,"#51405F",34);Path(c,curve,null,carryColor[skin],19);
                c.Pop();
            }else if(region==GripZone.Waist){
                for(int i=-1;i<=1;i+=2){
                    Place(c,x+i*381,318+y-19*Math.Sin(9*t),i*-.09,i*pop,pop);
                    const string rays="M2,-20 L46,-78 M24,15 L96,0";
                    Path(c,rays,null,"#FFFDF8",36);Path(c,rays,null,"#A76443",25);Path(c,rays,null,"#FFDE75",14);
                    c.Pop();
                }
            }else if(region==GripZone.Fringe){
                Spark(c,x-side*368,284+y-45*beat,1.19*pop,.3*t,carryColor[skin]);
                Spark(c,x-side*454,362+y-51*beat,.69*pop,-.3*t);
            }
            c.Pop();
        }
        // The bead stays at the temple during reversals. Only the slipstream changes sides.
        double fast=lift*rush*(1-.78*start);
        double bead=region==GripZone.Foot?Math.Max(fast,lift*Gestures.Hold(beat,.35,.6,1.60,2.08)):fast*.84;
        if(bead>.012){
            double p=.5-.5*Math.Cos(t*8);
            c.PushOpacity(bead);
            Place(c,x-302-47*pose.Swing,335+y+46*p,.34+.48*pose.Swing,.8+.17*p);
            Path(c,Dew,"#F6FFFF|#82D7FC|#60ACF3","#405A80",9);
            c.DrawEllipse(Brushes.White,null,new Point(-16,13),9,15);
            c.Pop();
            c.Pop();
            double trail=fast*Smooth(Math.Abs(pose.Swing)*2.3);
            if(trail>.015){
                double tailSide=pose.Swing>0?-1:1;
                c.PushOpacity(trail);
                for(int i=0;i<2;i++){
                    double phase=(t*1.8+i*.47)%1;
                    double u=385+90*phase;
                    Place(c,x+tailSide*u,494+y+95*i+12*Math.Sin(6*t),tailSide*.13,tailSide,1);
                    c.PushOpacity(Math.Sin(phase*Math.PI));
                    Path(c,"M-48,0 Q-46,-12 -28,-10 L81,0 -28,10 Q-46,12 -48,0Z",carryColor[skin],"#52607F",6);
                    c.Pop();c.Pop();
                }
                c.Pop();
            }
        }
        // An occasional, low-key glint only while the pet is held still.
        double age=t-1.25;
        if(age<0||rush>.8)return;
        double q=(age%3.3)/1.26;
        if(q>=1)return;
        double glow=lift*(1-Smooth(rush/.8))*Math.Sin(q*Math.PI);
        double sideX=((int)(age/3.3)%2==0?1:-1)*(410+23*Math.Sin(4*q));
        c.PushOpacity(.76*glow);
        Spark(c,x+sideX,490+y-205*q,.8*glow,q*.8,carryColor[skin]);
        c.Pop();
    }
}
}