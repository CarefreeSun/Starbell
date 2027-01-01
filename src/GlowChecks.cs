using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Starbell {
internal partial class QuickWindow {
    internal bool TestCopySelection(QuickJob task){
        // Exercise the button's exact text selection without writing the OS clipboard.
        if(task!=selected||!task.Done||task.Reply.Length<4||copyAnswer.Visibility!=Visibility.Visible)return false;
        reply.Select(0,0);
        if(CopyText()!=task.Reply)return false;
        reply.Select(1,3);
        return CopyText()==task.Reply.Substring(1,3);
    }
    internal bool TestFollows(QuickJob j){return replyTo==j;}
    internal QuickJob StartReading(){
        LocalResult("如何整理明天的课题组讨论？",string.Join("\n\n",new[]{
            "一、先明确本次讨论要解决的问题\n用一句话写出需要大家做的决定，把支持这个判断的图放在第一页。",
            "二、选一张最有用的对照图\n横轴、纵轴和单位保持一致。标明样本量、数据的时间范围，以及误差线代表什么。",
            "三、说明目前不能下的结论\n把已验证的现象和可能的解释分开。对最关键的假设，准备一个能推翻它的实验。",
            "四、把下一步写成具体任务\n记录负责人、截止时间和交付内容，尤其是会上需要他人提供的数据。",
            "五、会后整理\n保留原始图表和实验编号，把问题和结论分别记到研究笔记，方便下次复查。"
        }),"回复已就绪",false);
        selected.Chat=true;RefreshQueue();
        return selected;
    }
    internal bool TestExpand(){
        double limit=reply.MaxHeight;
        if(expand.Visibility!=Visibility.Visible)return false;
        expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return reply.IsReadOnly&&reading&&reply.MaxHeight>limit&&queueBox.MaxHeight<=70;
    }
    internal bool ReaderFits(){
        var card=(FrameworkElement)Content;
        Point bottom=send.TranslatePoint(new Point(send.ActualWidth,send.ActualHeight),card);
        return bottom.Y<=card.ActualHeight-10&&bottom.X<=card.ActualWidth-10&&reply.ActualHeight>0;
    }
}
public static partial class Tests {
    static void CheckReader(Host h,string folder){
        var w=new QuickWindow(h);
        for(int n=1;n<=5;n++)w.Commit(new Intent{action="chat",title="第 "+n+" 个问题",reply="简短回答"},"");
        var j=w.StartReading();
        RenderQuick((FrameworkElement)w.Content,Path.Combine(folder,"reader.png"),430);
        Expect(w.ReaderFits()&&w.TestCopySelection(j),"reader wraps long answers and selects exact text");
        Expect(w.TestExpand(),"expand a long answer without opening a second window");
        RenderQuick((FrameworkElement)w.Content,Path.Combine(folder,"reader-open.png"),430);
        Expect(w.ReaderFits()&&w.TestCopySelection(j),"expanded reader keeps submit button visible and selection intact");
        w.QueueFollow();w.QueueDraft("草稿");
        w.ClearDone();
        Expect(w.jobs.Single()==j&&w.TestFollows(j)&&w.TestInput=="草稿","cleanup preserves selected follow-up and draft");
    }
    static void WaitMotion(Animator player,int count){
        for(int n=0;n<count;n++)player.Tick(1.0/30);
    }
    static Motion DirectionOf(Animator player){
        var m=new Motion();player.AddAttention(ref m);return m;
    }
    static void CheckGlow(Host h,string folder){
        var old=h.Player;var data=h.D;var source=h.Sprite.Source;
        double w=h.Pet.Width,height=h.Pet.Height;
        try{
            h.D=new Data{Roam=false,IdleGestures=false,Look=0,Size=224,KeyFile="offline-test-no-key"};
            h.Pet.Width=224;h.Pet.Height=280;
            var a=h.Player=new Animator(h);a.Begin(Act.Idle);
            a.PreviewPointer=new Point(940,88);WaitMotion(a,24);var far=DirectionOf(a);
            WaitMotion(a,104);var relaxed=DirectionOf(a);
            a.PreviewPointer=new Point(-820,88);WaitMotion(a,4);var turn=DirectionOf(a);
            Expect(far.Gaze>19&&far.Lean>13&&Math.Abs(relaxed.Lean)<2&&relaxed.Gaze>1&&relaxed.Gaze<6&&turn.Gaze< -13,
                "parked far pointer releases neck tension and new motion re-engages eyes");
            a.PreviewPointer=new Point(200,132);WaitMotion(a,140);
            Expect(DirectionOf(a).Lean>9,"near pointer retains attention");
            var top=new Point(133,48);a.PreviewPointer=top;WaitMotion(a,17);
            Expect(a.Current==Act.Idle,"brief hover remains idle");
            WaitMotion(a,12);Expect(a.Current==Act.Glimmer,"steady hover starts glimmer");
            WaitMotion(a,340);Expect(a.Current==Act.Idle,"parked cursor cannot loop glimmer");
            a.PreviewPointer=new Point(-80,10);WaitMotion(a,15);
            a.PreviewPointer=top;WaitMotion(a,30);Expect(a.Current==Act.Glimmer,"leaving and returning re-arms hover");
            h.D.HoverGlow=false;a.StopOptional();WaitMotion(a,50);h.D.Save();
            Expect(a.Current==Act.Idle&&!Data.Load().HoverGlow&&Data.Json().Deserialize<Data>("{}").HoverGlow,
                "glow switch stops automatic effect and persists independently");
            var next=h.Player=new Animator(h);next.Begin(Act.Idle);next.PreviewPointer=top;
            h.D.HoverGlow=true;h.D.ActivityLevel=-1;WaitMotion(next,45);
            bool calm=next.Current==Act.Idle;
            h.D.ActivityLevel=0;h.D.PauseMotion=true;WaitMotion(next,45);calm&=next.Current==Act.Idle;
            h.D.PauseMotion=false;h.D.Plans.Add(new Plan{Focus=true,When=DateTime.Now.AddMinutes(5).Ticks});
            WaitMotion(next,45);calm&=next.Current==Act.Idle;h.D.Plans.Clear();
            Expect(calm,"quiet mode, pause and focus suppress hover");
            WaitMotion(next,30);next.React(.44,.14);Expect(next.Current==Act.Pat,"tap preempts glimmer");
            next.Begin(Act.Glimmer);next.PickUp(.45,.18);
            Expect(next.Current==Act.Carry,"pickup preempts glimmer");next.PutDown();WaitMotion(next,22);
            double low=0,high=0;
            for(int i=10;i<118;i++){
                double t=i/30.0;var f=Animator.Sample(Act.Chase,t,t,8,1);
                low=Math.Min(low,f.GazeY);high=Math.Max(high,f.GazeY);
            }
            Expect(low< -10&&high>3,"butterfly chase follows both high and low points");
            var grid=new UniformGrid{Columns=5,Rows=3,Background=Theme.B("#E4F1F3")};
            for(int skin=0;skin<3;skin++){
                h.D.Look=skin;
                var rig=next.Get(skin,Pose.Stand);var r=new Raster(224);
                string clipped="";
                for(int i=0;i<=96;i++){
                    double t=i/30.0;
                    Animator.Paint(r,rig,Act.Glimmer,t,t,8,skin==1?-1:1);
                    clipped+=Clipping(r);
                    if(i==9||i==25||i==45||i==63||i==82){
                        r.Publish();grid.Children.Add(Theme.Picture(r.Bitmap.Clone(),280,224));
                    }
                }
                Expect(clipped=="","glimmer stays inside transparent canvas "+skin+" "+clipped);
            }
            Render(grid,Path.Combine(folder,"glimmer.png"),1120,840);
            if(Environment.GetCommandLineArgs().Contains("--glow-preview"))Demo.Glow(h,folder);
        }finally{
            h.D=data;h.Player=old;h.Pet.Width=w;h.Pet.Height=height;h.Sprite.Source=source;
            data.Save();
        }
    }
}
}
