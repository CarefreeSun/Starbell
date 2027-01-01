using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Globalization;

namespace Starbell {
// Coordinates of the hand-drawn joints and eye contours are in the supplied 1024 x 1536 artboard.
internal enum Pose { Stand, Wave, Sleep, Read, Custom, Walk, Turn }
internal class Rig {
    internal const int W=512,H=768;
    public uint[] Body=new uint[W*H], Arm;
    public Pose Kind;
    public Profile Side;
    public int Skin;
    public double EX,EY,WX,WY;
    uint[][] lids=new uint[19][];
    const int eyeX=148,eyeY=170,eyeW=225,eyeH=90;
    int lastLid,lastRight;
    // Combine the raised arm and bent elbow with the neutral head's original
    // lids and lips. Both sources use the same shoulder and hair landmarks.
    internal Rig(Rig stand,Rig wave){
        Skin=stand.Skin;Kind=Pose.Stand;
        Arm=wave.Arm;EX=wave.EX;EY=wave.EY;WX=wave.WX;WY=wave.WY;
        lids=stand.lids;
        for(int j=0;j<H;j++){
            int blend=(int)(256*Raster.Smooth((j*2-558)/64.0));
            for(int i=0;i<W;i++){
                int k=j*W+i;
                Body[k]=Raster.Lerp(stand.Body[k],wave.Body[k],blend);
            }
        }
        for(int j=0;j<eyeH;j++)Array.Copy(lids[0],j*eyeW,Body,(eyeY+j)*W+eyeX,eyeW);
    }
    static string FileFor(int skin,Pose kind){
        if(kind==Pose.Stand)return Host.Art(skin);
        if(kind==Pose.Turn)return Path.Combine(Data.Root,"art",Host.Files[skin]+"-turn.png");
        if(kind==Pose.Walk)return Path.Combine(Data.Root,"art",Host.Files[skin]+"-walk.png");
        if(kind==Pose.Read || (kind==Pose.Wave&&skin==0)||(kind==Pose.Sleep&&skin==2))return Host.Special(skin);
        return Path.Combine(Data.Root,"art",Host.Files[skin]+(kind==Pose.Sleep?"-sleep":"-wave")+".png");
    }
    public Rig(int skin,Pose kind,Rig neutral=null,BitmapSource custom=null){
        Skin=skin;Kind=kind;
        var pic=custom??Theme.ReadPic(FileFor(skin,kind));
        double scale=Math.Min((double)W/pic.PixelWidth,(double)H/pic.PixelHeight);
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        using(var ctx=visual.RenderOpen()){
            double w=pic.PixelWidth*scale,h=pic.PixelHeight*scale;
            ctx.DrawImage(pic,new Rect((W-w)*.5,(H-h)*.5,w,h));
        }
        var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.CopyPixels(Body,W*4,0);
        if(kind==Pose.Stand || kind==Pose.Read){
            for(int i=0;i<lids.Length;i++){
                var patch=lids[i]=new uint[eyeW*eyeH];
                if(i==0){bmp.CopyPixels(new Int32Rect(eyeX,eyeY,eyeW,eyeH),patch,eyeW*4,0);continue;}
                var v=new DrawingVisual();
                using(var c=v.RenderOpen()){
                    c.DrawImage(bmp,new Rect(-eyeX,-eyeY,W,H));
                    c.PushTransform(new MatrixTransform(.5,0,0,.5,-eyeX,-eyeY));
                    DrawLid(c,i/14.0,false);DrawLid(c,i/14.0,true);
                    c.Pop();
                }
                var temp=new RenderTargetBitmap(eyeW,eyeH,96,96,PixelFormats.Pbgra32);
                temp.Render(v);temp.CopyPixels(patch,eyeW*4,0);
            }
        }
        if(kind==Pose.Wave)CutArm(neutral);
        if(kind==Pose.Walk)Side=new Profile(this);
    }
    public void Blink(double left,double right){
        if(lids[0]==null)return;
        int a=Math.Max(0,Math.Min(18,(int)(left*14+.5))),b=Math.Max(0,Math.Min(18,(int)(right*14+.5)));
        if(a==lastLid&&b==lastRight)return;
        const int split=256-eyeX;
        for(int j=0;j<eyeH;j++){
            int src=j*eyeW,dst=(eyeY+j)*W+eyeX;
            if(a!=lastLid)Array.Copy(lids[a],src,Body,dst,split);
            if(b!=lastRight)Array.Copy(lids[b],src+split,Body,dst+split,eyeW-split);
        }
        lastLid=a;lastRight=b;
    }
    static string N(double v){return v.ToString("0.0",CultureInfo.InvariantCulture);}
    // The lashes follow the lower edge of the moving lid. The exposed iris retains its full scale.
    void DrawLid(DrawingContext c,double p,bool right){
        double smile=Math.Max(0,(p-1)*3.5);
        p=Math.Min(p,1);
        double shift=Kind==Pose.Read?20:0;
        c.PushTransform(right?new MatrixTransform(-1,0,0,1,1025,-24+shift):new MatrixTransform(1,0,0,1,0,shift));
        double a=436+15*p,b=390+98*p-86*smile,d=370+126*p-92*smile,e=427+28*p;
        if(Kind==Pose.Read){a+=1;b+=18*(1-p);d+=22*(1-p);}
        string edge="M 339,"+N(a)+" C 368,"+N(b)+" 443,"+N(d)+" 465,"+N(e);
        var fill=new LinearGradientBrush(Color.FromRgb(255,226,214),Color.FromRgb(255,235,227),0);
        fill.GradientStops.Add(new GradientStop(Color.FromRgb(255,232,220),.6));
        string bound=right?" L 474,430 L 444,366 382,361 340,387 317,404 307,450 337,460 Z":" L 469,420 441,374 382,369 347,387 334,409 310,420 309,460 338,468 Z";
        c.PushOpacity(Math.Min(1,p*5));
        c.DrawGeometry(fill,null,Geometry.Parse(edge+bound));
        if(p>.62){
            c.PushOpacity((p-.62)/.38);
            c.DrawGeometry(fill,null,Geometry.Parse("M 337,450 Q 388,515 455,476 L 463,450 Z"));
            if(smile>0)c.DrawGeometry(fill,null,Geometry.Parse("M 335,449 Q 383,355 465,422 L 464,464 Q 401,516 337,456 Z"));
            c.Pop();
        }
        var dark=Theme.B("#392535");
        string outer=" L "+N(315+5*p)+","+N(a-6)+" Q 340,"+N(a-9)+" 333,"+N(a-21)+" L 352,"+N(a-11);
        c.DrawGeometry(dark,null,Geometry.Parse(edge+" C 436,"+N(d+16)+" 388,"+N(b+20)+" 351,"+N(a+12)+outer+" Z"));
        c.DrawGeometry(dark,null,Geometry.Parse("M 346,"+N(a+4)+" l -17,8 24,-3 Z"));
        c.Pop();c.Pop();
    }
    void CutArm(Rig neutral){
        string path;
        if(Skin==0){
            EX=329;EY=711;WX=315;WY=592;
            path="M 275,601 L 268,578 280,573 269,565 237,554 235,541 242,535 273,539 239,516 237,504 245,499 260,502 284,518 257,488 256,477 270,474 301,500 286,477 284,467 295,461 311,471 337,522 354,504 368,503 375,517 358,540 352,568 372,584 351,607 Q 346,643 364,701 Q 379,746 346,752 Q 297,780 282,721 L 264,625 Z";
        }else if(Skin==1){
            EX=330;EY=711;WX=315;WY=592;
            path=SpringArm;
        }else{
            EX=330;EY=711;WX=315;WY=592;
            path=BlueArm;
        }
        var mask=new DrawingVisual();
        using(var c=mask.RenderOpen()){c.PushTransform(new ScaleTransform(.5,.5));c.DrawGeometry(Brushes.White,null,Geometry.Parse(path));c.Pop();}
        var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);bmp.Render(mask);
        Arm=new uint[W*H];bmp.CopyPixels(Arm,W*4,0);
        for(int j=0;j<H;j++)for(int i=0;i<W;i++){
            int k=j*W+i,alpha=(int)(Arm[k]>>24);if(alpha==0)continue;
            uint color=Body[k];
            Arm[k]=alpha==255?color:Raster.Lerp(0,color,alpha);
            if(j*2<EY-8){
                uint back=neutral.Body[k];
                if(Skin==1 && j>275)back=neutral.Body[j*W+Math.Min(i,121)];
                Body[k]=Raster.Lerp(color,back,Math.Min(256,alpha*2));
            }
        }
    }
    const string SpringArm="M 280,573 271,565 238,554 Q 229,544 243,536 L 271,539 239,517 Q 228,496 251,500 L 282,516 257,489 Q 247,468 273,478 L 300,500 286,478 Q 280,457 302,466 Q 315,472 339,523 Q 362,490 374,514 L 359,538 Q 359,560 345,574 L 370,582 348,611 346,634 360,692 356,732 321,755 Q 295,755 285,702 L 289,610 266,578 Z",BlueArm="M 280,573 271,565 238,554 Q 229,544 243,536 L 271,539 239,517 Q 228,496 251,500 L 282,516 257,489 Q 247,468 273,478 L 300,500 286,478 Q 280,457 302,466 Q 315,472 339,523 Q 362,490 374,514 L 359,538 Q 359,560 345,574 L 354,602 343,628 344,659 362,691 353,739 329,758 Q 297,759 284,700 L 285,625 273,598 283,583 Z";
}
}
