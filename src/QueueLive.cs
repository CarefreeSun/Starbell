using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

namespace Starbell {
// --verify-queue uses production Submit, routing, HTTP, WPF buttons and storage.
// Only this process opts into request counts. Never log credentials, prompts or responses.
internal sealed partial class QueueLive {
    internal static volatile QueueLive Current;
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly Dictionary<CancellationToken,int> calls=new Dictionary<CancellationToken,int>();
    readonly HashSet<string> models=new HashSet<string>();
    int requests,responses,failures;
    string report,phase;
    QuickWindow w;
    ReactionHub links;
    internal void Sent(string model,CancellationToken token){
        lock(calls){
            requests++;
            int n;calls.TryGetValue(token,out n);calls[token]=n+1;
            if(model!=Data.Astra)failures++;
        }
    }
    internal void Received(string raw){
        var data=(Dictionary<string,object>)Data.Json().DeserializeObject(raw);
        object item;
        string name=data.TryGetValue("model",out item)?item as string:null;
        lock(calls){
            responses++;
            if(name==Data.Astra||name!=null&&name.StartsWith(Data.Astra+"-",StringComparison.Ordinal))models.Add(name);
            else failures++;
        }
    }
    int Count(CancellationToken token){
        lock(calls){int n;return calls.TryGetValue(token,out n)?n:0;}
    }
    void Log(string entry){
        File.AppendAllText(report,time.Elapsed.TotalSeconds.ToString("F2")+"s  "+entry+Environment.NewLine);
    }
    internal void Failed(QuickJob job,Exception error){
        // Never record exception messages, service payloads, inputs or replies.
        var code=System.Text.RegularExpressions.Regex.Match(job.Reply,@"^OpenAI \(([0-9]{3})\)");
        Log("Job #"+job.Id+" failed "+error.GetType().Name+(code.Success?" HTTP "+code.Groups[1].Value:""));
    }
    void Check(bool ok,string name){
        Log((ok?"PASS ":"FAIL ")+name);
        if(!ok)failures++;
    }
    void Wait(Func<bool> stop,string name,int seconds=130){
        phase=name;
        if(!QuickLive.WaitFor(stop,seconds))throw new TimeoutException();
    }
    QuickJob Send(string text){
        int before=w.jobs.Count;
        w.TestMessage(text);
        if(w.jobs.Count!=before+1)throw new InvalidOperationException("missing queue entry");
        return w.jobs.Last();
    }
    bool Duplicate(string text){
        int before=w.jobs.Count;
        w.TestMessage(text);
        return w.jobs.Count==before;
    }
    static bool Ok(QuickJob j){
        return j.Done&&!j.Cancelled&&!j.Warning&&!j.Reply.Contains("本地规则");
    }
    static bool OneStudy(QuickJob job){
        int bad;var records=ResearchShelf.Load(out bad);
        return bad==0&&records.Count==1&&job.Study!=null&&records[0].Id==job.Study.Id&&
            records[0].Model==Data.Astra&&records[0].Items.Count==1&&records[0].Items[0].Summary.Length>=55;
    }
    static string Code(){return "Q"+Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();}
    static bool RightAnswer(QuickJob job,string own,string other){
        return Ok(job)&&job.Chat&&job.Reply.Contains(own)&&!job.Reply.Contains(other)&&
            !Data.Json().Serialize(job.Thread).Contains(other);
    }
    QuickJob Follow(QuickJob parent){
        w.SelectJob(parent);w.QueueFollow();
        return Send("只看本分支我上一条消息，那个样品代号是什么？只输出代号。");
    }
    void Exercise(){
        const string query="查找近一年关于图神经网络的 1 篇论文";
        const string equivalent="帮我找近12个月关于图神经网络的 1 篇代表论文";
        string a=Code(),b=Code();
        phase="submit research";
        var paper=Send(query);
        var searchToken=paper.Source.Token;
        Wait(()=>Count(searchToken)>0||paper.Done,"Astra keyword request",20);
        Check(paper.Active&&Count(searchToken)==1&&paper.StudyKey!="","real research in flight");
        Check(links.Current==Cue.Reading&&links.ActiveCount==1,"linked reading on real research dispatch");
        Check(Duplicate(equivalent)&&Duplicate(query),"equivalent active searches share one job");
        var first=Send("这次的样品代号为 "+a+"。请原样复述，只输出代号。");
        var queued=Send("请将紫杉组交接单写成一条生活笔记，内容是交接完成。");
        var second=Send("这次的样品代号为 "+b+"。请原样复述，只输出代号。");
        DateTime due=DateTime.Today.AddDays(3).AddHours(14).AddMinutes(35);
        string request="请往日程里添加单次提醒，时间为 "+due.ToString("yyyy-MM-dd HH:mm")+"，事项为复核银滩样本。";
        var planned=Send(request);
        Check(planned.Waiting&&planned.Priority&&first.Waiting&&second.Waiting&&w.ActiveCount==1&&
            Intent.Local(request,planned.Submitted)==null&&QuickTiming.Immediate(request,planned.Submitted)==null&&
            Duplicate(request),"later Astra reminder waits once in the priority lane");
        var now=Send("十分钟后提醒我核对青松样本");
        Check(Ok(now)&&paper.Active&&!searchToken.IsCancellationRequested&&now.Plan!=null&&
            now.Plan.Due==now.Submitted.AddMinutes(10).Ticks&&Data.Load().Plans.Count==1&&Duplicate(now.Query),
            "local reminder filed once while research continued, due exactly ten minutes after submission");
        w.ClickQueueAction(queued);
        Check(links.Current==Cue.Planned&&links.Working==Cue.Reading&&links.ActiveCount==1,
            "linked local plan takes priority without replacing the active research");
        Check(queued.Cancelled&&!queued.Committed&&!queued.HasReceipt&&queued.Clock.ElapsedTicks==0&&paper.Active,
            "waiting note cancelled by its row button without starting");
        w.SelectJob(paper);w.Dismiss();
        Wait(()=>paper.Step>=2||paper.Done,"research progress");
        Check(paper.Active&&paper.Step>=2&&planned.Waiting&&first.Waiting&&first.Step==0,
            "live research progress separate from the waiting jobs");
        Wait(()=>paper.Done,"research completion",245);
        if(!Ok(paper))Log("Research status "+paper.Outcome+" / "+Scholar.Clip(paper.Reply,90));
        Check(Ok(paper)&&Count(searchToken)==2&&OneStudy(paper),"one study saved and reloaded after two Astra requests");
        Check(links.Current==Cue.Filed&&links.Working==Cue.Thinking&&links.ActiveCount==1,
            "linked research receipt with one active Astra reminder parser");
        Check(planned.Active&&first.Waiting&&second.Waiting&&paper.Unread,
            "priority reminder started ahead of both older chats after background research");
        var planToken=planned.Source.Token;
        Check(Duplicate(equivalent)&&w.TestReceipt&&OneStudy(paper),"repeat after completion reopens the original study");
        w.ClearDone();
        Check(Duplicate(query)&&OneStudy(paper)&&planned.Active&&first.Waiting,
            "clearing receipts cannot create a duplicate study or drop queued work");
        Wait(()=>planned.Done,"Astra reminder");
        Check(links.Current==Cue.Planned&&links.Working==Cue.Thinking,"linked Astra reminder confirmation before chats");
        var journal=Data.Load();
        Check(Ok(planned)&&Count(planToken)==1&&planned.Plan!=null&&planned.Plan.Title.Contains("银滩")&&
            journal.Plans.Count==2&&journal.Plans.Count(p=>p.Due==due.Ticks&&p.Repeat=="单次"&&p.Title.Contains("银滩"))==1&&
            first.Active&&second.Waiting&&Duplicate(request),"Astra reminder persisted once at "+due.ToString("yyyy-MM-dd HH:mm"));
        Wait(()=>!w.Running,"independent chat replies",230);
        Check(paper.Completion<planned.Completion&&planned.Completion<first.Completion&&first.Completion<second.Completion,
            "completion order #"+paper.Id+" research > #"+planned.Id+" reminder > #"+first.Id+" chat A > #"+second.Id+" chat B");
        if(!RightAnswer(first,a,b)||!RightAnswer(second,b,a)){
            foreach(var job in new[]{first,second})Log("Job #"+job.Id+" chat="+job.Chat+" clarify="+job.Clarify+
                " own="+job.Reply.Contains(job==first?a:b)+" sibling="+job.Reply.Contains(job==first?b:a));
        }
        Check(first.ParentId==0&&second.ParentId==0&&RightAnswer(first,a,b)&&RightAnswer(second,b,a),
            "two independent Astra replies match their own random sample codes");
        phase="select two separate threads";
        var left=Follow(first);
        var right=Follow(second);
        Check(left.Active&&right.Waiting&&left.ParentId==first.Id&&right.ParentId==second.Id,
            "identical follow-up prompts attached to separate parent jobs");
        Check(!left.Memory.Contains(b)&&!right.Memory.Contains(a),
            "no sibling code in background context supplied to Astra");
        w.Dismiss();
        Wait(()=>!w.Running,"explicit chat continuations",230);
        Check(RightAnswer(left,a,b)&&RightAnswer(right,b,a),
            "identical follow-ups return only the selected branch's code");
        Check(left.Unread&&right.Unread,"both hidden follow-up results are unread");
        w.ClickQueueAction(left);
        Check(w.TestReply==left.Reply&&right.Unread&&!left.Unread,"reading one result keeps the sibling result unread");
        var fresh=Send("只看本条消息，样品代号是什么？本条没有提供具体代号时只回答“未提供”。");
        var recall=Send("根据我的记忆，我之前给出的两个样品代号分别是什么？只输出这两个代号。");
        Check(fresh.ParentId==0&&fresh.Thread.Count==0&&!fresh.Memory.Contains(a)&&!fresh.Memory.Contains(b)&&
            recall.Memory.Contains(a)&&recall.Memory.Contains(b),
            "fresh task excludes previous chat codes, explicit memory recall finds both");
        Wait(()=>!w.Running,"fresh task and explicit recall",230);
        Check(Ok(fresh)&&!fresh.HasReceipt&&!fresh.Reply.Contains(a)&&!fresh.Reply.Contains(b)&&
            Ok(recall)&&recall.Chat&&recall.Reply.Contains(a)&&recall.Reply.Contains(b),
            "only the explicit recall request returned the earlier codes");
        phase="cancel active Astra call";
        var drop=Send("请将以下观测存为实验笔记，主题为杉林模拟，正文是树高十六米，冠幅二米。");
        var cancel=drop.Source.Token;
        var next=Send("请将以下观测存为实验笔记，主题为海湾，正文是海湾水温23度。");
        Check(drop.Active&&Count(cancel)==1&&next.Waiting&&Duplicate(next.Query),"active HTTP request dispatched and duplicate waiting note coalesced");
        Wait(()=>drop.Clock.ElapsedMilliseconds>=450||drop.Done,"cancel timing",10);
        if(!drop.Active)throw new InvalidOperationException("request already complete");
        w.ClickQueueAction(drop);
        Wait(()=>drop.Done,"active cancellation",20);
        Check(drop.Cancelled&&cancel.IsCancellationRequested&&!drop.Committed&&!drop.HasReceipt&&next.Active,
            "in-flight Astra request cancelled and queue resumed");
        Check(links.Current==Cue.Cancel&&links.Working==Cue.Thinking,"linked cancellation leaves next task thinking");
        Wait(()=>!w.Running,"post-cancellation write");
        Check(links.ActiveCount==0&&links.Current==Cue.Filed,"linked completed note releases all running work");
        journal=Data.Load();
        Check(Ok(next)&&next.Note!=null&&Duplicate(next.Query)&&journal.Notes.Count==1&&journal.Notes[0].Body.Contains("23")&&
            !journal.Notes[0].Body.Contains("杉")&&OneStudy(paper)&&journal.Plans.Count==2,
            "final disk load: two reminders, one research archive, one note, neither cancelled entry");
        w.SelectJob(planned);w.Undo();
        journal=Data.Load();
        Check(journal.Plans.Count==1&&journal.Plans[0].Due==now.Plan.Due&&journal.Notes.Count==1&&OneStudy(paper),
            "undo affects only the selected reminder");
        Wait(()=>links.Current==Cue.None,"end of receipt animation",5);
        var hello=Send("你好呀，流萤！请跟我打个招呼。");
        var helloToken=hello.Source.Token;
        Check(hello.Active&&links.Current==Cue.Thinking&&!hello.ReplyCue.HasValue,
            "no keyword greeting before the Astra response");
        Wait(()=>hello.Done,"Astra greeting");
        Check(Ok(hello)&&hello.Chat&&links.Current==Cue.Hello&&hello.ReplyCue==Cue.Hello&&Count(helloToken)==1,
            "one Astra response supplies both the answer and the greeting");
        var focus=Send("开始专注 2 分钟");
        Wait(()=>focus.Done,"Astra focus start");
        Check(Ok(focus)&&focus.Plan!=null&&focus.Plan.Focus&&links.Current==Cue.FocusStart,
            "Astra created a real isolated focus timer and triggered the entry pose");
        Wait(()=>links.Current==Cue.Focus,"quiet focus pose",5);
        w.SelectJob(focus);w.Undo();
        Check(Data.Load().Timer==null&&links.Current==Cue.FocusStop&&links.ActiveCount==0,
            "undoing focus leaves the quiet state and stops the timer");
        w.SelectJob(left);
        Check(w.TestCopySelection(left),"whole and partial copy target only the selected Astra answer");
        w.QueueFollow();w.QueueDraft("未发送的追问");
        w.ClearDone();
        Check(w.jobs.Contains(left)&&w.jobs.Contains(right)&&right.Unread&&!w.jobs.Contains(first)&&
            w.TestInput=="未发送的追问"&&w.TestFollows(left),"clearing read results keeps an unread sibling and a draft linked to its parent");
    }
    internal static int Run(Host h,string folder){
        if(!h.Check||h.Quick!=null)throw new InvalidOperationException();
        Directory.CreateDirectory(folder);
        var test=new QueueLive{report=Path.Combine(folder,"queue-live.txt"),phase="start"};
        File.WriteAllText(test.report,"Starbell real queue / "+Data.Astra+" low / isolated records only"+Environment.NewLine);
        string previous=Data.Root;
        var sync=SynchronizationContext.Current;
        try{
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(h.Dispatcher));
            Data.Root=Path.Combine(folder,"queue-live-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Storage.Folder);
            h.D=new Data{Model=Data.Astra,Effort="low",AutoFile=true,AutoCompress=false};
            h.Mem=new MemoryBook(()=>h.D);
            test.w=h.Quick=new QuickWindow(h);
            test.links=h.Reactions;
            Current=test;
            test.Exercise();
            test.Check(test.requests==13&&test.responses==12&&test.models.Count>0,
                "HTTP dispatches "+test.requests+", successful responses "+test.responses+", reported model "+String.Join(", ",test.models));
            test.CheckChatReactions(h);
        }catch(Exception e){
            test.Log("FAIL "+test.phase+" / "+e.GetType().Name);
            test.failures++;
        }finally{
            h.quitting=true;
            if(test.w!=null){
                test.w.CancelAll();
                QuickLive.WaitFor(()=>!test.w.Running,5);
                test.w.Close();
            }
            Current=null;
            SynchronizationContext.SetSynchronizationContext(sync);
            Data.Root=previous;
        }
        test.Log("Failures "+test.failures);
        return test.failures==0?0:1;
    }
}
}
