using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal enum GripZone { None, Crown, Cheek, Sleeve, Waist, Foot, Fringe }

// Pin is the local position of the pointer. Material is the artwork coordinate
// under it at mouse-down, before the window moves or the pose changes.
internal struct Grip {
    public Point Pin,Material;
    public GripZone Zone;
    public int Side {get{return Material.X<512?-1:1;}}
    public static Grip At(double u,double v,Raster frame=null){
        var pin=Raster.OnCanvas(u,v);
        var p=frame==null?pin:frame.SourceAt(pin);
        double x=p.X-512,y=p.Y,side=Math.Abs(x);
        GripZone zone;
        if(y<290)zone=GripZone.Crown;
        else if(y<578)zone=side<227?GripZone.Cheek:side<335?GripZone.Crown:GripZone.Fringe;
        else if(y>=1100&&side<212)zone=GripZone.Foot;
        else if(side>292)zone=GripZone.Fringe;
        else if((side>126&&y<1030)||(x<-26&&y<694))zone=GripZone.Sleeve;
        else zone=GripZone.Waist;
        return new Grip{Pin=pin,Material=p,Zone=zone};
    }
}

internal sealed partial class Raster {
    bool pinned;
    Point joint;
    internal static Point OnCanvas(double u,double v){return new Point(L+Width*u,T+Height*v);}
    internal Point SourceAt(Point pin){
        if(rig==null||rig.Kind!=Pose.Stand)return pin;
        double sx,sy;Map(pin.X,pin.Y,out sx,out sy);
        return new Point(sx,sy);
    }

    // Invert the local deformation at a single point per frame. Rotation alone
    // would still let breathing, lifting a heel or tilting the head slip the grip.
    Point SolveLocal(Point material){
        double x=material.X,y=material.Y+bob;
        for(int i=0;i<8;i++){
            double u,v,ux,vx,uy,vy;
            LocalMap(x,y,out u,out v);
            double a=material.X-u,b=material.Y-v;
            if(a*a+b*b<.000001)break;
            LocalMap(x+1,y,out ux,out vx);LocalMap(x,y+1,out uy,out vy);
            ux-=u;uy-=u;vx-=v;vy-=v;
            double det=ux*vy-uy*vx;
            double dx=det>.16?(a*vy-b*uy)/det:a,dy=det>.16?(b*ux-a*vx)/det:b;
            double step=Math.Min(1,90/Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy))));
            x+=step*dx;y+=step*dy;
        }
        return new Point(x,y);
    }
    Point Project(double x,double y){
        Vector v=SolveLocal(new Point(x,y))-joint;
        return pose.Grip.Pin+new Vector(v.X*swingCos-v.Y*swingSin,v.X*swingSin+v.Y*swingCos);
    }
    // Use the furthest tips of each silhouette. Only soften the last few
    // degrees when a fast reversal would carry a wing or lock beyond the window.
    void AllowTip(double x,double y,ref double limit){
        Point q=Project(x,y);
        double arm=pose.Grip.Pin.Y-q.Y;
        if(Math.Abs(arm)<80)return;
        double sign=Math.Sign(arm*pose.Angle);
        double room=sign>0?L+Width-q.X:q.X-L;
        if(room>=33)return;
        double excess=room<3?18-room:(33-room)*(33-room)/60;
        limit=Math.Min(limit,Math.Max(0,Math.Abs(pose.Angle)-excess/Math.Abs(arm)));
    }
    void PrepareGrip(){
        pinned=pose.PinWeight>0&&pose.Grip.Zone!=GripZone.None;
        if(!pinned)return;
        Point pin=pose.Grip.Pin;
        joint=pin+pose.PinWeight*(SolveLocal(pose.Grip.Material)-pin);
        swingCos=Math.Cos(pose.Angle);swingSin=Math.Sin(pose.Angle);
        if(Math.Abs(pose.Angle)>.005){
            double limit=Math.Abs(pose.Angle);
            if(rig.Skin==2){
                AllowTip(10,397,ref limit);AllowTip(1014,397,ref limit);
                AllowTip(6,753,ref limit);AllowTip(1018,753,ref limit);
            }
            AllowTip(27,830,ref limit);AllowTip(982,830,ref limit);
            AllowTip(138,410,ref limit);AllowTip(886,410,ref limit);
            AllowTip(213,190,ref limit);AllowTip(909,190,ref limit);
            if(limit<Math.Abs(pose.Angle)){
                double angle=Math.Sign(pose.Angle)*limit;
                swingCos=Math.Cos(angle);swingSin=Math.Sin(angle);
            }
        }
        // Flex a little further instead of clipping the lower sole. A held
        // shoe is already pinned and only its opposite knee may move.
        if(pose.Carry>.05&&pose.Grip.Zone!=GripZone.Foot&&pose.Grip.Material.Y<1035){
            double low=Math.Max(Project(359,1524).Y,Project(603,1524).Y);
            double room=T+Height-low;
            if(room<24){
                double extra=room<0?12-room:(24-room)*(24-room)/48;
                pose.Tuck+=Math.Min(76,extra/pose.Carry);
            }
        }
    }
    void Map(double x,double y,out double sx,out double sy){
        if(pinned){
            double u=x-pose.Grip.Pin.X,v=y-pose.Grip.Pin.Y;
            x=joint.X+swingCos*u+swingSin*v;
            y=joint.Y-swingSin*u+swingCos*v;
        }
        LocalMap(x,y,out sx,out sy);
    }
    // Vector details (mouth, rosy cheeks and visual cues) use the forward
    // transform, exactly inverse to the texture sampler's Map.
    void PushGrip(DrawingContext c){
        Point p=pose.Grip.Pin;
        c.PushTransform(new MatrixTransform(swingCos,swingSin,-swingSin,swingCos,
            p.X-swingCos*joint.X+swingSin*joint.Y,p.Y-swingSin*joint.X-swingCos*joint.Y));
    }
}
}