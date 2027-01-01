using System;

namespace Starbell {
// Shared by the flight path, the front plates and the two plumes. Opening
// and closing use seconds rather than fractions of the monitor-dependent
// descent. A catch folds only parts that had actually been deployed.
internal struct SuitPhase {
    internal const double Locked=.276;
    internal const double Ignition=.282;
    internal const double FullSide=.55;
    internal double Chest,Boots,Arms,Helm,Fins,Burn,Drive,Spark;
    internal static SuitPhase At(FlightFrame air){
        double t=air.Age;
        var s=new SuitPhase{
            Chest=Gestures.Ease(t,.013,.132),
            Boots=Gestures.Ease(t,.046,.176),
            Arms=Gestures.Ease(t,.095,.236),
            Helm=Gestures.Ease(t,.145,Locked),
            Fins=Gestures.Ease(t,.195,.344)
        };
        double fire=Gestures.Ease(t,Ignition,.409);
        double brake=Gestures.Ease(air.Remaining,.095,.542);
        double lateral=Math.Tanh(Math.Abs(air.BodyVX)/828);
        double braking=Math.Tanh(Math.Max(0,-air.AY)/3250);
        double accel=Math.Tanh(Math.Abs(air.AX)/3000);
        double coast=.24+.55*lateral+.16*accel+.12*Math.Tanh(Math.Max(0,-air.BodyVY)/670);
        double impact=AirArmor.Flash(air);
        double protect=.46*(1-Gestures.Ease(air.UntilHit,.007,.132))+.71*impact;
        double recovery=air.Reacting?air.Severity*Gestures.Hold(air.HitAge,.083,.161,.185,.329):0;
        double light=Gestures.Hold(t,Ignition,.383,.422,.561);
        s.Drive=Gestures.Ease(t,.326,.565)*brake*(.18+.82*lateral)*(1-Math.Min(.89,protect));
        // Two distinct burns. The vertical jets briefly flare again to brake
        // the descent, then idle until the feet take the weight.
        double cushion=Gestures.Hold(air.Remaining,.035,.159,.226,.46);
        double reverse=braking*Gestures.Ease(air.Remaining,.02,.155);
        s.Burn=fire*Math.Min(1,(.095+brake*(coast-.095)+.46*cushion+.41*reverse)*(1-Math.Min(.85,protect))
            +.39*recovery+.69*light);
        s.Spark=.66*Gestures.Hold(t,.035,.101,.112,.19)+.48*light;
        if(!air.Retracting)return s;

        double u=air.RetractAge*(air.Caught?1.59:1);
        s.Burn*=1-Gestures.Ease(u,0,.083);
        s.Drive*=1-Gestures.Ease(u,0,.105);
        s.Fins*=1-Gestures.Ease(u,.071,.24);
        s.Helm*=1-(air.Caught?Gestures.Ease(air.RetractAge,.07,.141):Gestures.Ease(u,.139,.304));
        s.Arms*=1-Gestures.Ease(u,.21,.385);
        s.Boots*=1-Gestures.Ease(u,.278,.477);
        s.Chest*=1-Gestures.Ease(u,.35,.562);
        s.Spark=s.Spark*(1-Gestures.Ease(u,0,.062))+
            .46*s.Chest*Gestures.Hold(u,.19,.36,.395,.51);
        return s;
    }
}
}
