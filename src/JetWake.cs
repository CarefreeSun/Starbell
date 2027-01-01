using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal partial class Animator {
    internal void PreviewWake(DrawingContext context){
        if(Flying&&host.Check)JetWake.Paint(context,flight,air,D.Look,host.Pet.Width,host.Pet.Height);
    }
}
// The two exhaust streams are sampled in desktop space. Reconstructing their
// short history from the flight path makes the trail independent of frame rate.
// Old gas keeps drifting after a wall strike; it never flips with the suit.
internal static class JetWake {
    const double life=.208;
    const int count=21;
    static readonly Color[] hue={Color.FromRgb(15,228,186),Color.FromRgb(255,104,145),Color.FromRgb(91,147,255)};
    static readonly Color[] hot={Color.FromRgb(163,255,222),Color.FromRgb(255,209,133),Color.FromRgb(166,251,255)};
    struct Ember {
        internal Point Where;
        internal Vector Normal;
        internal double Radius,Burn;
    }
    static bool Enabled(FlightFrame a){
        return a.Style==FlightStyle.Armor&&!a.Retracting&&Raster.Imported==null&&a.Remaining>.01&&a.Age>SuitPhase.Ignition;
    }
    internal static Rect Bounds(FlightPath path,FlightFrame a,double width,double height){
        if(!Enabled(a))return Rect.Empty;
        Rect box=Rect.Empty;
        for(int i=0;i<count;i++){
            double dt=life*i/(count-1);
            if(dt>=a.Age)break;
            var f=path.At(a.Age-dt);var view=new AirView(f);
            double burn=AirArmor.Burn(f);
            if(Gestures.Ease(view.Turn,.38,.81)*burn<.004)continue;
            for(int n=0;n<2;n++){
                var jet=new VectorJet(f,view,n,burn);
                box.Union(jet.Project(f,view,dt,width,height));
            }
        }
        if(box.IsEmpty)return box;
        box.Inflate(.23*width,.23*width);
        // Resize in coarse increments to avoid recreating a layered window
        // surface for every single additional pixel of travel.
        double bw=Math.Min(path.Work.Width,64*Math.Ceiling(box.Width/64));
        double bh=Math.Min(path.Work.Height,64*Math.Ceiling(box.Height/64));
        double left=Math.Max(path.Work.Left,Math.Min(path.Work.Right-bw,Math.Floor(box.X+(box.Width-bw)/2)));
        double top=Math.Max(path.Work.Top,Math.Min(path.Work.Bottom-bh,Math.Floor(box.Y+(box.Height-bh)/2)));
        return new Rect(left,top,bw,bh);
    }
    static Point Edge(Ember e,double k){return e.Where+e.Normal*(k*e.Radius);}
    static void Ribbon(DrawingContext c,Ember[] line,int first,int end,double spread,double bias,Color pigment,double opacity){
        Point from=line[first].Where,to=line[end].Where;
        if((to-from).LengthSquared<1)return;
        var shape=new StreamGeometry();
        using(var g=shape.Open()){
            g.BeginFigure(Edge(line[first],bias+spread),true,true);
            for(int j=first+1;j<=end;j++)g.LineTo(Edge(line[j],bias+spread),true,true);
            for(int j=end;j>=first;j--)g.LineTo(Edge(line[j],bias-spread),true,true);
        }
        shape.Freeze();
        var paint=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=from,EndPoint=to};
        double strength=0;
        for(int j=first;j<=end;j++)strength=Math.Max(strength,line[j].Burn);
        var clear=Color.FromArgb(0,pigment.R,pigment.G,pigment.B);
        paint.GradientStops.Add(new GradientStop(first==0?pigment:clear,0));
        paint.GradientStops.Add(new GradientStop(pigment,.24));
        paint.GradientStops.Add(new GradientStop(clear,1));
        paint.Opacity=opacity*strength;paint.Freeze();
        c.DrawGeometry(paint,null,shape);
    }
    static void Stream(DrawingContext c,Ember[] line,int first,int end,int skin,double clock){
        if(end-first<2)return;
        for(int j=first;j<=end;j++){
            Vector v=line[Math.Min(end,j+1)].Where-line[Math.Max(first,j-1)].Where;
            if(v.LengthSquared<.00001)v=new Vector(-1,0);
            v.Normalize();
            line[j].Normal=new Vector(-v.Y,v.X);
        }
        Ribbon(c,line,first,end,1.86,0,hue[skin],.082);
        Ribbon(c,line,first,end,1.29,0,hue[skin],.18);
        Ribbon(c,line,first,end,.80,0,hue[skin],.78);
        Ribbon(c,line,first,end,.48,.06,hot[skin],.94);
        Ribbon(c,line,first,end,.195,.042,Colors.White,.95);
        Ribbon(c,line,first,end,.057,-1.02,hot[skin],.89);
        Ribbon(c,line,first,end,.048,.93,Colors.White,.76);
        var paint=new SolidColorBrush(hot[skin]);paint.Freeze();
        for(int i=0;i<9;i++){
            double t=(clock*4.91+.381966*i)%1;
            double x=first+(end-first-1)*t;
            int j=(int)x;
            double side=(i%2==0?1:-1)*(1.07+1.5*t);
            Point p=Edge(line[j],side),q=Edge(line[j+1],side);
            p+=(q-p)*(x-j);
            double r=Math.Max(.7,line[j].Radius*.115);
            Vector tail=q-p;
            if(tail.LengthSquared>.01){
                tail.Normalize();tail*=Math.Min(12,6*r);
                c.PushOpacity(Math.Sin(Math.PI*t)*line[j].Burn);
                c.DrawLine(new Pen(paint,1.22*r),p,p+tail);
                c.DrawEllipse(Brushes.White,null,p,r,r);
                c.Pop();
            }
        }
    }
    internal static void Paint(DrawingContext c,FlightPath path,FlightFrame a,int skin,double width,double height){
        if(!Enabled(a))return;
        c.PushClip(new RectangleGeometry(path.Work));
        c.PushOpacity(Gestures.Ease(a.Remaining,.01,.165));
        var line=new Ember[count];
        for(int nozzle=1;nozzle>=0;nozzle--){
            int first=-1,lastSide=0;
            for(int i=0;i<=count;i++){
                double t=i/(double)(count-1),dt=life*t;
                var f=path.At(a.Age-dt);
                var view=new AirView(f);
                var jet=new VectorJet(f,view,nozzle,AirArmor.Burn(f));
                double emit=Gestures.Ease(view.Turn,.38,.81)*jet.Power;
                if(first>=0&&(i==count||emit<.004||f.Side!=lastSide)){
                    Stream(c,line,first,i-1,skin,a.Age+nozzle*.31);
                    first=-1;
                }
                if(i==count||emit<.004)continue;
                if(first<0)first=i;
                lastSide=f.Side;
                double noise=Math.Sin(37*f.Age+nozzle*4.12+13*t)+.57*Math.Cos(75*f.Age);
                double radius=width*(nozzle==0?.062:.044)*Math.Sqrt(emit)*(1-t)*(.98+.12*noise);
                line[i]=new Ember{Where=jet.Project(f,view,dt,width,height),Radius=radius,Burn=emit*(1-t)};
            }
        }
        c.Pop();c.Pop();
    }
}
}
