using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    // All transforms below are right-facing. Mirror once, after rendering,
    // to keep the two sides identical even at fractional device pixels.
    void TurnSuit(DrawingContext c,int skin,FlightFrame air,AirView view,SuitPhase state){
        double t=air.Age,burn=state.Burn,flash=AirArmor.Flash(air);
        double q=view.Turn;
        double roll=Gestures.Ease(q,0,.36);
        int side=air.Side;
        if(pinned)c.Pop();
        double angle=view.Pitch+(1-roll)*(side*pose.Angle-AirArmor.FrontLean(air)*side);
        double x=view.Mid,y=750;
        if(pinned&&roll<1){
            var anchor=pose.Grip.Pin;
            double u=512-joint.X,v=750-joint.Y;
            x+=(1-roll)*side*(anchor.X+u*swingCos-v*swingSin-512);
            y+=(1-roll)*(anchor.Y+v*swingCos+u*swingSin-750);
        }
        reflectSuit=side<0&&q==1&&!air.Reacting&&!air.Caught;
        if(side<0&&!reflectSuit)Place(c,1024,0,0,-1,1);
        Place(c,x,y,angle,view.Scale);
        Place(c,-512,-750);
        double boost=state.Drive;
        double lead=view.Lead;
        double head=Raster.Smooth(q+.123*lead);
        double hip=Raster.Smooth(q-.112*lead);
        double flex=Gestures.Ease(hip,.09,.92);
        double drive=Math.Min(1,.11+.89*boost+.058*Math.Tanh(air.AX*side/2850));
        double floatY=(bob+.81*pose.Knees)*(1-roll);
        double lean=side*pose.Lean*(1-roll);
        double bank=side*AirArmor.Bank(air);
        double brace=AirArmor.Brace(air)*(1-q);
        // Engines hinge from the hip sockets to the backpack rails. The
        // trajectory sampler uses the same two sockets, including on turns.
        AirExhaust(c,skin,air,view,1,burn,flash);
        if(q<.88){
            for(int d=-1;d<=1;d+=2){
                double width=1-Gestures.Ease(q,d<0?.35:.09,.88);
                if(width<.005)continue;
                Place(c,512+lean-202*q,708+floatY,-q*.37,d*width,1-.22*q);
                FitFin(c,skin,t,state.Fins,.5+.5*d*bank,burn,flash);c.Pop();
            }
        }
        if(q>.15){
            double unfold=Gestures.Ease(q,.15,.91);
            Place(c,345,694,.24*(1-unfold),unfold,.61+.39*unfold);
            Place(c,-345,-694);
            AirFins(c,skin,drive,t,burn,flash);c.Pop();c.Pop();
        }
        AirExhaust(c,skin,air,view,0,burn,flash);

        // The legs trail the chest. Fold the far knee, then the near knee,
        // swinging the greaves through the turn about their hip pivots.
        for(int d=-1;d<=1;d+=2){
            double rise=boost*(29+93*(.5+.5*d*bank));
            if(hip<.097){
                Place(c,512+lean,708+floatY,0,d,1);
                FitGreave(c,skin,d*side,.81*pose.Knees,.5+.5*d*bank,1,boost,burn,flash,brace);
                c.Pop();
            }else{
                double bend=Gestures.Ease(flex,d<0?0:.058,d<0?.90:1);
                AirGreave(c,skin,d>0,drive,t,burn,flash,bend,rise);
            }
        }
        // The same shoulder and elbow pivots carry the fist from its
        // guard position through extension. Never blend two sets of hands.
        double guard=Gestures.Ease(q+.076*lead,.045,.91);
        double guardAngle=boost*(.24-1.29*(.5+.5*bank))+.15*brace;
        Place(c,725+lean-139*guard,686+floatY+37*guard,
            -guard*(.88+.48*drive)-.36*brace,1-.09*guard,1);
        Place(c,-213,22);
        Arm(c,skin,t,.62+.38*boost,(1-guard)*guardAngle-guard*(.12+.44*drive));
        c.Pop();c.Pop();
        double rib=Gestures.Ease(q,.04,.61);
        if(rib>0){
            Place(c,512,708,0,rib,1);
            Place(c,-512,-708);
            SideHull(c,skin,t,burn,flash);
            c.Pop();c.Pop();
        }
        double front=1-Gestures.Ease(q,.21,.82);
        if(front>.001){
            Place(c,512+lean+106*q,708+floatY);
            for(int d=-1;d<=1;d+=2){
                double width=(1-d*.58*q)*front;
                Place(c,0,0,0,d*width,1);
                FitBreastplate(c,skin,1);c.Pop();
            }
            Place(c,0,0,0,front,1);
            FitReactor(c,skin,t,1,burn,flash);
            c.Pop();c.Pop();
        }
        double pull=Raster.Smooth(q-.04*lead);
        double shoulder=.17+.56*drive+.035*Math.Sin(8*t);
        double wrist=boost*(.24-1.29*(.5-.5*bank))+.15*brace;
        Place(c,299+lean+151*pull,686+floatY+24*pull,shoulder*pull+.36*brace,-1+.07*pull,1-.07*pull);
        Place(c,-213,22);
        Arm(c,skin,t,(.62+.38*boost)*(1-pull)+.8*pull,wrist*(1-pull)+(-.25+.38*drive)*pull);
        c.Pop();c.Pop();

        // Turn the visor before the torso and look back down the flight
        // path as the shoulders square for braking.
        if(head<.83){
            double nodY=(bob+pose.Knees+nod)*(1-head);
            Place(c,512+lean+39*head+side*6*pulse*(1-head),374+nodY+7*head,
                side*tilt*(1-head)-.23*head,1-.045*head,1);
            FrontHelm(c,skin,1,burn,flash,head/.83,.5*(pose.LeftEye+pose.RightEye));c.Pop();
        }else ProfileHelm(c,skin,burn,flash,air);
        c.Pop();c.Pop();
        if(side<0&&!reflectSuit)c.Pop();
        if(pinned)PushGrip(c);
    }
}
}
