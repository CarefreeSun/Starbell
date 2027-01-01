using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.CompilerServices;

namespace Starbell {
internal struct Motion {
    public double Time,Wave,Blink,Breath,Drop,LeftEye,RightEye,Lean,Nod,Turn,Wind,Jump,Knees,Gaze,GazeY,Blush,Mouth,Bend,Lift;
    public double Carry,Swing,Rush,Surprise,Kick,Angle,PinWeight,Tuck,Reach;
    public double LeftShoulder,RightElbow,RightWrist;
    public Grip Grip;
    public Point SparkStart;
    public Cue Signal;
    public double SignalAge,SignalWeight;
    // Blend joint and expression controls, never two different sets of facial features.
    public void ContinueFrom(Motion old,double fraction){
        double k=1-Raster.Smooth(fraction);
        if(k<=0)return;
        Blink+=k*(old.Blink-Blink);Breath+=k*(old.Breath-Breath);
        LeftEye+=k*(old.LeftEye-LeftEye);RightEye+=k*(old.RightEye-RightEye);
        Lean+=k*(old.Lean-Lean);Nod+=k*(old.Nod-Nod);
        Turn+=k*(old.Turn-Turn);Wind+=k*(old.Wind-Wind);
        Jump+=k*(old.Jump-Jump);Knees+=k*(old.Knees-Knees);
        Gaze+=k*(old.Gaze-Gaze);GazeY+=k*(old.GazeY-GazeY);
        Blush+=k*(old.Blush-Blush);Mouth+=k*(old.Mouth-Mouth);
        Bend+=k*(old.Bend-Bend);Lift+=k*(old.Lift-Lift);
        Carry+=k*(old.Carry-Carry);Swing+=k*(old.Swing-Swing);Kick+=k*(old.Kick-Kick);
        Angle+=k*(old.Angle-Angle);Tuck+=k*(old.Tuck-Tuck);Reach+=k*(old.Reach-Reach);
        LeftShoulder+=k*(old.LeftShoulder-LeftShoulder);
        RightElbow+=k*(old.RightElbow-RightElbow);
        RightWrist+=k*(old.RightWrist-RightWrist);
        if(Grip.Zone==GripZone.None){
            Grip=old.Grip;PinWeight=k*old.PinWeight;
        }
        Rush+=k*(old.Rush-Rush);Surprise+=k*(old.Surprise-Surprise);
    }
}
internal sealed partial class Raster {
    public const double Width=1300,Height=1625;
    const double L=-138,T=-74;
    const int W=Rig.W,H=Rig.H;
    public WriteableBitmap Bitmap;
    public uint[] Pixels;
    int w,h;
    double unit;
    public Raster(int width){
        w=width;h=w*5/4;unit=Width/w;
        Bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
        Pixels=new uint[w*h];
    }
    internal static double Smooth(double k){k=Math.Max(0,Math.Min(1,k));return k*k*(3-2*k);}
    // Premultiplied BGRA, two independent 16-bit lanes.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Lerp(uint a,uint b,int t){
        unchecked {
            const uint m=0x00ff00ff;
            uint s=(uint)(256-t),v=(uint)t;
            return ((((a&m)*s+(b&m)*v)>>8)&m)|((((a>>8)&m)*s+((b>>8)&m)*v)&0xff00ff00);
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Sample(uint[] plane,double x,double y){
        int u=(int)(x*128),v=(int)(y*128);
        if((uint)u>=511*256 || (uint)v>=767*256)return 0;
        int k=(v>>8)*W+(u>>8);
        int dx=u&255;
        return Lerp(Lerp(plane[k],plane[k+1],dx),Lerp(plane[k+W],plane[k+W+1],dx),v&255);
    }
    double t,breath,tilt,bob,hair,skirt,wing,nod,pulse,drop;
    double headCos,headSin,swingCos,swingSin;
    Rig rig;
    Motion pose;
    public void Draw(Rig model, Motion f,Rig resting=null,double raised=1,bool covered=false){
        rig=model;pose=f;rig.Blink(Math.Max(f.Blink,f.LeftEye),Math.Max(f.Blink,f.RightEye));t=f.Time;drop=f.Drop;
        int lift=(int)(256*raised+.5);
        if(resting!=null)resting.Blink(Math.Max(f.Blink,f.LeftEye),Math.Max(f.Blink,f.RightEye));
        bool sleeping=rig.Kind==Pose.Sleep;
        breath=(Math.Sin(t*(sleeping?1.57:2.06)+.22*Math.Sin(t*.78))+.12*Math.Sin(t*3.9))*(sleeping?12:9)+f.Breath*18;
        bob=-f.Jump+(sleeping?10*Math.Sin(t*1.2):0);
        tilt=.014*Math.Sin(t*1.21)-.032*f.Wave+.021*drop+f.Turn;
        headCos=Math.Cos(tilt);headSin=Math.Sin(tilt);
        nod=-.86*breath+(sleeping?3*Math.Sin(t*1.24):0)+drop*54+f.Nod;
        hair=11*Math.Sin(t*1.78-.7)+f.Wind;
        skirt=6*Math.Sin(t*2.03-.8)+f.Wind*.48;
        wing=9*Math.Sin(t*2.25);
        pulse=Math.Sin(t*1.73);
        PrepareGrip();
        // A sealed suit still needs the live pivot for a catch. The opaque
        // helmet and shell replace the pilot, so skip resampling that layer.
        if(covered)return;
        int span=pinned?4:8;
        int k=0;
        for(int j=0;j<h;j++){
            double y=T+(j+.5)*unit;
            double gx=L+unit*.5;
            double sx,sy; Map(gx,y,out sx,out sy);
            for(int i=0;i<w;i+=span){
                double nx,ny;gx+=unit*span;Map(gx,y,out nx,out ny);
                double dx=(nx-sx)/span,dy=(ny-sy)/span;
                int n=Math.Min(span,w-i);
                for(int v=0;v<n;v++,sx+=dx,sy+=dy){
                    uint px=SampleBody(sx,sy);
                    if(model.Arm!=null && sx>90 && sx<515 && sy>355 && sy<800)px=Hand(px,sx,sy);
                    if(resting!=null&&sy>490)px=Transition(Sample(resting.Body,sx,sy),px,lift);
                    Pixels[k++]=px;
                }
                sx=nx;sy=ny;
            }
        }
    }
    // Torso and head have different pivots. The side locks, back hair, ribbons and skirt trail the torso.
    void LocalMap(double x,double y,out double sx,out double sy){
        double yy=y-bob;
        double z=x-512,az=Math.Abs(z);
        double head=1-Smooth((yy-525)/230);
        // The SP wings sit behind the shoulders. A head tilt must not tip
        // their ends or lever the whole character down when a wing is held.
        if(rig.Skin==2&&az>307)head*=1-Smooth((az-307)/127)*Smooth((yy-262)/108);
        double chest=Smooth((yy-500)/160)*(1-Smooth((yy-680)/275));
        double edge=Smooth((az-192)/190);
        double locks=edge*Smooth((yy-365)/405)*(1-Smooth((yy-930)/180));
        double hem=Smooth((yy-800)/185)*(1-Smooth((yy-1020)/102));
        double shift=head*(headSin*(395-yy)+(1-headCos)*z+6*pulse)+locks*hair+hem*skirt;
        double rise=head*(headSin*z+(1-headCos)*(yy-395)+nod)+chest*(-breath+drop*35)+hem*3*pulse*(z/366);
        if(rig.Kind==Pose.Sleep){
            rise=rise*(1-Smooth((yy-770)/260));
            shift*=1-Smooth((yy-835)/270);
        }else if(rig.Skin==2){
            double wingtip=Smooth((az-330)/175)*Smooth((yy-265)/130)*(1-Smooth((yy-680)/160));
            rise+=wingtip*wing;
            shift-=wingtip*z*.002*wing;
        }
        if(rig.Skin==1 && rig.Kind==Pose.Stand){
            double bag=Smooth((x-630)/127)*Smooth((yy-865)/195)*(1-Smooth((yy-1160)/100));
            shift+=bag*(pulse*5);
        }
        if(pose.Lean!=0||pose.Knees!=0){
            double upper=1-Smooth((yy-800)/645);
            shift+=upper*pose.Lean;
            rise+=upper*pose.Knees;
        }
        if(yy>990&&(pose.Lift!=0||pose.Bend!=0||pose.Knees!=0)){
            // Shift load through the knee. Keep the supporting sole planted even on a deep landing.
            double knee=Smooth((yy-990)/210)*(1-Smooth((yy-1200)/202));
            double lift=Math.Max(0,z<0?pose.Lift:-pose.Lift);
            double split=Smooth(az/52);
            shift+=Math.Sign(z)*split*(knee*(pose.Bend+pose.Knees*.21)+lift*.21*Smooth((yy-1130)/196));
            rise-=split*lift*Smooth((yy-1030)/345);
        }
        if(pose.Reach!=0&&yy>550&&yy<1120){
            // Ease the held sleeve up from its shoulder; keep the neckline and
            // the opposite arm free to move with the torso.
            double sleeve=Smooth((z*pose.Grip.Side-30)/151)*(1-Smooth((az-224)/108))
                *Smooth((yy-550)/250)*(1-Smooth((yy-950)/170));
            shift+=pose.Grip.Side*pose.Reach*sleeve*.45;
            rise-=pose.Reach*sleeve;
        }
        // In flight the raised forearm has its own elbow and wrist layer.
        // Carry its root with the shoulder and keep the cheek above it still.
        if(pose.LeftShoulder!=0&&z<0&&yy>490&&yy<924){
            double arm=Smooth((-z-60)/93)*(1-Smooth((-z-234)/111))
                *Smooth((yy-490)/135)*(1-Smooth((yy-744)/180));
            rise-=arm*pose.LeftShoulder;
            shift-=arm*.47*pose.LeftShoulder;
        }
        // The opposite sleeve runs from the shoulder to a bent elbow at the
        // side and in towards the hip. Leave both neckline and hem attached.
        if((pose.RightElbow!=0||pose.RightWrist!=0)&&z>12&&yy>595&&yy<1035){
            double arm=Smooth((z-12)/92)*(1-Smooth((z-244)/133))
                *Smooth((yy-595)/130)*(1-Smooth((yy-854)/181));
            double forearm=Smooth((yy-709)/127)*(1-Smooth((z-158)/111));
            shift+=arm*(pose.RightElbow+.32*pose.RightWrist*forearm);
            rise-=arm*(.49*pose.RightElbow+pose.RightWrist*forearm);
        }
        if(pose.Carry>0&&yy>1000){
            // The two shoes hang independently. Flex the knee, tuck the heel
            // and tip the shoe out as its leg rises. Leave the skirt attached.
            double lower=Smooth((yy-1035)/336);
            double side=z<0?-1:1;
            double split=Smooth(az/55);
            bool shoe=pose.Grip.Zone==GripZone.Foot;
            double free=shoe?Smooth((56-z*pose.Grip.Side)/112):1;
            double kick=.5+.5*side*pose.Kick;
            double bend=(16+(40+33*pose.Rush)*kick+pose.Tuck)*pose.Carry*free;
            double ankle=Smooth((yy-1190)/192);
            double foot=side*pose.Carry*(.07+.17*kick)*ankle*split*free;
            // At full extension the inverse map must never reach through the
            // gap into the other shoe. Keep the bag and long skirt panels loose.
            double leg=1-Smooth((az-171)/133);
            double spread=lower*free*(13+kick*28-11*side*pose.Swing)*pose.Carry
                +side*foot*(yy-1342);
            shift+=side*leg*Math.Min(az*.97,spread);
            rise-=leg*(lower*bend+foot*(z-side*113));
        }
        sx=x-shift-chest*.009*breath*z/9;
        sy=yy-rise;
    }
    double ca,sa,cb,sb;
    public void HandAngle(double angle,double wrist){
        ca=Math.Cos(angle);sa=Math.Sin(angle);cb=Math.Cos(wrist);sb=Math.Sin(wrist);
    }
    uint Hand(uint back,double x,double y){
        double u=x-rig.EX,v=y-rig.EY;
        double elbow=Smooth((rig.EY+8-y)/94);
        double rx=x+((ca-1)*u+sa*v)*elbow,ry=y+((ca-1)*v-sa*u)*elbow;
        u=rx-rig.WX;v=ry-rig.WY;
        double wrist=Smooth((rig.WY+23-ry)/54);
        double q=rx+((cb-1)*u+sb*v)*wrist,r=ry+((cb-1)*v-sb*u)*wrist;
        uint front=Sample(rig.Arm,q,r);
        int a=(int)(front>>24);
        if(a==0)return back;
        return front+Lerp(back,0,a+1);
    }
    void Glow(double cx,double cy,double rad,double alpha,bool sleep){
        int x0=Math.Max(0,(int)((cx-rad-L)/unit)),y0=Math.Max(0,(int)((cy-rad-T)/unit));
        int x1=Math.Min(w,(int)((cx+rad-L)/unit)+1),y1=Math.Min(h,(int)((cy+rad-T)/unit)+1);
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
            double u=((x+.5)*unit+L-cx)/rad,v=((y+.5)*unit+T-cy)/rad;
            double a=u-.19*v,b=v+.19*u;
            double d=sleep?Math.Min(Math.Max(Math.Abs(a)-.48,Math.Abs(Math.Abs(b)-.57)),Math.Max(Math.Abs(b)-.57,Math.Abs(.76*a+.64*b)))-.12:
                Math.Sqrt(Math.Abs(a)) + Math.Sqrt(Math.Abs(b))-.95;
            int j=y*w+x;
            double cover=Raster.Smooth(.5-d*rad/unit);
            double rim=Raster.Smooth(.5+(.14-d)*rad/unit);
            if(rim<=0)continue;
            var color=Lerp(sleep?0xff475177:0xffcd8745,sleep?0xffe2fcff:0xfffff5ab,(int)(256*cover));
            Pixels[j]=Lerp(Pixels[j],color,(int)(256*alpha*rim));
        }
    }
    public void Dream(double time){
        for(int i=0;i<3;i++){
            double fade=(time*.32+i/3.0)%1;
            Glow(816+166*fade+22*Math.Sin(fade*6.28),326-322*fade,37+35*fade,Math.Sin(fade*Math.PI),true);
        }
    }
    public void Sparkles(double age){
        for(int i=0;i<3;i++){
            double fade=(age*.95+i*.33)%1;
            Glow(125-i*53+19*Math.Sin(fade*6.28),606-i*33-130*fade,33+6*i,Math.Sin(fade*Math.PI)*Smooth(age*4),false);
        }
    }
    public void Publish(){
        Bitmap.WritePixels(new Int32Rect(0,0,w,h),Pixels,w*4,0);
    }
}
}
