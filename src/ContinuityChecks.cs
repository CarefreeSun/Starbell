using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Starbell {
partial class QuickWindow {
    internal string TestInput {get{return input.Text;}}
    internal bool TestHistoryEmpty {
        get{return jobs.All(x=>x.Thread.Count==0&&x.Previous==""&&x.Question=="");}
    }
}
public partial class Board {
    internal bool TestFocusInputRefresh(){
        Open(0);
        string old=focusMinutes.Text;
        var row=focusMinutes.Parent;
        try{
            focusMinutes.Text="43";focusMinutes.CaretIndex=1;
            Changed();
            return focusMinutes.Text=="43"&&focusMinutes.CaretIndex==1&&row==focusMinutes.Parent;
        }finally{focusMinutes.Text=old;}
    }
    internal void TestBeginReminderDraft(Plan plan){
        EditPlan(plan);task.Text="尚未提交的修改";
        date.Text="2036-07-12";hour.Text="16:35";repeat.SelectedIndex=1;
    }
    internal bool TestLocated(Plan target,Plan draft){
        var row=planRows.Children.OfType<Border>().Single(r=>r.Tag==target);
        double top=row.TranslatePoint(new Point(),scroll).Y;
        return Current==2&&locatedPlan==target&&row.BorderThickness.Left==4&&
            scroll.VerticalOffset>0&&top>=-2&&top+row.ActualHeight<=scroll.ViewportHeight+2&&
            editing==draft&&task.Text=="尚未提交的修改"&&date.Text=="2036-07-12"&&hour.Text=="16:35"&&repeat.SelectedIndex==1;
    }
    internal void TestDiscardReminderDraft(){ClearPlan();}
    internal bool TestDraftKept(string command){
        Open(4);string before=prompt.Text;
        try{prompt.Text=command;Send();return pending==null&&prompt.Text==command;}
        finally{prompt.Text=before;}
    }
    internal bool TestPlanUndo(Plan reminder,QuickWindow w){
        EditPlan(reminder);
        try{
            task.Text="编辑中的临时标题";
            w.Undo();
            return D.Plans.Contains(reminder)&&Data.Load().Plans.Any(p=>p.MemoryId==reminder.MemoryId)&&
                editing==reminder&&task.Text=="编辑中的临时标题"&&w.TestReceipt;
        }finally{ClearPlan();}
    }
}
public static partial class Tests {
    static void CheckReminderLinks(Host h,Plan alarm,int tab){
        var body=(StackPanel)((Border)h.Bubble.Content).Child;
        var controls=body.Children.OfType<StackPanel>().Single();
        var view=controls.Children.OfType<Button>().Single(b=>(string)b.Content=="查看");
        view.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool correct=h.Panel.Current==tab;
        h.Open(1);h.OpenQuick();
        Expect(correct&&h.Panel.Current==tab&&h.Ringing==alarm&&!alarm.Done,
            (alarm.Focus?"focus":"schedule")+" alert opens its own panel from both entry points without completing");
    }
    static void CheckFocusCycle(Host h){
        Expect(h.Panel.TestFocusInputRefresh(),"refresh keeps the focus duration draft, input row and caret");
        Expect(Board.Countdown(TimeSpan.FromTicks(1))=="00:01"&&Board.Countdown(TimeSpan.Zero)=="00:00"&&
            Board.Countdown(TimeSpan.FromSeconds(-1))=="00:00"&&Board.Countdown(TimeSpan.FromMilliseconds(59999))=="01:00"&&
            Board.Countdown(TimeSpan.FromMinutes(180))=="180:00","countdown rounds up until the actual deadline");
        // Virtual timestamps only. The wall clock and OS timers remain untouched.
        var start=DateTime.Now.AddMinutes(-25).AddSeconds(-1);
        Plan focus;Entry unused;
        new Intent{action="focus",minutes=25}.Apply(h.D,start,out focus,out unused);
        h.Save();
        var restored=Data.Load().Timer;
        var end=start.AddMinutes(25);
        Expect(restored!=null&&restored.MemoryId==focus.MemoryId&&restored.Due==end.Ticks&&
            !restored.Ready(end.AddTicks(-1))&&restored.Ready(end),"synthetic 25-minute focus cycle and reload preserve deadline");
        h.Tick();Expect(h.Ringing==focus,"focus alert");
        CheckReminderLinks(h,focus,0);
        h.Finish(focus);Expect(h.D.Count==1&&h.D.Timer==null,"focus completion");
        var done=Data.Load();
        done.Complete(done.Plans.Single(p=>p.MemoryId==focus.MemoryId),end);
        Expect(done.Count==1&&done.Timer==null,"focus completion stays idempotent after local reload");
        var path=Directory.GetParent(Data.Root).FullName;
        CheckSnoozeButtons(h,path);
        CheckPlanLocation(h,path);
    }
    static void CheckSnoozeButtons(Host h,string path){
        foreach(int delay in new[]{10,5,30,60}){
            var baseline=DateTime.Now.AddMinutes(-1);
            var p=new Plan{Title="核对本周实验记录，整理组会材料",When=baseline.Ticks,Repeat="每周"};
            h.D.Plans.Add(p);h.Tick();
            Expect(h.Ringing==p,"weekly alert before snooze "+delay);
            var box=(Border)h.Bubble.Content;
            var body=(StackPanel)box.Child;
            var controls=body.Children.OfType<StackPanel>().Single();
            var extra=body.Children.OfType<UniformGrid>().Single();
            var toggle=controls.Children.OfType<Button>().Single(b=>b.ToolTip!=null);
            var chosen=controls.Children.OfType<Button>().Single(b=>(string)b.Content=="10 分钟后");
            Expect(extra.Visibility==Visibility.Collapsed,"snooze choices initially collapsed "+delay);
            if(delay!=10){
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                chosen=extra.Children.OfType<Button>().Single(b=>(string)b.Content==(delay==60?"1 小时后":delay+" 分钟后"));
                if(delay==5){
                    RenderQuick(box,Path.Combine(path,"alarm-delays.png"),264);
                    var all=controls.Children.OfType<Button>().Concat(extra.Children.OfType<Button>());
                    Expect(extra.Visibility==Visibility.Visible&&body.ActualWidth>0&&all.Count()==7&&all.All(b=>{
                        var at=b.TranslatePoint(new Point(),body);
                        return at.X>=-1&&at.Y>=-1&&b.ActualHeight>=30&&at.X+b.ActualWidth<=body.ActualWidth+1&&
                            at.Y+b.ActualHeight<=body.ActualHeight+1;
                    }),"all seven alert controls fit the expanded 264-pixel bubble");
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Expect(extra.Visibility==Visibility.Collapsed&&h.Ringing==p&&p.Snooze==0,"folding choices leaves alarm unchanged");
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
            long earliest=DateTime.Now.AddMinutes(delay).Ticks;
            chosen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var saved=Data.Load().Plans.Single(x=>x.MemoryId==p.MemoryId);
            Expect(h.Bubble==null&&h.Ringing==null&&saved.When==baseline.Ticks&&saved.Snooze>=earliest&&
                saved.Snooze<=DateTime.Now.AddMinutes(delay).Ticks&&saved.Due==p.Due&&
                !saved.Ready(new DateTime(saved.Due-1))&&saved.Ready(new DateTime(saved.Due)),
                "alert hides and exact snooze persists "+delay);
            saved.Finish(new DateTime(saved.Due));
            Expect(saved.Snooze==0&&saved.Due==baseline.AddDays(7).Ticks,"snooze keeps weekly clock "+delay);
            h.D.Plans.Remove(p);
        }
        h.Save();h.Refresh();
    }
    static void CheckPlanLocation(Host h,string path){
        var plans=Enumerable.Range(0,10).Select(i=>new Plan{Title="整理第 "+(i+1)+" 组样品",When=DateTime.Today.AddDays(2+i).AddHours(9).Ticks}).ToList();
        var target=new Plan{Title=plans.Last().Title,When=plans.Last().When};
        var past=new Plan{Title="复核数据备份",When=DateTime.Today.AddDays(-3).AddHours(15).Ticks,Done=true};
        plans.Add(target);plans.Add(past);
        h.D.Plans.AddRange(plans);
        try{
            h.Panel.TestBeginReminderDraft(plans[0]);
            var view=(FrameworkElement)h.Panel.Content;
            var size=new Size(846,450);
            foreach(var p in new[]{target,past}){
                h.ShowReminder(p);
                view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
                FlushQuickUI();view.UpdateLayout();FlushQuickUI();
                Render(view,Path.Combine(path,p.Done?"schedule-completed.png":"schedule-located.png"),846,450);
                Expect(h.Panel.TestLocated(p,plans[0]),"small panel locates "+(p.Done?"completed":"same-title")+" reminder without touching draft");
            }
        }finally{
            h.D.Plans.RemoveAll(plans.Contains);
            h.Panel.TestDiscardReminderDraft();
        }
    }
    static void CheckContinuity(Host h,QuickWindow w,Study study){
        var d=h.D;
        string command="记住本次测试的临时偏好";
        w.TestMessage(command);
        Expect(w.TestInput==command&&h.Panel.TestDraftKept(command),"disabled memory preserves both drafts");
        d.Remember=true;
        command="记住"+new string('字',2001);
        w.TestMessage(command);
        Expect(w.TestInput==command&&h.Panel.TestDraftKept(command),"oversized memory commands preserve both drafts");
        w.TestMessage("记住离线合成样例");
        Expect(w.TestInput==""&&w.TestReply.Contains("已写入"),"accepted memory command clears draft");

        // Block only this synthetic journal's staging path, without changing permissions.
        string stage=Path.Combine(Storage.Folder,"memory.json.tmp");
        command="记住重试合成样例";
        Directory.CreateDirectory(stage);
        try{
            w.TestMessage(command);
            Expect(w.TestInput==command&&w.TestReply.Contains("没有保存"),"failed memory write preserves input");
            w.TestMessage(command);
            Expect(w.TestInput==command&&w.TestReply.Contains("没有保存"),"duplicate pending memory cannot acknowledge a failed retry");
        }finally{Directory.Delete(stage);}
        w.TestMessage(command);
        Expect(w.TestInput==""&&new MemoryBook(()=>d).Cards.Count(c=>c.Text=="重试合成样例")==1,
            "recovery persists one copy before clearing the retry draft");

        var response=new TaskCompletionSource<Intent>();
        w.TestParser((message,ct)=>response.Task);
        w.TestMessage("介绍一下潮汐规律");w.Dismiss();
        h.Mem.Clear();h.ResetMemoryContext();
        ResolveQuick(w,response,new Intent{action="chat",reply="仅用于演示的回复"});
        Expect(w.TestReply=="仅用于演示的回复"&&w.TestHistoryEmpty&&h.Mem.Cards.Count==0&&
            new MemoryBook(()=>d).Cards.Count==0,"a delayed reply after forgetting stays visible but cannot restore history or memory");
        w.Popup();

        var note=Intent.Local("实验笔记：隔离回归样例",DateTime.Now);
        w.Commit(note,"");
        var entry=d.Notes.Last();
        d.Notes.Remove(entry);h.Save();
        h.Open(0);w.View();
        Expect(h.Panel.Current==0&&!w.TestReceipt&&w.TestReply.Contains("移除"),"deleted note receipt never opens schedule");
        w.CommitStudy(study);ResearchShelf.Delete(study);h.Mem.Remove("study:"+study.Id);w.View();
        Expect(h.Panel.Current==0&&!w.TestReceipt&&w.Outcome==""&&w.TestReply.Contains("移除"),"expired research receipt loses stale status");
        var action=Intent.Local("提醒我明天下午3点复核测试样本",DateTime.Now);
        w.Commit(action,"");var plan=d.Plans.Last();
        Expect(h.Panel.TestPlanUndo(plan,w),"quick undo protects an in-progress reminder edit and its draft");
        w.Undo();
        Expect(!d.Plans.Contains(plan)&&!Data.Load().Plans.Any(p=>p.MemoryId==plan.MemoryId),"undo works after leaving edit mode");
        w.Commit(action,"");d.Plans.Remove(d.Plans.Last());h.Save();
        h.Open(0);w.View();
        Expect(h.Panel.Current==0&&!w.TestReceipt&&w.TestReply.Contains("移除"),"deleted reminder receipt invalidates both controls");
    }
}
}
