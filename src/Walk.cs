using System;
using System.Runtime.CompilerServices;

namespace Starbell {
internal sealed partial class Raster {
    // Use two-link inverse kinematics to take a step between fixed world-space contacts.
    struct LegChain {
        internal readonly double ax,ay,hx,hy,kx,ky;
        readonly double c,s,centre,thighX,calfX;
        readonly Profile art;
        public LegChain(Profile p,Gait g,Gait.Foot foot,bool near){
            art=p;
            double depth=near?1:-1;
            hx=512+depth*10;hy=966+g.Bob;
            ax=512+foot.X+depth*10;
            ay=1521-(p.Sole-p.Heel)-foot.Lift+(near?0:-5);
            double dx=ax-hx,dy=ay-hy;
            double length=Math.Sqrt(dx*dx+dy*dy);
            // Make full extension asymptotic instead of snapping at the reach limit.
            double lengthAtRest=1521-(p.Sole-p.Heel)-966+(near?0:-5);
            // Project the knee softly into the image plane. At rest both legs are long.
            double margin=lengthAtRest+4-length;
            double slack=.5*(margin+Math.Sqrt(margin*margin+9));
            double bend=.5*Math.Sqrt(slack*(2*length+slack))*(.72+.23*Smooth(foot.Lift/40));
            kx=(hx+ax)*.5+dy*bend/length;
            ky=(hy+ay)*.5-dx*bend/length;
            thighX=(kx-hx)/Math.Sqrt((kx-hx)*(kx-hx)+(ky-hy)*(ky-hy));
            calfX=(ax-kx)/Math.Sqrt((ax-kx)*(ax-kx)+(ay-ky)*(ay-ky));
            centre=p.Skin==0?657:p.Skin==1?642:675;
            c=Math.Cos(foot.Pitch);s=Math.Sin(foot.Pitch);
        }
        public Row At(double y){
            var row=new Row();
            double u=(y-hy)/(ky-hy),v=(y-ky)/(ay-ky);
            double knee=Smooth((y-ky+62)/124);
            double a=hx+(kx-hx)*u,b=kx+(ax-kx)*v;
            row.X=a+(b-a)*knee;
            double t=Smooth((y-ay+84)/58);
            row.Y=966+u*237+(1203+v*(art.Heel-1203)-966-u*237)*knee;
            double st=art.Knee+(row.Y-1203)*(art.Ankle-art.Knee)/(art.Heel-1203);
            double top=centre+(art.Knee-centre)*(row.Y-1126)/77;
            row.Source=top+(st-top)*knee;
            double pitch=art.Ankle+(row.X-ax)*c+(y-ay)*s;
            row.Source+=t*(pitch-row.Source);
            row.Y+=t*(art.Heel+(y-ay)*c-(row.X-ax)*s-row.Y);
            // Rotate the bands, stockings and contours with the limb, blending across joints.
            double oblique=thighX+(calfX-thighX)*knee;
            row.Slope=(1-t)*oblique*.78-t*s;
            row.Scale=(1-t)*Math.Sqrt(1-oblique*oblique*.84)+t*c;
            return row;
        }
        internal struct Row{
            internal double X,Y,Source,Slope,Scale;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public uint Pixel(uint[] plane,double x){
                double dx=x-X;
                if(dx < -125 || dx>183)return 0;
                return Sample(plane,Source+dx*Scale,Y+dx*Slope);
            }
        }
    }
    struct Swing {
        public double x,y,c,s;
        public Swing(double px,double py,double angle){
            x=px;y=py;c=Math.Cos(angle);s=Math.Sin(angle);
        }
        public uint Pixel(uint[] plane,double u,double v){
            u-=x;v-=y;
            return Sample(plane,x+c*u+s*v,y-s*u+c*v);
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Over(uint front,uint back){
        if(front==0)return back;
        int alpha=(int)(front>>24);
        return alpha==255?front:front+Lerp(back,0,alpha+1);
    }
    static uint Shade(uint pixel){
        return (pixel&0xff000000)|(Lerp(pixel,0,31)&0xffffff);
    }
    internal double ScreenCorrection;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Transition(uint a,uint b,int mix){
        if(a==b||mix==0)return a;
        if(mix>=256)return b;
        // Shorten the overlap for silhouettes and high-contrast details (eyes, shoe rims).
        int contrast=Math.Max(Math.Abs((int)(a>>24)-(int)(b>>24)),
            Math.Abs((int)((a>>8)&255)-(int)((b>>8)&255)));
        int sharp=Math.Min(256,Math.Max(0,3*mix-256));
        return Lerp(a,b,mix+(sharp-mix)*Math.Min(256,contrast*2)/256);
    }
    void TurnPose(Profile p,double turn,int dir){
        // Interleave the two views by articulation. The eyes turn first, then the
        // shoulders, and finally the feet. Both views share the same ground line.
        double t=Math.Max(0,Math.Min(1,turn/.288));
        double head=Smooth(t*1.56),shoulders=Smooth((t-.09)/.70);
        double settle=Math.Sin(t*Math.PI);
        double feetBase=p.Skin==2?16:12;
        for(int j=0;j<h;j++){
            double y=T+unit*(j+.5);
            double crown=1-Smooth((y-445)/300), hem=Smooth((y-735)/650);
            double twist=crown*head+(1-crown)*shoulders;
            double toSide=Smooth((turn-.146+.032*crown-.032*hem)/.092);
            if(toSide>=1)continue;
            int mix=(int)(toSide*256+.5);
            // Close the stance towards the side pose. Keep the visible shoe
            // centred over its contact instead of translating the entire foot.
            double close=Smooth((turn-.055)/.204)*hem;
            double widen=1+.05*(twist-.5)+.41*close;
            double centre=512+(p.Skin==2?25:18)*(1-hem);
            double offset=(twist-.5)*(crown*38+12)*(1-hem)+close*22;
            double sy=y-feetBase-(7*(1-hem)*settle);
            int k=j*w+(dir<0?w-1:0);
            for(int i=0;i<w;i++,k+=dir){
                double x=L+unit*(i+.5)-ScreenCorrection*dir;
                double sx=(x-512-offset)*widen+centre;
                uint quarter=Sample(p.Turn,sx,sy+.017*settle*crown*(sx-512));
                Pixels[k]=Transition(quarter,Pixels[k],mix);
            }
        }
    }
    static uint Contact(double x,double y,Gait.Foot foot,double depth){
        double u=(x-foot.X-540-depth)/110,v=(y-1518)/14;
        double a=1-u*u-v*v;
        if(a<=0)return 0;
        int alpha=(int)(a*a*55*(1-.85*Smooth(foot.Lift/50)));
        return (uint)(alpha<<24);
    }
    internal void WalkFrame(Profile p,double age,int dir,double time,double scale=1,int steps=Gait.Steps){
        double duration=Gait.DurationFor(steps);
        double turn=Math.Min(age,duration-age);
        if(turn<=.113){TurnPose(p,turn,dir);return;}
        var g=Gait.At(age,scale,steps);
        var front=new LegChain(p,g,g.Near,true);var back=new LegChain(p,g,g.Far,false);
        // The arm opposite the support leg leads; the hand and hem trail the
        // shoulder and settle as the last step closes.
        double arm=-Math.Cos(g.Phase-.21)*g.Energy;
        var near=new Swing(p.ShoulderX,p.ShoulderY,-.59+arm*.35);
        var far=new Swing(722,814,.72-arm*.34);
        double wrist=-.084*g.Energy*Math.Sin(g.Phase-.59);
        double shoulderRoll=g.Energy*Math.Sin(g.Phase-.24);
        double trailing=g.Energy*(7*Math.Sin(g.Phase*2-.94)+4*Math.Cos(g.Phase-.5));
        double flutter=p.Skin==2?g.Energy*(.013*Math.Sin(g.Phase*2-.24)+.011*Math.Sin(time*3.1)):0;
        double tilt=.009*Math.Sin(time*2)+g.Energy*.009*Math.Sin(g.Phase*2-.9);
        double skirtMotion=8*g.Energy*Math.Cos(g.Phase-.53);
        double air=6*Math.Sin(time*2.1);
        double blinkTime=(age+1.62)%3.68;
        double blink=Smooth(blinkTime/.087)*Smooth((.241-blinkTime)/.121)*Smooth((turn-.30)/.24);
        double x0=p.Hip-512;
        double baseY=1521-p.Sole+g.Bob;
        for(int j=0;j<h;j++){
            double y=T+unit*(j+.5);
            var leg1=front.At(y);var leg2=back.At(y);
            double yy=y-baseY;
            double head=1-Smooth((yy-530)/230);
            double locks=Smooth((yy-317)/455);
            double swing=Smooth((yy-805)/290);
            double chest=Smooth((yy-513)/170)*(1-Smooth((yy-734)/238));
            double dx=x0-head*(g.Lean+tilt*(397-yy))-swing*skirtMotion+chest*shoulderRoll*5;
            double dy=yy-head*(air*.4+g.HeadLag)+chest*shoulderRoll*2.5;
            int k=j*w+(dir<0?w-1:0);
            for(int i=0;i<w;i++,k+=dir){
                double x=L+(i+.5)*unit-ScreenCorrection*dir;
                uint pixel=0;
                if(y>982+g.Bob){
                    pixel=Over(leg1.Pixel(p.Leg,x),Shade(leg2.Pixel(p.Leg,x)));
                    if(y>1504)pixel=Over(pixel,Over(Contact(x,y,g.Near,10),Contact(x,y,g.Far,-10)));
                }
                if(yy<1160){
                    double sx=x+dx;
                    double sy=dy-head*tilt*(sx-p.Hip);
                    double edge=Smooth((465-sx)/300);
                    sx+=edge*locks*(trailing+air);
                    sy+=edge*(trailing*1.08-air*.82);
                    if(flutter!=0&&sx<400&&yy>300&&yy<770){
                        double tip=edge*Smooth((yy-300)/105)*Smooth((770-yy)/115);
                        sy+=flutter*tip*(400-sx);
                        sx-=flutter*tip*(yy-670);
                    }
                    sy+=swing*skirtMotion*(sx-p.Hip)*.002;
                    if(p.Skin==1){
                        double flowers=Smooth((sx-625)/170)*Smooth((yy-543)/180);
                        sy-=flowers*trailing*.6;
                    }
                    uint core=Sample(p.Upper,sx,sy);
                    if(blink>0&&sy>315&&sy<520&&sx>570)core=p.Lid(core,sx,sy,blink);
                    if(p.Near!=null && yy>650 && yy<1145){
                        if(sx>399)pixel=Over(far.Pixel(p.Far,sx,sy),pixel);
                        double flex=Smooth((sy-843)/146);
                        double hand=sx+(sy-845)*flex*wrist;
                        core=Over(near.Pixel(p.Near,hand,sy-(sx-p.ShoulderX)*flex*wrist),core);
                    }
                    pixel=Over(core,pixel);
                }
                Pixels[k]=pixel;
            }
        }
        if(turn<.271)TurnPose(p,turn,dir);
    }
}
}
