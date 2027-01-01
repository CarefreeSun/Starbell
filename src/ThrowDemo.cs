using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
internal static partial class Demo {
    // The preview uses the normal drag handlers, toss classifier and renderer.
    internal static void Throw(Host h,string dir,bool suit){
        if(!h.Check)throw new InvalidOperationException();
        const int width=1120,height=566,fps=30;
        var lengths=suit?new[]{176,126,184}:new[]{132,132,132};
        int offset=0,total=lengths[0]+lengths[1]+lengths[2];
        var pixels=new byte[width*height*4];
        var p=h.Pet;var d=h.D;
        var area=new Rect(16,57,1088,492);
        h.PreviewWork=area;
        var colors=suit?new[]{"#0F3138","#302338","#122044"}:new[]{"#D6F3EC","#FFEEE4","#122044"};
        var inks=suit?new[]{"#67F3D3","#FFB0CA","#95DFFF"}:new[]{"#137367","#AC5666","#95DFFF"};
        var titles=new[]{"横向甩出","斜向上抛","快速甩出"};
        var armorTitles=new[]{"全盔展开与着陆","侧飞与半空接住","转向、反弹与制动"};
        var velocity=suit?new[]{new Vector(957,-64),new Vector(-1420,-75),new Vector(1890,-103)}:
            new[]{new Vector(1260,-370),new Vector(-875,-616),new Vector(1960,-166)};
        using(var file=File.Create(Path.Combine(dir,"Flight.bgra"))){
            for(int i=0;i<3;i++){
                int episode=lengths[i],landedAt=-1;
                var a=h.Player=new Animator(h);
                d.ThrowMode=suit?3:0;d.Look=i;d.Size=suit?226:194;d.Posture="stand";
                p.Width=d.Size;p.Height=d.Size*1.25;
                int side=i==1?-1:1;
                p.Left=suit&&i==2?area.Right-p.Width-624:
                    !suit&&i==0?350:side<0?area.Right-p.Width-37:area.Left+37;
                p.Top=area.Bottom-p.Height-5;
                a.Begin(Act.Idle);a.PreviewFrame();
                var hold=new Point(p.Width*.45,p.Height*.156);
                var start=hold+new Vector(p.Left,p.Top);
                var mouse=start;
                int stamp=400;
                bool exported=false,touched=suit&&i==0;
                var bg=new LinearGradientBrush(suit||i==2?Color.FromRgb(34,58,87):Colors.White,((SolidColorBrush)Theme.B(colors[i])).Color,90);
                var ink=Theme.B(inks[i]);
                for(int n=0;n<episode;n++){
                    double t=n/(double)fps;
                    if(n==9)h.Press(mouse,hold,stamp);
                    if(n>=9&&n<=30){
                        double pickup=Gestures.Ease(t,.30,.72);
                        double v=Math.Max(0,(n-24)/6.0);
                        // A 200 ms accelerating movement with a constant-speed finish.
                        double distance=v<.5?.2*v*v:.2*(v-.25);
                        mouse=start+new Vector(-24*side,-26)*pickup+velocity[i]*distance;
                        h.TrackPress(mouse,stamp);
                    }
                    if(n==30){
                        h.EndPress(true,false,stamp);
                        if(!a.Flying||(int)a.Air.Style!=(suit?3:i+1))throw new InvalidDataException("Unexpected demo flight");
                    }
                    if(suit&&i==1&&n==73){
                        if(!a.Flying)throw new InvalidDataException("No active flight to catch");
                        var where=new Point(.49*p.Width,.32*p.Height);
                        mouse=where+new Vector(p.Left,p.Top);
                        h.Press(mouse,where,stamp);h.EndPress(true,false,stamp+2);
                        touched=a.Catching&&h.Quick==null;
                    }
                    stamp=(int)Math.Round((n+1)*1000.0/fps)+400;
                    double slow=a.Flying?(!suit&&i==2?1.4:2):suit&&a.Current==Act.Land?2:1;
                    a.Tick(1.0/(slow*fps));
                    if(a.Current==Act.Land&&landedAt<0)landedAt=n;
                    var img=a.PreviewFrame();
                    var visual=new DrawingVisual();
                    RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                    using(var c=visual.RenderOpen()){
                        c.DrawRectangle(Theme.B("#132E40"),null,new Rect(0,0,width,height));
                        Text(c,suit?"星铃     /     萨姆装甲":"星铃     /     飞行与反弹",126,14,19,"#E6FFF8");
                        Text(c,Host.Styles[i]+"     ·     "+(suit?armorTitles[i]:Animator.Flights[i+1]),width/2,14,19,"#FFFFFF");
                        string label=n<30?titles[i]:a.Current==Act.Land?
                            (i==0?"屈膝缓冲":i==1?"轻盈落地":"收甲停稳"):"回到待机";
                        if(suit)label=n<30?(n<9?"待机":"抓起蓄势"):a.Current!=Act.Land?"回到待机":
                            a.Catching?(n-landedAt<18?"半空接住":"松一口气"):(n-landedAt<10?"屈膝缓冲":"装甲回收");
                        if(a.Flying){
                            label=a.Air.Remaining<.16?"准备着陆":a.Air.Age<.16?"松手转身":
                                i==2?"侧身飞行   0.71×":"侧身飞行   0.5×";
                            if(suit)label=a.Air.Age<.145?"胸甲合拢":a.Air.Age<SuitPhase.Ignition?"臂铠展开":
                                a.Air.Age<.451?"推进器点火":a.Air.Remaining<.43?"制动下降":a.Air.Age<.78?"加速飞行":"巡航飞行";
                            if(suit&&a.Air.UntilHit<.187)label="收翼制动";
                            if(a.Air.Reacting){
                                touched|=a.Air.Hit==(i==1?HitKind.Ceiling:HitKind.Right);
                                label=suit&&a.Air.HitAge>.156?"反向点火":(a.Air.Hit==HitKind.Ceiling?"碰顶回落":"碰壁反弹")+"  "+Math.Round(100*a.Air.Severity)+"%";
                            }
                        }
                        Text(c,label,1019,16,16,"#A5E6D7");
                        c.DrawRoundedRectangle(bg,null,area,19,19);
                        c.PushOpacity(.14);
                        for(int k=0;k<18;k++){
                            double x=area.Left+39+k*59;
                            c.DrawLine(new Pen(ink,1.6),new Point(x,522),new Point(x,522-(k%3==0?11:5)));
                        }
                        c.Pop();
                        double distanceToFloor=area.Bottom-p.Height-p.Top;
                        double scale=Math.Max(.42,1-distanceToFloor/320);
                        c.PushOpacity(.19*scale);
                        c.DrawEllipse(ink,null,new Point(p.Left+p.Width/2,area.Bottom-9),43*scale,4*scale);
                        c.Pop();
                        a.PreviewWake(c);
                        c.DrawImage(img,new Rect(p.Left,p.Top,p.Width,p.Height));
                        var kCursor=Gestures.Hold(t,.02,.25,1.02,1.29);
                        if(suit&&i==1&&n>=69){
                            if(n<73)mouse=new Point(p.Left+.49*p.Width,p.Top+.32*p.Height);
                            kCursor=Gestures.Hold(n,69,73,77,91);
                        }
                        if(kCursor>.01){
                            c.PushOpacity(kCursor);
                            if(n>=9&&n<30)c.DrawEllipse(ink,new Pen(Brushes.White,2),mouse,8,8);
                            CursorShape(c,mouse.X+38*(1-kCursor),mouse.Y-31*(1-kCursor));c.Pop();
                        }
                        c.DrawRectangle(Theme.B("#75DAC5"),null,new Rect(0,height-3,width*(offset+n+1.0)/total,3));
                    }
                    var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                    bmp.Render(visual);
                    if(!exported&&a.Flying&&!a.Air.Reacting&&a.Air.Age>=(suit?.671:i==0?.222:i==1?.165:.659)){
                        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                        using(var dest=File.Create(Path.Combine(dir,"flight-"+i+".png")))png.Save(dest);
                        exported=true;
                    }
                    bmp.CopyPixels(pixels,width*4,0);file.Write(pixels,0,pixels.Length);
                }
                if(a.Current!=Act.Idle||!exported||!touched)throw new InvalidDataException("Incomplete flight preview "+i);
                offset+=episode;
            }
        }
    }
}
}
