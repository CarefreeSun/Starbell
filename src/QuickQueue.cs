using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Starbell {
internal enum QuickState { Waiting, Active, Finished, Cancelled }

// Data only. The WPF dispatcher owns every transition, including cancellation,
// progress callbacks and the one commit for a completed request.
internal sealed class QuickJob {
    internal readonly int Id;
    internal readonly string Query;
    internal readonly DateTime Submitted;
    internal readonly bool Auto,Priority;
    internal readonly int Version;
    internal readonly Stopwatch Clock=new Stopwatch();
    internal QuickState State;
    internal bool Active {get{return State==QuickState.Active;}}
    internal bool Waiting {get{return State==QuickState.Waiting;}}
    internal bool Cancelled {get{return State==QuickState.Cancelled;}}
    internal bool Done {get{return !Waiting&&!Active;}}
    internal bool Warning,Unread,Revoked,Committed,Chat,Clarify;
    internal bool MayReact;
    internal Cue? ReplyCue;
    internal string Stage="等待执行",Detail="",Reply="",Outcome="",Key="",StudyKey="";
    internal int Step,Total,Completion,DraftVersion,ParentId;
    internal DateTime Finished;
    internal CancellationTokenSource Source;
    internal Data Config;
    internal Intent Direct;
    internal string Memory="",ResearchMemory="",Previous="",Question="";
    internal List<Dictionary<string,string>> Thread=new List<Dictionary<string,string>>();
    internal Plan Plan;
    internal Entry Note;
    internal Study Study;
    internal long Stamp;
    internal string SavedTitle,SavedRepeat;
    internal bool HasReceipt {get{return Plan!=null||Note!=null||Study!=null;}}
    internal string Duration {
        get{var t=Clock.Elapsed;return ((int)t.TotalMinutes).ToString("00")+":"+t.Seconds.ToString("00");}
    }
    internal QuickJob(int id,string query,Data settings,int version,bool priority){
        Id=id;Query=query;Submitted=DateTime.Now;Version=version;Priority=priority;
        Auto=settings.AutoFile;
        MayReact=settings.LinkedMotion&&settings.ChatMotion&&!settings.PauseMotion;
        Config=new Data{Model=settings.Model,Effort=settings.Effort,KeyFile=settings.KeyFile,ResearchContext=settings.ResearchContext};
    }
    internal void ForgetReceipt(){Study=null;Plan=null;Note=null;}
    internal void ForgetContext(){Thread.Clear();Memory=ResearchMemory=Previous=Question="";MayReact=false;ReplyCue=null;}
    internal void IncludeClarification(){
        if(Previous.Length==0)return;
        Thread.Add(new Dictionary<string,string>{{"role","user"},{"content",Previous}});
        Thread.Add(new Dictionary<string,string>{{"role","assistant"},{"content",Question}});
    }
    internal void Remember(string answer){
        Thread.Add(new Dictionary<string,string>{{"role","user"},{"content",Query}});
        Thread.Add(new Dictionary<string,string>{{"role","assistant"},{"content",answer}});
        if(Thread.Count>6)Thread.RemoveRange(0,2);
    }
    // A normal submission never carries another task's prompt or answer.
    // Only an explicit clarification can extend the original user instruction.
    internal string RoutingText(){
        return Previous.Length==0?Query:"此前用户请求："+Previous+"\n助手追问（仅作背景）："+Question+"\n本轮补充："+Query;
    }
    internal string Literal {get{return Previous.Length==0?Query:Previous+"\n"+Query;}}
}

internal partial class QuickWindow {
    internal const int Capacity=8,RecentResults=30;
    internal readonly List<QuickJob> jobs=new List<QuickJob>();
    QuickJob selected,current,replyTo;
    bool advancing,background;
    int serial,historyVersion,draftVersion;
    Func<string,CancellationToken,Task<Intent>> parseOverride;
    Func<Action<StudyStep>,CancellationToken,Task<Study>> studyOverride;
    Func<List<Dictionary<string,string>>,CancellationToken,Task<string>> answerOverride;
    internal int WaitingCount {get{return jobs.Count(j=>j.Waiting);}}
    internal int ActiveCount {get{return jobs.Count(j=>j.Active);}}
    internal int UnreadCount {get{return jobs.Count(j=>j.Unread);}}
    internal int CompletionVersion {get;private set;}
    internal bool Running {get{return jobs.Any(j=>!j.Done);}}
    internal bool Unread {get{return jobs.Any(j=>j.Unread);}}
    QuickJob NoticeResult {get{return jobs.Where(j=>j.Unread).OrderByDescending(j=>j.Completion).FirstOrDefault()??selected;}}
    internal string Stage {get{return current==null?"等待执行":current.Stage;}}
    internal string Outcome {get{var j=NoticeResult;return j==null?"":j.Outcome;}}
    internal bool Warning {get{var j=NoticeResult;return j!=null&&j.Warning;}}
    internal string Duration {get{var j=current??NoticeResult;return j==null?"00:00":j.Duration;}}
    bool LostParent(QuickJob j){return j.ParentId!=0&&j.Version!=historyVersion;}
    bool ChooseReaction(QuickJob j){return j.MayReact&&j.Version==historyVersion&&h.Reactions.Enabled(Cue.Listen);}
    internal void RevokeReactions(){
        foreach(var job in jobs)if(!job.Done)job.MayReact=false;
    }
    bool CanFile(QuickJob j){return j.Auto&&!j.Revoked&&h.D.AutoFile&&!LostParent(j)&&!h.quitting;}
    internal void Mode(){
        if(!h.D.AutoFile)foreach(var j in jobs.Where(x=>!x.Done&&x.Auto))j.Revoked=true;
        mode.Text=h.D.Model+(h.D.AutoFile?"   ·   自动归档":"   ·   仅聊天");
    }
    internal void ResetHistory(){
        historyVersion++;
        foreach(var job in jobs)job.ForgetContext();
        replyTo=null;RefreshQueue();
    }
    static string StudyKey(Intent intent){
        if(intent==null)return "";
        if(intent.action=="web"){
            Uri uri;
            return "web:"+(Uri.TryCreate(intent.body,UriKind.Absolute,out uri)?
                uri.GetComponents(UriComponents.HttpRequestUrl,UriFormat.UriEscaped):intent.body);
        }
        if(intent.action!="papers")return "";
        return "papers:"+Regex.Replace(intent.title.Trim(),@"\s+"," ").ToLowerInvariant()+"/"+intent.months+"/"+intent.count;
    }
    bool StillFiled(QuickJob j){
        if(j.Note!=null)return h.D.Notes.Contains(j.Note);
        if(j.Plan!=null)return h.D.Plans.Contains(j.Plan)&&!j.Plan.Done;
        if(j.Study==null)return false;
        int bad;
        return ResearchShelf.Load(out bad).Any(s=>s.Id==j.Study.Id);
    }
    // Clearing visible receipts must not make an overlapping research task
    // eligible for a second archive. Keep only identifiers, not paper contents.
    sealed class StudyCommit {
        internal DateTime At;
        internal string Id,Key;
    }
    readonly List<StudyCommit> recentStudies=new List<StudyCommit>();
    void TrimRecent(){
        var cutoff=DateTime.Now.AddSeconds(-30);
        foreach(var item in jobs)if(!item.Done&&item.Submitted<cutoff)cutoff=item.Submitted;
        recentStudies.RemoveAll(s=>s.At<cutoff);
    }
    bool AlreadyArchived(QuickJob j){
        if(j.StudyKey=="")return false;
        var ids=recentStudies.Where(s=>s.Key==j.StudyKey&&s.At>=j.Submitted.AddSeconds(-30)).Select(s=>s.Id).ToArray();
        if(ids.Length==0)return false;
        int bad;
        return ResearchShelf.Load(out bad).Any(s=>ids.Contains(s.Id));
    }
    QuickJob Duplicate(QuickJob incoming,bool byStudy){
        // Also cover an older job that finished while this one was queued.
        foreach(var j in jobs.AsEnumerable().Reverse()){
            if(j==incoming)continue;
            if(byStudy?j.StudyKey!=incoming.StudyKey:j.Key!=incoming.Key)continue;
            if(!j.Done){if(!byStudy)return j;continue;}
            if(j.Finished>=incoming.Submitted.AddSeconds(-30)&&StillFiled(j))return j;
        }
        return null;
    }
    void Enqueue(string q){
        var parent=replyTo;
        bool priority=h.D.AutoFile&&(parent==null||parent.Clarify)&&
            (QuickTiming.Priority(q)||parent!=null&&parent.Priority);
        TrimRecent();
        var j=new QuickJob(serial+1,q,h.D,historyVersion,priority);
        if(parent!=null){
            j.ParentId=parent.Id;
            if(parent.Clarify){j.Previous=parent.Literal;j.Question=parent.Reply;}
            else j.Thread=parent.Thread.ToList();
            if(j.Previous.Length+q.Length>12000){Hint("连续补充的内容过长，请另起任务。");return;}
        }
        var immediate=priority&&parent==null?QuickTiming.Immediate(q,j.Submitted):null;
        if(j.Auto&&parent==null&&immediate==null)j.Direct=Intent.StudyShortcut(q);
        j.StudyKey=StudyKey(j.Direct);
        j.Key=(j.Auto?"auto:":"chat:")+(parent==null?"":parent.Id+"/")+
            (j.StudyKey!=""?j.StudyKey:"text:"+q);
        var duplicate=Duplicate(j,false);
        if(duplicate!=null){
            SelectJob(duplicate);
            if(!h.Check){input.Focus();input.SelectAll();}
            Hint(duplicate.Done?"刚刚已完成相同归档，已打开原回执。":"相同任务已在队列里，已定位到该任务。");
            return;
        }
        if(AlreadyArchived(j)){Hint("相同检索刚刚已归档，请在科研检索页查看。");return;}
        int pending=jobs.Count(x=>!x.Done);
        if(immediate==null&&pending>=Capacity+(priority?1:0)){
            Hint("队列已满，输入已保留。请等待或取消一项任务。");return;
        }
        if(immediate==null){
            // Snapshot relevant memories before *other* queued jobs can write theirs.
            bool web=j.Direct!=null&&j.Direct.action=="web";
            // A same-topic match can pick up a different conversation's user
            // messages. Only a deliberate recall request may cross chat threads.
            if(!web&&j.StudyKey=="")j.Memory=h.Mem.Context(q,includeChats:Host.RecallQuestion(q));
            if(!web&&j.Auto)j.ResearchMemory=h.Mem.Context(j.StudyKey!=""?j.Direct.title:q,true);
        }
        input.Clear();j.DraftVersion=draftVersion;replyTo=null;
        serial=j.Id;jobs.Add(j);selected=j;Hint("");background=false;
        if(!h.Check&&IsActive)input.Focus();
        if(immediate!=null){
            // This path is synchronous, never occupies the network slot and cannot
            // release or cancel a running research request.
            j.State=QuickState.Active;j.Clock.Start();
            try{ApplyIntent(j,immediate,"");}
            catch(Exception e){Fail(j,e,false);}
            FinishJob(j);return;
        }
        Advance();
        RefreshQueue(true);
    }
    void Advance(){
        if(advancing||h.quitting)return;
        advancing=true;
        try{
            while(current==null&&!h.quitting){
                var j=jobs.FirstOrDefault(x=>x.Waiting&&x.Priority)??jobs.FirstOrDefault(x=>x.Waiting);
                if(j==null)break;
                current=j;j.State=QuickState.Active;j.Clock.Start();
                j.Source=new CancellationTokenSource();
                h.Reactions.Start(j);
                Execute(j);
            }
        }finally{advancing=false;}
    }
    internal void CancelJob(QuickJob j){
        if(j==null||j.Done||j.Committed||!jobs.Contains(j))return;
        if(j.Waiting){FinishJob(j,true);return;}
        if(j.Source==null||j.Source.IsCancellationRequested)return;
        ShowStep(j,"正在取消","等待当前请求停止。");
        j.Source.Cancel();
        if(!j.Done)RefreshQueue();
    }
    internal void CancelTask(){CancelJob(current);}
    internal void CancelAll(){
        foreach(var j in jobs.Where(x=>x.Waiting).ToArray())CancelJob(j);
        CancelTask();
    }
    void FinishJob(QuickJob j,bool cancelled=false){
        if(j.Done)return;
        j.Clock.Stop();
        if(cancelled){j.Outcome="任务已取消";j.Reply="已取消，未归档。";j.Warning=false;}
        j.State=cancelled?QuickState.Cancelled:QuickState.Finished;
        j.Finished=DateTime.Now;j.Completion=++CompletionVersion;
        j.Unread=!cancelled&&(background||(!h.Check&&!IsVisible)||selected!=j);
        j.Stage=j.Outcome;j.Detail="";j.Memory=j.ResearchMemory="";j.Config=null;j.Direct=null;
        if(j.Source!=null){j.Source.Dispose();j.Source=null;}
        if(current==j)current=null;
        h.Reactions.Finished(j);
        if(h.quitting)return;
        if((j.Warning||cancelled)&&selected==j&&draftVersion==j.DraftVersion&&input.Text==""&&replyTo==null){
            input.Text=j.Query;input.CaretIndex=input.Text.Length;
        }
        while(jobs.Count(x=>x.Done)>RecentResults){
            var drop=jobs.Where(x=>x.Done&&x!=selected&&x!=replyTo).OrderBy(x=>x.Unread).ThenBy(x=>x.Completion).First();
            jobs.Remove(drop);
        }
        Advance();RefreshQueue(selected==j);
    }
    void Fail(QuickJob j,Exception e,bool study){
        j.Warning=true;j.Outcome="任务未完成";
        j.Reply=study?Scholar.Explain(e):Brain.Error(e);
        var audit=QueueLive.Current;
        if(h.Check&&audit!=null)audit.Failed(j,e);
    }
    void ShowStep(QuickJob j,string title,string detail,int step=0,int total=0){
        if(j!=current||!j.Active||j.Source.IsCancellationRequested||h.quitting)return;
        j.Stage=title;j.Detail=detail;j.Step=step;j.Total=total;
        RefreshQueue();
    }
    async Task<ChatReply> Answer(QuickJob j,CancellationToken token){
        var thread=j.Thread.ToList();
        thread.Add(new Dictionary<string,string>{{"role","user"},{"content",j.Query}});
        if(h.Check&&answerOverride!=null)return new ChatReply{reply=await answerOverride(thread,token)};
        if(ChooseReaction(j))return await Brain.Express(j.Config,thread,token,j.Memory);
        return new ChatReply{reply=await Brain.Ask(j.Config,thread,token,j.Memory)};
    }
    async void Execute(QuickJob j){
        bool research=false;
        var token=j.Source.Token;
        try{
            if(j.Revoked||j.Auto&&!h.D.AutoFile){
                j.Warning=true;j.Outcome="未执行";j.Reply="自动归档已关闭。请核对输入后重新提交。";return;
            }
            if(LostParent(j)){NoWrite(j);return;}
            if(j.Config.KeyFile!=h.D.KeyFile)throw new ApplicationException("连接设置已更改，请重新提交。");
            string prefix="";
            var q=j.Query;
            bool directChat=!j.Auto||j.Thread.Count>0||Host.RecallQuestion(q)&&h.D.Remember&&h.D.RecallMemory&&j.Previous=="";
            Intent result;
            ShowStep(j,directChat?"生成回复":"理解请求",directChat?"正在等待模型回复。":"正在识别本次请求中的操作。");
            if(directChat)result=new Intent{action="chat"};
            else{
                try{
                    if(j.Direct!=null)result=j.Direct;
                    else if(h.Check&&parseOverride!=null)result=await parseOverride(j.RoutingText(),token);
                    // A router with write authority never sees the memory snapshot.
                    // Only ask for a reaction here if this can be the final reply.
                    else result=await Intent.Parse(j.Config,j.RoutingText(),j.Submitted,token,j.Memory.Length==0&&ChooseReaction(j));
                }catch(Exception){
                    token.ThrowIfCancellationRequested();
                    result=Intent.Local(q,j.Submitted);if(result==null)throw;
                    prefix="AI 不可用，已用本地规则识别。\n";
                }
                token.ThrowIfCancellationRequested();
                if(LostParent(j)){NoWrite(j);return;}
                result=result.ForExecution();
                result.ValidateStudy(j.Literal);
            }
            if(result.action=="chat"){
                j.IncludeClarification();
                if(directChat||j.Memory.Length>0&&j.Version==historyVersion){
                    ShowStep(j,"生成回复",j.Memory.Length>0?"正在结合相关记忆组织回答。":"正在等待模型回复。");
                    var answer=await Answer(j,token);
                    token.ThrowIfCancellationRequested();
                    result.reply=answer.reply;result.reaction=answer.reaction;
                }
                if(String.IsNullOrWhiteSpace(result.reply))throw new System.IO.InvalidDataException();
                if(ChooseReaction(j))j.ReplyCue=ChatReaction.Decode(result.reaction);
                j.Chat=true;
                if(j.Version==historyVersion){
                    j.Remember(result.reply);
                    if(CanFile(j)&&!Host.RecallQuestion(q))h.Mem.Conversation("快捷对话",q);
                }
            }
            if(result.action=="papers"||result.action=="web"){
                research=true;
                await StudyFromChat(j,result,token);
            }else{
                token.ThrowIfCancellationRequested();
                if(!h.quitting)ApplyIntent(j,result,prefix);
            }
        }catch(Exception e){if(!token.IsCancellationRequested)Fail(j,e,research);}
        finally{FinishJob(j,token.IsCancellationRequested&&!j.Committed);}
    }
    async Task StudyFromChat(QuickJob j,Intent intent,CancellationToken token){
        if(!CanFile(j)){NoWrite(j);return;}
        j.StudyKey=StudyKey(intent);
        var repeat=Duplicate(j,true);
        if(repeat!=null||AlreadyArchived(j)){
            j.Outcome="已跳过重复归档";
            j.Reply=repeat==null?"相同检索刚刚已归档，请在科研检索页查看。":"相同检索已在任务 #"+repeat.Id+" 中完成。";
            return;
        }
        h.Reactions.Start(j,true);
        IProgress<StudyStep> progress=new Progress<StudyStep>(step=>ShowStep(j,step.Stage,step.Detail,step.Step,step.Total));
        bool web=intent.action=="web";
        j.Config.ResearchContext&=h.D.ResearchContext;
        ShowStep(j,web?"准备网页分析":"准备论文检索",web?"正在核对网页地址。":"正在确定主题、时间范围和篇数。");
        var work=h.Check&&studyOverride!=null?studyOverride(progress.Report,token):
            Scholar.Run(j.Config,web,web?intent.body:intent.title,intent.months,intent.count,progress.Report,token,web?"":j.ResearchMemory);
        var record=await work;
        token.ThrowIfCancellationRequested();
        int steps=web&&!j.Config.ResearchContext?3:4;
        ShowStep(j,"保存科研归档","正在写入本地科研库。",steps,steps);
        if(!h.quitting)FileStudy(j,record);
    }
}
}
