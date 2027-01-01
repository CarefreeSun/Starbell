using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    const string Rim="#394261", Light="#FFFEF4", Gold="#FFDA73|#FFA454";
    static void ClockFace(DrawingContext c,double t,string fill){
        c.DrawEllipse(Ink(fill),Edge(Rim,8),new Point(),65,65);
        c.DrawEllipse(Ink(Light),null,new Point(),50,50);
        Place(c,0,0,.22*Math.Sin(t*5));
        Path(c,"M 0,-32 V 0 L 27,14",null,Rim,10);
        c.Pop();
        c.DrawEllipse(Ink(Rim),null,new Point(),7,7);
    }
    static void TickMark(DrawingContext c,double t){
        double u=Gestures.Ease(t,.07,.26),v=Gestures.Ease(t,.26,.52);
        var a=new Point(-43,-1);var b=new Point(-12,30);var d=new Point(48,-34);
        foreach(string color in new[]{Rim,"#52E4BC"}){
            var pen=Edge(color,color==Rim?31:17);
            c.DrawLine(pen,a,a+(b-a)*u);
            if(v>0)c.DrawLine(pen,b,b+(d-b)*v);
        }
    }
    static void LittleBell(DrawingContext c,double t,bool finish){
        double k=1-Gestures.Ease(t,1.5,2.45);
        double swing=.36*Math.Sin(12.5*t)*k;
        Place(c,0,0,swing);
        c.DrawEllipse(Ink("#FFCE68"),Edge(Rim,7),new Point(0,-63),13,15);
        c.DrawEllipse(Ink("#F18355"),Edge(Rim,8),new Point(44*swing,47),18,18);
        Path(c,"M-65,39 Q-71,30 -51,12 C-42,1 -57,-54 0,-58 C57,-54 42,1 51,12 Q71,30 65,39 Q0,53 -65,39Z",finish?"#FFF2AD|#FF9D9A":Gold,Rim,8);
        Path(c,"M-25,-15 Q-23,-32 -9,-34",null,Light,10);
        Path(c,"M-47,20 Q0,26 47,20",null,"#C46940",7);
        c.Pop();
        if(k<=0)return;
        c.PushOpacity(k);
        for(int sign=-1;sign<=1;sign+=2){
            Place(c,sign*(79+6*Math.Cos(t*12)),-26,0,sign,1);
            Path(c,"M0,-19 Q17,-2 8,19",null,Rim,8);c.Pop();
        }
        c.Pop();
    }
    static void OpenBook(DrawingContext c,double t,string tone){
        Place(c,0,0,-.08+.044*Math.Sin(t*2));
        Path(c,"M-77,-44 Q-24,-47 0,-27 Q24,-47 77,-44 L76,58 Q30,47 0,65 Q-30,47 -76,58Z",tone,Rim,8);
        for(int side=-1;side<=1;side+=2){
            Place(c,0,0,0,side,1);
            Path(c,"M0,-39 Q28,-60 65,-54 L65,38 Q32,32 0,53Z",Light,Rim,6);
            Path(c,"M16,-18 L48,-24 M16,2 L48,-4 M16,21 L39,16",null,"#8095AC",6);
            c.Pop();
        }
        double flip=Gestures.Ease(t%2.92,2.33,2.90);
        if(flip>0&&flip<1){
            Place(c,0,0,0,Math.Cos(Math.PI*flip),1+.18*Math.Sin(Math.PI*flip));
            Path(c,"M0,-38 Q27,-66 61,-56 L61,37 Q28,28 0,53Z","#D2E9F6|#FFFEF8",Rim,4);
            c.Pop();
        }
        c.Pop();
    }
    void DrawSignal(DrawingContext c){
        Cue a=pose.Signal;double t=pose.SignalAge;
        double alpha=pose.SignalWeight;
        if(a==Cue.Focus)alpha*=.66*(1-Gestures.Ease(t,1.4,3.2));
        if(alpha<.01)return;
        string tone=rig.Skin==1?"#FFDBCF|#FF95A9":rig.Skin==2?"#C3E8FF|#849DFF":"#B1F8E6|#49D5BB";
        string accent=rig.Skin==1?"#FFAD90":rig.Skin==2?"#8AB0FE":"#48E4B9";
        double scale=.86+.14*Gestures.Ease(t,.02,.21)+.12*Math.Sin(12*t)*Math.Exp(-3*t);
        double swing=6*Math.Sin(3*t);
        double x=962+pose.Lean*.3,y=175+swing+8*Math.Cos(t*4);
        c.PushOpacity(alpha);
        Place(c,x,y,0,scale);
        switch(a){
        case Cue.Listen:
        case Cue.Thinking:
            // The dots move with a staggered cadence instead of spinning.
            Path(c,"M-85,0 C-85,-64 85,-64 85,0 Q85,54 7,52 L-29,75 -23,50 Q-85,43 -85,0Z","#FFFFFC",Rim,7);
            for(int i=-1;i<2;i++){
                double up=.5+.5*Math.Cos(t*6-i*1.24);
                c.DrawEllipse(Ink(i==0?accent:Rim),null,new Point(i*39,8-14*up),10+4*up,10+4*up);
            }
            break;
        case Cue.Reading:OpenBook(c,t,tone);break;
        case Cue.Encourage:
            // The flame springs up as the head rises from the nod.
            double lift=Gestures.Hold(t,.4,.7,.92,1.4);
            Place(c,0,9-18*lift,.06*Math.Sin(11*t),1,1+.15*lift+.04*Math.Sin(16*t));
            Path(c,"M-46,-22 Q-38,-18 -34,-8 C-9,-35 -6,-51 -14,-74 Q33,-49 34,-13 L49,-30 C81,33 39,66 0,66 Q-77,60 -46,-22Z","#FF8367|#FFBE52",Rim,8);
            Path(c,"M-26,36 Q-29,22 -9,6 L-11,22 Q8,10 6,-14 C41,23 29,54 2,54 Q-20,54 -26,36Z","#FFFED5|#FFED78");
            c.Pop();
            Spark(c,65,-48-15*lift,.44+.21*lift,t*.8);
            break;
        case Cue.Curious:
            Place(c,10*Math.Sin(5*t),-6*Math.Cos(5*t),.18*Math.Sin(5*t));
            Path(c,"M14,14 L60,60",null,Rim,33);
            Path(c,"M14,14 L60,60",null,accent,17);
            c.DrawEllipse(Ink(tone),Edge(Rim,9),new Point(-16,-16),56,56);
            Path(c,"M-49,-23 Q-46,-44 -24,-49",null,Light,10);
            Spark(c,1,-6,.53,-t*.6,Light);
            c.Pop();
            break;
        case Cue.Shy:
            Place(c,-16,12-19*t,-.23+.09*Math.Sin(6*t),1.15);
            Path(c,Heart,"#FFD9E0|#FF7395",Rim,7);
            Path(c,"M-34,-17 Q-31,-29 -19,-28",null,Light,7);
            c.Pop();
            double peek=Gestures.Ease(t,.29,.61);
            if(peek>0){
                Place(c,52,-14-37*peek,.32,.73*peek);
                Path(c,Heart,"#FFCDD7|#F787AC",Rim,9);c.Pop();
            }
            break;
        case Cue.Hello:
        case Cue.Happy:
        case Cue.Comfort:
            bool tender=a==Cue.Comfort;
            double heartScale=1.21+.14*Math.Sin(t*(tender?4:8));
            Place(c,0,-13*t,.15*Math.Sin(5*t),heartScale);
            if(a==Cue.Hello){
                Path(c,Star,Gold,Rim,7);Path(c,"M-15,0 L0,-6 17,0 0,6Z",Light);
            }else{
                Path(c,Heart,tender?tone:"#FFCECC|#FF6F95",Rim,6);
                Path(c,"M-34,-17 Q-31,-29 -19,-28",null,Light,7);
            }
            c.Pop();
            Spark(c,-76,18-30*t,.53,.15+t*.7);
            Spark(c,56,-48-12*t,.34,-.4);
            break;
        case Cue.Rest:
            Place(c,0,0,-.21);
            Path(c,"M4,-64 C-84,-54 -70,81 24,59 Q60,48 64,11 Q-28,41 4,-64Z",Gold,Rim,8);
            Spark(c,45,-28,.68,t*.56);c.Pop();
            break;
        case Cue.Ready:
        case Cue.Done:
        case Cue.FocusDone:
            c.DrawEllipse(Ink(Light),Edge(Rim,7),new Point(),67,67);
            TickMark(c,t);
            for(int i=0;i<(a==Cue.FocusDone?5:2);i++){
                double angle=.88+i*1.33+t*.32;
                Spark(c,Math.Cos(angle)*99,Math.Sin(angle)*97,.5,angle);
            }
            break;
        case Cue.Filed:
        case Cue.Planned:
            Place(c,0,0,-.14+.06*Math.Sin(6*t));
            c.DrawRoundedRectangle(Ink(Light),Edge(Rim,8),new Rect(-62,-56,124,120),16,16);
            Path(c,"M-60,-22 L-60,-40 Q-60,-55 -45,-55 L45,-55 Q60,-55 60,-40 V-22Z",tone,Rim,6);
            if(a==Cue.Planned)Path(c,"M-31,-71 V-42 M31,-71 V-42",null,Rim,12);
            else Path(c,"M24,-53 H46 V12 L35,2 24,12Z","#FFB45C",Rim,5);
            Place(c,a==Cue.Planned?0:-10,19,0,.67);TickMark(c,t);c.Pop();c.Pop();
            break;
        case Cue.Error:
        case Cue.Question:
            Place(c,0,0,.16*Math.Sin(t*7));
            string mark=a==Cue.Error?"M0,-64 L0,8":"M-39,-25 C-40,-89 49,-76 40,-31 C36,-7 0,-10 0,12";
            Path(c,mark,null,Rim,39);
            Path(c,mark,null,a==Cue.Error?"#FF9A8C":"#FFDB74",24);
            c.DrawEllipse(Ink(a==Cue.Error?"#FF9A8C":"#FFDB74"),Edge(Rim,8),new Point(0,57),16,16);
            c.Pop();
            break;
        case Cue.Cancel:
        case Cue.FocusStop:
            c.DrawEllipse(Ink("#EFF5FC"),Edge(Rim,8),new Point(),59,59);
            Path(c,a==Cue.Cancel?"M-22,-22 L22,22 M22,-22 L-22,22":"M-17,-22 V22 M17,-22 V22",null,"#586C84",15);
            break;
        case Cue.Snoozed:
            ClockFace(c,t,tone);Place(c,58,-47,0,.79);
            Path(c,"M-22,-22 H22 L-22,22 H22",null,Rim,23);
            Path(c,"M-22,-22 H22 L-22,22 H22",null,Light,11);c.Pop();
            break;
        case Cue.Alarm:
        case Cue.FocusBell:LittleBell(c,t,a==Cue.FocusBell);break;
        case Cue.FocusStart:
        case Cue.Focus:ClockFace(c,t,tone);break;
        }
        c.Pop();c.Pop();
    }
}
}
