using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    // Parts follow the same rails in either direction. A short overtravel
    // seats each latch before the next joint takes the load.
    static double Latch(double q){
        return Gestures.Hold(q,.44,.79,.80,1);
    }
    static RectangleGeometry PlateClip(double y,double height){
        var clip=new RectangleGeometry(new Rect(-90,y,580,height));
        clip.Freeze();
        return clip;
    }
    static readonly RectangleGeometry shinClip=PlateClip(283,371),soleClip=PlateClip(652,180);

    // Slide each knee out from behind the toe plate. The sole stays on the
    // floor as the torso compresses, then the leading foot tucks up in flight.
    void FitGreave(DrawingContext c,int skin,int side,double drop,double lead,double boots,double drive,double burn,double flash,double brace){
        if(boots<=.001)return;
        double toe=Gestures.Ease(boots,0,.48),lockIn=Latch(boots);
        double slide=266*(1-Gestures.Ease(boots,.16,.92))-12*lockIn;
        double sole=807-drop-drive*(29+93*lead);
        if(pinned&&swingCos>.6){
            // A midflight catch can pin the whole suit above or below the waist.
            double x=512+side*190-joint.X;
            double low=pose.Grip.Pin.Y+x*swingSin+(708+bob+drop+sole-joint.Y)*swingCos;
            sole-=Math.Max(0,low-(T+Height-17))/swingCos;
        }
        c.PushOpacity(Gestures.Ease(boots,0,.15));
        Place(c,47*brace-side*pose.Lean,318,-.073*drive*(1-lead),1,Math.Max(.45,(sole-318)/489));
        Place(c,92+31*(1-toe),807-318,-.075*(1-toe),.62+.38*toe,1);
        Place(c,-92,-807);
        if(slide==0){
            Leg(c,skin);
        }else{
            // Clip in housing space so the retracting shin is occluded by
            // the fixed shoe, rather than stretching the knee ornament.
            c.PushClip(shinClip);
            Place(c,0,slide);Leg(c,skin);c.Pop();c.Pop();
            c.PushClip(soleClip);Leg(c,skin);c.Pop();
            double open=Math.Min(1,Math.Abs(slide)/48);
            c.PushOpacity(open);
            Plate(c,"M35,639 L92,653 175,632 166,668 89,687 42,668Z",gun);
            Path(c,"M46,650 L92,665 162,645 156,656 91,675Z",gems[skin]);
            c.Pop();
        }
        if(slide<160)FlightLamp(c,92,469+slide,0,.55*Gestures.Ease(160-slide,0,50),skin,burn,Math.Max(flash,lockIn));
        c.Pop();c.Pop();c.Pop();c.Pop();
    }

    // The halves enter from either side, swing square, then meet under
    // the reactor. The waist shield telescopes out of the chest housing.
    static void FitBreastplate(DrawingContext c,int skin,double chest){
        if(chest<=.001)return;
        double spread=Gestures.Ease(chest,0,.56);
        double open=1-Gestures.Ease(chest,.16,.89),click=Latch(chest);
        double skirt=Gestures.Ease(chest,.19,.92);
        c.PushOpacity(Gestures.Ease(chest,0,.16));
        Place(c,104*open-6*click,87*open,.19*open-.018*click,.29+.71*spread,.24+.76*skirt);
        Torso(c,skin);
        if(click>.01){
            c.PushOpacity(click);
            Path(c,"M34,34 L135,-23 M159,225 L214,337",null,pearl[skin],10);
            c.Pop();
        }
        c.Pop();c.Pop();
    }
    static void FitReactor(DrawingContext c,int skin,double t,double chest,double burn,double flash){
        if(chest<=.001)return;
        double lockIn=Gestures.Ease(chest,.28,.96),click=Latch(chest);
        double latchFlash=Math.Max(click,flash);
        c.PushOpacity(Gestures.Ease(chest,0,.15));
        Place(c,0,-73*(1-lockIn)+8*click,0,.5+.5*lockIn,.31+.69*lockIn);
        Reactor(c,skin,t);
        FlightLamp(c,0,9,0,1.19,skin,burn,latchFlash);
        FlightLamp(c,0,196,0,.49,skin,burn,latchFlash);
        c.Pop();c.Pop();
    }

    static void FitSleeve(DrawingContext c,int skin,double t,double arms,double lead,double drive,double charge,double brace){
        if(arms<=.001)return;
        double hinge=Gestures.Ease(arms,.025,.72),fold=1-Gestures.Ease(arms,.19,.93);
        double click=Latch(arms);
        // The shoulder slides in on its rail. The wrist is tucked in against
        // the breastplate until the shoulder is seated.
        c.PushOpacity(Gestures.Ease(arms,0,.16));
        Place(c,213+83*(1-hinge)-7*click,-22-61*(1-hinge),-.21*(1-hinge)-.36*brace,.34+.66*hinge,.36+.64*hinge);
        Place(c,-213,22);
        Arm(c,skin,t,.62+.38*drive,1.19*fold-.09*click+drive*(.24-1.29*lead)*(1-fold)+2.05*charge+.15*brace);
        c.Pop();c.Pop();c.Pop();
    }

    static void FitFin(DrawingContext c,int skin,double t,double fins,double lead,double burn,double flash){
        if(fins<=.001)return;
        double rail=Gestures.Ease(fins,0,.61),fold=1-Gestures.Ease(fins,.15,.95);
        double width=.975-.065*lead,click=Latch(fins);
        c.PushOpacity(Gestures.Ease(fins,0,.14));
        Place(c,290*width-35-67*(1-rail),8.28+87*(1-rail),-.72*fold+.051*click,
            width*(.36+.64*rail),.92-.58*fold);
        Place(c,-290,-9);
        FrameWing(c,skin,t,.96);
        Place(c,290,9,.0332+.06*Math.Sin(t*5));
        Path(c,"M58,-41 L172,-266 89,-62Z",pearl[skin]);
        FlightLamp(c,182,-251,-1.16,.63,skin,burn,Math.Max(flash,click));
        c.Pop();c.Pop();c.Pop();c.Pop();
    }

    void FitHelmet(DrawingContext c,int skin,double helm,double burn,double flash){
        if(helm<=.001)return;
        Place(c,512+pose.Lean+6*pulse,374+bob+pose.Knees+nod,tilt);
        FrontHelm(c,skin,helm,burn,flash,0,.5*(pose.LeftEye+pose.RightEye));
        c.Pop();
    }
}
}
