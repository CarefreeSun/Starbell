using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal static class CatchArt {
    // Just after a bounce the torso still carries some of the old velocity.
    // Use this for posture only, without restarting the throw or the spring.
    internal static Vector Momentum(FlightFrame a){
        return new Vector(.62*a.VX+.38*a.BodyVX,.62*a.VY+.38*a.BodyVY);
    }
    static double Pulse(double t,double start,double peak,double end){
        return Gestures.Hold(t,start,peak,peak,end);
    }
    internal static void Pose(ref Motion f,FlightFrame a,Grip grip,double t,bool held){
        if(t<0||t>=(held?.38:.68))return;
        var v=Momentum(a);
        double x=Math.Tanh(v.X/697),y=Math.Tanh(v.Y/742);
        double power=Raster.Smooth(v.Length/1390);
        double side=grip.Side;
        double handX=Math.Tanh((grip.Material.X-512)/199);
        double handY=Math.Tanh((grip.Material.Y-708)/389);
        // Signed angular impulse about the hand. Pinning the foot instead
        // of the head reverses which end swings forward.
        double torque=Math.Tanh(1.38*(handY*x-handX*y));
        double sweep=Pulse(t,0,.096,.251)-.44*Pulse(t,.153,.32,.516);
        double follow=Pulse(t,.018,.145,.327)-.32*Pulse(t,.238,.391,.585);
        double shock=Gestures.Hold(t,0,.058,.148,.289);
        double look=Gestures.Hold(t,.062,.199,.32,.6);
        double lift=Gestures.Hold(t,0,.086,.188,.464);
        double relief=Gestures.Hold(t,.245,.378,.473,.648);
        bool boot=grip.Zone==GripZone.Foot,sleeve=grip.Zone==GripZone.Sleeve;
        bool cheek=grip.Zone==GripZone.Cheek,waist=grip.Zone==GripZone.Waist;
        bool suit=a.Style==FlightStyle.Armor;
        double gasp=(suit?.45:.57)+.4*power;
        double gazeX=18*(x*shock*(1-look)+handX*look);
        double gazeY=13*(y*shock*(1-look)+Math.Tanh((grip.Material.Y-435)/325)*look);
        if(held){
            // The live spring continues to own both pin coordinates, the
            // held limb and its velocity. Only add a brief residual swing.
            double blend=Gestures.Hold(t,0,.052,.142,.38);
            f.Angle+=.061*torque*sweep*blend;
            f.Turn+=.043*x*follow*blend;
            f.Wind+=18*x*follow*blend;
            f.Nod+=(8*y*follow-5*shock)*blend;
            f.LeftShoulder+=((sleeve&&side<0)?0:9)*lift*blend;
            f.RightWrist+=((sleeve&&side>0)?0:15)*follow*blend;
            f.Tuck+=(8+10*power)*lift*blend;
            f.Blink*=1-blend;f.Surprise*=1-blend;
            f.LeftEye*=1-blend;f.RightEye*=1-blend;
            f.Gaze+=blend*(gazeX-f.Gaze);f.GazeY+=blend*(gazeY-f.GazeY);
            f.Mouth+=blend*(-gasp*shock+.36*relief-f.Mouth);
            f.Blush+=blend*(.34*shock+.32*look);
            return;
        }

        // A stationary catch has no foot strike. Let the loose leg sail
        // through, then bring the feet under the hips before settling.
        var m=new Motion{Time=f.Time,Grip=grip};
        // Rotate around the catch without locking the skin to a point
        // sampled from a different view after the mouse has let go.
        m.PinWeight=.001*Gestures.Hold(t,0,.03,.516,.60);
        m.Angle=(boot?.098:.128)*torque*sweep;
        m.Lean=25*x*sweep+12*handX*follow;
        m.Turn=.083*x*follow-.31*m.Angle+.064*handX*relief;
        m.Wind=x*(43*follow-29*sweep);
        m.Jump=lift*(10-6*y);
        m.Knees=11*y*sweep+5*relief;
        m.Nod=(15*y-7)*follow+(boot?23:9)*look+8*relief;
        m.Breath=.47*shock-.42*relief;
        m.Carry=(.54+.35*power)*lift;m.Swing=-x*sweep;
        m.Rush=.78*shock;m.Tuck=13+(waist?39:21)*lift;
        m.Kick=boot?-side*lift:Math.Tanh(1.6*x*sweep-.73*side*follow);
        m.Bend=(8+14*power)*lift;
        m.Reach=sleeve?28*follow:0;
        m.LeftShoulder=(sleeve&&side<0?30:16)*lift-10*x*sweep;
        m.RightElbow=(sleeve&&side>0?28:16)*lift+11*x*sweep;
        m.RightWrist=(suit?24:15)*follow+14*relief;

        // First glance in the direction of travel, then at the catching
        // hand. The held cheek squints on its own side. A waist catch
        // brings a giggle and a low catch draws a longer, downward look.
        double smile=Gestures.Hold(t,boot?.348:.281,.418,.473,.6);
        double blink=Gestures.Hold(t,.148,.196,.203,.259)*(.41+.59*power);
        m.Gaze=gazeX;m.GazeY=gazeY;
        m.LeftEye=m.RightEye=blink;
        if(cheek||sleeve||suit){
            if(side<0)m.LeftEye+=1.26*smile;else m.RightEye+=1.26*smile;
        }else if(!boot){
            m.LeftEye=m.RightEye=blink+(waist||a.Style==FlightStyle.Glide?1.28:1.12)*smile;
        }
        m.Mouth=-gasp*shock+(waist?.92:boot?.42:.72)*relief;
        m.Blush=(.28+.37*power)*shock+(cheek||waist?.94:.58)*relief;
        if(waist)m.Nod+=7*relief*Math.Sin(36*t);
        f.ContinueFrom(m,(t-.514)/.166);
    }
}

internal sealed partial class Raster {
    // There is no ground contact. A pair of open arcs closes around the
    // pointer, then expands and fades while the eyes find the hand.
    internal void CatchMarks(DrawingContext c,FlightFrame a,Grip grip,double t,bool held){
        if(t<=0||t>=(held?.38:.68))return;
        var v=CatchArt.Momentum(a);
        double force=Smooth(v.Length/1390);
        int skin=rig.Skin;
        Point head=new Point(512+pose.Lean+6*pulse,395+bob+pose.Knees+nod);
        if(pinned){
            // Keep the flash centred on the actual mouse even as the
            // artwork rotates and deforms beneath it.
            var p=pose.Grip.Pin;
            var d=head-joint;
            head=p+new Vector(swingCos*d.X-swingSin*d.Y,swingSin*d.X+swingCos*d.Y);
            c.PushTransform(new MatrixTransform(swingCos,-swingSin,swingSin,swingCos,
                joint.X-swingCos*p.X-swingSin*p.Y,joint.Y+swingSin*p.X-swingCos*p.Y));
        }
        double pop=Gestures.Hold(t,0,.05,.114,.255);
        Point pin=grip.Pin;
        double room=Math.Min(Math.Min(pin.X-L,L+Width-pin.X),Math.Min(pin.Y-T,T+Height-pin.Y));
        if(pop>.005&&room>21){
            double radius=Math.Min(room/94,(.73+.41*force)*(.68+.82*Smooth(t/.248)));
            c.PushOpacity(.88*pop);
            Place(c,pin.X,pin.Y,Math.Atan2(v.Y,v.X)+.37-2*t,radius);
            const string arcs="M-50,-41 Q-81,0 -50,41 M50,-41 Q81,0 50,41";
            Path(c,arcs,null,"#FFFDF8",27);
            Path(c,arcs,null,"#404362",16);
            Path(c,arcs,null,carryColor[skin],9);
            c.Pop();c.Pop();
        }
        // Keep the accent clear of the cursor and inside the sprite
        // window, including catches on the tip of a wing or a boot.
        double side=Math.Abs(pin.X-512)>69?(pin.X<512?1:-1):(v.X>0?-1:1);
        double x=Math.Max(L+149,Math.Min(L+Width-149,head.X+side*360));
        double y=Math.Max(T+185,Math.Min(438,head.Y-116));
        if(pop>.005){
            c.PushOpacity(pop);
            Place(c,x,y-55*Smooth(t/.23),side*.14,side*(.65+.39*force),.65+.39*force);
            const string rays="M-14,-20 L-5,-87 M20,-7 L67,-64 M41,26 L91,19";
            Path(c,rays,null,"#FFFEF9",33);
            Path(c,rays,null,"#65435C",22);
            Path(c,rays,null,a.Style==FlightStyle.Armor?gems[skin]:"#FFDE78",11);
            c.Pop();c.Pop();
        }
        double ease=Gestures.Hold(t,.244,.36,.445,.636);
        if(!held&&ease>.005){
            c.PushOpacity(ease);
            double rise=83*Gestures.Ease(t,.25,.64);
            if(grip.Zone==GripZone.Cheek||grip.Zone==GripZone.Waist){
                Place(c,x,y-rise,side*.19,.71+.48*ease);
                Path(c,Heart,"#FFD0CB|#FF709D","#FFFCFA",17);
                Path(c,Heart,null,"#8D4365",7);c.Pop();
            }else Spark(c,x,y-rise,1.24*ease,.24+1.4*t,carryColor[skin]);
            Spark(c,x+side*67,y+62-rise,.61*ease,-2*t);
            c.Pop();
        }
        if(pinned)c.Pop();
    }
}
}
