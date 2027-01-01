using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Starbell {
internal static partial class Demo {
    // Capture only the isolated test scene. All three outfits share a single
    // instance of the real animation clock and the same sequence of events.
    internal static void Linked(Host h,string dir){
        if(!h.Check)throw new InvalidOperationException();
        const int width=984,height=398,fps=30,frames=600;
        var pixels=new byte[width*height*4];
        var colors=new[]{Theme.B("#D5F2EA"),Theme.B("#FFEBDD"),Theme.B("#DBE7FF")};
        var r=h.Reactions;
        r.ClearPulse();h.D.Plans.Clear();
        var pet=h.Player=new Animator(h);pet.Begin(Act.Idle);
        var job=new object();
        var focus=new Plan{Focus=true,Title="校对图表",When=DateTime.Now.AddMinutes(25).Ticks};
        string scene="";
        using(var file=File.Create(Path.Combine(dir,"Linked.bgra"))){
            for(int frame=0;frame<frames;frame++){
                switch(frame){
                    case 0:scene="「流萤，早安！」";r.Notify(Cue.Hello);break;
                    case 60:scene="「今天有点累了」";r.Notify(Cue.Comfort);break;
                    case 120:scene="正在检索代表论文";r.Start(job,true);break;
                    case 210:scene="论文已归档";r.End(job,Cue.Filed);break;
                    case 270:scene="日程  ·  组会准备";h.Ringing=new Plan{Title="组会准备"};r.ClearPulse();break;
                    case 330:scene="日程已完成";h.Ringing=null;r.Notify(Cue.Done);break;
                    case 390:scene="专注  ·  校对图表";h.D.Plans.Add(focus);r.Notify(Cue.FocusStart);break;
                    case 480:scene="专注计时结束";h.Ringing=focus;r.ClearPulse();break;
                    case 540:scene="完成本轮专注";h.Ringing=null;h.D.Plans.Remove(focus);r.Notify(Cue.FocusDone);break;
                }
                pet.Tick(1.0/fps);
                var visual=new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                using(var c=visual.RenderOpen()){
                    c.DrawRectangle(Theme.B("#132E40"),null,new Rect(0,0,width,height));
                    Text(c,"星铃     /     动作联动",107,12,18,"#E5FFF7");
                    Text(c,scene,width/2,12,18,"#FFFFFF");
                    Text(c,pet.DisplayedCue==Cue.None?"自然呼吸":ReactionHub.Label(pet.DisplayedCue),906,14,15,"#9CE7D2");
                    for(int i=0;i<3;i++){
                        int center=172+320*i;h.D.Look=i;
                        var img=pet.PreviewFrame();
                        c.DrawRoundedRectangle(colors[i],null,new Rect(center-155,49,310,335),17,17);
                        c.DrawEllipse(Theme.B("#21304E66"),null,new Point(center,338),43,3.4);
                        c.DrawImage(img,new Rect(center-112,61,224,280));
                        Text(c,Host.Styles[i],center,350,16,Theme.Ink);
                    }
                    c.DrawRectangle(Theme.B("#82DCC2"),null,new Rect(0,height-3,width*(frame+1.0)/frames,3));
                }
                var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bmp.Render(visual);
                if(frame==18||frame==142||frame==286||frame==464){
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var output=File.Create(Path.Combine(dir,"linked-"+frame+".png")))png.Save(output);
                }
                bmp.CopyPixels(pixels,width*4,0);file.Write(pixels,0,pixels.Length);
            }
        }
    }
}
}
