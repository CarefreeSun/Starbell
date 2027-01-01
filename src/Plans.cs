using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
namespace Starbell {
public partial class Board {
    StackPanel planRows;
    TextBlock timeLeft,total;
    TextBox focusMinutes;
    Plan displayedTimer,locatedPlan;
    TextBox task=Input(), date=Input("",38,136), hour=Input("",38,90);
    ComboBox repeat=new ComboBox{ItemsSource=new[]{"单次","每天","工作日","每周"},SelectedIndex=0,Width=102,Height=36,VerticalContentAlignment=VerticalAlignment.Center,FontSize=14,Padding=new Thickness(8,3,3,3)};
    Plan editing;
    TextBlock err=T("",13,"#A74435");
    static void Detach(params FrameworkElement[] controls){
        foreach(var c in controls){
            var parent=c.Parent as Panel;
            if(parent!=null)parent.Children.Remove(c);
            var dec=c.Parent as Decorator;
            if(dec!=null)dec.Child=null;
        }
    }
    void Today(){
        D.NewDay();var timer=D.Timer;displayedTimer=timer;
        timeLeft=T("25:00",34,Ink,true);
        total=T("",13,Muted);
        if(focusMinutes==null){focusMinutes=Input(D.Minutes.ToString(),36,65);focusMinutes.MaxLength=3;}
        Detach(focusMinutes);
        var error=T("",13,"#AE3C3A");
        Action start=()=>{
            int value;
            if(!int.TryParse(focusMinutes.Text,out value)||value<1||value>180){error.Text="请输入 1 至 180 分钟";return;}
            D.Minutes=value;focusMinutes.Text=value.ToString();
            D.Plans.Add(new Plan{Title=value+" 分钟的专注已结束，起来活动一下吧。",Focus=true,When=DateTime.Now.AddMinutes(value).Ticks});
            H.Save();if(!H.saveError)H.Reactions.Notify(Cue.FocusStart);Open(0);
        };
        var actions=timer==null?Row(focusMinutes,Gap(T("分钟"),0,16,0,7),Btn("开始专注",start,1)):
          Row(Btn("停止计时",()=>{
              D.Plans.Remove(timer);if(H.Ringing==timer)H.HideBubble();H.Save();
              if(!H.saveError)H.Reactions.Notify(Cue.FocusStop);
              Open(0);
          },5));
        var intro=Stack(T(timer==null?"专注计时":"本轮剩余时间",15,Green,true),Gap(timeLeft,1),Gap(actions,10),Gap(total,12),error);
        var avatar=Picture((System.Windows.Media.Imaging.BitmapSource)H.Avatar.Source,178,176);
        Add(Card(Pair(intro,avatar),"#DFF3ED",22,17),0);
        Add(Row(Btn("＋  新日程",()=>Open(2),1),Btn("记录实验",()=>{Open(3);if(!Dirty())NewNote("实验");},5),Btn("提炼论文",()=>Draft("请按研究问题、方法、数据、主要发现、局限与待核验项提炼下列论文片段。没有提供的信息请标注未知。\n\n"),5),Btn("AI 对话",()=>Open(4),5)));
        Add(Pair(T("接下来",17,Ink,true),Btn("所有日程",()=>Open(2),2)),20);
        planRows=Stack();Add(planRows,0);UpdateClock();ShowPlans();
    }
    internal static string Countdown(TimeSpan remaining){
        // Keep 00:01 until the deadline. This only changes the displayed value.
        long seconds=remaining.Ticks<=0?0:1+(remaining.Ticks-1)/TimeSpan.TicksPerSecond;
        return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
    }
    public void UpdateClock(){
        if(Current!=0)return;
        D.NewDay();var t=D.Timer;
        TimeSpan span=t==null?TimeSpan.FromMinutes(D.Minutes):new TimeSpan(Math.Max(0,t.Due-DateTime.Now.Ticks));
        timeLeft.Text=Countdown(span);
        total.Text="今天完成 "+D.Count+" 轮专注    ·    "+D.Notes.Count+" 篇笔记";
    }
    void SetTime(DateTime when){
        date.Text=when.ToString("yyyy-MM-dd");hour.Text=when.ToString("HH:mm");
    }
    void Schedule(){
        locatedPlan=null;
        Detach(task,date,hour,repeat,err);
        if(date.Text=="")SetTime(DateTime.Now.AddMinutes(30));
        task.MaxLength=280;task.ToolTip="输入提醒事项";
        var presets=Row(Btn("10 分钟后",()=>SetTime(DateTime.Now.AddMinutes(10)),2),Btn("1 小时后",()=>SetTime(DateTime.Now.AddHours(1)),2),Btn("明早 9 点",()=>SetTime(DateTime.Today.AddDays(1).AddHours(9)),2));
        var buttons=Row(date,Gap(hour,0,8,0,8),repeat,Gap(Btn(editing==null?"添加提醒":"保存修改",SubmitPlan,1),0,6,0,12));
        if(editing!=null)buttons.Children.Add(Btn("取消",ClearPlan));
        Add(Card(Stack(Pair(T(editing==null?"提醒事项":"编辑提醒",15,Ink,true),presets),Gap(task,10),Gap(buttons,10),Gap(err,3))),0);
        Add(T("使用本地时间。关闭面板后仍可提醒，退出程序后会在下次启动时补提醒。",13,Muted),10);
        planRows=Stack();Add(planRows,0);ShowPlans();
    }
    void ClearPlan(){
        editing=null;task.Clear();SetTime(DateTime.Now.AddMinutes(30));repeat.SelectedIndex=0;err.Text="";Open(2);
    }
    void SubmitPlan(){
        DateTime when;
        if(string.IsNullOrWhiteSpace(task.Text)){err.Text="请填写要提醒的事项。";return;}
        if(!Data.ParseTime(date.Text,hour.Text,out when)||when<=DateTime.Now||when.Year>9998){
            err.Text="请输入未来的时间，日期格式为 yyyy-MM-dd，时间格式为 HH:mm。";return;
        }
        if(repeat.SelectedIndex==2)while(when.DayOfWeek==DayOfWeek.Saturday||when.DayOfWeek==DayOfWeek.Sunday)when=when.AddDays(1);
        var p=editing??new Plan();
        if(!D.Plans.Contains(p))D.Plans.Add(p);
        p.Title=task.Text.Trim();p.When=when.Ticks;p.Repeat=(string)repeat.SelectedItem;p.Snooze=0;p.Done=false;
        if(H.Ringing==p)H.HideBubble();
        H.Save();if(!H.saveError)H.Reactions.Notify(Cue.Planned);ClearPlan();
    }
    void EditPlan(Plan p){
        editing=p;SetTime(new DateTime(p.When));task.Text=p.Title;repeat.SelectedItem=p.Repeat;err.Text="";Open(2);task.Focus();
    }
    public void RefreshPlans(){
        if(Current==2)ShowPlans();
        if(Current==0){
            // Saving a background note or reminder must not steal keyboard focus.
            if(displayedTimer!=D.Timer)Open(0);
            else{UpdateClock();ShowPlans();}
        }
    }
    static void MarkPlan(Border row){
        row.BorderBrush=B(Green);row.BorderThickness=new Thickness(4,1,1,1);row.Background=B(Tint);
    }
    void AddPlanRow(Plan plan,Border row,double gap){
        row.Tag=plan;
        if(Current==2&&locatedPlan==plan)MarkPlan(row);
        planRows.Children.Add(Gap(row,gap));
    }
    // Open(2) queues a scroll to the top. Locate the exact object after layout
    // without entering edit mode or replacing any unfinished reminder draft.
    internal void LocatePlan(Plan plan){
        if(Current!=2||plan==null)return;
        var row=planRows.Children.OfType<Border>().FirstOrDefault(r=>r.Tag==plan);
        if(row==null)return;
        locatedPlan=plan;MarkPlan(row);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(Current!=2||row.Parent!=planRows||locatedPlan!=plan)return;
            row.BringIntoView();
        }));
    }
    void ShowPlans(){
        planRows.Children.Clear();
        var list=D.Plans.Where(p=>!p.Focus&&!p.Done).OrderBy(p=>p.Due).ToList();
        if(Current==2)planRows.Children.Add(Gap(T("待办   "+list.Count,16,Ink,true),19,0,1));
        if(list.Count==0)planRows.Children.Add(Gap(Card(T("没有待办事项。可以先记下下一次组会的时间。",14,Muted)),10));
        foreach(var p in list.Take(Current==0?3:int.MaxValue)){
            var when=new DateTime(p.Due);
            var late=when<=DateTime.Now;
            string label=when.ToString(when.Date==DateTime.Today?"今天 HH:mm":"yyyy-MM-dd HH:mm")+"     "+p.Repeat+(p.Snooze>0?"    已延后":"")+(late?"    已到期":"");
            var actions=Row(Btn("完成",()=>H.Finish(p),2),Btn("编辑",()=>EditPlan(p)));
            if(Current==2)actions.Children.Add(Btn("删除",()=>Delete(p),3));
            AddPlanRow(p,Card(Pair(Stack(T(p.Title,15,Ink,true),Gap(T(label,12,late?"#B45238":Muted),5)),actions),"White",14),9);
        }
        if(Current!=2)return;
        var past=D.Plans.Where(p=>p.Done&&!p.Focus).OrderByDescending(p=>p.Due).ToArray();
        if(past.Length==0)return;
        planRows.Children.Add(Gap(T("已完成   "+past.Length,16,Ink,true),20));
        foreach(var p in past)AddPlanRow(p,Card(Pair(Stack(T(p.Title,14,Muted),Gap(T(new DateTime(p.Due).ToString("yyyy-MM-dd HH:mm"),12,Muted),5)),
            Row(Btn("重新安排",()=>EditPlan(p)),Btn("删除",()=>Delete(p),3))),"White",12),8);
    }
    void Delete(Plan p){
        if(MessageBox.Show("删除这条日程及其后续提醒？","星铃",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        D.Plans.Remove(p);
        if(H.Ringing==p)H.HideBubble();H.Save();
        if(editing==p)ClearPlan();else ShowPlans();
    }
}
}
