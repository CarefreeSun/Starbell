using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal static class AirArmor {
    internal static double Bank(FlightFrame air){
        return Math.Tanh(air.BodyVX/440.0);
    }
    internal static double Brace(FlightFrame air){
        if(air.Style!=FlightStyle.Armor||air.Caught)return 0;
        double approach=1-Gestures.Ease(air.Remaining,.127,.485);
        double settle=air.Retracting?1-Gestures.Ease(air.RetractAge,.082,.365):1;
        return approach*settle*(.37+.63*air.LandingForce);
    }
    internal static double FrontLean(FlightFrame a){
        double bank=Bank(a),fire=Gestures.Hold(a.Age,SuitPhase.Ignition,.36,.39,.547);
        double flare=Gestures.Hold(a.Remaining,.035,.171,.301,.525);
        double aim=Math.Tanh(a.AX/3680)*Gestures.Ease(a.Age,.282,.439);
        return (bank*(.144+.063*a.Power+.062*fire)+.068*aim-.079*flare*bank)*
            Gestures.Ease(a.Age,.092,.311)*Gestures.Ease(a.Remaining,.031,.257);
    }
    internal static double Flash(FlightFrame air){
        return air.Reacting?air.Severity*(1-Gestures.Ease(air.HitAge,.024,.16)):0;
    }
    internal static double Burn(FlightFrame air){return SuitPhase.At(air).Burn;}
    internal static void Pose(ref Motion f,FlightFrame air){
        double t=air.Age;
        var state=SuitPhase.At(air);
        double bank=Bank(air),drive=state.Drive;
        double lift=Gestures.Ease(t,.032,.311)*Gestures.Ease(air.Remaining,0,.258);
        double brake=Gestures.Hold(air.Remaining,.01,.126,.24,.48);
        double fire=Gestures.Hold(t,SuitPhase.Ignition,.36,.39,.547);
        double dive=Math.Tanh(air.VY/620.0);
        // Counter-rotate the head to keep the gaze on the destination. The
        // shared waist pivot keeps the texture, face and chest plates aligned.
        if(lift>.001){
            var waist=new Point(512,738);
            f.Grip=new Grip{Pin=waist,Material=waist,Zone=GripZone.Waist};
            f.PinWeight=lift;
            f.Angle=FrontLean(air);
        }
        f.Turn=-.29*f.Angle;
        f.Nod=lift*(8*dive-8*drive+4*Math.Sin(t*9)-15*fire)+11*brake;
        f.Knees=17*Gestures.Hold(t,.02,.116,.19,.30)-10*fire-16*brake;
        f.Bend=14*brake;f.RightElbow=14*state.Arms-26*drive;
        f.LeftShoulder=11*state.Arms+11*fire;
        f.Wind=-bank*lift*(41+8*Math.Sin(t*10));
        f.Gaze=lift*(15*bank+2*air.Side);f.GazeY=lift*9*dive;
        f.Carry=lift;f.Tuck=37+13*drive;f.Kick=-bank*.56;
        f.LeftEye=f.RightEye=Gestures.Hold(t,0,.09,.179,.283);
        f.Blush=.34*lift;
        f.Mouth=-.58*Gestures.Hold(t,0,.086,.142,.212)+.44*drive;
    }
}

internal sealed partial class Raster {
    // Remove the original shoes and satchel under the deployed greaves.
    // The mask follows the same bank angle as the rig, including reversals.
    void CoverFlightBoots(double boots,double drop){
        double amount=Gestures.Ease(boots,.045,.25);
        if(amount<=0)return;
        double top=1010+bob+drop+266*(1-Gestures.Ease(boots,.16,.92));
        double cs=pinned?swingCos:1,sn=pinned?swingSin:0;
        double cx=pinned?pose.Grip.Pin.X:512,cy=pinned?pose.Grip.Pin.Y:708;
        double ux=pinned?joint.X:cx,uy=pinned?joint.Y:cy;
        for(int j=Math.Max(0,(int)((810-T)/unit));j<h;j++){
            double y=T+(j+.5)*unit-cy,x=L+.5*unit-cx;
            double u=ux+cs*x+sn*y,v=uy-sn*x+cs*y;
            for(int i=0;i<w;i++,u+=cs*unit,v-=sn*unit){
                if(v<top||u<275||u>(rig.Skin==1?958:740))continue;
                int k=j*w+i;
                Pixels[k]=Lerp(Pixels[k],0,(int)(256*amount*Smooth((v-top)/80)));
            }
        }
    }
    void ArmorFlightArt(DrawingContext c,FlightFrame air){
        AssembleSuit(c,air,SuitPhase.At(air),0);
    }
    void AssembleSuit(DrawingContext c,FlightFrame air,SuitPhase state,double charge){
        int skin=rig.Skin;
        double chest=state.Chest,boots=state.Boots,sleeves=state.Arms,helm=state.Helm,fins=state.Fins;
        double burn=state.Burn,drive=state.Drive,spark=state.Spark;
        double t=air.Age,bank=AirArmor.Bank(air),flash=AirArmor.Flash(air),drop=.81*pose.Knees;
        double brace=AirArmor.Brace(air);
        if(chest<=0)return;
        bool flying=air.Style==FlightStyle.Armor&&Imported==null;
        var view=flying?new AirView(air):default(AirView);
        if(Imported==null&&helm>.70){
            // Hide all three silhouettes, including hair, bows and wing tips,
            // as the lower cheek plates lock. Reverse when the face opens.
            int hide=(int)(256*Gestures.Ease(helm,.70,.93));
            if(hide==256)Array.Clear(Pixels,0,Pixels.Length);
            else for(int j=0;j<Pixels.Length;j++)Pixels[j]=Lerp(Pixels[j],0,hide);
            if(flying&&view.Turn>.0001){
                TurnSuit(c,skin,air,view,state);
                return;
            }
        }
        Place(c,512+pose.Lean,708+bob+drop);
        // Each bell swings out below the hip shield before ignition. It can
        // only fire once deployed, and follows the same hinge when stowing.
        double nozzle=Gestures.Ease(boots,.17,.91);
        if(nozzle>.001)for(int side=-1;side<=1;side+=2){
            int index=side==air.Side?1:0;
            var jet=flying?new VectorJet(air,view,index,burn):default(VectorJet);
            double thrust=(flying?jet.Power:burn*.92)*nozzle;
            double angle=flying?air.Side*jet.Angle:-side*.063;
            double offset=flying?jet.Y-1146:0;
            Place(c,side*(199+112*nozzle),304+134*nozzle+offset,
                nozzle*angle-side*.62*(1-nozzle),.735*nozzle);
            if(Imported==null)Thruster(c,skin,thrust,flash);
            JetPlume(c,skin,t,side<0?0:1,thrust,flash);
            c.Pop();
        }
        if(Imported!=null){
            // Keep an imported suit inside the window even at maximum bank.
            double size=Math.Min(805.0/Imported.PixelWidth,1250.0/Imported.PixelHeight);
            double iw=Imported.PixelWidth*size,ih=Imported.PixelHeight*size;
            // A custom suit is a single image without separable joints.
            double reveal=Gestures.Ease(chest,.28,.74);
            int fade=(int)(256*reveal);
            for(int k=0;k<Pixels.Length;k++)Pixels[k]=Lerp(Pixels[k],0,fade);
            c.PushOpacity(reveal);
            Place(c,0,38,0,.84+.16*chest,.94+.06*chest);
            c.DrawImage(Imported,new Rect(-iw/2,-ih/2,iw,ih));c.Pop();c.Pop();
        }else{
            if(helm<.93)CoverFlightBoots(boots,drop);
            for(int side=-1;side<=1;side+=2){
                double lead=.5+.5*side*bank;
                Place(c,0,0,0,side,1);
                FitFin(c,skin,t,fins,lead,burn,flash);
                FitGreave(c,skin,side,drop,lead,boots,drive,burn,flash,brace);
                FitBreastplate(c,skin,chest);
                c.Pop();
            }
            FitReactor(c,skin,t,chest,burn,flash);
            if(sleeves>.005)for(int side=-1;side<=1;side+=2){
                double lead=.5+.5*side*bank;
                Place(c,0,0,0,side,1);
                FitSleeve(c,skin,t,sleeves,lead,drive,charge,brace);
                c.Pop();
            }
        }
        if(charge>0){
            Place(c,0,98,0,charge);
            Shine(c,0,0,184,gems[skin]);Shine(c,0,0,110,"#FFFEE9");
            Spark(c,0,0,1.65,t*2,gems[skin]);c.Pop();
        }
        if(spark>.01){
            // Track the latches instead of flashing over the entire figure.
            double spread=(chest+boots+sleeves+helm+fins)*.2;
            double radius=159+267*spread;
            c.PushOpacity(spark);
            Shine(c,0,9,210,gems[skin]);
            Spark(c,0,9,spark*1.49,spread*.72,pearl[skin]);
            for(int i=0;i<6;i++){
                double angle=i*Math.PI/3+.36+spread*.82;
                Place(c,radius*Math.Cos(angle),radius*Math.Sin(angle),angle,spark);
                Place(c,0,0,0,air.Retracting?-1:1,1);
                Path(c,"M-94,0 L-6,-9 25,0 -6,9Z",gems[skin]);
                Spark(c,0,0,.74,angle,pearl[skin]);c.Pop();c.Pop();
            }
            c.Pop();
        }
        c.Pop();
        if(Imported==null)FitHelmet(c,skin,helm,burn,flash);
    }
}
}
