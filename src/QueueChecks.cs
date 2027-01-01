using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Starbell {
partial class QuickWindow {
    internal void QueueDraft(string text){input.Text=text;}
    internal void QueueAnswer(Func<List<Dictionary<string,string>>,CancellationToken,Task<string>> answer){answerOverride=answer;}
    internal void QueueFollow(){Follow();}
    internal void ClearDone(){Clear();}
    internal void ClickQueueAction(QuickJob job){
        var row=queueRows.Children.OfType<Border>().Single(b=>b.Tag==job);
        var action=((DockPanel)row.Child).Children.OfType<Button>().Single();
        action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    internal bool TestFollowButton {get{return continueChat.Visibility==Visibility.Visible;}}
}

public static partial class Tests {
    // These fixtures deliberately ignore cancellation until the test releases
    // the response. A cancelled request must never commit its late result.
    sealed class QueueRequest {
        internal string Message;
        internal CancellationToken Token;
        internal readonly TaskCompletionSource<Intent> Completion=new TaskCompletionSource<Intent>();
        internal void Answer(Intent result){
            Completion.SetResult(result);
            FlushQuickUI();
        }
    }
    static QuickWindow QueueWindow(Host h,List<QueueRequest> requests){
        var w=h.Quick=new QuickWindow(h);
        w.TestParser((message,ct)=>{
            var request=new QueueRequest{Message=message,Token=ct};
            requests.Add(request);
            return request.Completion.Task;
        });
        return w;
    }
    static QuickJob EnqueueFixture(QuickWindow w,string text){
        w.TestMessage(text);
        FlushQuickUI();
        return w.jobs.Last(j=>j.Query==text);
    }
    static void CheckQueue(Host h,string path){
        if(!h.Check)throw new InvalidOperationException();
        var previous=Data.Root;
        var root=Path.Combine(previous,"queue-"+Guid.NewGuid().ToString("N"));
        var data=Path.Combine(root,"data");
        var sync=SynchronizationContext.Current;
        var oldData=h.D;var oldMem=h.Mem;var oldBoard=h.Panel;var oldQuick=h.Quick;
        var oldError=h.saveError;
        try{
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(h.Dispatcher));
            Data.Root=root;
            Directory.CreateDirectory(data);
            h.Panel=null;
            h.D=new Data{AutoFile=true,Remember=false,KeyFile=Path.Combine(root,"no-credentials.fixture"),Model=Data.Astra};
            h.Mem=new MemoryBook(()=>h.D);
            CheckQueueOrdering(h,path);
            CheckQueueCancellation(h);
            CheckQueueCapacity(h);
            CheckQueueContext(h);
            CheckQueueIdempotence(h);
            CheckQueueSettings(h);
        }finally{
            h.D=oldData;h.Mem=oldMem;h.Panel=oldBoard;h.Quick=oldQuick;h.saveError=oldError;
            Data.Root=previous;
            SynchronizationContext.SetSynchronizationContext(sync);
            foreach(string file in new[]{"journal.json","journal.json.bak","memory.json"}){
                string item=Path.Combine(data,file);
                if(File.Exists(item))File.Delete(item);
            }
            foreach(string dir in new[]{Path.Combine(data,"research"),data,root})
                if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
        }
    }
    static void CheckQueueOrdering(Host h,string path){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        var studyTask=new TaskCompletionSource<Study>();
        int lookups=0,bad;
        Action<StudyStep> report=null;
        CancellationToken studyToken=CancellationToken.None;
        w.TestStudy((progress,ct)=>{lookups++;report=progress;studyToken=ct;return studyTask.Task;});
        var paper=EnqueueFixture(w,"帮我找近半年关于图神经网络的 5 篇代表论文");
        var first=EnqueueFixture(w,"解释一下海陆风的成因");
        var skip=EnqueueFixture(w,"介绍一下沙丘的形成");
        var second=EnqueueFixture(w,"什么是行星的逆行现象");
        var weekly=EnqueueFixture(w,"请给我安排每周二下午四点提醒我组会");
        Expect(lookups==1&&requests.Count==0&&paper.Active&&first.Waiting&&weekly.Waiting&&weekly.Priority&&
            w.ActiveCount==1&&w.WaitingCount==4,"queue keeps one remote operation active and tags a pending reminder");
        w.TestMessage(paper.Query);w.TestMessage(second.Query);FlushQuickUI();
        Expect(w.jobs.Count==5&&lookups==1&&w.jobs.Select(j=>j.Id).Distinct().Count()==5,
            "queue coalesces duplicate active and waiting submissions");
        report(new StudyStep("筛选代表论文","已找到 18 篇候选，正在比较方法与证据。",3));FlushQuickUI();
        Expect(paper.Step==3&&paper.Total==4&&paper.Stage=="筛选代表论文"&&first.Stage!=paper.Stage,
            "queue progress belongs only to the reporting task");
        var urgent=EnqueueFixture(w,"5分钟后提醒我测试优先级");
        Expect(urgent.Done&&paper.Active&&!studyToken.IsCancellationRequested&&requests.Count==0&&
            Data.Load().Plans.Single().Title.Contains("测试优先级"),"immediate reminder bypasses an ongoing lookup without interrupting it");
        w.SelectJob(paper);
        RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick-queue.png"),(int)w.Width);
        w.ClickQueueAction(skip);FlushQuickUI();
        Expect(skip.Cancelled&&skip.Done&&w.WaitingCount==3&&!studyToken.IsCancellationRequested,
            "cancelling one waiting task leaves the running operation intact");
        w.Dismiss();
        var study=new Study{Title="图神经网络",Model=Data.Astra,Overview="示例摘要"};
        study.Items.Add(new StudyItem{Title="示例论文",Url="https://example.org/queue"});
        studyTask.SetResult(study);FlushQuickUI();
        Expect(requests.Count==1&&weekly.Active&&first.Waiting&&requests[0].Message.Contains(weekly.Query)&&
            ResearchShelf.Load(out bad).Count==1,"queued reminder starts before older ordinary work after a single research commit");
        var badge=new QuickNotice(()=>{});
        badge.Update(w,true);
        Expect(QuickNotice.Counts(w).Contains("未读 1")&&w.Outcome.Contains("1 篇")&&w.Stage==weekly.Stage,
            "tray keeps current stage and the older unread receipt separate");
        RenderQuick((FrameworkElement)badge.Content,Path.Combine(path,"quick-queue-badge.png"),(int)badge.Width);
        string received=paper.Reply;
        report(new StudyStep("过期进度","旧操作的回调",1));FlushQuickUI();
        Expect(paper.Done&&received==paper.Reply&&weekly.Stage!="过期进度",
            "late progress cannot overwrite a receipt or the next task");
        requests[0].Answer(new Intent{action="reminder",title="组会",repeat="每周",when=DateTime.Today.AddDays(7).AddHours(16).ToString("yyyy-MM-dd HH:mm")});
        Expect(requests.Count==2&&first.Active&&second.Waiting&&requests[1].Message.Contains(first.Query)&&
            !requests[1].Message.Contains("组会"),"ordinary jobs resume in submission order without reminder context");
        requests[1].Answer(new Intent{action="chat",reply="海陆风示例回答"});
        Expect(requests.Count==3&&second.Active&&requests[2].Message.Contains(second.Query)&&
            !requests[2].Message.Contains("海陆风")&&!requests.Any(r=>r.Message.Contains(skip.Query)),
            "queued chat never inherits a previous exchange or sends a cancelled item");
        requests[2].Answer(new Intent{action="chat",reply="行星示例回答"});
        Expect(!w.Running&&paper.Unread&&weekly.Unread&&first.Unread&&second.Unread&&w.UnreadCount>=4,
            "several hidden completions retain individual unread states");
        int unread=w.UnreadCount;
        w.ClickQueueAction(first);
        Expect(w.UnreadCount==unread-1&&second.Unread&&w.TestReply==first.Reply&&!w.TestReceipt,
            "opening one chat result does not acknowledge a different result");
        w.SelectJob(paper);
        Expect(w.TestReceipt&&w.TestReply==received&&w.TestReply.Contains("图神经网络"),
            "an older research receipt remains addressable");
        RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick-queue-result.png"),(int)w.Width);
        w.SelectJob(urgent);w.Undo();
        Expect(Data.Load().Plans.Single().Title=="组会"&&ResearchShelf.Load(out bad).Count==1&&
            second.Reply=="行星示例回答","undo targets only the selected reminder");
        w.SelectJob(paper);w.Undo();
        Expect(ResearchShelf.Load(out bad).Count==0&&Data.Load().Plans.Count==1,
            "undo of an older archive leaves the unrelated reminder intact");
        w.SelectJob(weekly);w.Undo();
        Expect(Data.Load().Plans.Count==0,"remaining reminder has its own independent undo");
        var next=EnqueueFixture(w,"介绍一下热带气旋");
        Expect(requests.Count==4&&!requests[3].Message.Contains("行星")&&!requests[3].Message.Contains("海陆风"),
            "a fresh submission after queue drain does not reuse another job's chat");
        requests[3].Answer(new Intent{action="chat",reply="示例"});
        Expect(next.Done&&!w.Running,"queue accepts a new task after draining");
    }
    static void CheckQueueCancellation(Host h){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        var current=EnqueueFixture(w,"整理银湾水样的复核结果");
        var waiting=EnqueueFixture(w,"介绍一下极光");
        const string draft="手头还没发出的新句子";
        w.QueueDraft(draft);
        w.ClickQueueAction(current);FlushQuickUI();
        Expect(requests[0].Token.IsCancellationRequested,"active cancellation targets the current request token");
        requests[0].Answer(new Intent{action="note",title="不应归档",body="迟到的记录",group="实验"});
        Expect(current.Cancelled&&requests.Count==2&&waiting.Active&&!requests[1].Token.IsCancellationRequested&&
            Data.Load().Notes.Count==0&&w.TestInput==draft,"late cancelled result is discarded without clobbering a newer draft");
        var tail=EnqueueFixture(w,"介绍一下流星雨");
        w.QueueDraft(draft);
        requests[1].Completion.SetException(new ApplicationException("模拟网络中断"));FlushQuickUI();
        Expect(waiting.Done&&tail.Active&&requests.Count==3&&w.TestInput==draft,
            "one failed task preserves the draft and releases the next task");
        requests[2].Answer(new Intent{action="chat",reply="流星雨示例回答"});
        Expect(!w.Running&&tail.Reply=="流星雨示例回答"&&w.TestInput==draft&&Data.Load().Notes.Count==0,
            "completion of another task cannot clear the draft or restore cancelled work");
    }
    static void CheckQueueCapacity(Host h){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        for(int i=0;i<8;i++)EnqueueFixture(w,"介绍天文学概念 "+(i+1));
        const string extra="介绍大气物理";
        w.TestMessage(extra);FlushQuickUI();
        Expect(requests.Count==1&&w.ActiveCount==1&&w.WaitingCount==7&&w.TestInput==extra,
            "at capacity the queue preserves the rejected submission without another request");
        var priority=EnqueueFixture(w,"10分钟后提醒我检查烘箱");
        Expect(priority.Done&&Data.Load().Plans.Single().Title.Contains("检查烘箱")&&w.WaitingCount==7,
            "a full normal queue still accepts an immediate reminder");
        var reserved=EnqueueFixture(w,"每周一下午三点提醒我项目周报");
        Expect(reserved.Priority&&reserved.Waiting&&w.WaitingCount==8,"reserved slot accepts a complex reminder above normal capacity");
        w.TestMessage("每周二上午提醒我参加讨论");
        Expect(w.WaitingCount==8&&w.TestInput.Contains("参加讨论"),"the reminder reservation cannot grow without bound");
        w.CancelJob(reserved);
        foreach(var queued in w.jobs.Where(j=>j.Waiting).ToArray())w.CancelJob(queued);
        w.CancelJob(w.jobs.Single(j=>j.Active));
        requests[0].Answer(new Intent{action="chat",reply="已取消"});
        Expect(!w.Running&&requests.Count==1&&w.jobs.Count(j=>j.Cancelled)==9,
            "draining a cancelled queue does not issue any waiting requests");
        w.SelectJob(priority);w.Undo();
        Expect(Data.Load().Plans.Count==0,"urgent reminder remains undoable after other tasks are cancelled");
    }
    static void CheckQueueContext(Host h){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        var first=EnqueueFixture(w,"解释火山形成过程");
        requests[0].Answer(new Intent{action="chat",reply="火山样例甲"});
        var unrelated=EnqueueFixture(w,"介绍极地冰川");
        w.SelectJob(first);
        Expect(w.TestFollowButton,"completed chat offers explicit continuation");
        w.QueueFollow();
        string seen="";
        var reply=new TaskCompletionSource<string>();
        w.QueueAnswer((messages,ct)=>{seen=Data.Json().Serialize(messages);return reply.Task;});
        var child=EnqueueFixture(w,"简化第二段");
        requests[1].Answer(new Intent{action="chat",reply="冰川样例乙"});
        Expect(child.Active&&child.ParentId==first.Id&&seen.Contains(first.Query)&&seen.Contains(first.Reply)&&
            seen.Contains(child.Query)&&!seen.Contains(unrelated.Query)&&!seen.Contains(unrelated.Reply)&&requests.Count==2,
            "queued follow-up carries only the explicitly selected thread");
        reply.SetResult("简化后的火山样例");FlushQuickUI();
        var question=EnqueueFixture(w,"帮我安排一次组会");
        requests[2].Answer(new Intent{action="clarify",reply="需要在哪天提醒？"});
        var independent=EnqueueFixture(w,"星光是怎么产生的");
        Expect(!requests[3].Message.Contains("组会")&&!requests[3].Message.Contains(first.Query),
            "an unrelated new job never consumes another job's clarification");
        w.SelectJob(question);w.QueueFollow();
        var supplement=EnqueueFixture(w,"下周五下午一点");
        requests[3].Answer(new Intent{action="chat",reply="星光样例"});
        Expect(independent.Done&&supplement.Active&&requests[4].Message.Contains(question.Query)&&
            requests[4].Message.Contains(supplement.Query)&&!requests[4].Message.Contains(independent.Query),
            "a clarification attaches to its selected request only");
        h.ResetMemoryContext();
        requests[4].Answer(new Intent{action="reminder",minutes=15,title="不可保存"});
        Expect(supplement.Warning&&supplement.Done&&!w.TestFollowButton&&h.D.Plans.Count==0,
            "reset during a clarification prevents stale action and context reuse");
    }
    static void CheckQueueIdempotence(Host h){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        int calls=0,bad;
        var pending=new TaskCompletionSource<Study>();
        w.TestStudy((progress,ct)=>{calls++;return pending.Task;});
        const string q="查找近半年关于海洋风电的 3 篇论文";
        var primary=EnqueueFixture(w,q);
        w.TestMessage("帮我找近半年关于海洋风电的 3 篇代表论文");FlushQuickUI();
        Expect(calls==1&&w.jobs.Count==1&&primary.Active,"equivalent direct research requests coalesce before a second lookup");
        var study=new Study{Title="海洋风电",Model=Data.Astra};
        study.Items.Add(new StudyItem{Title="离线样例",Url="https://example.org/fixture"});
        pending.SetResult(study);FlushQuickUI();
        w.TestMessage(q);FlushQuickUI();
        Expect(calls==1&&w.jobs.Count==1&&w.TestReceipt&&ResearchShelf.Load(out bad).Count==1,
            "resubmitting a just-filed study reopens its only receipt");
        w.ClearDone();w.TestMessage(q);
        Expect(calls==1&&w.jobs.Count==0&&ResearchShelf.Load(out bad).Single().Id==study.Id,
            "clearing receipts cannot bypass recent-archive protection");
        ResearchShelf.Delete(study);h.Mem.Remove("study:"+study.Id);
        pending=new TaskCompletionSource<Study>();
        var again=EnqueueFixture(w,q);
        Expect(calls==2&&again.Active,"removing an archive permits an intentional new lookup");
        w.CancelJob(again);
        pending.SetResult(study);FlushQuickUI();
        Expect(again.Cancelled&&ResearchShelf.Load(out bad).Count==0,"a cancelled research response cannot recreate an archive");
        pending=new TaskCompletionSource<Study>();
        var web=EnqueueFixture(w,"https://example.org/Paper?id=1#methods");
        w.TestMessage("分析这个网址 https://EXAMPLE.ORG/Paper?id=1#results");
        Expect(w.jobs.Count(j=>!j.Done)==1&&calls==3,"equivalent web requests ignore fragments and hostname case");
        var different=EnqueueFixture(w,"https://example.org/Paper?id=2");
        Expect(different.Waiting&&different.StudyKey!=web.StudyKey,"different article query parameters stay distinct");
        w.CancelAll();pending.SetResult(study);FlushQuickUI();
        Expect(different.Cancelled&&web.Cancelled&&ResearchShelf.Load(out bad).Count==0,"queue cancellation leaves no pending web archive");
    }
    static void CheckQueueSettings(Host h){
        var requests=new List<QueueRequest>();
        var w=QueueWindow(h,requests);
        var one=EnqueueFixture(w,"把分组假设归入实验记录");
        var two=EnqueueFixture(w,"把清单放进笔记");
        h.D.AutoFile=false;w.ResetHistory();w.Mode();
        h.D.AutoFile=true;w.Mode();
        requests[0].Answer(new Intent{action="note",body="不得写入",title="临时",group="实验"});
        Expect(one.Warning&&two.Warning&&requests.Count==1&&!w.Running&&Data.Load().Notes.Count==0,
            "re-enabling auto filing does not restore revoked permissions on current or queued jobs");
        var wait=EnqueueFixture(w,"解释季风的形成");
        var dropped=EnqueueFixture(w,"解释大气环流");
        w.CancelAll();
        requests[1].Answer(new Intent{action="chat",reply="模拟返回"});
        Expect(wait.Cancelled&&dropped.Cancelled&&!w.Running&&requests.Count==2,
            "shutdown cancellation never dispatches a waiting job");
    }
}
}
