using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace Starbell {
internal sealed partial class Raster {
    RenderTargetBitmap overlay;
    uint[] layer;
    static readonly Dictionary<string,Geometry> paths=new Dictionary<string,Geometry>();
    static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
    static readonly Dictionary<string,Pen> outlines=new Dictionary<string,Pen>();
    static Brush Ink(string colors){
        Brush b;
        if(brushes.TryGetValue(colors,out b))return b;
        var palette=colors.Split('|');
        if(palette.Length==1)b=Theme.B(colors);
        else{
            var gradient=new LinearGradientBrush{StartPoint=new Point(.3,0),EndPoint=new Point(.7,1)};
            for(int i=0;i<palette.Length;i++)gradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(palette[i]),(double)i/(palette.Length-1)));
            b=gradient;
        }
        b.Freeze();brushes.Add(colors,b);return b;
    }
    static Pen Edge(string color,double width){
        string key=color+"-"+width;Pen p;
        if(!outlines.TryGetValue(key,out p)){
            p=new Pen(Ink(color),width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            p.Freeze();outlines.Add(key,p);
        }
        return p;
    }
    static void Path(DrawingContext c,string path,string fill,string stroke=null,double weight=5){
        Geometry g;
        if(!paths.TryGetValue(path,out g)){g=Geometry.Parse(path);g.Freeze();paths.Add(path,g);}
        c.DrawGeometry(fill==null?null:Ink(fill),stroke==null?null:Edge(stroke,weight),g);
    }
    static void Place(DrawingContext c,double x,double y,double angle=0,double scale=1,double vertical=double.NaN){
        double a=Math.Cos(angle),b=Math.Sin(angle),v=double.IsNaN(vertical)?scale:vertical;
        c.PushTransform(new MatrixTransform(a*scale,b*scale,-b*v,a*v,x,y));
    }
    static void Shine(DrawingContext c,double x,double y,double size,string color){
        string key="glow"+color;
        Brush b;
        if(!brushes.TryGetValue(key,out b)){
            var col=(Color)ColorConverter.ConvertFromString(color);
            b=new RadialGradientBrush(col,Color.FromArgb(0,col.R,col.G,col.B));b.Freeze();brushes.Add(key,b);
        }
        c.DrawEllipse(b,null,new Point(x,y),size,size);
    }
    const string Star="M0,-53 Q5,-6 38,0 Q6,6 0,53 Q-6,6 -38,0 Q-5,-6 0,-53Z";
    const string Heart="M0,40 C-16,26 -53,5 -48,-22 C-43,-49 -12,-46 0,-24 C12,-46 43,-49 48,-22 C53,5 16,26 0,40Z";
    static void Spark(DrawingContext c,double x,double y,double size,double a,string color="#FFDB71"){
        if(size<.01)return;
        Place(c,x,y,a,size);Path(c,Star,color,"#8655384D",9);Path(c,Star,null,"#FFFEF1",4);c.Pop();
    }
    void Face(DrawingContext c){
        if(pose.Blush<=0&&pose.Mouth==0)return;
        Place(c,512+pose.Lean+6*pulse-100*tilt,495+bob+pose.Knees+nod,tilt);
        if(pose.Blush>0){
            c.PushOpacity(Math.Min(1,pose.Blush));Place(c,0,0,0,1,.55);
            Shine(c,-111,17,69,"#DCFF817E");Shine(c,115,-26,66,"#DCFF817E");c.Pop();
            for(int s=-1;s<=1;s+=2)for(int n=-1;n<=1;n++){
                double x=113*s+n*15,y=-10*s;
                c.DrawLine(Edge("#A6EC616B",4),new Point(x-4,y+11),new Point(x+4,y-7));
            }
            c.Pop();
        }
        if(Math.Abs(pose.Mouth)>.015){
            double open=Math.Abs(pose.Mouth);
            c.PushOpacity(Math.Min(1,open*3.5));
            c.DrawEllipse(Ink("#FFE7DF"),null,new Point(12,18),36,14);
            Place(c,12,18,-.075,Math.Min(1,.45+open),open);
            if(pose.Mouth>0){
                Path(c,"M-37,-9 Q0,-17 37,-12 C31,36 -27,38 -37,-9Z","#922E47|#F97B7D","#B54946",5);
                Path(c,"M-26,8 Q-5,-3 25,5 Q4,34 -26,8Z","#FFB2A2");
            }else c.DrawEllipse(Ink("#8E3A4C|#FF9B8F"),Edge("#B75356",4),new Point(0,0),14+open*5,25);
            c.Pop();c.Pop();
        }
        c.Pop();
    }
    static void Butterfly(DrawingContext c,double x,double y,double t,double scale,string tone){
        Place(c,x,y,.24*Math.Sin(t*5),scale);
        Shine(c,0,0,133,tone);
        for(int i=-1;i<=1;i+=2){
            Place(c,0,0,0,i*(.24+.76*Math.Abs(Math.Cos(10*t))),1);
            Path(c,"M0,-4 Q18,-49 72,-63 Q80,-14 33,0 Q61,8 48,35 Q11,45 0,-4Z","#F8FFFF|"+tone+"|#5888B6","#345570",5);
            Path(c,"M4,2 Q42,-26 70,-58 M9,1 L38,25",null,"#FFFCDA",4);
            c.Pop();
        }
        c.DrawEllipse(Ink("#433951"),null,new Point(0,2),7,23);c.Pop();
    }
    void Decorations(DrawingContext c,Act a,double t,int d){
        double k=Gestures.Hold(t,.02,.26,Gestures.Duration(a)-.5,Gestures.Duration(a));
        c.PushOpacity(k);
        if(a==Act.Glimmer)DrawGlimmer(c,t,d);
        if(a==Act.Pat){
            for(int i=0;i<3;i++){
                double p=(t-.19*i)/1.23;
                if(p<=0||p>=1)continue;
                int side=(i==1?-1:1)*d;
                double sc=Math.Sin(Math.PI*p)*(.74+.24*(i==0?1:0));
                Place(c,512+side*(370+90*p+25*Math.Sin(6*p)),287-268*p+i*58,side*.27,sc);
                Path(c,Heart,"#FFB1B7|#FF5C7D","#B75373",10);
                Path(c,Heart,null,"#FFF4F3",5);
                c.DrawEllipse(Brushes.White,null,new Point(-29,-20),8,6);c.Pop();
            }
        }
        if(a==Act.Wink||a==Act.Leap||a==Act.Bow||a==Act.Land){
            for(int i=0;i<4;i++){
                int side=a==Act.Wink?d:i%2==1?1:-1;
                double p=(t-.075*i)/(a==Act.Land?.43:a==Act.Bow?1.7:.94);
                if(p<0||p>1)continue;
                Spark(c,512+side*(345+i*26+76*p), (a==Act.Wink?430:a==Act.Bow?830:a==Act.Land?1470:560)-p*178-i*65,
                    Math.Sin(p*Math.PI)*(i==0?1.46:.85),.9*p-.3);
            }
        }
        if(a==Act.Ponder){
            Place(c,512+d*424,156-16*Math.Sin(t*4),d*.17,1.04*k);
            const string q="M-36,-25 C-38,-86 58,-83 46,-29 C39,2 -5,-6 -4,34";
            Path(c,q,null,"#51425E",37);Path(c,q,null,"#FFF2AE",24);
            c.DrawEllipse(Ink("#FFF2AE"),Edge("#51425E",6),new Point(-5,75),16,16);c.Pop();
        }
        if(a==Act.Doze){
            for(int i=0;i<2;i++){
                double p=(t-.33-i*.54)/1.92;
                if(p<0||p>=1)continue;
                double size=50*Math.Sin(p*Math.PI);
                Place(c,512+d*(284+146*p),532-203*p);
                c.DrawEllipse(Ink("#64F2FFFF|#9885CEE2"),Edge("#E1FFFF",4),new Point(),size,size);
                c.DrawEllipse(Brushes.White,null,new Point(-size*.35,-size*.41),.24*size,.15*size);c.Pop();
            }
        }
        if(a==Act.Chase){
            for(int i=1;i<7;i++){
                double b=t-i*.049;
                Shine(c,512+d*Gestures.BugX(b),Gestures.BugY(b),33-3*i,"#EEF5FD94");
            }
            Butterfly(c,512+d*Gestures.BugX(t),Gestures.BugY(t),t,.92,"#8DFFDE");
        }
        if(a==Act.Breeze){
            for(int i=0;i<13;i++){
                double p=(t*.4+i*.381)%1,x=512+d*(p-.5)*1230,y=90+i*104+63*Math.Sin(i*3.1+t*3);
                double size=.45+.48*Math.Sin(p*Math.PI);
                if(rig.Skin==1){
                    Place(c,x,y,p*9+i,size,.23+.52*Math.Abs(Math.Cos(4*t+i)));
                    Path(c,"M-49,0 Q-24,-49 32,-24 L45,-4 31,1 45,9 C17,41 -30,32 -49,0Z","#FFF5F2|#FF87A9","#DB708A",4);c.Pop();
                }else if(rig.Skin==2&&i%4==0)Butterfly(c,x,y,t+.5*i,size*.63,"#95D7FF");
                else{
                    Shine(c,x,y,48*size,rig.Skin==0?"#CC6EFFE3":"#BE80BEFF");
                    Spark(c,x,y,size*.66,p*2,rig.Skin==0?"#FFF799":"#DCEFFF");
                }
            }
        }
        c.Pop();
    }
    bool reflectSuit;
    internal void Accents(Act a,double t,int dir,FlightFrame air=default(FlightFrame)){
        reflectSuit=false;
        if(overlay==null){
            overlay=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            layer=new uint[Pixels.Length];
        }
        overlay.Clear();
        var v=new DrawingVisual();
        using(var c=v.RenderOpen()){
            c.PushTransform(new MatrixTransform(1/unit,0,0,1/unit,-L/unit,-T/unit));
            if(pinned)PushGrip(c);
            if(a==Act.Armor){Face(c);Suit(c,t);}
            else{
                if(air.Style!=FlightStyle.Armor||a!=Act.Flight||air.Age<SuitPhase.Locked)Face(c);
                if(pose.Signal!=Cue.None)DrawSignal(c);
                if(air.Caught){
                    bool held=a==Act.Carry;
                    if(held){
                        c.PushOpacity(Gestures.Ease(air.RetractAge,.15,.35));
                        CarryAccents(c,t);c.Pop();
                    }
                    if(air.Style==FlightStyle.Armor)ArmorFlightArt(c,air);
                    if(air.ShowCatch)CatchMarks(c,air,pose.Grip,air.RetractAge,held);
                }
                else if(a==Act.Carry)CarryAccents(c,t);
                else if(a==Act.Land&&air.Style!=FlightStyle.Auto){
                    if(air.Style==FlightStyle.Armor)ArmorFlightArt(c,air.Stop(t,false));
                    ContactArt(c,air,true,t);
                }
                else if(a==Act.Flight){
                    if(air.Style==FlightStyle.Armor)ArmorFlightArt(c,air);
                    else{
                        c.PushOpacity(1-ImpactArt.Response(air));
                        if(air.Style==FlightStyle.Panic)PanicArt(c,air);
                        else GlideArt(c,air);
                        c.Pop();
                    }
                    if(air.Reacting)ContactArt(c,air,false,air.HitAge);
                }
                else if(a>=Act.Pat)Decorations(c,a,t,dir);
            }
            if(pinned)c.Pop();
            c.Pop();
        }
        overlay.Render(v);overlay.CopyPixels(layer,w*4,0);
        if(reflectSuit){
            for(int j=0;j<h;j++)Array.Reverse(layer,j*w,w);
        }
        for(int i=0;i<layer.Length;i++){
            int alpha=(int)(layer[i]>>24);
            if(alpha!=0)Pixels[i]=alpha==255?layer[i]:layer[i]+Lerp(Pixels[i],0,alpha+1);
        }
    }
}
}
