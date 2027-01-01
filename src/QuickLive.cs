using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Starbell {
public partial class Host {
    internal void PrepareTestTray(){
        Tray=new System.Windows.Forms.NotifyIcon{Visible=false,ContextMenuStrip=new System.Windows.Forms.ContextMenuStrip()};
        BindQuickStatus(Tray.ContextMenuStrip);
    }
    internal bool TestNoticeShown {get{return notice!=null&&notice.IsVisible&&!notice.IsActive;}}
    internal void DisposeTestTray(){
        if(notice!=null)notice.Close();
        if(Tray!=null){Tray.ContextMenuStrip.Dispose();Tray.Dispose();}
        if(Pet!=null)Pet.Close();
    }
}
// Explicit --verify-quick only. The same window handles the request, the
// system close event and the receipt. No user journal or screenshot is read.
internal static class QuickLive {
    static bool HasReceipt(QuickWindow w){
        return w.TestReceipt&&w.TestReply.Contains("已加入日程")&&!w.TestReply.Contains("本地规则");
    }
    internal static bool WaitFor(Func<bool> ready,int seconds){
        if(ready())return true;
        var frame=new DispatcherFrame();
        var watch=Stopwatch.StartNew();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=(s,e)=>{if(ready()||watch.Elapsed.TotalSeconds>=seconds)frame.Continue=false;};
        timer.Start();
        try{Dispatcher.PushFrame(frame);}
        finally{timer.Stop();}
        return ready();
    }
    internal static int Run(Host h,string report){
        Directory.CreateDirectory(report);
        string file=Path.Combine(report,"quick-live.txt");
        File.WriteAllText(file,"Synthetic reminder only. Model "+Data.Astra+" / low\n");
        Action<string> log=text=>File.AppendAllText(file,text+"\n");
        string original=Data.Root;
        string root=Path.Combine(report,"quick-live-"+Guid.NewGuid().ToString("N"));
        var sync=SynchronizationContext.Current;
        string step="initialization";
        QuickWindow w=null;
        try{
            if(!h.Check||h.Quick!=null)throw new InvalidOperationException();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(h.Dispatcher));
            Data.Root=root;
            Directory.CreateDirectory(Storage.Folder);
            h.D=new Data{Model=Data.Astra,Effort="low",AutoFile=true};
            h.Mem=new MemoryBook(()=>h.D);
            h.Pet=new Window{Left=100,Top=320,Width=160,Height=200,ShowInTaskbar=false,ShowActivated=false,IsHitTestVisible=false,
                WindowStyle=WindowStyle.None,AllowsTransparency=true,Opacity=0};
            h.Pet.Show();h.PrepareTestTray();
            w=h.Quick=new QuickWindow(h){Opacity=0,IsHitTestVisible=false,ShowActivated=false,Topmost=false};
            w.Show();
            DateTime due=DateTime.Today.AddDays(3).AddHours(14).AddMinutes(35);
            string q="请往日程里添加单次提醒，时间为 "+due.ToString("yyyy-MM-dd HH:mm")+"，事项为复核银滩样本。";
            step="exclude local action shortcuts";
            if(Intent.Local(q,DateTime.Now)!=null||Intent.StudyShortcut(q)!=null)throw new InvalidOperationException();
            step="Astra request and visible task status";
            w.TestMessage(q);
            if(!w.IsVisible||!w.TestProgress)throw new InvalidOperationException();
            log("PASS progress visible while awaiting the model");
            step="close during request";
            w.Close();
            if(!WaitFor(()=>!w.IsVisible&&h.TestNoticeShown,4)||!w.Running||!h.Tray.Text.Contains("查看进度"))throw new InvalidOperationException();
            log("PASS Closing hides the window, progress appears on non-activating badge and tray");
            step="hidden completion";
            EventHandler pulse=(s,e)=>w.Pulse();
            h.Clock.Tick+=pulse;h.Clock.Start();
            try{
                if(!WaitFor(()=>!w.Running,115))throw new TimeoutException();
            }finally{h.Clock.Stop();h.Clock.Tick-=pulse;}
            if(w.IsVisible||!w.Unread||!h.TestNoticeShown||!h.Tray.Text.Contains("查看结果")||string.IsNullOrWhiteSpace(w.Outcome)||!HasReceipt(w))
                throw new InvalidOperationException();
            step="durable reminder";
            var saved=Data.Load().Plans.Single();
            if(saved.Due!=due.Ticks||saved.Focus||saved.Repeat!="单次"||!saved.Title.Contains("银滩"))
                throw new InvalidDataException();
            log("PASS Astra produced a single durable reminder in the background, with unread result and no local fallback ("+w.Duration+")");
            step="reopen";
            w.Popup(); // In verification mode Popup acknowledges without activating.
            w.Show();
            if(w.Unread||h.TestNoticeShown||!HasReceipt(w))throw new InvalidOperationException();
            step="undo";
            w.Undo();
            if(Data.Load().Plans.Count!=0)throw new InvalidDataException();
            log("PASS reopening preserves the receipt and undo removes the reminder");
            return 0;
        }catch(Exception ex){
            log("FAIL "+step+" / "+ex.GetType().Name);return 1;
        }finally{
            h.quitting=true;
            if(w!=null){if(w.Running)w.CancelTask();w.Close();}
            h.DisposeTestTray();
            SynchronizationContext.SetSynchronizationContext(sync);
            Data.Root=original;
            string folder=Path.Combine(root,"data");
            if(Directory.Exists(folder)){
                foreach(string name in new[]{"journal.json","journal.json.bak","memory.json"})
                    File.Delete(Path.Combine(folder,name));
                if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
                if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root);
            }
        }
    }
}
}
