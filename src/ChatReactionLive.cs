using System;
using System.Linq;

namespace Starbell {
// Uses the same isolated Astra session as --verify-queue. The report contains
// only checks, counts and allow-listed visual choices, not reply/memory text.
internal sealed partial class QueueLive {
    static bool Plain(QuickJob j){
        return Ok(j)&&j.Chat&&!String.IsNullOrWhiteSpace(j.Reply)&&!j.Reply.Contains("\"reaction\"")&&
            j.Thread.Count>=2&&j.Thread.Last()["content"]==j.Reply&&
            j.Thread.All(m=>m.Count==2&&m.ContainsKey("role")&&m.ContainsKey("content")&&!m["content"].Contains("\"reaction\""));
    }
    static string Choice(QuickJob job){return job.ReplyCue.HasValue?job.ReplyCue.Value.ToString():"absent";}
    void CheckChatReactions(Host h){
        phase="start isolated reply checks";
        int start=requests;
        w.ResetHistory();w.QueueDraft("");
        h.D.AutoFile=false;w.Mode();
        const string result="刚拆开信封，里面是蓝色卡片。";
        var a=Send("我盼了两年的驻地创作申请明天出结果。规则是蓝色卡片代表全额资助录取，灰色代表落选。我把全部心血都投入了这次申请。");
        var b=Send("我盼了两年的驻地创作申请明天出结果。规则是灰色卡片代表全额资助录取，蓝色代表落选。我把全部心血都投入了这次申请。");
        Wait(()=>!w.Running,"Astra two independent contexts");
        Check(Plain(a)&&Plain(b)&&a.ParentId==0&&b.ParentId==0&&a.ReplyCue.HasValue&&b.ReplyCue.HasValue,
            "chat-only mode stores text and keeps model expressions separate");
        w.SelectJob(a);w.QueueFollow();var positive=Send(result);
        w.SelectJob(b);w.QueueFollow();var negative=Send(result);
        w.Dismiss();
        Wait(()=>positive.Done,"positive branch follow-up");
        Check(Plain(positive)&&positive.ReplyCue==Cue.Happy&&links.Current==positive.ReplyCue&&positive.ParentId==a.Id&&
            !positive.Thread.Any(m=>m["content"]==b.Query),"same line in acceptance branch -> "+Choice(positive));
        Wait(()=>negative.Done,"negative branch follow-up");
        Check(Plain(negative)&&negative.ReplyCue==Cue.Comfort&&links.Current==negative.ReplyCue&&negative.ParentId==b.Id&&
            !negative.Thread.Any(m=>m["content"]==a.Query),"same line in rejection branch -> "+Choice(negative));
        Check(requests==start+4&&positive.Unread&&negative.Unread,"four chat turns, four HTTP requests, both hidden results unread");
        h.D.AutoFile=true;w.ResetHistory();w.Mode();
        phase="prepare local test memory";
        const string good="白鹭计划是我为之努力三年的梦想。通知的代号若是苔原，表示我拿到了最期待的全额资助，我会非常激动。";
        const string bad="白鹭计划是我为之努力三年的梦想。通知的代号若是苔原，表示我的申请被最终否决，我会非常伤心。";
        const string news="白鹭计划来信了，通知上的代号是苔原。";
        Check(h.Mem.Write(good,false),"isolated long-term memory stored");
        h.Mem=new MemoryBook(()=>h.D);
        var card=h.Mem.Cards.Single(x=>x.Kind=="手记"&&x.Text==good);
        var won=Send(news);
        bool matched=won.Memory.Contains("全额资助")&&!won.Memory.Contains("最终否决");
        Wait(()=>won.Done,"Astra after reloading a stored memory");
        Check(matched&&Plain(won)&&won.ParentId==0&&won.ReplyCue==Cue.Happy&&links.Current==Cue.Happy&&
            !won.Thread.Any(m=>m["content"]==good),"reloaded memory, no parent -> "+Choice(won));
        Check(h.Mem.Edit(card.Id,bad),"corrected isolated memory");
        h.ResetMemoryContext();h.Mem=new MemoryBook(()=>h.D);
        var lost=Send(news);
        matched=lost.Memory.Contains("最终否决")&&!lost.Memory.Contains("全额资助");
        Wait(()=>lost.Done,"Astra after correcting stored memory");
        Check(matched&&Plain(lost)&&lost.ParentId==0&&lost.ReplyCue==Cue.Comfort&&links.Current==Cue.Comfort,
            "identical message after memory correction -> "+Choice(lost));
        Check(requests==start+8,"each memory-aware turn used existing routing and answer calls only");
        h.D.RecallMemory=false;h.ResetMemoryContext();
        var technical=Send("请把引文“太棒了，真是太开心了”翻译成英文。只写译文。");
        Check(technical.Memory==""&&technical.Thread.Count==0,"recall off starts with no memory or previous threads");
        Wait(()=>technical.Done,"neutral quotation");
        Check(Plain(technical)&&technical.ReplyCue==Cue.None&&links.Current==Cue.None,
            "quoted enthusiasm with translation intent -> "+Choice(technical));
        h.D.AutoFile=false;w.ResetHistory();w.Mode();
        h.D.ChatMotion=false;links.OptionsChanged();
        var off=Send("早上好，请向我问好。");
        Wait(()=>off.Done,"chat toggle off");
        Check(Plain(off)&&!off.MayReact&&!off.ReplyCue.HasValue&&links.Current==Cue.Ready,
            "chat toggle off preserves the plain answer and independent task status");
        h.D.ChatMotion=true;h.D.TaskMotion=false;links.OptionsChanged();
        var before=Send("刚刚终于收到了梦校的录取通知！快和我一起庆祝！");
        bool pending=before.Active&&links.Current==Cue.None;
        h.D.ChatMotion=false;links.OptionsChanged();h.D.ChatMotion=true;links.OptionsChanged();
        Wait(()=>before.Done,"chat toggle changed during in-flight answer");
        Check(pending&&Plain(before)&&!before.ReplyCue.HasValue&&links.Current==Cue.None,
            "switching off then on during generation suppresses the previous reaction");
        var bedtime=Send("我去睡觉啦，我们明天见。晚安！");
        Wait(()=>bedtime.Done,"independent chat feedback");
        Check(Plain(bedtime)&&bedtime.ReplyCue==Cue.Rest&&links.Current==Cue.Rest,
            "task feedback off, chat motion still on -> "+Choice(bedtime));
        h.D.LinkedMotion=false;links.OptionsChanged();
        var master=Send("流萤，早安呀。");
        Wait(()=>master.Done,"master switch off");
        Check(Plain(master)&&!master.ReplyCue.HasValue&&links.Current==Cue.None,"master switch suppresses all reactions without blocking chat");
        Check(requests==start+13&&responses==requests-1&&links.ActiveCount==0&&Data.Load().Plans.Count==1,
            "Astra total HTTP dispatches "+requests+", successful responses "+responses+", one deliberately cancelled, no extra writes");
    }
}
}
