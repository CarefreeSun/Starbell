using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
public static partial class Tests {
    static Motion SamplePull(int fps,double dx,double dy){
        var model=new Suspension();model.Reset(.51,.19);
        for(int i=0;i<fps/2;i++){
            model.Feed(dx/fps,dy/fps);
            model.Advance(1.0/fps);
        }
        var m=new Motion();model.Pose(ref m,.5);return m;
    }
    static Motion SampleLanding(double x,double y,double t,int fps=60,double hold=0){
        var model=new Suspension();model.Reset(.5,.15);
        for(int i=0;i<fps/2;i++){
            model.Feed(x/fps,y/fps);model.Advance(1.0/fps);
        }
        if(hold>0)model.Advance(hold);
        model.Release();
        var m=Animator.Sample(Act.Land,t,t,8,1);
        model.Landing(ref m,t);return m;
    }
    static void CheckLanding(Host h,string path){
        foreach(double t in new[]{.15,.25}){
            var left=SampleLanding(-4,0,t);var right=SampleLanding(4,0,t);
            var still=SampleLanding(0,0,t);var down=SampleLanding(0,4,t);var up=SampleLanding(0,-4,t);
            Expect(left.Lean< -16&&right.Lean>16&&Math.Abs(left.Lean+right.Lean)<.001&&
                down.Knees>still.Knees+9&&still.Knees>up.Knees+1,
                "landing responds to both release axes at "+t);
        }
        var slow=SampleLanding(4,2,.18,30);var fast=SampleLanding(4,2,.18,120);
        Expect(Math.Abs(slow.Lean-fast.Lean)<.01&&Math.Abs(slow.Knees-fast.Knees)<.01&&
            SampleLanding(4,0,.45).Lean< -7&&Math.Abs(SampleLanding(4,0,.16,60,.5).Lean)<.1,
            "landing rebounds once, settles on hold and agrees at 30 and 120 fps");
        var pending=new Suspension();pending.Reset(.5,.15);pending.Feed(-.25,0);pending.Release();
        var last=new Motion();pending.Landing(ref last,.18);
        pending.Reset(.5,.15);pending.Feed(.25,0);pending.Release(true);
        var escaped=new Motion();pending.Landing(ref escaped,.18);
        Expect(last.Lean< -20&&escaped.Lean==0,"release captures final unrendered motion and escape discards it");
        var sheet=new UniformGrid{Rows=3,Columns=5,Background=Theme.B("#E7F2F4")};
        var a=h.Player;var p=h.Pet;
        var origin=new Point(p.Left,p.Top);
        var speeds=new[]{new Vector(-4,0),new Vector(4,0),new Vector(0,0),new Vector(0,4),new Vector(0,-4)};
        for(int skin=0;skin<3;skin++){
            h.Change(skin);
            var r=new Raster(240);var rig=a.Get(skin,Pose.Stand);
            bool clear=true;
            foreach(var v in speeds){
                foreach(double t in new[]{.15,.25,.36,.45,.56,.66}){
                    var m=SampleLanding(v.X,v.Y,t);
                    r.Draw(rig,m);
                    clear&=Clipping(r)==""&&m.Jump==0&&m.Lift==0;
                }
                a.PickUp(Grip.At(.5,.15));
                for(int i=0;i<30;i++){a.Pull(v.X*p.Width/60,v.Y*p.Height/60);a.Tick(1.0/60);}
                a.PreviewFrame();a.PutDown();a.Tick(.18);
                sheet.Children.Add(Theme.Picture(a.PreviewFrame(),250,200));
                a.Tick(.51);
                clear&=a.Current==Act.Idle&&p.Left==origin.X&&p.Top==origin.Y;
            }
            Expect(clear,"landing keeps feet and window fixed, no cut edges, returns to idle "+skin);
        }
        Render(sheet,Path.Combine(path,"landing.png"),1000,750);
    }
    static void CheckDragging(Host h,string path){
        var d=h.D;var p=h.Pet;var a=h.Player;var initial=new Point(p.Left,p.Top);
        var from=new Point(424,199);var anchor=new Point(79,36);
        var first=SamplePull(30,4,0);var second=SamplePull(120,4,0);
        Expect(first.Swing>.6&&Math.Abs(first.Swing-second.Swing)<.02,"drag swing stable at 30 and 120 fps");
        Expect(SamplePull(60,-4,0).Swing<-.6&&SamplePull(60,0,-4).Rush>.75,"opposite drags and fast vertical lift");
        Expect(Data.Json().Deserialize<Data>("{}").DragFeedback,"new drag option enabled for existing data");
        h.Change(0);h.Quick=null;
        h.Press(from,anchor);h.TrackPress(from+new Vector(2,1));h.EndPress(true);
        Expect(h.Quick!=null&&a.Current==Act.Pat&&p.Left==initial.X,"click jitter still opens quick chat and reacts");
        h.Quick=null;h.Press(from,anchor);h.TrackPress(from+new Vector(64,-33));a.Tick(.19);
        Expect(a.Current==Act.Carry&&p.Left==initial.X+64&&p.Top==initial.Y-33&&h.Blocked,"movement lifts immediately and blocks autonomy");
        h.TrackPress(from);a.Tick(.1);h.EndPress(true);
        Expect(h.Quick==null&&p.Left==initial.X&&a.Current==Act.Land,"drag returning to origin never fires a click");
        a.Tick(.75);Expect(a.Current==Act.Idle,"landing completes");
        h.Press(from,anchor);h.TrackPress(from+new Vector(-90,30));h.EndPress(false,true);
        Expect(p.Left==initial.X&&p.Top==initial.Y&&!h.Blocked,"escape restores origin and releases state");
        d.DragFeedback=false;a.Begin(Act.Idle);h.Press(from,anchor);h.TrackPress(from+new Vector(-15,-12));a.Tick(.45);
        h.EndPress(true);Expect(a.Current==Act.Idle&&Data.Load().X==initial.X-15&&!Data.Load().DragFeedback&&h.Quick==null,"feedback off still moves and saves");
        d.DragFeedback=true;d.TouchFeedback=false;d.PauseMotion=true;h.Press(from,anchor);
        h.TrackPress(from+new Vector(15,12));a.Tick(90);
        Expect(a.Current==Act.Carry&&p.Top==initial.Y,"holding never times out even when autonomous actions and taps are off");
        h.EndPress(false);h.EndPress(true);
        Expect(a.Current==Act.Land&&!h.Blocked&&h.Quick==null,"capture loss releases once without click");
        d.TouchFeedback=true;d.PauseMotion=false;
        foreach(var pose in new[]{Act.Sleep,Act.Read,Act.Wave}){
            if(pose==Act.Sleep){h.Change(2);h.Play(Act.Sleep);}else h.Change(pose==Act.Read?1:0,"special");
            h.Press(from,anchor);h.TrackPress(from+new Vector(15,14));
            a.Tick(.3);bool picked=a.Current==Act.Carry;
            h.EndPress(false,true);a.Tick(.86);
            Expect(picked&&a.Current==pose,"restores "+pose+" after carry");
        }
        var sheet=new UniformGrid{Rows=3,Columns=5,Background=Theme.B("#E7F2F4")};
        for(int i=0;i<3;i++){
            h.Change(i);
            a.PreviewFrame();
            h.Press(from,anchor);h.TrackPress(from+new Vector(8,-6));
            double[] moments={.26,.96,1.98,2.79,3.52};
            int which=0;
            for(int frame=1;frame<=216;frame++){
                double t=frame/60.0;
                double x=8+265*Gestures.Ease(t,.7,1.12)-364*Gestures.Ease(t,2.51,2.92);
                if(frame==205)h.EndPress(false,true);
                if(frame<205)h.TrackPress(from+new Vector(x,-6));
                a.Tick(1.0/60);
                if(which<moments.Length&&t>=moments[which]){
                    sheet.Children.Add(Theme.Picture(a.PreviewFrame(),312.5,250));
                    which++;
                }
            }
            Expect(which==5&&a.Current==Act.Land,"pickup, fast sweep, hold, reverse and drop render "+i);
            a.Tick(.8);
        }
        Render(sheet,Path.Combine(path,"carry.png"),1250,938);
        CheckLanding(h,path);
        h.Change(0);h.Quick=null;
        if(Environment.GetCommandLineArgs().Contains("--drag-preview"))Demo.Dragging(h,path);
    }
}

internal static partial class Demo {
    static void CursorShape(DrawingContext c,double x,double y){
        c.PushTransform(new TranslateTransform(x,y));
        c.DrawGeometry(Brushes.White,new Pen(Theme.B("#193449"),1.8){LineJoin=PenLineJoin.Round},
            Geometry.Parse("M 0,0 L 1,23 7,17 12,27 17,24 12,15 21,15 Z"));
        c.Pop();
    }
    internal static void Dragging(Host h,string path){
        const int width=1152,height=396,fps=30,size=200,high=250;
        const int first=108,second=234,release=102;
        var pins=new[]{new Point(.47,.15),new Point(.605,.334),new Point(.63,.56),
                       new Point(.50,.55),new Point(.568,.885),new Point(.817,.484)};
        string[] parts={"头顶","脸颊","衣袖","腰身","鞋子","翅膀"};
        var colors=new[]{Theme.B("#E1F3EC"),Theme.B("#FFF0E3"),Theme.B("#E6ECFD")};
        var b=new byte[width*height*4];var d=h.D;
        var saved=h.Player;var source=h.Sprite.Source;
        int oldSize=d.Size,look=d.Look;
        double w=h.Pet.Width,ht=h.Pet.Height;
        bool roam=d.Roam,idle=d.IdleGestures,paused=d.PauseMotion,follow=d.FollowPointer,carry=d.DragFeedback;
        try{
            d.Roam=d.IdleGestures=d.PauseMotion=false;
            d.FollowPointer=d.DragFeedback=true;
            d.Size=size;h.Pet.Width=size;h.Pet.Height=high;
            var players=new Animator[3];
            for(int i=0;i<3;i++){
                d.Look=i;h.Player=players[i]=new Animator(h);
                players[i].Begin(Act.Idle);
            }
            double lastX=0,lastY=0;
            using(var stream=File.Create(Path.Combine(path,"Dragging.bgra"))){
                for(int j=0;j<fps*12;j++){
                    double time=j/(double)fps;
                    bool intro=j<first,later=j>=second;
                    int frame=j-(later?second:first);
                    double t=frame/(double)fps;
                    bool held=frame>=0&&frame<release;
                    double zoom=1-Gestures.Ease(time,2.52,3.46),scale=1+.49*zoom;
                    double x=58*Gestures.Ease(t,.06,.81)-123*Gestures.Ease(t,.97,1.65)
                        +118*Gestures.Ease(t,1.94,2.41)-53*Gestures.Ease(t,2.76,3.35);
                    double y=-35*Gestures.Hold(t,0,.48,2.95,3.39)
                        +5*Math.Sin(6*t)*Gestures.Hold(t,.57,.85,2.36,2.89);
                    string stage=intro?(time<2.8?"指针移出窗口":"靠近抓取点"):
                        t<.52?"提起":t<.97?"平移":t<2.41?"变向":t<2.95?"悬停":held?"放下":"落地";
                    var v=new DrawingVisual();RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
                    using(var c=v.RenderOpen()){
                        c.DrawRectangle(Theme.B("#102D40"),null,new Rect(0,0,width,height));
                        Text(c,"星铃   /   "+(intro?"视线跟随":"分区拖动"),104,12,18,"#EAFBF7");
                        Text(c,stage,width-93,14,16,"#9FEDD2");
                        for(int i=0;i<3;i++){
                            int mid=192+384*i,sign=(i==1?-1:1)*(later?-1:1);
                            int slot=i+(later?3:0);
                            var pin=pins[slot];
                            var a=h.Player=players[i];d.Look=i;
                            double px=mid+sign*x,top=84+y-17*zoom;
                            var box=new Rect(px-size*scale*.5,top,size*scale,high*scale);
                            var cursor=new Point(box.Left+pin.X*box.Width,box.Top+pin.Y*box.Height);
                            // Sweep around the outside of the window, then move the same
                            // pointer to the anchor. Undo the close-up for the real gaze input.
                            if(intro){
                                var from=new Point(mid+(i==1?-1:1)*(-155+310*Gestures.Ease(time,.78,1.94)),
                                    55+179*(1-Gestures.Hold(time,.12,.76,1.95,2.67)));
                                cursor=from+(cursor-from)*Gestures.Ease(time,2.78,3.55);
                            }else if(frame>=release){
                                var to=later?new Point(mid+sign*146,185):
                                    new Point(box.Left+pins[slot+3].X*size,top+pins[slot+3].Y*high);
                                cursor+=(to-cursor)*Gestures.Ease(t,3.49,4.13);
                            }
                            a.PreviewPointer=new Point((cursor.X-box.Left)/scale,(cursor.Y-box.Top)/scale);
                            if(frame==0)a.PickUp(pin.X,pin.Y);
                            if(held)a.Pull(sign*(x-lastX),y-lastY);
                            if(frame==release)a.PutDown();
                            a.Tick(1.0/fps);
                            var img=a.PreviewFrame();
                            c.DrawRoundedRectangle(colors[i],null,new Rect(mid-186,49,372,336),16,16);
                            c.PushClip(new RectangleGeometry(new Rect(mid-185,50,370,284)));
                            c.PushOpacity(1-zoom);
                            c.DrawEllipse(Theme.B("#242D3C50"),null,new Point(px,329),42+y*.39,3.5);
                            c.Pop();
                            c.DrawImage(img,box);
                            c.Pop();
                            c.DrawLine(EdgeLine,new Point(mid-159,335),new Point(mid+159,335));
                            if(held){
                                double radius=7+6*(1-Gestures.Ease(t,0,.3));
                                c.DrawEllipse(Theme.B("#7031D5BA"),new Pen(Brushes.White,1.6),cursor,radius,radius);
                            }
                            CursorShape(c,cursor.X,cursor.Y);
                            Text(c,Host.Styles[i]+(intro?"":"    /    "+parts[slot]),mid,348,16,Theme.Ink);
                        }
                    }
                    var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                    bmp.Render(v);bmp.CopyPixels(b,width*4,0);stream.Write(b,0,b.Length);lastX=x;lastY=y;
                }
            }
        }finally{
            h.Player=saved;h.Sprite.Source=source;d.Size=oldSize;d.Look=look;h.Pet.Width=w;h.Pet.Height=ht;
            d.Roam=roam;d.IdleGestures=idle;d.PauseMotion=paused;d.FollowPointer=follow;d.DragFeedback=carry;
        }
    }
}
}
