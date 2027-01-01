using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
// The frantic beat runs in seconds. Takeoff, anticipation of contact and the
// release of the pose follow the trajectory even on a very short throw.
internal static class AirPanic {
    static double Beat(FlightFrame a){
        return a.Age*(17.4+2.75*a.Power)+.59*Math.Sin(a.Phase*5.1);
    }
    static double Effort(FlightFrame a){
        return Gestures.Hold(a.Phase,0,.105,.78,.98)*(.86+.14*a.Power);
    }
    internal static void Hand(Raster r,FlightFrame air){
        double beat=Beat(air),k=Effort(air);
        // Fingers trail changes of direction at the elbow. Keep the palm
        // inside the source layer, even at the widest part of the sweep.
        r.HandAngle(k*(-.112+.354*Math.Sin(beat)),k*.18*Math.Sin(beat-.83));
    }
    internal static void Pose(ref Motion f,FlightFrame air){
        double p=air.Phase,b=Beat(air),k=Effort(air);
        double vx=Math.Tanh(air.VX/590.0),vy=Math.Tanh(air.VY/740.0);
        double brace=Gestures.Hold(p,.75,.91,.96,1);
        double start=Gestures.Hold(p,0,.09,.22,.41);
        double flutter=Math.Sin(b-.62),pedal=Math.Sin(.91*b+.84);

        // Use the existing rotation and silhouette limits with a pivot near
        // the centre of mass. No material point is locked to the mouse.
        Point pivot=new Point(512,727);
        f.Grip=new Grip{Zone=GripZone.Waist,Pin=pivot,Material=pivot};
        f.PinWeight=.001;
        f.Angle=k*vx*(.149-.062*vy+.068*Math.Sin(11*air.Age+.38));
        f.Lean=k*(15*vx+13*flutter);
        f.Turn=k*(.058*Math.Sin(b-.92)-.044*vx);
        f.Nod=k*(5-10*start+6*Math.Cos(b-.85))+13*brace;
        f.Wind=k*(-44*vx-12*Math.Sin(b*.6-1.42));
        f.LeftShoulder=k*(9+17*Math.Sin(b+.78));
        f.RightElbow=k*(15-22*Math.Sin(b+.55));
        f.RightWrist=k*(6-29*Math.Sin(b-.28));

        // Hip flexion leads the ankle. Feet alternate, then tuck together
        // and extend for the incoming landing.
        f.Carry=k;
        f.Swing=vx;
        f.Kick=pedal;
        f.Rush=.97;
        f.Tuck=14+13*start+21*brace;
        f.Knees=k*(7+10*Math.Sin(1.72*b-1.45));
        f.Lift=-k*40*Math.Sin(.86*b+.91);
        f.Bend=10*k;

        // Look after the flight, gasp, blink once, and brace before impact.
        f.Gaze=16*vx*k;
        f.GazeY=k*(11*vy-7*start);
        f.Blink=Math.Max(f.Blink,Math.Max(brace,Gestures.Hold(p,.37,.446,.467,.557)));
        f.Mouth=-k*(.83+.135*Math.Cos(b*1.34)+.10*start);
        f.Blush=k*(.48+.17*start)+.25*brace;
    }
}

internal sealed partial class Raster {
    void PanicArt(DrawingContext c,FlightFrame air){
        double p=air.Phase,t=air.Age;
        double k=Gestures.Hold(p,0,.09,.83,.98);
        if(k<=.004)return;
        double pop=Gestures.Hold(p,.013,.12,.29,.58);
        // These marks are in the same local coordinates as the painted
        // face, so the droplet stays at the temple as the body rolls.
        Place(c,512+pose.Lean+6*pulse,395+bob+pose.Knees+nod,tilt);
        if(pop>.01){
            c.PushOpacity(pop);
            Place(c,-360,-142-39*pop,-.34+.105*Math.Sin(t*18),.59+.51*pop);
            Path(c,SurpriseMark,"#FFFBB7|#FF904F","#FFFEF6",21);
            Path(c,SurpriseMark,null,"#603844",8);
            c.DrawEllipse(Ink("#FF994D"),Edge("#FFFEF6",19),new Point(0,61),20,20);
            c.DrawEllipse(null,Edge("#603844",8),new Point(0,61),20,20);
            c.Pop();c.Pop();
        }
        double bead=k*Gestures.Ease(p,.07,.25);
        if(bead>.01){
            c.PushOpacity(bead);
            Place(c,265+10*Math.Sin(14*t),-48+83*p,.32+.18*Math.Sin(11*t),.69+.22*bead);
            Path(c,Dew,"#FCFFFF|#A6EBFF|#50B0E8","#435884",8);
            c.DrawEllipse(Brushes.White,null,new Point(-15,12),8,14);
            c.Pop();c.Pop();
        }
        c.Pop();
        // Pairs of short arcs follow the palm and the kicking ankle.
        double wave=Math.Sin(t*20);
        for(int i=0;i<2;i++){
            double speed=k*(.55+(i==0?wave:-wave)*.42);
            c.PushOpacity(speed);
            if(i==0)Place(c,121+pose.Lean,567-30*wave,-.27+.16*wave);
            else Place(c,814,1220+43*pose.Kick,.18,-.91,.91);
            const string streak="M-9,-61 Q-47,-12 -23,37 M21,-37 Q-10,2 7,50";
            Path(c,streak,null,"#FFFDF9",23);
            Path(c,streak,null,"#536587",12);
            Path(c,streak,null,carryColor[rig.Skin],5);
            c.Pop();c.Pop();
        }
    }
}
}
