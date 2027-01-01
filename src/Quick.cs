using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
namespace Starbell {
public partial class Board {
    internal void Changed(){
        RefreshPlans();if(Current==3)ListNotes();
    }
    internal void ShowEntry(Entry entry){
        if(!Discard())return;
        query.Clear();LoadNote(entry);Open(3);
    }
    internal bool Editing(Entry note){return editingNote==note;}
    internal bool Editing(Plan plan){return editing==plan;}
}
public partial class Host {
    internal QuickWindow Quick;
    internal bool Talking {get{return Quick!=null&&Quick.IsVisible;}}
    internal void Talk(){
        if(!D.QuickChat){Greet();return;}
        OpenQuick();
    }
    internal void OpenQuick(){
        if(Ringing!=null){ShowReminder(Ringing);return;}
        if(!Pet.IsVisible&&!Check)Pet.Show();
        if(Bubble!=null)HideBubble();
        Player.InterruptWalk();if(Player.Sleeping)Play(Act.Idle);
        if(Quick==null)Quick=new QuickWindow(this);
        Quick.Popup();
    }
}
internal partial class QuickWindow:Theme {
    Host h;
    TextBox input=Input("",62);
    readonly TextBox reply=Input("",double.NaN);
    TextBlock mode=T("",12,Green,true);
    Button send,undo,open,clearReply;
    public QuickWindow(Host host){
        h=host;Title="星铃 · 快捷对话";Width=430;SizeToContent=SizeToContent.Height;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
        AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;FontFamily=Font;
        input.TextChanged+=(s,e)=>{draftVersion++;Hint("");};
        input.MaxLength=6000;input.ToolTip="试试「记住我喜欢简短回答」「查看长期记忆」。Enter 发送，Shift + Enter 换行。";
        send=Btn("发送 ↵",Submit,1);
        undo=Btn("撤销",Undo,3);open=Btn("查看",View,2);
        undo.Visibility=open.Visibility=Visibility.Collapsed;
        clearReply=Btn("清理已读",Clear);
        var card=Card(QuickBody(),"White",14,15);card.BorderBrush=B("#85C8BB");Content=card;
        Closing+=(s,e)=>{
            if(h.quitting)return;
            e.Cancel=true;
            // Alt+F4 enters WPF's Closing event before Hide can be called safely.
            background=true;
            Dispatcher.BeginInvoke(new Action(()=>{if(!h.quitting&&background)Dismiss();}));
        };
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Dismiss();}
            if(e.Key==Key.Enter&&input.IsKeyboardFocusWithin&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Submit();}
        };
        SizeChanged+=(s,e)=>Position();Mode();
    }
    internal void Popup(){
        background=false;Mode();
        if(Unread)SelectJob(NoticeResult);else RefreshQueue(true);
        if(h.Check)return;
        Position();Show();Position();Activate();input.Focus();RefreshQueue(true);
    }
    internal void Position(){
        Rect r=h.Work();double height=ActualHeight<1?286:ActualHeight;
        double y=h.Pet.Top-height-5;
        if(y<r.Top)y=h.Pet.Top+h.Pet.Height+5;
        Left=Math.Max(r.Left,Math.Min(r.Right-Width,h.Pet.Left+(h.Pet.Width-Width)/2));
        Top=Math.Max(r.Top,Math.Min(r.Bottom-height,y));
    }
    internal void Dismiss(){
        background=true;
        if(IsVisible)Hide();
        h.QuickStatus();
    }

    void Clear(){
        // Keep all unread results and the parent of an unsent follow-up.
        jobs.RemoveAll(CanClear);
        if(selected!=null&&!jobs.Contains(selected))selected=replyTo??current;
        Hint("");RefreshQueue(true);input.Focus();
    }
    bool CanClear(QuickJob j){return j.Done&&!j.Unread&&j!=replyTo;}
    void Submit(){
        string q=input.Text.Trim();if(q=="")return;
        if(Intent.ContainsPrivateLink(q)){Hint("请移除私密链接、登录凭据和访问令牌。此消息没有发送。");return;}
        if(h.MemoryLookup(q)){input.Clear();replyTo=null;Dismiss();return;}
        string memo;bool saved;
        if(replyTo==null&&h.D.AutoFile&&h.MemoryCommand(q,out memo,out saved)){
            if(saved)input.Clear();
            h.Reactions.Notify(saved?Cue.Filed:Cue.Error);
            LocalResult(q,memo,saved?"已记住":"未写入记忆",!saved);return;
        }
        if(Regex.IsMatch(q,@"^(?:请|帮我)?(?:打开|查看|显示|管理|删除)(?:我的)?(?:科研|论文|网页)(?:检索)?归档[。！! ]*$")){
            input.Clear();replyTo=null;Dismiss();h.Open(7);h.Panel.ShowArchive(null);return;
        }
        if(replyTo==null){
            var recent=jobs.Where(j=>j.Study!=null).OrderByDescending(j=>j.Completion).FirstOrDefault();
            if(Regex.IsMatch(q,@"^(?:请|帮我)?(?:撤销|删除|删掉|打开|查看)(?:刚才|刚刚|上次|这次|最近)(?:的)?(?:这份|那份)?(?:论文|网页|科研)?(?:检索|分析)?(?:归档|结果)[。！! ]*$")){
                if(recent==null){Hint("当前没有可用的科研回执，请到科研检索页查看。");return;}
                SelectJob(recent);
                if(Regex.IsMatch(q,@"打开|查看")){input.Clear();View();return;}
                if(MessageBox.Show(this,"确认删除任务 #"+recent.Id+" 的归档？\n"+Scholar.Clip(recent.Study.Title,90),"科研归档",
                    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                    input.Clear();UndoJob(recent);
                }
                return;
            }
        }
        Enqueue(q);
    }
    QuickJob NewLocal(string text){
        var j=new QuickJob(++serial,text,h.D,historyVersion,false){State=QuickState.Active};
        jobs.Add(j);selected=j;Hint("");return j;
    }
    void LocalResult(string text,string message,string status,bool warning){
        var j=NewLocal(text);j.Reply=message;j.Outcome=status;j.Warning=warning;
        FinishJob(j);
    }
    void ChangeReceipt(QuickJob j,string text,string status="",bool forget=true){
        if(forget)j.ForgetReceipt();
        j.Outcome=status;j.Reply=text;j.Warning=!forget;j.Unread=false;RefreshQueue();
    }
    internal void View(){
        var j=selected;
        if(j==null||!j.Done||!j.HasReceipt)return;
        if(j.Study!=null){
            int bad;var record=ResearchShelf.Load(out bad).FirstOrDefault(s=>s.Id==j.Study.Id);
            if(record==null){ChangeReceipt(j,"这份归档已移除或暂时无法读取。");return;}
            h.Open(7);h.Panel.ShowArchive(record);
        }else if(j.Note!=null){
            if(!h.D.Notes.Contains(j.Note)){ChangeReceipt(j,"这篇笔记已移除。");return;}
            h.Open(3);h.Panel.ShowEntry(j.Note);
        }else{
            if(!h.D.Plans.Contains(j.Plan)){ChangeReceipt(j,"这项记录已移除。");return;}
            h.ShowReminder(j.Plan);
        }
        Dismiss();
    }
    internal void Undo(){UndoJob(selected);}
    void UndoJob(QuickJob j){
        if(j==null||!j.Done||!j.HasReceipt||!jobs.Contains(j))return;
        var note=j.Note;var plan=j.Plan;var study=j.Study;
        if(study!=null){
            try{
                int bad;var record=ResearchShelf.Load(out bad).FirstOrDefault(s=>s.Id==study.Id);
                if(record==null){ChangeReceipt(j,"这份归档已移除或暂时无法读取。");return;}
                if(Data.Json().Serialize(record)!=Data.Json().Serialize(study)){
                    ChangeReceipt(j,"归档已发生变化，请到科研检索页处理。","无法撤销",false);return;
                }
                ResearchShelf.Delete(record);h.Mem.Remove("study:"+record.Id);
                h.Reactions.Notify(Cue.Cancel);
                ChangeReceipt(j,"已撤销这次科研归档。","已撤销");
                if(h.Panel!=null)h.Panel.ArchiveChanged(record.Id);
            }catch{ChangeReceipt(j,"无法删除这份归档，请检查文件权限。","无法撤销",false);}
            return;
        }
        if(note!=null&&(note.Edited!=j.Stamp||h.Panel!=null&&h.Panel.Editing(note))||
            plan!=null&&(plan.Done||plan.Due!=j.Stamp||plan.Title!=j.SavedTitle||plan.Repeat!=j.SavedRepeat||
                h.Panel!=null&&h.Panel.Editing(plan))){
            ChangeReceipt(j,"这项记录正在编辑或已更改，请到工作台处理。","无法撤销",false);return;
        }
        bool ok=plan!=null?h.D.Plans.Remove(plan):h.D.Notes.Remove(note);
        if(plan!=null&&h.Ringing==plan)h.HideBubble();
        if(ok){
            h.Save();if(h.Panel!=null)h.Panel.Changed();
            if(!h.saveError){
                if(plan!=null&&plan.Focus)h.Reactions.Notify(Cue.FocusStop);
                else if(plan==null||h.D.PlanMotion){h.Reactions.ClearPulse();h.Reactions.Notify(Cue.Cancel);}
            }
        }
        ChangeReceipt(j,!ok?"这条记录已移除。":h.saveError?"撤销未能保存。":"已撤销本次归档。",ok&&!h.saveError?"已撤销":"");
    }
    void NoWrite(QuickJob j){
        j.Warning=true;j.Outcome="未保存归档";
        j.Reply=LostParent(j)?"关联对话已重置，未执行后续操作。请单独提交完整请求。":"自动归档已关闭，没有写入。";
    }
    void ApplyIntent(QuickJob j,Intent result,string prefix){
        if(j.Done||j.Committed||h.quitting)return;
        if(result.action=="chat"||result.action=="clarify"){
            j.Clarify=result.action=="clarify";j.Reply=prefix+result.reply;
            j.Outcome=j.Clarify?"需要补充信息":"回复已就绪";return;
        }
        if(!CanFile(j)){NoWrite(j);return;}
        j.Reply=prefix+QuickTiming.Apply(result,h.D,j.Submitted,DateTime.Now,out j.Plan,out j.Note);
        if(!j.HasReceipt){j.Warning=true;j.Outcome="未新增记录";return;}
        j.Committed=true;
        j.Stamp=j.Plan!=null?j.Plan.Due:j.Note.Edited;
        if(j.Plan!=null){j.SavedTitle=j.Plan.Title;j.SavedRepeat=j.Plan.Repeat;}
        h.Save();if(h.Panel!=null)h.Panel.Changed();
        if(h.saveError){j.Warning=true;j.Outcome="保存失败";j.Reply="仅在内存中，保存失败。\n"+j.Reply;}
        else j.Outcome=j.Note!=null?"笔记已保存":j.Plan.Focus?"已开始专注":"提醒已设置";
    }
    void FileStudy(QuickJob j,Study study){
        if(j.Done||j.Committed||h.quitting)return;
        if(!CanFile(j)){NoWrite(j);return;}
        try{ResearchShelf.Save(study);}
        catch{throw new ApplicationException("无法保存科研归档，请检查磁盘空间和目录权限。");}
        j.Committed=true;j.Study=study;
        if(j.StudyKey!="")recentStudies.Add(new StudyCommit{Id=study.Id,Key=j.StudyKey,At=DateTime.Now});
        bool web=study.Kind=="web";
        j.Outcome=web?"网页已归档":"已归档 "+study.Items.Count+" 篇论文";
        j.Reply=j.Outcome+" · "+Scholar.Clip(study.Title,54)+"\n"+
            Scholar.Clip(web?study.Items[0].Summary:study.Overview,134)+(web&&study.Items.Count==1&&study.Scope.Contains("未附")?"\n补充检索暂不可用。":"");
        h.Mem.Research(study);
        if(h.Panel!=null)h.Panel.ArchiveChanged();
    }
}
}
