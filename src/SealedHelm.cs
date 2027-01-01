using System;
using System.Windows.Media;

namespace Starbell {
internal sealed partial class Raster {
    const string ceramicShade="#B9C7DC|#7C90B3|#535D83",visorBlack="#252D49|#090F22|#374059";

    // The temple pivots about the same luminous bearing in both views.
    // The antenna first swings up, then a separate lower guard locks it.
    static void Temple(DrawingContext c,int skin,double hinge,double burn,double flash){
        Place(c,0,0,.53*(1-hinge),1,.53+.47*hinge);
        Plate(c,"M-59,-32 L-9,-115 81,-206 158,-299 129,-123 53,22Z",gun);
        Plate(c,"M-49,-31 L3,-122 153,-301 93,-133 27,-5Z");
        Path(c,"M-22,-69 L17,-117 115,-246 24,-98Z","#FFFFFF");
        Path(c,"M20,-45 L136,-267 88,-130Z",gold);
        Path(c,"M57,-44 L140,-220 104,-101Z",gems[skin]);
        c.Pop();
        Plate(c,"M-57,-69 L4,-96 71,-44 77,24 39,97 -24,111 -80,35Z",gun);
        Plate(c,"M-34,61 L66,13 53,93 8,165 -9,105Z");
        Path(c,"M8,134 L3,77 47,43Z",ceramicShade);
        Plate(c,"M-74,-35 L-9,-84 53,-40 37,23 -6,75 -65,40Z");
        Plate(c,"M-50,-14 L-6,-58 32,-20 15,25 -9,49 -46,17Z",gun);
        Jewel(c,-8,-6,.61,skin);
        FlightLamp(c,-8,-6,-.16,.55,skin,burn,flash);
    }

    // The sensor glass is opaque. A separate luminous aperture can narrow
    // on impact without exposing the pilot behind the faceplate.
    static void Aperture(DrawingContext c,int skin,double lit,double burn,double flash,double squint){
        Plate(c,"M13,5 L204,-105 222,-79 184,7 81,55 24,45Z",visorBlack);
        Path(c,"M44,44 L170,-13 205,-72 177,0 83,46Z",deep[skin]);
        if(lit<=.001)return;
        c.PushOpacity(lit);
        Place(c,27,21,-.454,1,1-.52*Raster.Smooth(squint));
        Path(c,"M-4,-10 L127,-26 195,-48 150,9 29,25Z",deep[skin]+"|"+gems[skin]);
        Path(c,"M-4,-9 L128,-23 185,-39 139,1 17,15Z",gems[skin]);
        Path(c,"M9,-5 L160,-25 108,-5 24,7Z",pearl[skin]);
        Place(c,96,-7,0,1,.39);
        Shine(c,0,0,98+34*burn,jetAura[skin]);c.Pop();
        FlightLamp(c,63,-3,-.11,.46+.16*burn,skin,burn,flash);
        c.Pop();c.Pop();
    }

    // A three-quarter turn exposes more of the near temple and the rear
    // of the shell. Near and far halves still meet at the moving bridge.
    static void FrontHelm(DrawingContext c,int skin,double helm,double burn,double flash,double yaw=0,double squint=0){
        double hinge=Gestures.Ease(helm,0,.54);
        double hood=Gestures.Ease(helm,.08,.52);
        double latch=Latch(helm),mask=Gestures.Ease(helm,.31,.78);
        double jaw=Gestures.Ease(helm,.38,.81),lit=Gestures.Ease(helm,.70,.95);
        double edge=Gestures.Ease(yaw,.54,1);
        double x=112*yaw+79*edge;
        c.PushOpacity(Gestures.Ease(helm,0,.18));
        double cover=Gestures.Ease(hood,.08,.58);
        if(hood>.001){
            c.PushOpacity(cover);
            Place(c,0,-105*(1-hood),0,.59+.41*hood,.56+.44*hood);
            Plate(c,"M-251,-1 L-242,-121 -155,-213 -57,-246 57,-246 155,-213 242,-121 251,-1 0,-31Z");
            for(int d=-1;d<=1;d+=2){
                Place(c,0,0,0,d,1);
                Path(c,"M28,-241 L146,-204 220,-129 91,-159Z","#FFFFFF");
                Path(c,"M109,-191 L187,-148 238,-81 237,-18 204,-52 164,-142Z",ceramicShade);
                Path(c,"M46,-213 L137,-185 171,-139 129,-164Z",gun);c.Pop();
            }
            c.Pop();c.Pop();
        }
        if(mask>.001){
            c.PushOpacity(Gestures.Ease(mask,0,.22));
            // A sliding shutter behind the two cheek plates closes the visor.
            Place(c,0,-103*(1-mask),0,.81+.19*mask,mask);
            Plate(c,"M-254,-73 L-151,-134 0,-96 151,-134 254,-73 225,114 83,213 0,240 -83,213 -225,114Z",visorBlack);
            c.Pop();
            Place(c,0,255,0,1,jaw);
            Plate(c,"M-111,-101 L119,-103 113,15 0,51 -110,8Z",gun);
            Path(c,"M-96,0 L0,23 92,0 0,39Z",gold);c.Pop();
            c.Pop();
        }
        for(int d=-1;d<=1;d+=2){
            bool near=d<0;
            double width=near?1+.18*yaw+.088*edge:1-.52*yaw-.26*edge;
            Place(c,x,0,0,d*width,1);
            if(mask>.001){
                Place(c,0,-92*(1-mask),0,1,mask);
                Aperture(c,skin,lit,burn,flash,squint);c.Pop();
            }
            if(hood>.001){
                c.PushOpacity(cover);
                Place(c,0,-117*(1-hood)+5*latch,0,.62+.38*hood,.47+.53*hood);
                Plate(c,"M-3,-103 L106,-159 189,-169 257,-222 223,-87 35,9 -4,-18Z");
                Path(c,"M15,-80 L140,-143 231,-191 211,-129 49,-38Z",gun);
                Path(c,"M21,-74 L213,-167 192,-139 62,-76Z",gems[skin]);
                Path(c,"M33,-17 L222,-111 206,-89 39,-3Z",gold);
                Path(c,"M12,-103 L120,-157 154,-157 46,-107Z","#FFFFFF");
                c.Pop();c.Pop();
            }
            if(jaw>.001){
                // Upper cheek hinges in from the side as the jaw rises.
                c.PushOpacity(Gestures.Ease(jaw,0,.21));
                double spread=1-jaw;
                Place(c,131*spread-6*latch,76*spread,.33*spread,.44+.56*jaw,.64+.36*jaw);
                Plate(c,"M44,77 L161,18 239,-74 228,91 161,179 55,225 15,161Z");
                Path(c,"M82,82 L159,33 210,-20 176,65 99,116Z","#FFFFFF");
                Path(c,"M102,124 L172,68 222,-13 205,82 133,163 83,180Z",ceramicShade);
                Plate(c,"M146,106 L211,29 190,92 119,148Z",gun);
                Path(c,"M152,105 L196,56 177,92 142,122Z",gems[skin]);
                Plate(c,"M-3,62 L49,40 93,88 114,169 48,231 -4,242Z",gun);
                Path(c,"M49,69 L80,95 102,163 66,194 84,151Z",ceramicShade);
                Path(c,"M40,91 L69,108 M44,114 L75,131 M48,139 L78,154",null,"#0D1123",9);
                Path(c,"M50,204 L113,151 105,176 47,226Z",gold);
                c.Pop();c.Pop();
            }
            c.Pop();
        }
        if(jaw>.001){
            Place(c,x,236*(1-jaw),0,(1-.22*yaw)*jaw,jaw);
            Plate(c,"M0,24 L49,82 62,183 0,243 -62,183 -49,82Z");
            Path(c,"M0,33 L39,81 54,179 0,232Z",ceramicShade);
            Path(c,"M-46,103 L0,147 46,103 28,168 0,198 -28,168Z",gun);
            Path(c,"M-23,148 L0,167 23,148 0,185Z",gems[skin]);c.Pop();
        }
        if(hood>.001){
            c.PushOpacity(cover);
            Place(c,x,-116*(1-hood),0,(1-.20*yaw)*(.48+.52*hood),.48+.52*hood);
            Plate(c,"M0,-290 L83,-180 59,-50 0,31 -59,-50 -83,-180Z");
            Path(c,"M0,-275 L75,-176 54,-62 0,12Z",ceramicShade);
            Path(c,"M-64,-165 L0,-259 0,-195 -46,-103Z","#FFFFFF");
            Plate(c,"M0,-197 L51,-100 0,-5 -51,-100Z",gun);
            Jewel(c,0,-99,1,skin);
            FlightLamp(c,0,-99,0,.77,skin,burn,Math.Max(latch,flash));c.Pop();c.Pop();
        }
        Place(c,267+53*(1-hinge)-24*yaw,7-36*(1-hinge),0,
            (.50+.5*hinge)*(1-.76*yaw-.22*edge),.56+.44*hinge);
        Temple(c,skin,hinge,burn,flash);c.Pop();
        Place(c,-267-53*(1-hinge)+127*yaw+45*edge,7-36*(1-hinge),-.28*yaw-.15*edge,
            -(.50+.5*hinge)*(1+.20*yaw),.56+.44*hinge);
        Temple(c,skin,hinge,burn,flash);c.Pop();
        c.Pop();
    }

    static void ProfileHelm(DrawingContext c,int skin,double burn,double flash,FlightFrame air){
        double pace=Math.Tanh(Math.Abs(air.BodyVX)/805);
        double dive=Math.Tanh(air.BodyVY/680);
        // Rotate on the neck bearing rather than at the tip of the visor.
        // The helmet keeps looking ahead when the torso pitches into thrust.
        Place(c,546,381+7*dive,-.06-.21*pace+.07*dive);
        Plate(c,"M-172,123 L74,142 42,286 -144,272Z",gun);
        Path(c,"M-106,220 L38,241 33,254 -92,240Z",gold);
        Plate(c,"M-263,31 L-251,-123 -161,-212 -51,-244 88,-233 182,-183 246,-89 248,14 209,169 147,220 -27,182 -178,136Z",visorBlack);
        Plate(c,"M-261,-4 L-270,-99 -174,-208 -45,-249 88,-235 198,-176 240,-87 124,-101 -42,-73 -153,45Z");
        Path(c,"M-186,-178 L-51,-235 81,-224 155,-177 -10,-198Z","#FFFFFF");
        Path(c,"M-254,-85 L-141,-175 35,-161 -101,-87 -161,25Z",ceramicShade);
        Path(c,"M-103,-185 L47,-166 125,-126 21,-141Z",gun);
        Plate(c,"M-243,-47 L-129,-121 -60,-9 -125,89 -250,129 -208,63Z",gun);
        Plate(c,"M-241,69 L-75,13 -54,162 -171,165 -247,127 -173,95Z");
        Path(c,"M-175,122 L-82,77 -120,138Z",deep[skin]);
        Place(c,233,-6,-.079,-1.27,1.16);
        Aperture(c,skin,1,burn,flash,flash);
        c.Pop();
        Plate(c,"M-59,-187 L63,-154 195,-99 256,-113 222,-17 46,-75 -18,-108Z");
        Path(c,"M-26,-160 L41,-146 190,-83 212,-46 43,-96Z",gun);
        Path(c,"M-8,-149 L48,-134 162,-89 59,-116Z",gems[skin]);
        Path(c,"M8,-106 L214,-43 214,-27 54,-80Z",gold);
        Plate(c,"M-54,-54 L77,3 166,50 145,153 67,202 -48,164 -90,91Z");
        Path(c,"M-31,-25 L60,20 119,51 34,23Z","#FFFFFF");
        Path(c,"M-49,31 L26,104 138,105 71,191 -39,155Z",ceramicShade);
        Plate(c,"M-53,7 L59,86 18,114 -42,75Z",gun);
        Path(c,"M-36,32 L36,85 8,88 -30,62Z",gems[skin]);
        Plate(c,"M97,92 L225,23 250,79 224,161 156,215 84,175Z",gun);
        Path(c,"M108,119 L151,99 M107,143 L156,121 M112,166 L157,145",null,"#8493AE",9);
        Path(c,"M59,187 L169,165 198,189 149,217Z",gold);
        Plate(c,"M225,11 L265,55 248,145 183,222 142,191 178,76Z");
        Path(c,"M227,28 L257,60 241,142 185,209 200,160Z",ceramicShade);
        Path(c,"M187,144 L251,78 241,129 190,176Z",gun);
        Path(c,"M207,132 L241,99 230,126 202,151Z",gems[skin]);
        Plate(c,"M65,-248 L185,-203 268,-114 242,6 214,-49 141,-109Z");
        Path(c,"M91,-226 L172,-192 222,-137 160,-116Z",ceramicShade);
        Plate(c,"M166,-136 L264,-244 240,-152 278,-98 246,-9Z");
        Place(c,232,-93,-.34,.62,1.06);
        Jewel(c,0,0,.94,skin);
        FlightLamp(c,0,0,-.12,.76,skin,burn,flash);c.Pop();
        Place(c,-95,10,-.43,-1.32,1);
        Temple(c,skin,1,burn,flash);
        c.Pop();c.Pop();
    }
}
}
