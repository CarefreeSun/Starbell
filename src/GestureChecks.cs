using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Starbell {
public static partial class Tests {
    static void CheckMoves(Host h,string path){
        var d=h.D;var player=h.Player;
        h.Change(0);h.Open(1);
        for(int skin=0;skin<3;skin++){
            var rig=player.Get(skin,Pose.Stand);
            int w=320,ht=400;
            var r=new Raster(w);
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Rows=4,Background=Theme.B("#DFEFEF")};
            var times=new[]{.61,.45,.52,.87,.88,1.72,2.08,1.68,2.9,.95,1.43,.4};
            int j=0;
            foreach(var a in Gestures.Manual){
                Animator.Paint(r,rig,a,0,0,5,1);
                var initial=(uint[])r.Pixels.Clone();
                var t=times[j++];
                Animator.Paint(r,rig,a,t,t,5,1);r.Publish();
                var img=r.Bitmap.Clone();img.Freeze();
                grid.Children.Add(Theme.Picture(img,ht,w));
                Expect(!initial.SequenceEqual(r.Pixels)&&r.Pixels.Count(px=>(px>>24)>200)>8000,"new motion "+skin+" "+a);
                if(a==Act.Armor){
                    var shots=Theme.Row();shots.Background=Theme.B("#233A51");
                    foreach(var at in new[]{.51,.98,1.43,2.15,3.36,4.01}){
                        Animator.Paint(r,rig,a,at,at,5,-1);r.Publish();
                        shots.Children.Add(Theme.Picture(r.Bitmap.Clone(),300,240));
                    }
                    Render(shots,Path.Combine(path,"suit"+skin+".png"),1440,300);
                }
            }
            Render(grid,Path.Combine(path,"gestures"+skin+".png"),3*w,4*ht);
        }
        foreach(var a in Gestures.Manual){
            h.Play(a);player.Tick(Gestures.Duration(a)+.01);
            Expect(player.Current==Act.Idle,"return to idle "+a);
        }
        h.Quick=null;h.Touch(.45,.16);
        Expect(h.Quick!=null&&player.Current==Act.Pat,"tap opens chat with expression");
        h.Quick=null;d.QuickChat=false;
        h.Touch(.55,.32);Expect(h.Quick==null&&player.Current==Act.Wink,"tap feedback independent from chat");
        d.TouchFeedback=false;h.Play(Act.Idle);h.Touch(.45,.16);
        Expect(player.Current==Act.Idle&&h.Quick==null,"both click actions disabled");
        d.QuickChat=true;d.TouchFeedback=true;
        Directory.CreateDirectory(Path.GetDirectoryName(Raster.ArmorFile));
        using(var art=Theme.OpenPic(Host.Art(0)))
        using(var copy=File.Create(Raster.ArmorFile))art.CopyTo(copy);
        Raster.LoadArmor();
        var probe=new Raster(144);Animator.Paint(probe,player.Get(1,Pose.Stand),Act.Armor,3,3,5,1);
        Expect(Raster.Imported!=null&&probe.Pixels.Any(px=>(px>>24)==255),"user armor import rendering");
        File.Delete(Raster.ArmorFile);Raster.LoadArmor();Expect(Raster.Imported==null,"armor fallback");
        player.React(.45,.16);Expect(player.Current==Act.Pat,"hair tap");
        player.React(.55,.32);Expect(player.Current==Act.Wink,"cheek tap");
        player.React(.45,.6);Expect(player.Current==Act.Ponder,"left tap");
        player.React(.55,.59);Expect(player.Current==Act.Bow,"right tap");
        player.React(.45,.81);Expect(player.Current==Act.Leap,"shoe tap");
        player.PickUp(.45,.81);player.PutDown();Expect(player.Current==Act.Land,"drag release");
        d.TouchFeedback=false;player.React(.45,.16);Expect(player.Current==Act.Land,"touch disabled");d.TouchFeedback=true;
        d.Roam=false;h.Play(Act.Idle);player.Tick(35);Expect(player.Current>=Act.Pat&&player.Current!=Act.Armor,"idle action with roaming off");
        d.IdleGestures=false;player.StopOptional();player.Tick(90);Expect(player.Current==Act.Idle,"idle toggle stops gestures");
        d.IdleGestures=true;
        var task=new Plan{Title="focus",Focus=true,When=DateTime.Now.AddHours(1).Ticks};d.Plans.Add(task);
        player.Tick(100);Expect(player.Current==Act.Idle,"no random motion during focus");d.Plans.Remove(task);
        d.RareArmor=true;bool seen=false;
        for(int i=0;i<10;i++){player.Tick(36);seen|=player.Current==Act.Armor;player.Tick(7);}
        Expect(seen,"optional armor cycle");
        d.RareArmor=false;d.Roam=true;
        d.PauseMotion=true;d.FollowPointer=false;d.ActivityLevel=-1;
        d.Save();var restored=Data.Load();
        Expect(restored.PauseMotion&&!restored.FollowPointer&&restored.ActivityLevel==-1,"motion preferences persist independently");
        d.PauseMotion=false;d.FollowPointer=true;d.ActivityLevel=0;
        h.Change(1,"special");player.React(.45,.16);player.Tick(2);
        Expect(player.Current==Act.Read,"restore reading after reaction");
        h.Change(0);
        if(Environment.GetCommandLineArgs().Contains("--gestures"))Demo.ShowGestures(h,path);
    }
}
internal static partial class Demo {
    internal static void ShowGestures(Host h,string path){
        var acts=new[]{Act.Pat,Act.Wink,Act.Leap,Act.Bow,Act.Ponder,Act.Doze,Act.Chase,Act.Breeze,Act.Breeze};
        var r=new Raster(280);
        bool raw=Environment.GetCommandLineArgs().Contains("--raw");
        var bytes=raw?new byte[768*344*4]:null;
        using(var file=new BinaryWriter(File.Create(Path.Combine(path,raw?"Reactions.bgra":"Reactions.gif")))){
            bool first=true;
            for(int row=0;row<4;row++){
                int n=(int)(25*new[]{1.9,3.6,4.4,6.44}[row]);
                for(int frame=0;frame<n;frame++){
                    var visual=new DrawingVisual();
                    RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                    using(var c=visual.RenderOpen()){
                        c.DrawRectangle(Theme.B("#142E40"),null,new Rect(0,0,768,344));
                        for(int i=0;i<3;i++){
                            Act a=row==3?Act.Armor:acts[row*3+i];
                            int left=i*256;double t=frame/25.0;
                            c.DrawRoundedRectangle(Theme.B(new[]{"#E3F4EF","#FFF0E3","#E7EDFF"}[i]),null,new Rect(left+7,7,242,292),13,13);
                            var rig=h.Player.Get(i,Pose.Stand);
                            double at=row==3?t:Math.Min(t,Gestures.Duration(a));
                            Animator.Paint(r,rig,a,t,at,2,i==1?-1:1);r.Publish();
                            c.DrawImage(r.Bitmap.Clone(),new Rect(left+12,8,232,290));
                            Text(c,Gestures.Names[(int)a],left+128,308,16,"#D4FFF3");
                        }
                    }
                    var bmp=new RenderTargetBitmap(768,344,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
                    if(raw){bmp.CopyPixels(bytes,768*4,0);file.Write(bytes);}
                    else Frame(file,bmp,first);
                    first=false;
                }
            }
            if(!raw)file.Write((byte)59);
        }
    }
}
}
