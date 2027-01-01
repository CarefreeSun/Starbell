using System;
using System.Windows;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    // The colour stops stay constant so Ink and Path can reuse frozen resources.
    static readonly string[] jetAura={"#B951FFDC","#BBFF8AB9","#BC76C6FF"};
    static readonly string[] jetEdge={
        "#CFCCFFF3|#D34FFBD5|#9212BBD6|#003CA8FF",
        "#D5FFE7C6|#DAFF9EAE|#9CE74DA2|#00AE5AFA",
        "#D1E1FCFF|#D18BCDFF|#9A6A74FF|#008336FB"
    };
    static readonly string[] jetCore={
        "#FFFFFFEB|#FFF8FFF4|#D382FFED|#1051FBFF",
        "#FFFFFFE4|#FFFFF6DC|#F8FFC799|#1AFF89C1",
        "#FFFFFEFF|#FFF1FFFF|#E2ACFFFF|#157490FF"
    };
    static void FlightLamp(DrawingContext c,double x,double y,double angle,double size,int skin,double burn,double flash){
        double light=.32+.68*burn;
        Place(c,x,y,angle,size*(.76+.24*light+.28*flash));
        Shine(c,0,0,69+37*light,jetAura[skin]);
        Place(c,0,0,0,1,.18);
        Shine(c,0,0,96+47*light,gems[skin]);
        if(flash>.005)Shine(c,0,0,163*Math.Sqrt(flash),"#F6FFDB95");
        c.Pop();
        Path(c,"M-74,0 L-10,-5 0,-23 8,-5 95,0 8,5 0,21 -9,5Z","#FFFFFB");
        c.Pop();
    }

    // The nozzle lip is the origin. The bell swivels with the jet, keeping
    // the bright throat attached even when the exhaust shortens abruptly.
    static void Thruster(DrawingContext c,int skin,double burn,double flash){
        Plate(c,"M-63,-126 L50,-135 71,-58 56,-9 37,0 -49,0 -67,-13 -79,-44Z",gun);
        Plate(c,"M-72,-121 L43,-133 80,-67 43,-41 -63,-54Z");
        Path(c,"M-58,-103 L-30,-115 -17,-66 -43,-70Z M37,-111 L66,-70 47,-61Z","#8799B8");
        Path(c,"M-60,-38 L54,-30 50,-19 -56,-24Z",gems[skin]);
        Path(c,"M-56,-19 L48,-14 50,-6 -54,-11Z",gold);
        c.DrawEllipse(Ink(deep[skin]),Edge(line,5),new Point(0,-3),55,13);
        c.DrawEllipse(Ink(gems[skin]),null,new Point(),47,5+6*burn);
        if(flash>0)Shine(c,0,-25,93*flash,"#F7FFBD6A");
    }

    static void JetPlume(DrawingContext c,int skin,double t,int i,double burn,double flash){
        if(burn<.008)return;
        double phase=2.37*i+31*t;
        double flutter=.035*Math.Sin(phase)+.021*Math.Cos(1.73*phase);
        double stretch=.21+.77*burn+flutter;
        double sway=.041*Math.Sin(phase*.6)+.017*Math.Sin(phase*1.9);
        c.PushOpacity(Math.Min(1,2.3*burn));
        Place(c,0,0,0,.89+.14*burn,stretch);
        Place(c,0,129,0,.68,1.35);
        Shine(c,0,0,184,jetAura[skin]);
        c.Pop();
        // The coloured mantle drifts around a short, almost stationary white
        // core. Separate filaments respond to the slower shear at the edge.
        Place(c,0,0,sway);
        Path(c,"M-47,-4 C-101,98 -46,161 -50,244 L-30,207 Q-42,271 0,382 "+
            "Q48,239 38,169 L57,222 Q49,170 73,108 Q82,49 48,-4Z",jetEdge[skin]);
        Path(c,"M-51,16 Q-98,76 -59,178 L-66,123 Q-46,164 -48,212 Q-36,107 -51,16Z "+
            "M59,54 Q99,119 51,232 L62,180 42,212 Q81,133 59,54Z",jetEdge[skin]);
        Place(c,0,0,-1.44*sway,1,1-.06*Math.Sin(phase-.85));
        Path(c,"M-41,-3 Q-59,41 -27,136 L-37,108 C-17,191 -47,202 0,321 "+
            "L15,207 25,232 Q13,176 36,122 L28,142 Q61,45 41,-3Z",jetCore[skin]);
        Path(c,"M-31,0 Q-30,59 -8,93 L-20,133 0,206 21,132 9,93 Q35,55 30,0Z","#FFFFFA");
        Path(c,"M0,199 L10,225 0,263 -11,225Z","#D6FFFFFF");
        c.Pop();c.Pop();
        // High-pressure bands form near the throat. As the gas expands the
        // bands travel downstream and fade, with no per-frame geometry keys.
        for(int n=0;n<2;n++){
            double u=(t*3.65+n*.5+.33*i)%1;
            Place(c,0,27+212*u,.04*Math.Cos(phase),1-.42*u,Math.Sin(u*Math.PI));
            Path(c,"M-65,-7 Q-14,25 65,-7 Q-11,45 -65,-7Z","#9CF3FFFF");
            c.Pop();
        }
        for(int n=0;n<7;n++){
            double u=(t*(2.44+.16*(n%3))+.618*n+i*.29)%1;
            double side=(n%2==0?1:-1);
            double x=side*(49+(41+18*Math.Sin(4*n))*u+16*Math.Sin(7*u+n));
            double size=Math.Sin(Math.PI*u)*(.66+.42*burn);
            Place(c,x,21+332*u,-side*(.14+.16*Math.Cos(6*u+n)),size);
            if(n%3==1){
                Shine(c,0,0,34,jetAura[skin]);
                Path(c,"M-14,0 L-4,-4 0,-26 4,-4 14,0 4,4 0,22 -4,4Z",pearl[skin]);
            }else Path(c,"M0,-34 L6,8 0,21 -6,8Z",n%3==0?gems[skin]:pearl[skin]);
            c.Pop();
        }
        c.Pop();
        FlightLamp(c,0,2,0,1.04,skin,burn,flash);
        c.Pop();
    }
}
}
