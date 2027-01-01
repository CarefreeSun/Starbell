using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
// Joint references for the three side illustrations. Work in portrait coordinates throughout.
internal sealed class Profile {
    internal readonly uint[] Upper,Leg,Near,Far,Turn;
    internal readonly uint[] AirUpper,Bouquet;
    internal readonly int Skin;
    internal readonly double Hip,Knee,Ankle,Heel,Sole,ShoulderX,ShoulderY;
    const int W=Rig.W,H=Rig.H;
    public Profile(Rig rig){
        Skin=rig.Skin;Turn=new Rig(Skin,Pose.Turn).Body;Upper=rig.Body;Leg=new uint[W*H];
        Hip=new[]{597,577,612}[Skin];Knee=new[]{677,664,696}[Skin];
        Ankle=new[]{712,695,722}[Skin];Heel=new[]{1395,1410,1395}[Skin];Sole=new[]{1511,1504,1496}[Skin];
        ShoulderX=Skin==0?550:560;ShoulderY=Skin==0?770:810;
        string[] skirts={
            "M 0,1125 L 431,1125 439,1090 468,1101 500,1108 506,1103 557,1113 562,1106 607,1107 606,1093 654,1098 657,1103 710,1109 737,1102 810,1100 1024,1100",
            "M 0,1110 L 424,1110 442,1069 492,1080 498,1077 555,1087 565,1085 622,1088 629,1086 694,1081 714,1071 805,1100 1024,1100",
            "M 0,1146 L 461,1146 471,1110 504,1117 514,1106 575,1121 605,1116 609,1099 653,1104 681,1094 691,1060 714,1061 725,1098 731,1102 742,1117 810,1130 1024,1130"
        };
        uint[] skirt=Mask(skirts[Skin]+" L 1024,1536 0,1536 Z");
        // A clean forward shoe is shared between the two legs so both soles meet the same baseline.
        int first=Skin==1?1106:1128;
        for(int j=first/2;j<H;j++)
            for(int i=(int)Hip/2;i<W;i++)Leg[j*W+i]=Upper[j*W+i];
        // Extend the top of each thigh underneath the hem, where the source is occluded.
        int row=first/2;
        double centre=Skin==0?657:Skin==1?642:675;
        for(int j=row-1;j>465;j--){
            double factor=1+(row-j)*.0016;
            for(int i=0;i<W;i++){
                int ix=(int)((i-centre/2)/factor+centre/2+.5);
                Leg[j*W+i]=ix>=0&&ix<W?Leg[row*W+ix]:0;
            }
        }
        for(int k=0;k<Upper.Length;k++)Upper[k]=Raster.Lerp(Upper[k],0,(int)(skirt[k]>>24)*256/255);
        if(Skin==1){
            // Both hands grip the same wrapping. Keep them, the striped cuff and
            // the flowers on one joint at (582,783), leaving the walk art intact.
            AirUpper=(uint[])Upper.Clone();
            Bouquet=Mask("M 670,581 L 883,581 883,932 724,932 701,891 692,859 697,839 694,831 "+
                "C 657,852 627,860 604,860 Q 594,860 587,851 L 570,818 "+
                "Q 554,821 549,816 L 536,784 C 553,763 601,739 630,746 "+
                "L 643,778 Q 643,786 631,792 Q 681,785 709,768 L 718,754 725,745 "+
                "Q 703,727 686,697 L 684,691 691,681 680,675 678,664 Z");
            BehindBouquet();
            return;
        }
        string near=Skin==0?
          "M 512,774 L 543,758 582,747 599,770 560,818 545,849 522,898 490,934 453,979 438,991 431,1015 417,1013 391,1047 368,1056 350,1078 328,1070 325,1043 311,1038 317,1017 345,993 369,978 358,951 387,942 392,929 416,906 443,870 469,830 489,815 Z":
          "M 518,825 L 527,819 558,825 568,814 595,827 556,890 509,935 492,957 490,974 471,988 464,1032 448,1051 425,1075 399,1066 376,1045 382,1023 409,989 414,973 430,960 444,936 454,928 480,882 Z";
        string far=Skin==0?
          "M 736,805 L 786,797 945,895 950,1010 820,1002 779,929 724,873 Z":
          "M 754,838 L 796,837 966,948 946,1048 870,1040 795,969 746,922 Z";
        Near=Mask(near);Far=Mask(far);
        var uncut=(uint[])Upper.Clone();
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int k=y*W+x,px=x*2,py=y*2;
            uint src=uncut[k];
            int n=(int)(Near[k]>>24),f=(int)(Far[k]>>24);
            Near[k]=Raster.Lerp(0,src,n*256/255);
            Far[k]=Raster.Lerp(0,src,f*256/255);
            if(py>ShoulderY+9&&n>0){
                int sample=Math.Min(482,x+52);
                Upper[k]=uncut[y*W+sample];
            }
            if(Skin==0&&py>848&&py<1081&&px>296&&px<566){
                double edge=py<1042?381+(1042-py)*.98:381+(py-1042)*1.30;
                if(px<edge){
                    // The cape ends against the loose hair in a tapered point.
                    double cape=429+(py-848)*.32;
                    if(px>cape && py<926)Upper[k]=px<cape+6?0xff2c2a40:Raster.Lerp(0xff377680,0xff255266,(int)(196*Smooth((py-847)/67)));
                    else if(px>426-.62*(py-848) || (py>951&&px>326) || py>988)Upper[k]=0;
                }else if(n>0||px<edge+8){
                    uint cloth=py>1044?0xffc9b4c9:py>1005?0xff544052:0xff9b8199;
                    double d=px-edge;
                    if(d<6)Upper[k]=0xff33243d;
                    else Upper[k]=Raster.Lerp(cloth,uncut[y*W+Math.Min(x+54,302)],(int)(256*Smooth((d-8)/67)));
                }
            }
            if(Skin==2&&n>0&&py>838&&py<989){
                double edge=539-(py-898)*1.05;
                if(px<edge)Upper[k]=uncut[y*W+Math.Max(15,x-35)];
            }
            if((Skin==0&&py>=814&&py<=1004)||(Skin==2&&py>=844&&py<=1028)){
                double edge=Skin==0?717+.46*Math.Max(0,py-895):741+.41*Math.Max(0,py-902);
                if(py<870)edge+=(870-py)*.35;
                if(Skin==0&&py>=966)edge-=Math.Sin((py-966)*.081)*4;
                if(Skin==2&&py>=946)edge-=(py-946)*.13;
                if(px>edge)Upper[k]=0;
                else if(px>edge-5)Upper[k]=Skin==0?0xff382337:0xff3b3456;
            }
        }
        FinishSilhouette();
    }
    // Restore the puff sleeve, blouse and top of the belt exposed by a swinging
    // forearm. The outer contour of the bouquet borders transparent pixels.
    void BehindBouquet(){
        var layer=new DrawingVisual();
        using(var c=layer.RenderOpen()){
            c.PushTransform(new ScaleTransform(.5,.5));
            Action<string,string,string,double> shape=(path,a,b,width)=>{
                var fill=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),75);
                var edge=width==0?null:new Pen(Theme.B("#463443"),width){LineJoin=PenLineJoin.Round};
                c.DrawGeometry(fill,edge,Geometry.Parse(path));
            };
            shape("M 532,828 Q 617,844 687,846 L 688,867 535,869 Z","#9B9788","#686E64",3);
            shape("M 584,840 L 593,842 591,863 582,863 Z","#646960","#8F9082",0);
            shape("M 624,844 L 630,844 629,863 623,863 Z","#61665C","#8A8877",0);
            shape("M 520,819 L 536,713 684,716 Q 700,782 693,842 L 687,856 Q 578,847 520,831 Z","#FFF5EE","#E4CCCF",4);
            shape("M 544,800 Q 578,821 641,808 L 617,824 642,838 Q 568,835 544,800","#C6ABB4","#F9E7DF",0);
            shape("M 676,683 Q 703,706 714,754 L 697,774 Q 690,723 676,683 Z","#445356","#748679",3);
            shape("M 513,736 Q 539,709 622,720 Q 635,738 625,762 Q 591,759 554,796 Q 519,777 513,736","#FEF2EA","#D1B9BF",3);
            shape("M 542,761 Q 564,770 578,750 L 571,765 609,749 Q 575,765 555,782 Z","#D2BBC0","#EEDCDD",0);
            c.Pop();
        }
        var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        var cloth=new uint[W*H];bmp.Render(layer);bmp.CopyPixels(cloth,W*4,0);
        for(int k=0;k<Bouquet.Length;k++){
            int alpha=(int)(Bouquet[k]>>24);
            if(alpha==0)continue;
            Bouquet[k]=Raster.Lerp(0,Upper[k],alpha*256/255);
            AirUpper[k]=Raster.Lerp(Upper[k],cloth[k],Math.Min(256,alpha*2));
        }
    }
    // Behind the swinging arm: continue the hidden folds from the two visible seams.
    // These paths are drawn once into the back layer, at the original illustration scale.
    void FinishSilhouette(){
        var layer=new DrawingVisual();
        using(var c=layer.RenderOpen()){
            c.PushTransform(new ScaleTransform(.5,.5));
            Action<string,string,string,double> shape=(path,a,b,width)=>{
                var fill=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),75);
                var edge=width==0?null:new Pen(Theme.B(Skin==0?"#372D45":"#454164"),width){LineJoin=PenLineJoin.Round};
                c.DrawGeometry(fill,edge,Geometry.Parse(path));
            };
            if(Skin==0){
                for(int y=422;y<466;y++)for(int x=207;x<273;x++){
                    int u=2*x,v=2*y;
                    if(u<376+(1042-v)*.98 && u>427-.6*(v-848))Upper[y*W+x]=0;
                }
                shape("M 412,849 Q 372,870 353,918 Q 341,947 365,950 Q 352,931 400,914 Q 450,901 459,849","#ADABB9","#B1BFCA",3);
                shape("M 420,822 C 429,863 460,900 500,912 L 575,855 578,811 Q 497,788 420,822","#32526D","#77BCBB",4);
                shape("M 422,820 Q 432,847 445,857 Q 464,834 519,828 L 558,818 Q 510,782 422,820","#30526B","#45788A",0);
                shape("M 384,1042 Q 429,978 494,914 L 575,852 L 599,860 Q 485,921 384,1042","#705873","#C8B2C7",4);
                shape("M 384,1042 Q 440,980 496,957 L 476,973 Q 429,998 384,1042","#443548","#5B455B",2);
                shape("M 740,943 Q 764,989 791,1028 L 762,1017 Q 748,980 740,943","#FFF0DE","#A1CBCB",1.8);
                shape("M 382,1044 Q 410,1083 448,1093 L 455,1076 L 412,1051 Z","#CEB7CD","#FFEBED",3);
            }else{
                shape("M 450,856 Q 453,921 426,957 Q 480,953 521,910 Q 544,884 556,834 L 508,814 Q 490,859 450,856","#9492AD","#B0BECD",3);
                shape("M 455,849 Q 428,871 395,856 Q 423,851 441,827 L 489,816 Q 527,797 567,823 Q 514,878 455,849","#ACADC3","#797B9D",3);
                shape("M 482,823 C 490,859 508,860 543,836 Q 571,815 586,845 L 598,808 Q 522,796 482,823","#939ACC","#FFF2E8",3);
                shape("M 547,825 Q 543,844 568,848 L 583,823 596,811 550,807 Z","#F0C4BA","#FFE4D7",2);
                shape("M 505,798 Q 537,806 555,793 Q 564,820 607,796 Q 568,841 562,814 Q 548,831 513,816 Z","#FFEEE8","#AEAED5",1.6);
                shape("M 361,1016 C 405,980 463,918 534,890 Q 498,918 459,990 Q 444,1005 401,1020 Q 369,1045 389,1059 Q 340,1050 361,1016","#B8C1F2","#68B8F4",2);
                shape("M 389,1028 Q 395,987 482,934 Q 438,984 389,1028","#F2EAF7","#7ACAF8",0);
                shape("M 739,911 Q 767,977 824,1035 L 796,1046 Q 780,1023 767,1000 Q 753,958 739,911","#D2C5EC","#75BDF9",2);
            }
            c.Pop();
        }
        var bitmap=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        bitmap.Render(layer);
        var patch=new uint[W*H];bitmap.CopyPixels(patch,W*4,0);
        for(int i=0;i<patch.Length;i++){
            int alpha=(int)(patch[i]>>24);
            if(alpha>0)Upper[i]=patch[i]+Raster.Lerp(Upper[i],0,alpha+1);
        }
    }
    internal uint Lid(uint orig,double sx,double sy,double amount){
        double x=sx-(Skin==1?614:648),y=sy-(Skin==0?350:Skin==1?358:369);
        if(x<0||x>150)return orig;
        double u=x/150;
        double top=71-38*u-40*Math.Sin(u*Math.PI);
        double lower=69+54*u+14*Math.Sin(Math.PI*u);
        if(y<top-10 || y>lower+3)return orig;
        double line=top+amount*(lower-top-9);
        double lash=1-Raster.Smooth((Math.Abs(line-y)-4-4*Math.Sin(u*Math.PI))/5);
        double mask=Smooth(amount*5)*Smooth((line+11-y)/8);
        uint color=Raster.Lerp(0xffffe5d9,0xff382231,(int)(256*lash));
        return Raster.Lerp(orig,color,(int)(256*mask));
    }
    static double Smooth(double t){return Raster.Smooth(t);}
    static uint[] Mask(string path){
        var view=new DrawingVisual();
        using(var c=view.RenderOpen()){
            c.PushTransform(new ScaleTransform(.5,.5));c.DrawGeometry(Brushes.White,null,Geometry.Parse(path));c.Pop();
        }
        var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        var p=new uint[W*H];bmp.Render(view);bmp.CopyPixels(p,4*W,0);return p;
    }
}
}
