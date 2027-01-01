using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
internal static partial class Demo {
    // Use the actual per-frame desktop controller. The pointer is local to each
    // pane so a headless run never moves or samples the user's cursor.
    internal static void Glow(Host h,string dir){
        const int width=984,height=398,fps=30;
        var pixels=new byte[width*height*4];
        var players=new Animator[3];
        var colors=new[]{Theme.B("#D5F2EA"),Theme.B("#FFEBDD"),Theme.B("#DBE7FF")};
        for(int i=0;i<3;i++){
            h.D.Look=i;players[i]=new Animator(h);players[i].Begin(Act.Idle);
        }
        using(var file=File.Create(Path.Combine(dir,"Glimmer.bgra"))){
            double lastX=0,lastY=0;
            for(int frame=0;frame<216;frame++){
                double t=frame/(double)fps;
                var visual=new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                double x=-26*Gestures.Ease(t,4.19,4.89)+57*Gestures.Ease(t,4.89,5.51)-42*Gestures.Ease(t,5.51,5.90);
                double y=-28*Gestures.Ease(t,4.19,4.73)+30*Gestures.Ease(t,5.28,5.90);
                using(var c=visual.RenderOpen()){
                    c.DrawRectangle(Theme.B("#132E40"),null,new Rect(0,0,width,height));
                    Text(c,"星铃     /     指尖萤光",107,12,18,"#E5FFF7");
                    Text(c,t<1.07?"轻停在头顶":t<4.19?"目光追随":t<5.75?"拖动与转向":"松手回弹",893,14,15,"#9CE7D2");
                    for(int i=0;i<3;i++){
                        int center=172+320*i,side=i==1?-1:1;
                        var pet=h.Player=players[i];h.D.Look=i;
                        var box=new Rect(center-112+side*x,61+y,224,280);
                        double u=.5+side*.105,v=.161;
                        var hold=new Point(224*u,280*v);
                        var outside=new Point(112+side*135,107);
                        var pointer=outside+(hold-outside)*(Gestures.Hold(t,0,.25,1.18,1.72)+Gestures.Hold(t,3.70,4.19,5.75,6.27));
                        pet.PreviewPointer=pointer;
                        if(frame==126)pet.PickUp(u,v);
                        if(frame>=126&&frame<173)pet.Pull(side*(x-lastX),y-lastY);
                        if(frame==173)pet.PutDown();
                        pet.Tick(1.0/fps);
                        var img=pet.PreviewFrame();
                        c.DrawRoundedRectangle(colors[i],null,new Rect(center-155,49,310,335),17,17);
                        c.DrawEllipse(Theme.B("#21304E66"),null,new Point(box.Left+112,338),43+y*.45,3.4);
                        c.DrawImage(img,box);
                        var cursor=new Point(box.Left+pointer.X,box.Top+pointer.Y);
                        if(frame>=126&&frame<173)c.DrawEllipse(Theme.B("#965BE9C7"),new Pen(Brushes.White,1),cursor,8,8);
                        c.PushOpacity(Gestures.Hold(t,0,.19,1.36,1.72)+Gestures.Hold(t,3.74,4.19,5.87,6.14));
                        CursorShape(c,cursor.X,cursor.Y);
                        c.Pop();Text(c,Host.Styles[i],center,350,16,Theme.Ink);
                    }
                }
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bmp.Render(visual);
                if(frame==60||frame==178){
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var output=File.Create(Path.Combine(dir,frame==60?"glow-desktop.png":"glow-release.png")))png.Save(output);
                }
                bmp.CopyPixels(pixels,width*4,0);file.Write(pixels,0,pixels.Length);lastX=x;lastY=y;
            }
        }
    }
}
}
