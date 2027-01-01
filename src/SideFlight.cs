using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
// The direction belongs to the moving body, not to a particular view of
// the artwork. The same timing and projection place the two rocket nozzles.
internal struct AirView {
    internal readonly double Turn,Lead,Pitch,Scale,Mid;
    internal AirView(FlightFrame a){
        bool armor=a.Style==FlightStyle.Armor,panic=a.Style==FlightStyle.Panic;
        double begin=Math.Min((a.Age-.024)/.18,(a.HitAge-.115-.071*a.Severity)/.166);
        double end=Math.Min((a.Remaining-.028)/(.16+.033*a.LandingForce),
            (a.UntilHit-.012)/(.123+.052*a.NextSeverity));
        if(armor){
            // Show the plates and the ignition in front view. Pitch forward
            // on thrust, level off and point the jets down to brake.
            begin=Math.Min((a.Age-SuitPhase.Ignition)/(SuitPhase.FullSide-SuitPhase.Ignition),
                (a.HitAge-.070-.04*a.Severity)/.194);
            end=Math.Min((a.Remaining-.163)/.322,(a.UntilHit-.015)/(.158+.056*a.NextSeverity));
        }
        double open=Raster.Smooth(begin),close=Raster.Smooth(end);
        if(a.Caught)close*=1-Gestures.Ease(a.RetractAge,0,.106);
        // A short rebound need only turn the eyes and shoulders. Never
        // switch all the way back to the front on a one-frame threshold.
        double yaw=open*close;
        if(armor){
            // Side is only meaningful while the horizontal component
            // carries the suit. A vertical throw never defaults to right.
            double preload=.068*Math.Max(0,a.AX*a.Side)*Gestures.Ease(a.HitAge,.08,.26)*
                Gestures.Ease(a.BodyVX*a.Side,0,66);
            double across=Math.Abs(a.BodyVX)+preload;
            double forward=Gestures.Ease(across,94,359+.64*Math.Abs(a.BodyVY));
            yaw=Raster.Imported!=null?0:yaw*forward;
        }
        Turn=yaw;
        Lead=(close-open)*Turn*(1-Turn)*4;
        double dive=Math.Tanh(a.BodyVY/830),speed=Math.Tanh(Math.Abs(a.BodyVX)/735);
        double rock=Math.Sin(10.7*a.Age+.6);
        double bank=panic?.09+.26*rock+.18*dive:.22+.18*dive+.071*rock;
        if(armor){
            double forward=Math.Abs(a.BodyVX);
            double lead=Math.Tanh(a.AX*a.Side/3900);
            double climb=Math.Atan2(a.BodyVY,390+forward);
            bank=.128+.565*speed+.204*climb+.065*lead;
            double face=AirArmor.FrontLean(a)*a.Side;
            Pitch=face+(bank-face)*Turn;
        }else Pitch=bank*Turn;
        Scale=1-Turn*(armor?.129+.045*speed:.053+.052*Math.Abs(bank));
        Mid=512+Turn*(armor?13:26);
    }
}
internal partial class Animator {
    // Turn into the velocity, open up towards the viewer to react and brace
    // for touchdown. An imported suit is one front view with no side rig.
    void PaintAir(Raster r,int skin,Rig front,Motion pose,FlightFrame a){
        if(a.Style==FlightStyle.Armor){
            // The closed suit is a single articulated vector rig. Its
            // jets, hips and face turn separately, without a sprite swap.
            PaintPose(r,front,Act.Flight,pose.Time,a.Age,a.Side,pose,a);
            return;
        }
        var view=new AirView(a);
        if(view.Turn<.55){
            double lift=a.Style!=FlightStyle.Panic?1:Gestures.Ease(a.Age,.063,.164)*
                Gestures.Ease(a.Remaining,.072,.183);
            Rig rest=lift<1?Get(skin,Pose.Stand):null;
            PaintPose(r,lift==0?rest:front,Act.Flight,pose.Time,a.Age,a.Side,pose,a,lift==0?null:rest,lift);
        }
        if(view.Turn>.012)r.AirSide(Get(skin,Pose.Walk).Side,a,view,pose.Angle);
    }
}
internal sealed partial class Raster {
    // Joint targets are in the travelling character's frame. Each ankle
    // sweeps an ellipse, with the knee solved by the same chain as a stride.
    static Gait.Foot Pedal(double phase,double energy,bool near,bool panic){
        double b=phase+(near?0:Math.PI+.23);
        if(!panic)return new Gait.Foot{X=(near?-89:-199)+28*Math.Sin(b),
            Lift=(near?64:112)+16*Math.Cos(b),Pitch=.31+.16*Math.Cos(b-.36)};
        return new Gait.Foot{
            X=-22+energy*196*Math.Sin(b),
            Lift=117+energy*(69*Math.Cos(b-.29)+14*Math.Sin(2*b+.74)),
            Pitch=.19-.41*energy*Math.Sin(b-.63)
        };
    }
    // The forearm follows the upper arm with a short lag. Blend at the elbow
    // in bind coordinates so the sleeve stays connected as the palm rises.
    struct AirArm {
        readonly Swing shoulder,elbow;
        internal AirArm(double sx,double sy,double ex,double ey,double sweep,double flex){
            shoulder=new Swing(sx,sy,sweep);elbow=new Swing(ex,ey,flex);
        }
        internal uint Pixel(uint[] plane,double x,double y){
            double u=x-shoulder.x,v=y-shoulder.y;
            if(u*u+v*v>171396)return 0;
            double i=shoulder.x+shoulder.c*u+shoulder.s*v;
            double j=shoulder.y-shoulder.s*u+shoulder.c*v;
            if(j<elbow.y-32)return Sample(plane,i,j);
            if(j>elbow.y+32)return elbow.Pixel(plane,i,j);
            double f=Smooth((j-elbow.y+32)/64);
            u=i-elbow.x;v=j-elbow.y;
            return Sample(plane,i+f*((elbow.c-1)*u+elbow.s*v),j+f*((elbow.c-1)*v-elbow.s*u));
        }
    }
    // The walking rasterizer assumes that height varies along the shin.
    // In a high kick the shin may be almost horizontal. Project onto each
    // bone's own axis, retaining full width even when that height is zero.
    struct KickingLeg {
        readonly LegChain joint;
        readonly double tx,ty,cx,cy,thigh,calf,c,s,reach;
        readonly Profile art;
        internal KickingLeg(Profile p,Gait.Foot goal,bool near){
            art=p;
            joint=new LegChain(p,new Gait(),goal,near);
            double x=joint.kx-joint.hx,y=joint.ky-joint.hy;
            double length=Math.Sqrt(x*x+y*y);
            tx=x/length;ty=y/length;thigh=237/length;
            x=joint.ax-joint.kx;y=joint.ay-joint.ky;
            length=Math.Sqrt(x*x+y*y);
            cx=x/length;cy=y/length;calf=(p.Heel-1203)/length;
            c=Math.Cos(goal.Pitch);s=Math.Sin(goal.Pitch);
            reach=p.Skin==1?43:38;
        }
        internal uint Pixel(double x,double y){
            double u=x-joint.kx,v=y-joint.ky;
            uint color=0;
            double along=u*tx+v*ty,across=u*ty-v*tx;
            if(Math.Abs(across)<86&&(along<=0||along*along+across*across<2209)){
                double d=Math.Max(-231,along*thigh);
                color=Sample(art.Leg,art.Knee+across+.24*Math.Max(-77,d),1203+d);
            }
            along=u*cx+v*cy;across=u*cy-v*cx;
            double below=along*calf,span=art.Heel-1203;
            if(Math.Abs(across)<77&&below<span-9&&(along>=0||along*along+across*across<2025)){
                double line=art.Knee+across+below*(art.Ankle-art.Knee)/span;
                color=Over(Sample(art.Leg,line,1203+below),color);
            }
            u=x-joint.ax;v=y-joint.ay;
            double height=v*c-u*s;
            if(height> -reach&&height<145){
                double shoe=u*c+v*s;
                if(shoe> -116&&shoe<180)
                    color=Over(Sample(art.Leg,art.Ankle+shoe,art.Heel+height),color);
            }
            return color;
        }
    }
    internal void AirSide(Profile p,FlightFrame a,AirView view,double frontAngle){
        bool panic=a.Style==FlightStyle.Panic;
        double time=a.Age,dive=Math.Tanh(a.BodyVY/830),speed=Math.Tanh(Math.Abs(a.BodyVX)/735);
        double turn=view.Turn;
        double beat=time*(17.4+2.75*a.Power)+.59*Math.Sin(a.Phase*5.1);
        double kick=panic?.91*beat+.84:time*6.4;
        double energy=(.88+.12*a.Power)*(.74+.26*Gestures.Ease(a.Remaining,.07,.21))*
            (.46+.54*Gestures.Ease(turn,.40,.99));
        double rock=Math.Sin(10.7*time+.6);
        double tilt=view.Pitch+(1-turn)*a.Side*frontAngle;
        double scale=view.Scale;
        double co=Math.Cos(tilt),si=Math.Sin(tilt),mid=view.Mid;
        double wind=11+22*speed+11*Math.Sin(.54*beat-1.3);
        double head=panic?.087*Math.Sin(10.7*time-.61)-.045*dive:-.053*dive;
        double blink=Gestures.Hold(a.Phase,.382,.431,.45,.516);
        double sweep=panic?-.72+energy*1.55*Math.Sin(beat+.15):.26+.22*rock;
        double reach=panic?.68-1.46*energy*Math.Sin(beat-.46):1.25+.28*Math.Sin(7*time);
        var arm=new AirArm(p.ShoulderX,p.ShoulderY,p.Skin==0?461:484,p.Skin==0?902:937,
            sweep,panic?.32*Math.Sin(beat-.85)-.13:.12);
        var far=new AirArm(p.Skin==0?732:759,p.Skin==0?811:851,814,p.Skin==0?904:946,
            reach,panic?-.32*Math.Sin(beat-1.57):.10);
        var bouquet=new Swing(582,783,panic?.094+.374*Math.Sin(beat-.42):.14*Math.Sin(7*time));
        var leg1=new KickingLeg();var leg2=new KickingLeg();
        if(turn>=.4){
            // The front pose's inverse warp cannot be used for a side catch.
            rig=null;pinned=false;
            leg1=new KickingLeg(p,Pedal(kick,energy,true,panic),true);
            leg2=new KickingLeg(p,Pedal(kick,energy,false,panic),false);
            SideDetails(p,a,mid,tilt,scale,beat,kick);
        }
        // Keep the waist on the flight path as the head, shoulders and
        // lower body turn in sequence. Bend and stagger the intermediate
        // drawing's knees to carry the pedalling beat across both views.
        double stepBeat=Math.Sin(kick),swingBeat=Math.Sin(beat-.27);
        double gasp=Gestures.Ease(a.Remaining,.08,.193)*(1-ImpactArt.Response(a));
        double tuck=(panic?80:59)*Gestures.Ease(a.Remaining,.032,.185);
        double stepX=unit*co/scale,stepY=-unit*si/scale;
        for(int j=0;j<h;j++){
            double v=T+(j+.5)*unit-750,u=L+.5*unit-mid;
            double x=512+(co*u+si*v)/scale,y=750+(co*v-si*u)/scale;
            double yaw=turn+view.Lead*(.124-.222*Smooth((v+345)/884));
            double crisp=1-Smooth((v+285)/186);
            double half=.101-.066*crisp;
            int faceMix=(int)(256*Gestures.Ease(yaw,.266-half,.266+half)+.5);
            const double roll=.71;
            int blend=(int)(256*Gestures.Ease(yaw,roll-half,roll+half)+.5);
            int idx=j*w+(a.Side<0?w-1:0);
            for(int i=0;i<w;i++,idx+=a.Side,x+=stepX,y+=stepY){
                uint quarter=0;
                if(blend!=256){
                    if(faceMix>0){
                        double headTurn=1-Smooth((y-480)/237),feet=Smooth((y-976)/435);
                        double outer=Smooth((Math.Abs(x-512)-111)/117);
                        double sleeves=outer*Smooth((y-575)/172)*(1-Smooth((y-906)/160));
                        double offset=(yaw-.48)*(63*headTurn+22);
                        double qx=x+16-offset+feet*(30-36*stepBeat)+sleeves*26*swingBeat;
                        double qy=y-7+feet*tuck*(1+.36*stepBeat*(x<512?-1:1))+sleeves*(31-21*swingBeat);
                        quarter=Sample(p.Turn,qx,qy);
                        if(panic&&qy>463&&qy<552&&qx>665&&qx<776&&gasp>0)
                            quarter=TurnMouth(quarter,qx-(p.Skin==0?734:716),qy-(p.Skin==2?512:501),gasp);
                    }
                    if(faceMix<256)quarter=Transition(Pixels[idx],quarter,faceMix);
                    if(blend==0){Pixels[idx]=quarter;continue;}
                }
                uint pixel=0;
                if(y>=970&&y<1620&&x>112&&x<978)
                    pixel=Over(leg1.Pixel(x,y),Shade(leg2.Pixel(x,y)));
                if(y<1200&&y>=-48){
                    double sx=x+p.Hip-512;
                    double trail=Smooth((465-sx)/300)*Smooth((y-256)/375);
                    double sx0=sx+trail*wind+(1-Smooth((y-527)/192))*head*(y-449);
                    double sy=y+trail*(wind*.75+46*dive)+Smooth((y-820)/269)*rock*(sx-p.Hip)*.071;
                    uint core=Sample(p.AirUpper??p.Upper,sx0,sy);
                    if(blink>0&&sy>315&&sy<520&&sx0>570)core=p.Lid(core,sx0,sy,blink);
                    if(y>365){
                        if(p.Skin==1)core=Over(bouquet.Pixel(p.Bouquet,sx,y),core);
                        else{
                            pixel=Over(far.Pixel(p.Far,sx,y),pixel);
                            core=Over(arm.Pixel(p.Near,sx,y),core);
                        }
                    }
                    pixel=Over(core,pixel);
                }
                // Composite in portrait space, then mirror the finished
                // drawing, including subpixel edges, in a single write.
                pixel=Over(layer[j*w+i],pixel);
                Pixels[idx]=blend==256?pixel:Transition(quarter,pixel,blend);
            }
        }
    }
    // The intermediate drawing originally smiles. Keep the gasp from the
    // front and side portraits during the brief three-quarter view too.
    static uint TurnMouth(uint baseColor,double x,double y,double amount){
        double d=x*x+y*y*.64;
        if(d>690)return baseColor;
        uint color=Lerp(0xff662d41,0xffbc5164,(int)(256*Smooth((y+12)/31)));
        color=Lerp(color,0xffff919c,(int)(256*Smooth((97-x*x-(y-11)*(y-11))/43)));
        color=Lerp(color,0xff6b3247,(int)(256*Smooth((d-185)/85)));
        color=Lerp(color,0xffffe6da,(int)(256*Smooth((d-281)/76)));
        return Lerp(baseColor,color,(int)(256*amount*Smooth((690-d)/154)));
    }
    void SideDetails(Profile p,FlightFrame a,double mid,double tilt,double scale,double beat,double kick){
        if(overlay==null){
            overlay=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            layer=new uint[Pixels.Length];
        }
        overlay.Clear();
        var visual=new DrawingVisual();
        using(var c=visual.RenderOpen()){
            c.PushTransform(new MatrixTransform(1/unit,0,0,1/unit,-L/unit,-T/unit));
            Place(c,mid,750);
            Place(c,0,0,tilt,scale);
            Place(c,-512,-750);
            if(a.Style==FlightStyle.Panic){
                // The mouth and sweat bead stay fixed to the side portrait.
                double mx=p.Skin==1?704:p.Skin==0?725:722;
                double my=p.Skin==1?522:p.Skin==0?516:543;
                Place(c,mx,my,-.11,1,.94+.16*Math.Cos(beat*1.19));
                c.DrawEllipse(Ink("#FFE6DA"),null,new Point(0,0),24,27);
                c.DrawEllipse(Ink("#662C41|#CE5165"),Edge("#632F44",4),new Point(),15,23);
                c.DrawEllipse(Ink("#FF9496"),null,new Point(-1,11),10,7);c.Pop();
                Place(c,505,400+64*a.Phase+.8*beat,-.31,.83);
                Path(c,Dew,"#F8FFFF|#92E7FF|#59AFEC","#395883",7);
                c.DrawEllipse(Brushes.White,null,new Point(-15,12),8,14);c.Pop();
                double alarm=1-Gestures.Ease(a.Phase,.41,.68);
                if(alarm>0){
                    c.PushOpacity(alarm);
                    Place(c,859,278+18*Math.Sin(beat),.30,.86);
                    Path(c,SurpriseMark,"#FFF59C|#FF9341","#FFFEF6",22);
                    Path(c,SurpriseMark,null,"#603844",8);
                    c.DrawEllipse(Ink("#FF994D"),Edge("#FFFEF6",20),new Point(0,61),20,20);
                    c.DrawEllipse(null,Edge("#603844",8),new Point(0,61),20,20);
                    c.Pop();c.Pop();
                }
                for(int i=0;i<2;i++){
                    double ph=i==0?beat:kick;
                    c.PushOpacity(.22+.67*Math.Abs(Math.Cos(ph)));
                    if(i==0)Place(c,929,802+127*Math.Sin(ph),.31*Math.Sin(ph));
                    else Place(c,195,1240-74*Math.Cos(ph),-.38,-1,1);
                    const string sweep="M9,-63 Q46,-12 23,37 M-21,-37 Q10,2 -7,50";
                    Path(c,sweep,null,"#FFFDF9",21);
                    Path(c,sweep,null,"#536587",11);
                    Path(c,sweep,null,gems[p.Skin],5);
                    c.Pop();c.Pop();
                }
            }else{
                double t=a.Age;
                for(int i=0;i<3;i++){
                    double flap=.5+.5*Math.Sin(8*t+.34*i);
                    Place(c,365-34*i,763+66*i,.22-.39*flap-.28*i,-1.44+.16*i,.66+.4*flap);
                    Path(c,"M0,25 C35,-44 122,-42 193,-129 Q195,7 0,25Z",pearl[p.Skin]+"|"+gems[p.Skin],deep[p.Skin],6);
                    Path(c,"M22,14 Q139,-24 175,-93 Q142,-17 22,14Z","#FFFFFF");
                    c.Pop();
                }
                for(int i=0;i<6;i++){
                    double d=(t*1.55+.163*i)%1;
                    double x=310-263*d,y=820+241*d+142*Math.Sin(i*4.1+4*t);
                    double k=Math.Sin(d*Math.PI);
                    Shine(c,x,y,64*k,"#855CEADC");Spark(c,x,y,.94*k,3*t+i,gems[p.Skin]);
                }
            }
            c.Pop();c.Pop();c.Pop();c.Pop();
        }
        overlay.Render(visual);overlay.CopyPixels(layer,w*4,0);
    }
}
}
