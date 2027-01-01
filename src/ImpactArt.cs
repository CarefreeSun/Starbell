using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal static class ImpactArt {
    static double Peak(double t,double start,double high,double end){
        return Gestures.Hold(t,start,high,high,end);
    }
    // ContinueFrom applies smoothstep internally. Use the same envelope for
    // the drawn marks and give the next impact or landing room to start.
    static double Envelope(FlightFrame a){
        if(!a.Reacting||a.HitAge<=0)return 0;
        double strength=Raster.Smooth(a.Severity);
        double attack=a.HitAge/(.056-.016*strength);
        double release=(.238+.082*strength-a.HitAge)/(.105+.027*strength);
        double room=Math.Min(a.Remaining/.099,a.UntilHit/.074);
        return Math.Max(0,Math.Min(1,Math.Min(Math.Min(attack,release),room)));
    }
    internal static double Response(FlightFrame a){return Raster.Smooth(Envelope(a));}
    // Compression leads the head. Hair, hands and feet take longer to
    // reverse. A glancing touch only draws a glance and a brief tilt.
    internal static void Edge(ref Motion f,FlightFrame a){
        double t=a.HitAge,weight=Envelope(a);
        if(weight<=0)return;
        double flinch=Gestures.Ease(a.Severity,.19,.65);
        double hard=Gestures.Ease(a.Severity,.52,.95);
        double force=.09+.91*Raster.Smooth(a.Severity);
        double strike=Peak(t,0,.052,.135);
        double back=Peak(t,.058,.134+.022*hard,.304);
        double head=Peak(t,.009,.073,.153)-(.25+.42*hard)*Peak(t,.096,.187,.318);
        double shut=Gestures.Hold(t,.006,.046,.066+.039*hard,.154+.05*hard);
        var m=new Motion{Time=f.Time};
        m.Blush=force*(.45+.50*back);
        m.Carry=.33+.55*force;m.Tuck=11+force*(27+27*strike);m.Rush=.65*force;
        m.LeftEye=m.RightEye=shut*(.23*flinch+.77*hard);
        m.Breath=force*(-.36*strike+.19*back);
        m.Mouth=.22*(1-flinch)*back-flinch*(.23+.30*back)-hard*(.14+.27*back);
        if(a.Hit==HitKind.Left||a.Hit==HitKind.Right){
            double side=a.Hit==HitKind.Left?-1:1;
            double recoil=side*force*(strike-.83*back);
            m.Lean=43*recoil;
            m.Angle=.083*recoil;
            m.Turn=side*.144*head*force;
            m.Nod=force*(9+12*head);
            m.Wind=side*force*(50*back-32*strike);
            m.Kick=side*force*(.94*strike-.98*back);
            m.Bend=14*force*back;m.Lift=-side*49*force*back;
            m.LeftShoulder=21*recoil;m.RightElbow=-21*recoil;m.RightWrist=25*force*back;
            m.Gaze=side*(19-3*force);m.GazeY=-4*force;
            // The eye on the struck side stays squeezed shut a little longer.
            double wince=flinch*Gestures.Hold(t,0,.038,.145+.026*hard,.24+.057*hard);
            if(side<0)m.LeftEye=wince;else m.RightEye=wince;
        }else if(a.Hit==HitKind.Ceiling){
            m.Knees=force*(49*strike-10*back);
            m.Nod=force*(41*head+6);
            m.Wind=-20*a.Side*force*head;
            m.Turn=.080*Math.Sin(t*35)*force;
            m.Bend=24*force*strike;m.Tuck=52*force*strike+15;
            m.Kick=.73*a.Side*force*back;
            m.LeftShoulder=28*force*strike;m.RightElbow=32*force*strike;
            m.RightWrist=16*force*strike;
            m.GazeY=-14;m.Mouth-=.24*force*strike;
            m.LeftEye=m.RightEye=flinch*Gestures.Hold(t,0,.042,.078+.065*hard,.16+.071*hard);
        }else{
            // Brief first contact on a downward toss, followed by a startled
            // intake of breath as both feet leave the floor again.
            m.Carry=(.32+.54*force)*back;m.Knees=force*(64*strike-11*back);
            m.Bend=21*force*strike;m.Nod=27*force*head;
            m.RightElbow=20*force*strike;m.LeftShoulder=22*force*back;
            m.GazeY=13;
            m.LeftEye=m.RightEye=flinch*Gestures.Hold(t,0,.033,.066,.143);
        }
        if(f.Grip.Zone==GripZone.None&&m.Angle!=0){
            var waist=new Point(512,736);
            m.Grip=new Grip{Zone=GripZone.Waist,Pin=waist,Material=waist};
            m.PinWeight=.001;
        }
        f.ContinueFrom(m,1-weight);
    }
    internal static double Load(FlightFrame a){
        return Math.Max(0,Math.Min(1,a.LandingForce));
    }
    internal static void Landing(ref Motion f,FlightFrame a,double t){
        if(t<0||t>=.68)return;
        double load=Load(a),force=Raster.Smooth(load);
        double brace=Gestures.Ease(load,.19,.61);
        // Braking has already removed most of the suit's forward speed.
        double hard=a.Style==FlightStyle.Armor?Gestures.Ease(load,.51,.77):Gestures.Ease(load,.63,.96);
        double contact=Peak(t,0,.107,.286),rise=Peak(t,.132,.328,.526);
        double settle=Peak(t,.293,.454,.641);
        double side=a.Side;
        // Suspension supplies the direction of travel and planted feet. A
        // gentle arrival should not inherit the full drop's crouch or blink.
        f.Knees*=.18+.82*force;
        f.Nod*=.16+.84*force;f.Turn*=.25+.75*force;
        f.Lean*=.39+.61*force;f.Wind*=.42+.58*force;
        f.Blush*=.22+.78*force;
        f.LeftEye=f.RightEye=brace*Gestures.Hold(t,0,.078,.106+.08*hard,.23+.09*hard);
        f.GazeY+=(1-brace)*13*Peak(t,0,.109,.305);
        if(a.Style==FlightStyle.Armor){
            // A light hover ends with a glance. More thrust needs a wider
            // stance and a longer braking beat before the confident wink.
            double brake=.19+.81*force;
            f.Knees+=28*force*contact;f.Bend+=18*force*contact;
            f.Nod+=21*force*Peak(t,.024,.141,.319);
            f.Lean+=side*brake*(22*contact-11*rise);
            f.RightElbow+=23*brake*contact;f.LeftShoulder-=22*brake*contact;
            f.RightWrist+=22*hard*rise;
            double wink=1.25*Gestures.Ease(load,.135,.35)*Gestures.Hold(t,.133,.208+.076*hard,.376,.55);
            if(side<0)f.LeftEye=Math.Max(f.LeftEye,wink);
            else f.RightEye=Math.Max(f.RightEye,wink);
            f.Gaze+=side*(12*settle+15*(1-brace)*rise);
            f.Mouth=(.38+.38*brace)*Gestures.Hold(t,.061+.13*hard,.222+.094*hard,.393,.59)-.61*hard*contact;
            f.Blush+=.32*rise;
        }else if(a.Style==FlightStyle.Glide){
            f.Knees*=.61+.33*hard;f.Nod*=.65;
            f.Bend+=13*hard*contact;
            f.Lean+=side*((9+8*force)*settle-15*hard*rise);
            f.Turn-=side*(.052+.054*force)*rise;
            f.RightWrist+=24*force*rise;f.LeftShoulder+=18*force*rise;
            // A firm touchdown interrupts the smile, then it returns as
            // the arms float back down. Keep the gentle glide open-eyed.
            double happy=Gestures.Hold(t,.024+.176*hard,.142+.18*hard,.338,.522);
            double eyes=1.27*brace*happy;
            f.LeftEye=f.RightEye=Math.Max(eyes,f.LeftEye);
            f.Mouth=(.39+.34*brace)*happy-.63*hard*Peak(t,0,.101,.252);
            f.Blush+=(.32+.24*brace)*Gestures.Hold(t,.012,.173,.253,.641);
            f.Wind+=side*(7+16*force)*Peak(t,.091,.27,.60);
        }else{
            // Bent knees absorb the fall. A delayed head wobble, a breath
            // and a tiny relieved smile finish in time for the next action.
            f.Knees+=force*15*contact;
            f.Nod+=force*(18*Peak(t,.047,.165,.322)-11*settle);
            f.Bend+=force*15*contact;
            f.Turn+=side*force*(.078*contact-.137*rise+.05*settle);
            f.Lean-=side*force*19*rise;
            f.LeftShoulder-=force*22*contact;f.RightElbow+=18*force*contact;
            f.RightWrist+=hard*28*Peak(t,.084,.213,.372);
            f.Blush+=(.19+.42*force)*Gestures.Hold(t,.021,.122,.341,.632);
            f.GazeY+=brace*(11*rise-6*settle);
            f.Mouth=.42*(1-brace)*Gestures.Hold(t,.018,.148,.229,.47)
                -(.48*brace+.4*hard)*Gestures.Hold(t,0,.093,.129+.076*hard,.346)+.42*settle;
        }
    }
}

internal sealed partial class Raster {
    const string hitLine="#51415F";
    static void HitStar(DrawingContext c,double x,double y,double angle,double size){
        if(size<.015)return;
        Place(c,x,y,angle,size);
        const string path="M-3,-63 Q3,-69 10,-52 L22,-23 59,-17 Q70,-13 59,-3 L31,21 37,53 Q37,66 27,61 L-3,43 -34,60 Q-45,65 -42,51 L-36,17 -61,-8 Q-69,-20 -53,-20 L-21,-25Z";
        Path(c,path,"#FFFDB7|#FFBA42|#FF9261","#FFFFF8",17);
        Path(c,path,null,hitLine,8);
        Path(c,"M-9,-21 L-31,-13",null,"#FFFFFF",7);c.Pop();
    }
    static void Bonk(DrawingContext c,FlightFrame a){
        double u=Raster.Smooth(a.HitAge/.292);
        double force=Raster.Smooth(a.Severity);
        double burst=Gestures.Ease(a.Severity,.22,.61);
        double hard=Gestures.Ease(a.Severity,.54,.93);
        double intensity=(.54+.46*force)*(1-.32*u);
        if(a.Hit==HitKind.Ceiling){
            // A little orbit above the crown after a head bump.
            double w=(234+58*force+52*u)*burst,y=59+17*(1-u);
            Place(c,512,y,-.072+.123*u);
            if(hard>0){
                c.PushOpacity(hard);
                c.DrawEllipse(null,Edge("#FFFFF5",18),new Point(),w,39);
                c.DrawEllipse(null,Edge("#AA7258",7),new Point(),w,39);
                c.Pop();
            }
            for(int i=0;i<3;i++){
                double angle=i*2.094+.25+u*2.61;
                double size=i==0?1:i==1?burst:hard;
                HitStar(c,w*Math.Cos(angle),39*burst*Math.Sin(angle),angle*.67,
                    (.84+.15*Math.Sin(angle))*intensity*size);
            }
            c.Pop();
        }else{
            double side=a.Hit==HitKind.Left?-1:1;
            Place(c,512+side*(493-55*u),353-54*u,0,side,1);
            const string crack="M-14,9 L23,-79 -57,-57 -25,-162 -114,-18 -35,-42Z";
            if(burst>0){
                Place(c,8,32,.2*u,intensity*burst);
                Path(c,crack,"#FFFFBC|#FFC33E|#FF8462","#FFFDF1",24);
                Path(c,crack,null,hitLine,10);
                c.Pop();
            }
            HitStar(c,32+25*u,44+64*u,.46+u*.94,.79*intensity);
            HitStar(c,-108-50*u,-129-58*u,u*2.6,.54*hard*intensity);
            c.Pop();
        }
    }
    static void TouchDown(DrawingContext c,FlightFrame a,int skin,double age,bool landing){
        double load=landing?ImpactArt.Load(a):a.Severity;
        double force=Raster.Smooth(load);
        double hard=landing&&a.Style==FlightStyle.Armor?Gestures.Ease(load,.51,.77):Gestures.Ease(load,.56,.93);
        double t=age/(landing?.365+.275*force:.31);
        if(t<=0||t>=1)return;
        double k=Gestures.Hold(t,0,.17,.52,.99);
        double u=1-(1-t)*(1-t);
        string light=gems[skin];
        c.PushOpacity(k*(.51+.49*force));
        if(landing&&a.Style==FlightStyle.Armor){
            // Concentric pulse from the nozzle shutdown, fixed to the floor.
            double w=158+(145+221*force)*u;
            c.DrawEllipse(null,Edge(deep[skin],17),new Point(512,1486),w,34);
            c.DrawEllipse(null,Edge(light,10),new Point(512,1486),w,34);
            c.PushOpacity(force);
            c.DrawEllipse(null,Edge("#F9FFFA",6),new Point(512,1486),w*.88,23);
            c.Pop();
            for(int side=-1;side<=1;side+=2){
                for(int i=0;i<3;i++){
                    double scale=i==0?.44+.56*force:i==1?Gestures.Ease(load,.18,.61):hard;
                    if(scale<.01)continue;
                    Place(c,512+side*(186+49*i+145*u*force),
                        1465-u*(114+71*i)*(.47+.53*force),side*.48,(.57+.22*k)*scale);
                    Path(c,"M0,-74 L17,-4 0,46 -17,-4Z",pearl[skin]+"|"+light,deep[skin],6);
                    c.Pop();
                }
            }
        }else if(landing&&a.Style==FlightStyle.Glide){
            for(int side=-1;side<=1;side+=2){
                double x=512+side*(178+(89+149*force)*u),y=1424-(98+149*force)*u-(side<0?62:0);
                Butterfly(c,x,y,t+.36*side,(.49+.42*force)*k,light);
                Spark(c,x-57*side,y+97,.78*k*force,t*2);
                Spark(c,x+85*side,y-59,.57*k*hard,-t,light);
            }
        }else{
            // Footfall dust parts in two, with smaller tufts following behind.
            for(int side=-1;side<=1;side+=2){
                double x=512+side*(201+u*(64+144*force)),y=1489-u*(22+90*force);
                Place(c,x,y,0,side,1);
                double size=(.31+.68*force)*(.61+.39*k);
                Place(c,0,0,-.26*u,size);
                const string puff="M-118,10 Q-50,12 -55,-15 C-76,-69 -12,-78 5,-56 C13,-131 115,-85 86,-39 Q137,-10 86,12 Q34,30 -118,10Z";
                Path(c,puff,"#FFFFFF|#E5EEFC","#687297",8);
                Path(c,"M22,-62 Q36,-91 59,-71",null,"#FFFFFF",11);
                c.Pop();
                c.PushOpacity(force);
                c.DrawEllipse(Ink("#FFFFFF"),Edge("#687297",6),new Point(88+27*u,-64-73*u),15,14);
                c.Pop();
                c.Pop();
            }
            if(landing&&hard>0){
                c.PushOpacity(hard);
                Place(c,512-a.Side*389,362-162*u,.19*Math.Sin(9*t),(.63+.36*hard)*(.81+.19*k));
                const string dazed="M-67,29 C-100,-48 3,-88 52,-39 C105,18 25,80 -17,42 C-50,9 -12,-27 13,-6 Q23,4 11,14";
                Path(c,dazed,null,"#FFFCF4",29);
                Path(c,dazed,null,hitLine,17);c.Pop();c.Pop();
            }
        }
        c.Pop();
    }
    void ContactArt(DrawingContext c,FlightFrame a,bool landing,double t){
        // The contact flash belongs to the surface, not the rotating torso.
        if(pinned){
            var p=pose.Grip.Pin;
            c.PushTransform(new MatrixTransform(swingCos,-swingSin,swingSin,swingCos,
                joint.X-swingCos*p.X-swingSin*p.Y,joint.Y+swingSin*p.X-swingCos*p.Y));
        }
        if(landing)TouchDown(c,a,rig.Skin,t,true);
        else if(a.Reacting){
            c.PushOpacity(ImpactArt.Response(a));
            if(a.Hit==HitKind.Floor)TouchDown(c,a,rig.Skin,a.HitAge,false);
            else Bonk(c,a);
            c.Pop();
        }
        if(pinned)c.Pop();
    }
}
}
