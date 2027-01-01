using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    // All joints are local to the right-facing profile. The outer transform
    // handles the turn and pitch of the pilot and suit together.
    static void AirGreave(DrawingContext c,int skin,bool near,double boost,double t,double burn,double flash,
            double bend,double height){
        double cycle=Math.Sin(6*t+(near?0:1.6));
        double thigh=bend*(near?-.17-.74*boost+.051*cycle:.058+.28*boost-.049*cycle);
        double calf=bend*(near?.056+.54*boost-.059*cycle:.15+.61*boost+.06*cycle);
        double hip=near?604-72*bend:420+28*bend;
        Place(c,hip,947+(1-bend)*(29-.31*height),thigh);
        Plate(c,"M-64,-42 L58,-41 69,96 53,202 -47,216 -76,88Z",gun);
        Plate(c,"M-74,-9 L63,-31 87,91 45,162 -55,176 -89,97Z",near?shell:"#AAB7D4|#677697");
        Path(c,"M-51,23 L40,6 57,28 -42,93Z",pearl[skin]);
        // The ankle rolls under the shin as the leg tucks into the slipstream.
        Place(c,0,201,calf-thigh,.77+.23*bend,1+(1-bend)*(.258-.00256*height));
        Plate(c,"M-45,-11 L53,-24 46,167 117,209 129,249 72,268 -74,257 -90,209 -56,125Z",gun);
        Plate(c,"M-64,166 L15,159 68,201 126,222 129,248 53,257 -72,238 -83,202Z",near?shell:"#CBD4E6|#7383A5");
        Path(c,"M17,200 L106,232 73,243 -13,214Z",gold);
        Plate(c,"M-73,-5 L34,-60 78,9 54,103 10,193 -60,161 -91,86Z",near?shell:"#C9D2E6|#8391AE");
        Path(c,"M-68,18 L-18,50 -31,155 -54,141Z","#7C8BAD");
        Plate(c,"M52,7 L55,85 12,164 -2,46Z",gun);
        Path(c,"M42,39 L41,82 13,130 15,53Z",gems[skin]);
        Plate(c,"M-77,-38 L16,-89 92,-32 48,48 -12,75 -77,40Z");
        Path(c,"M-55,-28 L17,-69 70,-27 29,-32Z",pearl[skin]);
        Jewel(c,0,0,.69,skin);
        FlightLamp(c,0,0,0,.56,skin,burn,flash);
        c.Pop();c.Pop();
    }

    static void AirExhaust(DrawingContext c,int skin,FlightFrame air,AirView view,int i,double burn,double flash){
        var jet=new VectorJet(air,view,i,burn);
        Place(c,jet.X,jet.Y,jet.Angle,jet.Size);
        Thruster(c,skin,jet.Power,flash);
        JetPlume(c,skin,air.Age,i,jet.Power,flash);
        c.Pop();
    }

    static void AirFins(DrawingContext c,int skin,double boost,double t,double burn,double flash){
        Place(c,345,694,.24*(1-boost)+.055*Math.Sin(6*t),.79+.21*boost);
        Plate(c,"M-19,40 L-261,-110 -378,-314 -108,-164 26,-42Z",gun);
        Plate(c,"M-14,-15 L-206,-109 -364,-298 -151,-178Z");
        Path(c,"M-28,-43 L-223,-173 -143,-157Z",deep[skin]);
        Plate(c,"M-12,14 L-291,-24 -402,-112 -132,-96Z",pearl[skin]+"|"+gems[skin]+"|"+deep[skin]);
        Path(c,"M-90,-25 L-364,-99 -181,-75Z",pearl[skin]);
        Plate(c,"M-71,29 L-316,74 -220,1 -78,-6Z",deep[skin]+"|"+gems[skin]);
        Path(c,"M-95,24 L-272,55 -208,21Z",pearl[skin]);
        Path(c,"M-92,-88 L-247,-192 -156,-158Z",gems[skin]);
        FlightLamp(c,-231,-179,.61,.58,skin,burn,flash);
        FlightLamp(c,-279,-74,.24,.83,skin,burn,flash);
        c.Pop();
    }

    static void SideHull(DrawingContext c,int skin,double t,double burn,double flash){
        Plate(c,"M342,704 L435,612 562,573 669,642 683,762 614,842 654,951 747,1105 426,1143 244,1084 361,878Z",gun);
        Plate(c,"M405,651 L553,585 671,626 708,723 578,812 424,762Z");
        Plate(c,"M483,674 L653,655 673,709 573,765 491,735Z",gun);
        Path(c,"M511,688 L643,674 634,702 576,732Z",gems[skin]);
        Jewel(c,620,718,.87,skin);
        FlightLamp(c,620,718,-.14,.98+.07*Math.Cos(13*t),skin,burn,flash);
        Plate(c,"M435,792 L564,844 622,798 645,854 565,891 429,860Z",gold);
        Plate(c,"M409,847 L590,892 653,861 752,994 728,1115 526,1079 439,1127 246,1101Z");
        Plate(c,"M372,876 L509,916 522,1049 421,1127 184,1104 283,1006Z");
        Plate(c,"M394,917 L475,954 417,1034 266,1071Z",gun);
        Path(c,"M393,949 L445,961 390,1013 316,1032Z",gems[skin]);
        Path(c,"M556,921 L607,942 689,1084 592,1030Z",deep[skin]);
        Path(c,"M577,941 L605,954 642,1016Z",gems[skin]);
        Jewel(c,531,911,.69,skin);
        FlightLamp(c,531,911,.22,.55,skin,burn,flash);
    }
}
}
