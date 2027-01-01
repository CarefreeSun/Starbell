using System;

namespace Starbell {
// Distances are measured on the 1024 x 1536 artboard. Turn only at path endpoints.
internal struct Gait {
    internal const double TurnIn=.32, TurnOut=.32, Period=.52, Stride=194;
    internal const int Steps=8;
    internal const double Duration=TurnIn+Period*Steps+TurnOut, Distance=(Steps-1)*Stride;
    internal double Travel,Phase,Energy,Bob,Lean,HeadLag;
    internal Foot Near,Far;
    internal struct Foot {
        public double X,Lift,Pitch;
        public bool Planted;
    }
    // The first and final feet are slightly staggered even when stopped in profile.
    // Contact points are shared by the swing immediately before and stance immediately after.
    static double Mark(int step,double stride,int steps){
        double offset=Math.Min(54,stride*.30);
        if(step<0)return -offset;
        if(step==0)return offset;
        if(step==steps-1)return (steps-1)*stride+offset;
        if(step==steps)return (steps-1)*stride-offset;
        return step*stride;
    }
    internal static double DurationFor(int steps){
        if(steps<2)throw new ArgumentOutOfRangeException("steps");
        return TurnIn+Period*steps+TurnOut;
    }
    internal static Gait At(double age,double scale=1,int steps=Steps){
        double duration=DurationFor(steps);
        double stride=Stride*scale;
        double f=Math.Max(0,Math.Min(steps,(age-TurnIn)/Period));
        int step=Math.Min(steps-1,(int)Math.Floor(f));
        double u=f-step;
        // Start with a half step and close with the other foot.
        double progress=step==0?.5*u*u:step==steps-1?steps-1-.5*(1-u)*(1-u):f-.5;
        double reach=.42+.58*Raster.Smooth(scale);
        double energy=Raster.Smooth(f/.88)*Raster.Smooth((steps-f)/.88)*reach;
        double a=u*2*Math.PI;
        // Short compression after landing, then rise smoothly as the hip passes the foot.
        double bob=energy*(9.6*Math.Cos(a-.79)-2.8);
        double start=Raster.Smooth((age-.10)/.22)*(1-Raster.Smooth(f/.52));
        double stop=Raster.Smooth((f-steps+.45)/.45)*(1-Raster.Smooth((age-duration+TurnOut)/.22));
        var gait=new Gait{Travel=progress*stride,Phase=f*Math.PI,Energy=energy,
            Bob=bob+6*start+4*stop,Lean=energy*11+start*6-stop*3,
            HeadLag=energy*(-3.4*Math.Cos(a-.32)-1.3*Math.Sin(a-.8))};
        // Each shoe is stationary during double support. Its toe drops at push-off,
        // then the heel leads on landing. Vertical clearance includes the toe radius.
        var fixedFoot=new Foot{X=Mark(step,stride,steps)-gait.Travel,Planted=true};
        double from=Mark(step-1,stride,steps),to=Mark(step+1,stride,steps);
        double t=Math.Max(0,Math.Min(1,(u-.062)/.875));
        double x=from+(to-from)*Raster.Smooth(t);
        double swing=Math.Sin(Math.PI*t);
        double flex=swing*swing*(step==0||step==steps-1?.78:1)*reach;
        double pitch=flex*(.08+.35*Math.Cos(Math.PI*t));
        var movingFoot=new Foot{
            X=x-gait.Travel,Planted=t<=0||t>=1,
            Lift=flex*(39+8*Math.Cos(Math.PI*t))+Math.Max(110*pitch,-34*pitch),
            Pitch=pitch
        };
        bool front=(step&1)==0;
        gait.Near=front?movingFoot:fixedFoot;
        gait.Far=front?fixedFoot:movingFoot;
        return gait;
    }
}
}
