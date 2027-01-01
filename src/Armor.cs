using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
namespace Starbell {
internal sealed partial class Raster {
    const string shell="#FFFEF9|#E0EBF7|#95A5C0",gun="#53597C|#2D324E|#191F36",line="#332F4C",gold="#FFEDAB|#D1924E";
    static readonly string[] gems={"#60FFE2","#FF90C1","#75BFFF"};
    static readonly string[] deep={"#167D87","#BC496D","#4553B6"};
    static readonly string[] pearl={"#F7FFEE","#FFF1DF","#EFEEFF"};
    internal static BitmapSource Imported;
    internal static string ArmorFile {get{return System.IO.Path.Combine(Storage.Folder,"looks","armor.png");}}
    internal static void LoadArmor(){
        try{Imported=File.Exists(ArmorFile)?Theme.ReadPic(ArmorFile):null;}catch{Imported=null;}
    }
    static void Plate(DrawingContext c,string shape,string color=shell){Path(c,shape,color,line,7);}
    static void Jewel(DrawingContext c,double x,double y,double size,int skin){
        Place(c,x,y,0,size);
        Plate(c,"M0,-72 L51,-4 0,72 -51,-4Z",gold);
        Path(c,"M0,-51 L34,-5 0,46 -34,-5Z",deep[skin]+"|"+gems[skin],line,4);
        Path(c,"M-31,-5 L0,-46 0,15Z",pearl[skin]);c.Pop();
    }
    // Half of the suit is drawn in a local space with its origin at the centre of the chest.
    static void Leg(DrawingContext c,int skin){
        Plate(c,"M21,360 L151,345 141,551 164,691 58,735 34,561Z",gun);
        Plate(c,"M36,607 L154,592 189,685 174,779 137,806 33,807 17,760 55,676Z",gun);
        Plate(c,"M44,683 L153,665 181,732 164,780 33,778 16,747Z");
        Plate(c,"M24,490 L132,457 196,494 138,694 80,738 45,692Z");
        Path(c,"M44,526 L80,593 79,715 51,679Z","#7C8BAD");
        Path(c,"M171,506 L103,645 94,597 108,534Z",deep[skin]);
        Path(c,"M167,489 L104,617 131,506Z",gems[skin]);
        Plate(c,"M18,408 L102,374 167,424 148,508 81,569 26,508Z");
        Path(c,"M28,428 L98,390 145,423 92,412Z",pearl[skin]);
        Jewel(c,92,469,.72,skin);
        Path(c,"M44,755 L82,725 143,737 161,757 101,744Z",gold);
    }
    static void FrameWing(DrawingContext c,int skin,double t,double k){
        Place(c,290,9,(1-k)*.83+.06*Math.Sin(t*5));
        Plate(c,"M-13,30 L74,-292 199,-478 187,-274 77,-39 35,63Z",gun);
        Plate(c,"M40,-89 L92,-303 195,-463 121,-202Z");
        Path(c,"M52,-7 L216,-365 158,-158 87,-22Z",pearl[skin]+"|"+gems[skin]+"|"+deep[skin],line,6);
        Path(c,"M65,-29 L190,-308 92,-44Z",pearl[skin]);
        Plate(c,"M40,25 L235,-227 202,-69 99,36Z",deep[skin]+"|"+gems[skin]);
        Path(c,"M81,2 L218,-201 143,-49Z",pearl[skin]);
        Plate(c,"M16,74 L194,18 280,91 166,94 140,128Z");
        Path(c,"M128,55 L189,41 253,82Z",gems[skin]);
        c.Pop();
    }
    static void Arm(DrawingContext c,int skin,double t,double extend,double elbow=double.NaN){
        Place(c,213,-22,(1-extend)*.32-.125*extend+.04*Math.Sin(t*4));
        Plate(c,"M-25,5 L76,10 111,162 64,276 -42,208 -50,71Z",gun);
        Plate(c,"M-73,15 L-38,-72 71,-103 128,-57 183,62 62,101 -16,60Z");
        Path(c,"M-47,-53 L69,-92 109,-58 42,-43 17,-7Z","#FFFFFF");
        Plate(c,"M60,-54 L119,-17 158,44 48,75Z",gun);
        Path(c,"M70,-20 L110,0 134,34 64,51Z",gems[skin]);
        Plate(c,"M-16,5 L46,17 68,97 -8,77Z",gold);
        if(double.IsNaN(elbow))elbow=2.05*Gestures.Hold(t,2.25,2.98,3.57,3.97);
        Place(c,50,147,elbow);Place(c,-50,-147);
        Plate(c,"M-1,215 L107,225 130,366 92,419 8,405 -18,354Z",gun);
        Path(c,"M21,390 L19,344 53,289 M54,402 L60,337 M86,410 L100,338",null,"#8E91AF",6);
        Plate(c,"M-29,143 L84,98 143,148 106,311 57,349 -23,288Z");
        Plate(c,"M-23,158 L51,113 92,139 42,190Z",gun);
        Path(c,"M2,160 L51,123 78,137 39,170Z",gems[skin]);
        Path(c,"M111,161 L135,144 99,304 56,336 33,288Z","#7D8BAB");
        Plate(c,"M76,188 L172,75 137,229 86,270Z",gems[skin]+"|"+deep[skin]);
        Path(c,"M-11,272 L52,313 93,288 58,336Z",gold);
        c.Pop();c.Pop();c.Pop();
    }
    static void Torso(DrawingContext c,int skin){
        Plate(c,"M-2,-99 L155,-62 217,13 157,157 125,222 244,306 321,446 137,441 -4,480Z",gun);
        Plate(c,"M-5,208 L185,179 250,282 340,393 256,467 101,409 -8,470Z");
        Plate(c,"M50,242 L140,159 202,196 259,368 136,420Z",gun);
        Path(c,"M139,199 L191,213 237,349 200,328Z",gems[skin]);
        Path(c,"M262,394 L320,389 258,450 209,433Z",gold);
        Plate(c,"M-5,203 L92,169 145,235 97,386 -2,473Z");
        Path(c,"M12,242 L110,222 90,357 18,417Z","#7F8DA6");
        Path(c,"M25,268 L55,279 33,378Z",gems[skin]);
        Plate(c,"M-3,-65 L136,-91 200,-12 161,109 56,175 -4,145Z");
        Path(c,"M26,61 L157,-26 173,11 149,96 58,146Z","#A6B6CF");
        Plate(c,"M-3,4 L181,-82 162,-9 20,97Z",gun);
        Path(c,"M35,15 L149,-47 136,-14 31,67Z",gems[skin]);
        Plate(c,"M-4,141 L126,96 115,175 42,224 -5,198Z",gold);
        Path(c,"M0,151 L116,112 102,158 21,185Z",line);
    }
    static void Reactor(DrawingContext c,int skin,double t){
        Plate(c,"M0,-119 L71,-65 58,71 0,148 -58,71 -71,-65Z",gun);
        Jewel(c,0,9,1.31,skin);Jewel(c,0,196,.71,skin);
        Path(c,"M0,249 L48,301 0,458 -48,301Z",shell,line,6);
        Path(c,"M0,288 L23,309 0,401 -23,309Z",deep[skin]);
        Shine(c,0,8,82+17*Math.Cos(t*7),gems[skin]);
    }
    void Suit(DrawingContext c,double t){
        int skin=rig.Skin;
        string light=gems[skin];
        double power=Gestures.Hold(t,.03,.61,5.42,6.38);
        // The wardrobe and ambient versions hover locally. Run the same
        // mechanical sequence more slowly without moving the desktop window.
        double torso=Gestures.Hold(t,.36,.83,5.64,6.07);
        c.PushOpacity(power*.86);
        c.DrawEllipse(null,Edge(light,8),new Point(512,1462),404*power,52*power);
        c.DrawEllipse(null,Edge("#B0FFFEE0",4),new Point(512,1462),470*power,65*power);
        c.Pop();
        if(Imported!=null&&torso>0){
            double scale=Math.Min(1040.0/Imported.PixelWidth,1450.0/Imported.PixelHeight);
            double ww=Imported.PixelWidth*scale,hh=Imported.PixelHeight*scale;
            int blend=(int)(256*torso);
            for(int i=0;i<Pixels.Length;i++)Pixels[i]=Lerp(Pixels[i],0,blend);
            c.PushOpacity(torso);
            c.DrawImage(Imported,new Rect(512-ww*.5,1510+bob-hh,ww,hh));c.Pop();
        }else if(Imported==null&&torso>0){
            var state=new SuitPhase{
                Chest=torso,Boots=Gestures.Hold(t,.54,1.02,5.37,5.9),
                Arms=Gestures.Hold(t,.79,1.25,5.17,5.62),
                Helm=Gestures.Hold(t,.98,1.49,4.95,5.38),
                Fins=Gestures.Hold(t,1.20,1.76,4.71,5.15),
                Drive=.7*Gestures.Hold(t,1.72,2.42,4.04,4.59),
                Burn=Gestures.Hold(t,1.53,1.95,4.45,4.8)*(.52+.41*Gestures.Hold(t,1.52,1.99,2.24,2.68)+
                    .33*Gestures.Hold(t,4.05,4.39,4.55,4.74)),
                Spark=.64*(Gestures.Hold(t,.56,.83,.88,1.23)+Gestures.Hold(t,5.37,5.6,5.68,5.92))
            };
            var frame=new FlightFrame{Age=t,Retracting=t>4.67};
            double charge=Gestures.Hold(t,2.38,3.17,3.59,4.16);
            AssembleSuit(c,frame,state,charge);
        }
        for(int i=0;i<24;i++){
            double p=(t*(.56+.075*(i%5))+.618*i)%1;
            double x=512+(i%2==0?1:-1)*(319+165*Math.Sin(18*i+.44)+86*Math.Sin(t*3+i));
            double y=1490-p*1415;
            double s=power*Math.Sin(Math.PI*p);
            if(i%4==0)Spark(c,x,y,s*.93,t*.67,light);
            else if(s>.012){
                Place(c,x,y,.26*Math.Cos(t+i),s);
                Shine(c,0,0,48,light);Path(c,"M-10,0 L0,-55 10,0 0,23Z",pearl[skin]+"|"+light);c.Pop();
            }
        }
        double flash=Gestures.Hold(t,.22,.48,.53,.81)+Gestures.Hold(t,5.66,5.93,5.96,6.14);
        if(flash>0){
            c.PushOpacity(.84*flash);Shine(c,512,697,500,light);Shine(c,512,697,261,"#FFFEF2");
            Spark(c,512,697,3*flash,.04,light);c.Pop();
        }
        if(t>3.57&&t<4.47){
            double e=(t-3.57)/.90,travel=1-(1-e)*(1-e);
            c.PushOpacity(Math.Sin(e*Math.PI));
            for(int j=0;j<10;j++){
                double angle=.62831853*j+.14*e,radius=60+travel*(j%2==0?523:445);
                if(Math.Sin(angle)<-.80)continue;
                Place(c,512+radius*Math.Cos(angle),766+radius*Math.Sin(angle),angle,1.2-e*.52);
                Path(c,"M-190,0 Q-45,-5 8,-18 L64,0 8,18Z",light);
                Path(c,"M-81,0 L8,-9 54,0 8,9Z",pearl[skin]);c.Pop();
            }
            c.Pop();
        }
        if(t>1.6&&t<2.45){
            double p=(t-1.6)/.85;
            c.PushOpacity(Math.Sin(p*Math.PI));
            c.DrawEllipse(null,Edge(light,11),new Point(512,703),561*p,561*p);c.Pop();
        }
    }
}
}
