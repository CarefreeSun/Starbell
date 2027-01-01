using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Starbell {
internal partial class QuickWindow {
    readonly TextBlock stageTitle=T("",14,Green,true),elapsed=T("",13,Green,true);
    readonly TextBlock detail=T("",13,Muted),receipt=T("",13,Green,true);
    readonly TextBlock hint=T("",12,"#9A532B"),summary=T("",12,Muted,true);
    readonly TextBlock continuation=T("",12,Green,true);
    readonly ProgressBar taskProgress=Bar(4);
    readonly StackPanel queueRows=Stack();
    Border taskStrip,responseCard;
    ScrollViewer queueBox;
    FrameworkElement queueHeader,followBar;
    Button useAgain,continueChat,copyAnswer,expand;
    bool reading;
    QuickJob displayed;

    static ProgressBar Bar(double height){
        return new ProgressBar{Height=height,Foreground=B(Green),Background=B("#C2E9DF"),BorderThickness=new Thickness(0)};
    }
    static void SetProgress(ProgressBar target,QuickJob job){
        target.IsIndeterminate=job!=null&&job.Active&&job.Total==0;
        target.Maximum=job==null||job.Total<1?1:job.Total;target.Value=job==null?0:job.Step;
    }
    internal void MirrorProgress(ProgressBar target){SetProgress(target,current);}
    static void Visible(UIElement el,bool show){el.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
    static Button Small(string text,Action clicked,int style){
        var btn=Btn(text,clicked,style);
        btn.MinHeight=25;btn.FontSize=12;btn.Padding=new Thickness(9,4,9,4);
        btn.Margin=new Thickness(0);return btn;
    }
    FrameworkElement QuickBody(){
        var exit=Btn("收起",Dismiss,5);exit.Margin=new Thickness(0);exit.ToolTip="Esc 收起窗口，所有任务继续执行";
        queueHeader=Pair(T("任务队列",13,Ink,true),summary);
        queueBox=new ScrollViewer{Content=queueRows,MaxHeight=185,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        reply.IsReadOnly=true;reply.IsUndoEnabled=false;reply.AcceptsReturn=true;
        reply.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;reply.TextWrapping=TextWrapping.Wrap;
        reply.Background=Brushes.Transparent;reply.BorderThickness=reply.Padding=new Thickness(0);
        reply.VerticalContentAlignment=VerticalAlignment.Top;reply.MaxHeight=116;
        copyAnswer=Small("复制",CopyAnswer,5);
        copyAnswer.ToolTip="复制选中的文字，未选中时复制整条回复。";
        expand=Small("展开",ToggleReading,5);
        useAgain=Small("重填",Reuse,5);continueChat=Small("继续聊",Follow,2);
        foreach(var button in new[]{undo,open,useAgain,continueChat,copyAnswer,expand}){
            button.Margin=new Thickness(5,0,0,0);button.Padding=new Thickness(9,4,9,4);button.MinHeight=25;button.FontSize=12;
        }
        responseCard=Card(Stack(Pair(receipt,Row(undo,open,useAgain,expand,copyAnswer,continueChat)),Gap(reply,7)),Paper,11);
        taskStrip=Card(Stack(Pair(stageTitle,Gap(elapsed,0,0,0,8)),Gap(taskProgress,8),Gap(detail,7)),"#E9F7F3",11);
        send.Margin=new Thickness(0);send.MinWidth=88;
        clearReply.ToolTip="只清理已读结果，保留未读、当前续聊、草稿、正在执行的任务和本地归档。";
        followBar=Pair(continuation,Small("另起任务",()=>{replyTo=null;UpdateComposer();input.Focus();},2));
        detail.MaxHeight=56;detail.TextTrimming=TextTrimming.CharacterEllipsis;
        Visible(hint,false);
        var view=Stack(Pair(Stack(T("快捷对话",17,Ink,true),Gap(mode,3)),exit),Gap(queueHeader,12),Gap(queueBox,3),
            Gap(taskStrip,9),Gap(responseCard,9),Gap(followBar,9),Gap(input,9),Gap(hint,6),
            Gap(Pair(Row(clearReply,T("收起后继续执行",12,Muted)),send),10));
        DrawList(false);DrawSelection();UpdateComposer();
        return view;
    }
    void Hint(string text){
        hint.Text=text;Visible(hint,!string.IsNullOrEmpty(text));
    }
    void UpdateComposer(){
        Visible(followBar,replyTo!=null);
        if(replyTo!=null)continuation.Text=(replyTo.Clarify?"补充任务 #":"继续对话 #")+replyTo.Id+"   ·   仅关联此任务";
        send.Content=replyTo!=null?"回复 ↵":Running?"加入队列":"发送 ↵";
        clearReply.IsEnabled=jobs.Any(CanClear);
    }
    string CopyText(){
        if(selected==null||!selected.Done||selected!=displayed)return "";
        return reply.SelectionLength>0?reply.SelectedText:selected.Reply;
    }
    void CopyAnswer(){
        string text=CopyText();if(text.Length==0)return;
        try{
            Clipboard.SetText(text);
            Hint(reply.SelectionLength>0?"已复制选中文字。":"已复制任务 #"+selected.Id+" 的回复。");
        }catch(System.Runtime.InteropServices.ExternalException){Hint("剪贴板暂不可用，请稍后重试。");}
    }
    void ToggleReading(){
        reading=!reading;
        UpdateReading();if(!reading)DrawList(true);
    }
    void UpdateReading(){
        expand.Content=reading?"折叠":"展开";
        double hgt=h.Work().Height;
        queueBox.MaxHeight=reading?67:Math.Max(64,Math.Min(228,hgt-457));
        reply.MaxHeight=reading?Math.Max(118,Math.Min(472,hgt-398)):Math.Max(62,Math.Min(116,hgt-402));
    }
    void Reuse(){
        if(selected==null||!selected.Done)return;
        if(input.Text!=""){Hint("输入框里还有草稿，请先处理草稿。");return;}
        replyTo=null;UpdateComposer();input.Text=selected.Query;input.CaretIndex=input.Text.Length;input.Focus();Hint("");
    }
    void Follow(){
        if(selected==null||!selected.Done||selected.Version!=historyVersion||(!selected.Chat&&!selected.Clarify))return;
        replyTo=selected;Hint("");UpdateComposer();input.Focus();
    }
    internal void SelectJob(QuickJob j){
        if(j==null||!jobs.Contains(j))return;
        selected=j;j.Unread=false;Hint("");
        if(replyTo!=null&&replyTo!=j&&input.Text=="")replyTo=null;
        RefreshQueue(true);
    }
    void DrawSelection(){
        var j=selected;
        bool busy=j!=null&&!j.Done;
        Visible(taskStrip,busy);Visible(responseCard,!busy);
        bool changed=displayed!=j;
        if(changed){reading=false;displayed=j;reply.Select(0,0);reply.ScrollToHome();}
        bool longAnswer=j!=null&&j.Done&&(j.Reply.Length>90||j.Reply.Count(c=>c=='\n')>=4);
        if(!longAnswer)reading=false;
        Visible(expand,longAnswer);
        Visible(copyAnswer,j!=null&&j.Done&&!string.IsNullOrEmpty(j.Reply));
        UpdateReading();
        Visible(undo,j!=null&&j.Done&&j.HasReceipt);
        Visible(open,j!=null&&j.Done&&j.HasReceipt);
        Visible(useAgain,j!=null&&j.Done&&!j.HasReceipt&&(j.Cancelled||j.Warning));
        Visible(continueChat,j!=null&&j.Done&&(j.Chat||j.Clarify)&&j.Version==historyVersion);
        if(j==null){
            receipt.Text="每次发送一项任务";receipt.Foreground=B(Green);
            reply.Text="可以连续发送多条，日程提醒优先。\n试试「十分钟后提醒我喝水」或「查近半年图学习论文」。";
            return;
        }
        if(busy){
            int rank=WaitingOrder(j);
            stageTitle.Text="#"+j.Id+"   "+(j.Waiting?(j.Priority?"优先等待":"等待执行"):j.Stage)+
                (j.Total>0?"    "+j.Step+" / "+j.Total:"");
            elapsed.Text=j.Waiting?"第 "+rank+" 位":j.Duration;
            detail.Text=j.Waiting?"已加入队列，前面的任务完成后会自动开始。":j.Detail;
            SetProgress(taskProgress,j);Visible(taskProgress,j.Active);
        }else{
            taskProgress.IsIndeterminate=false;
            receipt.Text="#"+j.Id+"   "+(j.Outcome==""?"记录已失效":j.Outcome)+"    "+j.Duration;
            receipt.Foreground=B(j.Warning?"#AC4937":j.Cancelled?Muted:Green);
            continueChat.Content=j.Clarify?"补充":"继续聊";
            if(changed||reply.Text!=j.Reply)reply.Text=j.Reply;
        }
    }
    int WaitingOrder(QuickJob job){
        if(!job.Waiting)return 0;
        return 1+jobs.Count(j=>j.Waiting&&(j.Priority&&!job.Priority||j.Priority==job.Priority&&j.Id<job.Id));
    }
    TextBlock activeLabel;
    string ShortState(QuickJob j){
        if(j.Waiting)return (j.Priority?"提醒优先":"等待")+"   ·   第 "+WaitingOrder(j)+" 位";
        if(j.Active)return j.Stage+(j.Total>0?"  "+j.Step+"/"+j.Total:"")+"   ·   "+j.Duration;
        return (j.Unread?"●  ":"")+(j.Outcome==""?"记录已失效":j.Outcome)+"   ·   "+j.Submitted.ToString("HH:mm");
    }
    Border MakeRow(QuickJob j){
        bool marked=j==selected;
        var subject=T("#"+j.Id+(j.ParentId>0?"  接 #"+j.ParentId:"")+"   "+Scholar.Clip(j.Query,90),13,Ink,marked);
        subject.TextWrapping=TextWrapping.NoWrap;subject.TextTrimming=TextTrimming.CharacterEllipsis;
        var state=T(ShortState(j),12,j.Warning?"#984A32":j.Active||j.Priority&&j.Waiting||j.Unread?Green:Muted,j.Unread);
        if(j.Active)activeLabel=state;
        var lines=Stack(subject,Gap(state,3));
        var action=j.Done?Small(j.Unread?"未读":marked?"当前":"结果",()=>SelectJob(j),j.Unread?1:marked?2:5):
            Small("取消",()=>CancelJob(j),3);
        if(j.Active&&j.Source!=null&&j.Source.IsCancellationRequested)action.IsEnabled=false;
        action.VerticalAlignment=VerticalAlignment.Center;
        var id=j.Id;action.ToolTip=(j.Done?"查看任务 #":"取消任务 #")+id;
        lines.ToolTip=Scholar.Clip(j.Query,500);
        var body=Pair(Gap(lines,0,8),action);
        var box=Card(body,marked?"#E4F4EF":j.Active?"#F1FAF7":"White",8,10);
        box.Tag=j;
        box.BorderBrush=B(marked?"#5FBAA7":Line);box.Cursor=Cursors.Hand;
        box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;SelectJob(j);};
        return Gap(box,4,2);
    }
    void DrawList(bool locate){
        queueRows.Children.Clear();activeLabel=null;
        Visible(queueHeader,jobs.Count>0);Visible(queueBox,jobs.Count>0);
        summary.Text="执行 "+ActiveCount+"    等待 "+WaitingCount+"    未读 "+UnreadCount;
        Border highlight=null;
        foreach(var j in jobs.OrderBy(x=>x.Active?0:x.Waiting?x.Priority?1:2:3)
            .ThenBy(x=>x.Done?-x.Completion:x.Id)){
            var row=MakeRow(j);queueRows.Children.Add(row);
            if(j==selected)highlight=row;
        }
        if(locate&&highlight!=null&&IsVisible){
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                if(highlight.Parent==queueRows&&IsVisible)highlight.BringIntoView();
            }));
        }
    }
    void RefreshQueue(bool locate=false){
        if(h.quitting)return;
        DrawList(locate);DrawSelection();UpdateComposer();h.QuickStatus();
    }
    internal void Pulse(){
        if(current!=null){
            if(activeLabel!=null)activeLabel.Text=ShortState(current);
            if(selected==current)elapsed.Text=current.Duration;
        }
        h.QuickStatus();
    }
}
}
