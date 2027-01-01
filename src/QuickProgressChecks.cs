using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Starbell {
partial class QuickWindow {
    // Synchronous fixtures also exercise the same per-job commit and receipt code.
    internal void Commit(Intent intent,string prefix){
        var j=NewLocal(intent.title);ApplyIntent(j,intent,prefix);FinishJob(j);
    }
    internal void CommitStudy(Study study){
        var j=NewLocal(study.Title);FileStudy(j,study);FinishJob(j);
    }
    internal void TestParser(Func<string,CancellationToken,Task<Intent>> parse){parseOverride=parse;}
    internal void TestResubmit(){Submit();}
    internal void TestStudy(Func<Action<StudyStep>,CancellationToken,Task<Study>> run){studyOverride=run;}
    internal bool TestStep(int step,int count){return !taskProgress.IsIndeterminate&&taskProgress.Value==step&&taskProgress.Maximum==count;}
    internal string TestReply {get{return reply.Text;}}
    internal bool TestProgress {
        get{return Running&&taskStrip.Visibility==Visibility.Visible&&taskProgress.Visibility==Visibility.Visible&&
            !String.IsNullOrWhiteSpace(Stage)&&!String.IsNullOrWhiteSpace(elapsed.Text)&&!input.IsReadOnly&&send.IsEnabled;}
    }
    internal bool TestIdle {get{return !Running&&taskStrip.Visibility==Visibility.Collapsed&&!input.IsReadOnly&&send.IsEnabled;}}
    internal bool TestReceipt {get{return undo.Visibility==Visibility.Visible&&open.Visibility==Visibility.Visible;}}
}

public static partial class Tests {
    // --verify runs before Application.Run. Pump the real WPF dispatcher while a
    // simulated slow parser returns from another thread, even after cancellation.
    static void ResolveQuick(QuickWindow w,TaskCompletionSource<Intent> request,Intent value){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
        var clock=System.Diagnostics.Stopwatch.StartNew();
        timer.Tick+=(s,e)=>{if((request.Task.IsCompleted&&!w.Running)||clock.ElapsedMilliseconds>4000)frame.Continue=false;};
        timer.Start();
        try{
            ThreadPool.QueueUserWorkItem(_=>{
                if(value==null)request.SetException(new ApplicationException("模拟请求失败"));
                else request.SetResult(value);
            });
            Dispatcher.PushFrame(frame);
        }finally{timer.Stop();}
        if(w.Running||!request.Task.IsCompleted)throw new TimeoutException("Quick reply did not settle.");
    }

    static void FlushQuickUI(){
        var frame=new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
        Dispatcher.PushFrame(frame);
    }
    static void RenderQuick(FrameworkElement element,string path,int width){
        // A wrapped TextBox first measures its template, then its text viewport.
        var available=new Size(width,double.PositiveInfinity);
        element.Measure(available);
        element.Arrange(new Rect(0,0,width,element.DesiredSize.Height));
        element.UpdateLayout();
        element.Measure(available);
        Render(element,path,width,(int)Math.Ceiling(element.DesiredSize.Height));
    }
    static void CheckQuickProgress(Host h,string path){
        var d=h.D;
        var original=h.Quick;
        var sync=SynchronizationContext.Current;
        bool auto=d.AutoFile,remember=d.Remember,notify=d.QuickNotify;
        string key=d.KeyFile;
        try{
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(h.Dispatcher));
            d.AutoFile=true;d.Remember=false;d.KeyFile=Path.Combine(Data.Root,"offline-test-no-key");
            var w=h.Quick=new QuickWindow(h);
            var request=new TaskCompletionSource<Intent>();
            CancellationToken token=CancellationToken.None;
            int calls=0,notes=d.Notes.Count;
            w.TestParser((message,ct)=>{calls++;token=ct;return request.Task;});
            const string command="实验笔记：银湾水样复核 42 组";
            var note=Intent.Local(command,DateTime.Now);
            w.TestMessage(command);
            w.TestResubmit();
            Expect(calls==1&&token.CanBeCanceled&&w.TestProgress,"quick progress, elapsed time, duplicate submit blocked");
            RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick-progress.png"),(int)w.Width);
            w.Dismiss();w.Popup();w.Dismiss();
            Expect(!token.IsCancellationRequested&&w.TestProgress&&!w.Unread,"hiding and reopening keep the same request alive");
            ResolveQuick(w,request,note);
            Expect(w.TestIdle&&w.Unread&&!String.IsNullOrWhiteSpace(w.Outcome)&&!w.Outcome.Contains("银湾")&&
                Data.Load().Notes.Count==notes+1&&d.Notes.Last().Body==note.body,"background task saves once and notifies privately");
            w.Popup();
            Expect(!w.Unread&&w.TestReceipt&&w.TestReply.Contains("银湾"),"reopen shows receipt, view and undo controls");
            RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick-result.png"),(int)w.Width);
            w.Undo();
            Expect(Data.Load().Notes.Count==notes,"background receipt remains undoable");

            request=new TaskCompletionSource<Intent>();
            w.TestMessage(command);w.Dismiss();w.CancelTask();
            Expect(token.IsCancellationRequested,"explicit cancel reaches the active request");
            ResolveQuick(w,request,note);
            Expect(w.TestIdle&&!w.TestReceipt&&w.TestReply.Contains("取消")&&Data.Load().Notes.Count==notes,"a late response cannot commit after explicit cancel");

            request=new TaskCompletionSource<Intent>();
            w.TestMessage(command);w.Dismiss();d.AutoFile=false;w.Mode();
            ResolveQuick(w,request,note);
            Expect(w.TestIdle&&!w.TestReceipt&&Data.Load().Notes.Count==notes,"disabling auto-file blocks a late background write");
            Expect(w.TestInput==command,"switching off filing retains the pending draft");
            w.Popup();d.AutoFile=true;w.Mode();

            request=new TaskCompletionSource<Intent>();
            w.TestMessage("介绍一下潮汐规律");w.Dismiss();
            ResolveQuick(w,request,null);
            Expect(w.TestIdle&&w.Unread&&!String.IsNullOrWhiteSpace(w.Outcome)&&w.TestReply.Contains("模拟请求失败"),"background failure is reported and releases controls");
            w.Popup();
            request=new TaskCompletionSource<Intent>();
            w.TestMessage("介绍一下潮汐规律");w.Dismiss();
            const string answer="潮汐会引起周期性的水位变化。";
            ResolveQuick(w,request,new Intent{action="chat",reply=answer});
            Expect(w.TestIdle&&w.Unread&&!w.TestReceipt&&!String.IsNullOrWhiteSpace(w.Outcome)&&!w.Outcome.Contains("潮汐"),"ordinary chat completion after a failed task");
            w.Popup();
            Expect(!w.Unread&&w.TestReply==answer&&calls==5,"chat response retained on reopen without a second request");
            Expect(w.TestInput=="","successful chat clears its draft");

            var work=new TaskCompletionSource<Study>();
            Action<StudyStep> report=null;
            w.TestStudy((progress,ct)=>{report=progress;token=ct;return work.Task;});
            w.TestMessage("帮我找近半年关于图神经网络的 5 篇代表论文");
            Expect(report!=null&&w.Running,"direct paper query starts tracked research");
            report(new StudyStep("检索论文库","正在检索并合并重复记录。",2));FlushQuickUI();
            Expect(w.Stage=="检索论文库"&&w.TestStep(2,4),"real stage index reaches progress bar");
            w.Dismiss();
            var alarm=new Plan{Title="离线测试日程",When=DateTime.Now.Ticks};
            h.Say(alarm.Title,alarm);
            report(new StudyStep("筛选代表论文","已找到 18 篇候选，正在比较方法与证据。",3));FlushQuickUI();
            Expect(!token.IsCancellationRequested&&h.Ringing==alarm&&!h.AllowQuickNotice&&w.TestStep(3,4),"alarm has priority while hidden research advances");
            h.HideBubble();
            Expect(h.AllowQuickNotice,"research notice resumes after alarm");
            d.QuickNotify=false;
            Expect(!h.AllowQuickNotice&&w.Running,"quiet notifications do not stop background research");
            d.QuickNotify=true;
            var toast=new QuickNotice(()=>{});
            toast.Update(w);
            RenderQuick((FrameworkElement)toast.Content,Path.Combine(path,"quick-badge.png"),(int)toast.Width);
            w.Popup();
            RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick-research.png"),(int)w.Width);
            w.Dismiss();
            var study=new Study{Title="图神经网络",Model=Data.Astra,Overview="离线演示资料"};
            study.Items.Add(new StudyItem{Title="示例论文",Url="https://example.org/test"});
            work.SetResult(study);FlushQuickUI();
            report(new StudyStep("过期进度","该消息不应覆盖结果。",2));FlushQuickUI();
            int bad;
            Expect(!w.Running&&w.Unread&&w.TestReceipt&&w.Outcome.Contains("1 篇")&&w.TestReply.Contains(study.Title)&&
                ResearchShelf.Load(out bad).Single().Id==study.Id,"hidden paper task archives once and ignores delayed progress");
            toast.Update(w);
            RenderQuick((FrameworkElement)toast.Content,Path.Combine(path,"quick-done.png"),(int)toast.Width);
            w.Popup();w.Undo();
            Expect(ResearchShelf.Load(out bad).Count==0&&!h.HasQuickStatus,"reopening clears unread and supports research undo");
            CheckContinuity(h,w,study);
            Directory.Delete(Path.Combine(Storage.Folder,"research"));
        }finally{
            h.Quick=original;d.AutoFile=auto;d.Remember=remember;d.QuickNotify=notify;d.KeyFile=key;
            SynchronizationContext.SetSynchronizationContext(sync);
            d.Save();
        }
    }
}
}
