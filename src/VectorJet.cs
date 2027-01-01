using System;
using System.Windows;

namespace Starbell {
// One transform for the gimbal, the hot plume and the smoke still drifting
// behind the moving window. Angles are measured from the downward axis in
// the right-facing rig, then reflected with the entire suit.
internal struct VectorJet {
    internal readonly double X,Y,Angle,Size,Power;
    internal VectorJet(FlightFrame a,AirView view,int index,double burn){
        double turn=view.Turn;
        double fold=Gestures.Ease(turn,0,.94);
        int side=index==0?-1:1;
        double steer=a.Side*Math.Tanh(a.AX/3200);
        double along=a.Side*Math.Tanh(a.BodyVX/650);
        double fall=Math.Tanh(a.BodyVY/900);
        double decel=Math.Tanh(Math.Max(0,-a.AY)/3100);
        double flare=Gestures.Hold(a.Remaining,.04,.17,.295,.52);
        double spread=.067+.148*flare+.056*decel;
        // The front pair swings down during braking. On a bank, the far
        // engine travels behind the hips and the near one clears the wing.
        double upright=along*.174+.32*steer-side*spread;
        double cruise=1.51*along+.30*steer+.19*fall-.54*decel;
        double axis=upright+(cruise-upright)*turn-side*.133*turn;
        Angle=axis-view.Pitch;
        X=512+side*311+fold*((index==0?217:300)-(512+side*311));
        Y=1146+fold*((index==0?806:928)-1146)-28*flare;
        Size=.735+fold*(index==0?.265:.045);
        double diff=Math.Tanh(.64*along+.94*steer)*(1-.55*turn);
        Power=burn*(.907-.093*side*diff);
    }
    internal Point Project(FlightFrame a,AirView view,double age,double w,double h){
        // Ejected gas continues along the orientation at emission. Moving
        // faster lengthens the wake without moving the attachment point.
        double outflow=Size*(51+Power*46+age*(565+Power*807));
        double x=X-512-outflow*Math.Sin(Angle),y=Y-750+outflow*Math.Cos(Angle);
        double co=Math.Cos(view.Pitch),si=Math.Sin(view.Pitch);
        double px=view.Mid-512+view.Scale*(co*x-si*y);
        double py=824+view.Scale*(si*x+co*y);
        return a.Position+new Vector(w*(.5+a.Side*px/Raster.Width),h*py/Raster.Height);
    }
}
}
