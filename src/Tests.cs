using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
namespace Starbell {
public partial class Board {
    public bool TestLocalUI(){
        Open(2);task.Text="验证提醒";SetTime(DateTime.Now.AddHours(3));repeat.SelectedIndex=1;SubmitPlan();
        var p=D.Plans.Last();
        if(p.Title!="验证提醒"||p.Repeat!="每天")return false;
        EditPlan(p);task.Text="更新提醒";SubmitPlan();
        if(p.Title!="更新提醒")return false;
        Open(3);NewNote("实验");subject.Text="验证笔记";SaveNote();
        if(D.Notes.Last().Title!="验证笔记" || !D.Notes.Last().Body.Contains("对照"))return false;
        query.Text="验证笔记";if(results.Children.Count!=1)return false;
        Draft("只保存在输入框");if(prompt.Text!="只保存在输入框"||pending!=null)return false;
        Open(5);Open(4);
        return prompt.Text=="只保存在输入框";
    }
}
public static partial class Tests {
    static List<string> tests=new List<string>();
    static void Expect(bool yes,string name){if(!yes)throw new Exception("FAILED "+name);tests.Add("PASS "+name);}
    static void Render(FrameworkElement view,string path,int w,int h){
        var s=new Size(w,h);view.Measure(s);view.Arrange(new Rect(s));view.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(path))png.Save(f);
    }
    static void Icon(string path){
        using(var bmp=new System.Drawing.Bitmap(64,64))
        using(var g=System.Drawing.Graphics.FromImage(bmp)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(System.Drawing.Color.Transparent);
            g.FillEllipse(new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(13,111,103)),1,1,62,62);
            var star=new System.Drawing.Drawing2D.GraphicsPath();
            star.AddBezier(30,7,35,26,36,27,54,32);star.AddBezier(54,32,36,36,35,38,30,57);
            star.AddBezier(30,57,26,39,24,37,7,32);star.AddBezier(7,32,24,27,26,25,30,7);
            g.FillPath(System.Drawing.Brushes.White,star);
            g.FillEllipse(System.Drawing.Brushes.Gold,41,12,10,10);
            using(var stream=new MemoryStream()){
                bmp.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
                using(var f=new BinaryWriter(File.Create(path))){
                    f.Write(new byte[]{0,0,1,0,1,0,64,64,0,0,1,0,32,0});f.Write((int)stream.Length);f.Write(22);f.Write(stream.ToArray());
                }
            }
        }
    }
    public static void Run(Host h,string path){
        Directory.CreateDirectory(path);
        Icon(Path.Combine(path,"star.ico"));
#if !STANDALONE
        string src=Path.Combine(Data.Root,"art");
#endif
        Data.Root=Path.Combine(path,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Data.Root,"art"));
#if STANDALONE
        Expect(typeof(Host).Assembly.GetManifestResourceNames().Count(n=>n.StartsWith("Starbell.Art."))==16,
            "single executable contains all 16 built-in poses");
#else
        foreach(var f in Directory.GetFiles(src,"*.png"))File.Copy(f,Path.Combine(Data.Root,"art",Path.GetFileName(f)));
#endif
        // Offline verification must never inherit the installation's credential path.
        h.D=new Data{KeyFile=Path.Combine(Data.Root,"offline-test-no-key")};h.Init();
        for(int i=0;i<3;i++){
            Expect(Theme.HasArt(Host.Special(i)),"artwork "+i);
            h.Change(i,"special");Expect(Data.Load().Posture=="special"&&Data.Load().Look==i,"pose restore "+i);
        }
        h.Change(0);
        TestMotion(h,path);
        var d=h.D;
        d.Notes.Add(new Entry{Title="消融实验记录",Group="实验",Body="复现基线，记录版本和参数。"});
        var p=new Plan{Title="整理组会材料",Repeat="每周",When=DateTime.Today.AddDays(1).AddHours(10).Ticks};d.Plans.Add(p);
        d.Plans.Add(new Plan{Title="给阳台的花浇水",When=DateTime.Now.AddMinutes(45).Ticks});
        d.Save();Expect(Data.Load().Notes[0].Title==d.Notes[0].Title && Data.Load().Plans.Count==2,"journal round trip");
        DateTime q;Expect(Data.ParseTime("2026-12-25","9:06",out q)&&q.Hour==9&&q.Minute==6,"parse date");
        Expect(!Data.ParseTime("2027-02-29","19:00",out q),"reject invalid date");
        var a=new Plan{When=new DateTime(2026,12,25,9,0,0).Ticks,Repeat="工作日"};
        a.Finish(new DateTime(2026,12,25,12,0,0));Expect(new DateTime(a.When)==new DateTime(2026,12,28,9,0,0),"skip weekend");
        var b=new Plan{When=DateTime.Now.AddDays(-17).Ticks,Repeat="每周"};b.Finish(DateTime.Now);Expect(new DateTime(b.When).Date==DateTime.Today.AddDays(4),"missed week");
        var overdue=new Plan{Title="确认今天的实验结果",When=DateTime.Now.AddMinutes(-2).Ticks};
        d.Plans.Add(overdue);d.Save();h.D=d=Data.Load();h.Tick();Expect(h.Ringing!=null,"catch up on start");
        var alarm=h.Ringing;Render((FrameworkElement)h.Bubble.Content,Path.Combine(path,"alarm.png"),264,145);
        CheckReminderLinks(h,alarm,2);
        h.Snooze(alarm);h.Tick();Expect(h.Ringing==null&&alarm.Due>DateTime.Now.AddMinutes(9).Ticks,"snooze");
        h.Finish(alarm);Expect(alarm.Done,"mark done");
        CheckFocusCycle(h);
        Expect(Brain.Decode("{\"output\":[{\"type\":\"reasoning\"},{\"content\":[{\"text\":\"你好\"}]}]}")=="你好","response parser");
        foreach(int tab in new[]{0,1,2,3,4,5,6,2,3,4,1}){
            h.Open(tab);var w=(FrameworkElement)h.Panel.Content;
            Render(w,Path.Combine(path,"view"+tab+".png"),864,650);
        }
        for(int i=0;i<3;i++)h.Change(i,"special");
        var row=Theme.Row(Theme.Picture(h.Still(0,"special"),260,200),Theme.Picture(h.Still(1,"special"),260,200),Theme.Picture(h.Still(2,"special"),260,200));
        Render(Theme.Card(row,"#F5F8F9",15),Path.Combine(path,"poses.png"),632,292);
        Expect(DrawCheck(h),"built-in portrait availability");
        Expect(h.Panel.TestLocalUI(),"create and edit plan, save and search notes, retain unsent draft");
        CheckAssistant(h,path);CheckMoves(h,path);CheckStride(h,path);CheckRoutes(h,path);CheckBehavior(h,path);CheckDragging(h,path);CheckGrips(h,path);CheckStudy(h,path);CheckMemory(h,path);CheckQuickProgress(h,path);
        CheckQuickTiming();CheckQueue(h,path);
        CheckGlow(h,path);CheckReader(h,path);
        CheckFeedbackOptions(h,path);CheckReactions(h,path);
        CheckThrows(h,path);
        h.Import(0,"special",Host.Art(1));
        Expect(File.Exists(Host.Custom(0,"special")),"custom slot");
        h.Reset(0,"special");Expect(!File.Exists(Host.Custom(0,"special")),"restore slot");
        File.Delete(Host.Custom(0,"special")+".bak");Directory.Delete(Path.GetDirectoryName(Host.Custom(0,"special")));
        Expect(System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)!=null,"tray icon");
        File.WriteAllLines(Path.Combine(path,"passed.txt"),tests);
        foreach(var f in Directory.GetFiles(Path.Combine(Data.Root,"art")))File.Delete(f);
        foreach(var f in Directory.GetFiles(Path.Combine(Data.Root,"data")))File.Delete(f);
        Directory.Delete(Path.Combine(Data.Root,"art"));Directory.Delete(Path.Combine(Data.Root,"data"));Directory.Delete(Data.Root);
    }
    static void TestMotion(Host h,string path){
        int w=232,ht=w*5/4;
        Raster r=new Raster(w);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<3;i++){
            var strip=new System.Windows.Controls.Primitives.UniformGrid{Columns=5,Rows=3,Background=Theme.B("#E2EEF0")};
            for(int j=0;j<3;j++){
                Act action=j==0?Act.Blink:j==1?Act.Wave:Act.Walk;
                Rig rig=h.Player.Get(i,j==1?Pose.Wave:j==2?Pose.Walk:Pose.Stand);
                uint[] prev=null;
                for(int frame=0;frame<5;frame++){
                    double time=j==1?.50+.145*frame:j==2?Gait.TurnIn+(2+frame*.25)*Gait.Period:.07*frame;
                    Animator.Paint(r,rig,action,time,time,time,1);r.Publish();
                    if(frame==2)Expect(!prev.SequenceEqual(r.Pixels),"animated "+i+" "+action);
                    prev=(uint[])r.Pixels.Clone();
                    strip.Children.Add(Theme.Picture(r.Bitmap.Clone(),ht,w));
                }
            }
            Render(strip,Path.Combine(path,"rig"+i+".png"),w*5,ht*3);
            if(i!=1){
                var plate=h.Player.Get(i,Pose.Walk).Side.Upper;
                var raw=BitmapSource.Create(512,768,96,96,PixelFormats.Pbgra32,null,plate,512*4);
                Render(Theme.Card(Theme.Picture(new CroppedBitmap(raw,new Int32Rect(120,350,340,220)),440,680),"#DDDCD4",0,0),Path.Combine(path,"plate"+i+".png"),682,442);
                var detail=new Raster(608);
                var set=Theme.Row();
                foreach(double age in new[]{Gait.TurnIn+2*Gait.Period,Gait.TurnIn+3*Gait.Period}){
                    Animator.Paint(detail,h.Player.Get(i,Pose.Walk),Act.Walk,age,age,2,1);detail.Publish();
                    set.Children.Add(Theme.Picture(new CroppedBitmap(detail.Bitmap.Clone(),new Int32Rect(70,300,465,350)),350,465));
                }
                Render(Theme.Card(set,"#DAEFE6",0,0),Path.Combine(path,"arms"+i+".png"),932,352);
            }
            var film=new System.Windows.Controls.Primitives.UniformGrid{Columns=5,Rows=2,Background=Theme.B("#EDF4F6")};
            foreach(double age in new[]{.05,.158,.215,.31,.49,.74,.908,1.09,1.23,1.36}){
                Animator.Paint(r,h.Player.Get(i,Pose.Walk),Act.Walk,age,age,1,1);r.Publish();
                film.Children.Add(Theme.Picture(r.Bitmap.Clone(),ht,w));
            }
            Render(film,Path.Combine(path,"gait"+i+".png"),w*5,ht*2);
            var walker=h.Player.Get(i,Pose.Walk);
            Animator.Paint(r,walker,Act.Walk,.08,.08,1,1);
            uint[] turning=(uint[])r.Pixels.Clone();
            Animator.Paint(r,walker,Act.Walk,.08,Gait.Duration-.08,1,1);
            Expect(r.Pixels.SequenceEqual(turning),"return turn matches start pose "+i);
            Animator.Paint(r,walker,Act.Walk,.25,.25,1,1);
            Expect(!r.Pixels.SequenceEqual(turning),"three-quarter drawing "+i);
            int baselineMin=ht,baselineMax=0;
            for(int frame=0;frame<=120;frame++){
                double at=frame*Gait.Duration/120;
                Animator.Paint(r,walker,Act.Walk,at,at,1,1);
                int last=Array.FindLastIndex(r.Pixels,q=>(q>>24)>152);
                baselineMin=Math.Min(baselineMin,last/w);baselineMax=Math.Max(baselineMax,last/w);
            }
            Expect(baselineMin>=ht-11 && baselineMax<ht-1,"ground contact across full cycle "+i+" "+baselineMin+".."+baselineMax);
            var sleep=h.Player.Get(i,Pose.Sleep);
            Animator.Paint(r,sleep,Act.Sleep,1,1,1,1);
            var start=(uint[])r.Pixels.Clone();
            Animator.Paint(r,sleep,Act.Sleep,2,2,2,1);
            Expect(!start.SequenceEqual(r.Pixels),"animated sleep "+i);
            Animator.Paint(r,h.Player.Get(i,Pose.Stand),Act.Breathe,1,1,1,1);
            var mid=(uint[])r.Pixels.Clone();
            Animator.Paint(r,h.Player.Get(i,Pose.Stand),Act.Breathe,1,0,1,1);
            Expect(!mid.SequenceEqual(r.Pixels),"breathing "+i);
        }
        var rr=new Raster(360);
        var sw=System.Diagnostics.Stopwatch.StartNew();
        for(int j=0;j<100;j++){
            double t=.6+j*.031;Animator.Paint(rr,h.Player.Get(0,Pose.Walk),Act.Walk,t,t,1,1);rr.Publish();
        }
        tests.Add("mean walk draw "+(sw.Elapsed.TotalMilliseconds/100).ToString("F2")+" ms @ 360px");
        for(int n=0;n<2;n++){
            double scale=n==0?1:.61;
            double lastX=0,maxError=0;
            var last=Gait.At(0,scale);
            for(int f=1;f<=600;f++){
                var now=Gait.At(f*.008,scale);
                if(now.Travel+1e-6<lastX)throw new InvalidDataException("walk moved backward");
                foreach(bool near in new[]{true,false}){
                    var a=near?last.Near:last.Far;var b=near?now.Near:now.Far;
                    if(a.Planted && b.Planted)maxError=Math.Max(maxError,Math.Abs((now.Travel+b.X)-(last.Travel+a.X)));
                }
                last=now;lastX=now.Travel;
            }
            Expect(maxError<.0001,"planted foot stays fixed, scale "+scale);
            Expect(Math.Abs(lastX-Gait.Distance*scale)<.0001,"total distance, scale "+scale);
        }
        for(int i=0;i<3;i++){
            var side=h.Player.Get(i,Pose.Walk);
            Animator.Paint(rr,side,Act.Walk,1,1,1,1);
            var first=(uint[])rr.Pixels.Clone();
            Animator.Paint(rr,side,Act.Walk,1,1,1,-1);
            bool mirrored=true;
            for(int p=0;p<first.Length;p++)if(first[p]!=rr.Pixels[p/360*360+359-p%360])mirrored=false;
            Expect(mirrored,"directional art "+i);
        }
        var initial=h.D.X;
        h.Player.Begin(Act.Walk);
        for(int j=0;j<320;j++)h.Player.Tick(.016);
        Expect(h.Player.Current==Act.Idle&&Math.Abs(initial-h.D.X)>25,"walk travel and return to idle");
        h.Play(Act.Sleep);Expect(h.Player.Sleeping,"sleep action");h.Play(Act.Sleep);Expect(!h.Player.Sleeping,"wake");
        if(Environment.GetCommandLineArgs().Contains("--demo"))Demo.Export(h,path);
    }
    static bool DrawCheck(Host h){return h.Looks.All(p=>p.PixelHeight>0 && p.PixelWidth>0);}
}
}
