using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using SD=System.Drawing;
namespace Starbell {
public partial class Host {
    internal ActivityLog Log;
    internal string Status="尚未采样";
    internal DateTime NextSample;
    internal Scene LastScene;
    internal bool Active {get{return D.Sampling&&(D.LogActivity||D.Avoid||D.Pace);}}
    internal int Tempo {get{return Active&&D.Pace&&LastScene!=null?(LastScene.Result.Busy?-1:1):0;}}
    internal bool Protect {get{return Active&&D.Avoid&&LastScene!=null;}}
    internal bool Blocked {get{return drag||Talking||Bubble!=null||Pet.IsMouseOver||(!Check&&!Pet.IsVisible);}}
    internal bool BusySampling {get{return capture!=null;}}
    internal bool MenuOpen;
    CancellationTokenSource capture;
    Button badge;
    Forms.ToolStripItem pause;
    Rect observed;
    DateTime observedAt;
    [StructLayout(LayoutKind.Sequential)]struct LastInput {public uint Size,Time;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")]static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr desktop);
    static bool InUse(){
        var input=new LastInput{Size=8};
        if(!GetLastInputInfo(ref input)||unchecked((uint)Environment.TickCount-input.Time)>240000)return false;
        var desk=OpenInputDesktop(0,false,1);if(desk==IntPtr.Zero)return false;
        CloseDesktop(desk);return true;
    }
    void SetupSense(){
        Log=new ActivityLog();
        if(D.Interval<1||D.Interval>60)D.Interval=5;
        var root=new Grid();Pet.Content=null;root.Children.Add(Sprite);
        badge=Theme.Btn("● 采样中",PauseScreen,1);
        badge.ToolTip="屏幕分析已开启，点击关闭";badge.FontSize=10;badge.MinHeight=18;
        badge.Padding=new Thickness(5,1,5,1);badge.Margin=new Thickness(0);
        badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Top;
        root.Children.Add(badge);Pet.Content=root;ResetSense();
    }
    internal void PauseScreen(){
        D.Sampling=false;ResetSense();Save();
        if(Panel!=null&&Panel.Current==6)Panel.Open(6);
    }
    internal void ResetSense(){
        if(capture!=null)capture.Cancel();
        LastScene=null;NextSample=DateTime.Now.AddSeconds(8);
        if(Player!=null)Player.ResetAdaptation();
        Status=Active?"等待采样":D.Sampling?"没有启用分析用途，已停止采集":"定时分析已关闭";
        badge.Visibility=Active?Visibility.Visible:Visibility.Collapsed;
        if(pause!=null)pause.Enabled=D.Sampling;
        QuickStatus();
        UpdateSense();
    }
    void UpdateSense(){
        if(Panel!=null&&Panel.Current==6)Panel.UpdateSense();
    }
    internal Point PointerPosition(){
        if(Check)return new Point(-50000,-50000);
        var cur=Forms.Cursor.Position;
        var source=PresentationSource.FromVisual(Pet);
        var m=source==null?Matrix.Identity:source.CompositionTarget.TransformFromDevice;
        return m.Transform(new Point(cur.X,cur.Y));
    }
    internal double Destination(bool roam){
        var area=Work();var p=Pet;
        if(!Protect||observed!=area||area.Width<=p.Width||area.Height<=p.Height)return p.Left;
        var cursor=PointerPosition();
        double x=(p.Left-area.Left)/area.Width;
        double dest=LastScene.Target(x,(p.Top-area.Top)/area.Height,p.Width/area.Width,p.Height/area.Height,
            (cursor.X-area.Left)/area.Width,(cursor.Y-area.Top)/area.Height,p.Height*Gait.Distance/Raster.Height/area.Width,roam);
        return area.Left+area.Width*dest;
    }
    internal void PollScreen(){
        if(Check||!Active||quitting)return;
        var now=DateTime.Now;
        if(LastScene!=null&&(now-observedAt).TotalMinutes>D.Interval+1){LastScene=null;Player.ResetAdaptation();}
        if(now<NextSample||capture!=null)return;
        if(!Pet.IsVisible||Talking||drag||MenuOpen||Bubble!=null||Player.Moving||Player.Flying||Panel!=null&&Panel.IsActive||!InUse()){
            Status="暂缓采样 · 隐藏、空闲或正在操作星铃";UpdateSense();return;
        }
        Capture();
    }
    async void Capture(){
        var job=capture=new CancellationTokenSource();
        var now=DateTime.Now;
        NextSample=now.AddMinutes(D.Interval);
        try{
            Status="正在分析缩略图…";UpdateSense();
            var area=Work();double left=Pet.Left,top=Pet.Top;
            var center=Pet.PointToScreen(new Point(Pet.Width/2,Pet.Height/2));
            var rect=Forms.Screen.FromPoint(new SD.Point((int)center.X,(int)center.Y)).WorkingArea;
            var scene=new Scene();string jpeg;
            using(var frame=new SD.Bitmap(rect.Width,rect.Height)){
                using(var g=SD.Graphics.FromImage(frame))g.CopyFromScreen(rect.Location,SD.Point.Empty,rect.Size,SD.CopyPixelOperation.SourceCopy);
                jpeg=scene.Encode(frame);
            }
            job.Token.ThrowIfCancellationRequested();
            scene.Result=await Finding.See(D,jpeg,job.Token);
            if(job.IsCancellationRequested||!Active||quitting||!Pet.IsVisible)return;
            Accept(scene,now,area,left,top);
        }catch(Exception e){
            if(!job.IsCancellationRequested){
                LastScene=null;Player.ResetAdaptation();
                Status=e is System.ComponentModel.Win32Exception?"屏幕不可用，已跳过。":Brain.Error(e);
                NextSample=DateTime.Now.AddMinutes(Math.Max(5,D.Interval));
            }
        }finally{job.Dispose();capture=null;UpdateSense();}
    }
    internal void Accept(Scene scene,DateTime now,Rect area,double left,double top){
            if(!Active)return;
            int prev=Tempo;
            LastScene=scene;observedAt=now;observed=area;
            if(prev!=Tempo)Player.ResetAdaptation();
            Status=now.ToString("HH:mm")+"   "+scene.Result.category+(D.Pace?"   ·   "+Player.Mode:"");
            if(D.LogActivity){
                try{Log.Add(now,D.Interval,scene.Result.category);Mem.Activity(Log,now);if(Panel!=null)Panel.RefreshStats();}
                catch{Status+="   ·   活动数据写入失败";}
            }
            if(Protect&&Pet.Left==left&&Pet.Top==top&&Work()==area)
                Player.ProposeAvoidance(left,top);
    }
}
}
