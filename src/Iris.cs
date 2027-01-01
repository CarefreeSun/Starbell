using System;
using System.Runtime.CompilerServices;
namespace Starbell {
internal sealed partial class Raster {
    // Map per pixel after the head transform. An eight-pixel body span is
    // almost a whole iris at the smallest desktop size.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    uint SampleBody(double sx,double sy){
        if(sy>380 && sy<486 && rig.Kind==Pose.Stand && (pose.Gaze!=0 || pose.GazeY!=0))
            return SampleIris(sx,sy);
        return Sample(rig.Body,sx,sy);
    }

    // Lash and lower-lid contours every ten artwork pixels, from the outer
    // corner to the inner. The three standing costumes share these landmarks.
    static readonly double[] eyeTopL={450,434,423,416,411,409,409,410,412,416,429,448};
    static readonly double[] eyeBaseL={450,464,475,481,484,484,484,481,479,475,466,448};
    static readonly double[] eyeTopR={437,425,418,412,409,406,406,407,410,415,424,440};
    static readonly double[] eyeBaseR={437,455,466,475,479,481,482,482,482,478,470,440};
    static void EyeBounds(bool left,double x,out double top,out double bottom){
        double u=(x-350)*.1;
        int i=Math.Max(0,Math.Min(10,(int)u));
        double[] t=left?eyeTopL:eyeTopR,b=left?eyeBaseL:eyeBaseR;
        double k=u-i;
        top=t[i]+k*(t[i+1]-t[i]);
        bottom=b[i]+k*(b[i+1]-b[i]);
    }

    uint SampleIris(double sx,double sy){
        uint raw=Sample(rig.Body,sx,sy);
        bool left=sx<512;
        double x=left?sx:1026-sx,y=left?sy:sy+24;
        if(x<=350 || x>=460)return raw;
        double shut=Math.Max(pose.Blink,left?pose.LeftEye:pose.RightEye);
        if(shut>=.34)return raw;
        double top,bottom;
        EyeBounds(left,x,out top,out bottom);
        double mask=Smooth(Math.Min(y-top,bottom-y)/4)*(1-Smooth(shut/.34));
        if(mask==0)return raw;

        // Slide the original iris and highlights together under a stationary
        // lid. Fade each side independently when a blink or wink begins.
        double open=1-Smooth(shut/.55);
        double dx=open*Math.Max(-24,Math.Min(24,pose.Gaze))*(left?.82:-.82);
        double dy=open*Math.Max(-15,Math.Min(15,pose.GazeY));
        double u=x-dx,v=y-dy*.9;
        double visible=Smooth((y-top)/5);
        double weight=Smooth((456-u)/4)*Smooth((u-370)/4);
        u=Math.Max(362,Math.Min(454,u));
        EyeBounds(left,u,out top,out bottom);

        // In places hidden by the painted lids, complete the narrow rim and
        // shade the exposed sclera. Never sample a lash as part of the iris.
        double pupil=(u-412)/40,py=(v-443)/47;
        double shadow=Smooth((top+6-v)/11)*Smooth((1-pupil*pupil)/.25);
        double irisBottom=485-14*pupil*pupil;
        double pen=Smooth((1-pupil*pupil-py*py)/.19);
        bottom=Math.Min(bottom+1,irisBottom);
        double rim=pen*Smooth((v-bottom+5)/5);
        double fill=Smooth((bottom-v+1)/3);
        double side=pen*Smooth((u-449)/6);
        rim=Math.Max(rim,side);
        v=Math.Max(top+2,Math.Min(bottom-2,v));
        uint tex=Sample(rig.Body,left?u:1026-u,left?v:v-24);
        uint white=Lerp(0xffd6cdd5,0xfffefbfc,(int)(256*Smooth((y-416)/38)));
        tex=Lerp(tex,0xff2b2447,(int)(256*shadow));
        tex=Lerp(tex,0xff44395f,(int)(223*rim));
        weight*=fill;
        double strength=Smooth((Math.Abs(dx)+Math.Abs(dy))/6);
        uint result=Lerp(white,tex,(int)(weight*256));
        result=Lerp(0xff39253b,result,(int)(256*visible));
        return Lerp(raw,result,(int)(256*mask*strength));
    }
}
}