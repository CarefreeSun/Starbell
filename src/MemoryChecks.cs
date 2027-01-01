using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace Starbell {
partial class QuickWindow {
    internal bool TestMemoryRouting(){
        var thread=new QuickJob(0,"我之前的项目代号是什么？",h.D,historyVersion,false);
        thread.Remember("ST-7315");thread.Remember("普通回答");thread.Remember("普通回答");
        bool safe=Data.Json().Serialize(thread.Thread).Contains("ST-7315")&&!thread.RoutingText().Contains("ST-7315");
        thread.Remember("下一轮");
        bool trimmed=thread.Thread.Count==6&&!Data.Json().Serialize(thread.Thread).Contains("ST-7315");
        jobs.Add(thread);ResetHistory();jobs.Remove(thread);
        return safe&&trimmed&&thread.Thread.Count==0;
    }
    internal void TestMessage(string text){input.Text=text;Submit();}
}
public partial class Board {
    internal bool TestMemoryPane(){
        OpenMemory("银滩");bool found=memoryCount.Text.EndsWith("1");
        memoryDraft.Text="草稿仅保留在输入框";Open(3);OpenMemory("");
        bool kept=memoryDraft.Text=="草稿仅保留在输入框";
        memoryDraft.Clear();return found&&kept;
    }
}
public static partial class Tests {
    static MemoryBatch Digest(string text){
        return new MemoryBatch{items=new[]{new MemoryDigest{index=1,brief=text,keywords="银滩 实验"}}};
    }
    static void CheckMemory(Host h,string path){
        CheckRecall();CheckStorage();
        var d=h.D;var book=h.Mem;
        Expect(d.Model==Data.Astra&&new Data().Model==Data.Astra&&Data.Json().Deserialize<Data>("{}").Model==Data.Astra,"Astra defaults and test selection");
        Expect(book.Cards.Any(c=>c.Kind=="专注")&&book.Cards.Any(c=>c.Kind=="日程")&&book.Cards.Any(c=>c.Kind=="笔记"),"journal events captured across board and quick actions");
        Expect(book.Clear(),"clear memory without clearing original data");
        var note=new Entry{Title="银滩项目",Group="实验",Body="项目代号 ST-7315，每批抽查 37 份。password=mockPrivateValue "+new string('甲',800)};
        var plan=new Plan{Title="准备标注组会",When=DateTime.Today.AddDays(3).AddHours(10).Ticks};
        d.Notes.Add(note);d.Plans.Add(plan);h.Save();
        var first=book.Cards.Single(c=>c.Kind=="笔记");
        Expect(book.Cards.Count==2&&book.Pending==1&&!first.Text.Contains("mockPrivateValue"),"clean excerpts and no auto-reimport after forgetting");
        Expect(book.Ready(DateTime.Now.AddMinutes(3)),"automatic compression scheduled for long entries");
        var restored=new MemoryBook(()=>d);restored.Start(new ActivityLog());
        Expect(restored.Context("银滩项目").Contains("7315")&&restored.Cards.Count==2,"durable journal context across reload");
        var oldPlan=plan.Due;
        plan.When=plan.When+TimeSpan.TicksPerDay;h.Save();
        var newPlan=book.Cards.Single(c=>c.Kind=="日程");
        Expect(newPlan.Text.Contains(new DateTime(plan.Due).ToString("yyyy-MM-dd"))&&!newPlan.Text.Contains(new DateTime(oldPlan).ToString("yyyy-MM-dd")),"rescheduling replaces obsolete details");
        note.Body="银滩项目更新为 ST-4052，固定抽查 46 条，沿用之前的双人复核与独立评估流程。";note.Edited++;
        h.Save();
        Expect(book.Merge(new[]{first},Digest("stale summary"))==0&&!book.Context("银滩项目").Contains("7315"),"stale compression cannot overwrite an edited note");
        var current=book.Cards.Single(c=>c.Kind=="笔记");bool rejected=false;
        var bad=Digest("无效结果");bad.items[0].index=2;
        try{book.Merge(new[]{current},bad);}catch(InvalidDataException){rejected=true;}
        Expect(rejected&&book.Pending==1,"out of range memory batch rejected");
        Expect(book.Merge(new[]{current},Digest("银滩项目 ST-4052 抽查 46 条"))==1&&book.Flush(),"merge and commit a compacted update");
        var compact=new MemoryBook(()=>d);compact.Start(new ActivityLog());
        Expect(compact.Cards.Single(c=>c.Kind=="笔记").Text==""&&compact.Context("银滩实验",true).Contains("ST-4052")&&
            !compact.Context("准备标注组会",true).Contains("准备标注组会"),"research uses matching compacted context, excludes private plans");
        d.RecallMemory=false;
        Expect(book.Context("银滩项目")==""&&book.Cards.Count==2,"disable cross-feature recall without deleting records");
        d.RecallMemory=true;d.RememberChats=false;book.Conversation("对话","测试未保存");d.RememberChats=true;
        Expect(book.Cards.Count==2,"conversation switch independent from source records");
        book.Conversation("对话","我最近在对比风电场的短期功率预测模型。");
        book.Conversation("快捷对话","下周我计划整理海洋传感器的实验进度。");
        Expect(book.Context("风电场模型").Contains("功率")&&book.Context("海洋传感器").Contains("海洋传感器"),"both chat surfaces write retrievable entries");
        var quick=h.Quick=new QuickWindow(h);
        Expect(quick.TestMemoryRouting(),"recalled answers isolated from action routing, bounded history and reset");
        quick.TestMessage("记住我喜欢用中文回答，结论放在开头。");
        Expect(book.Cards.Any(c=>c.Pinned&&c.Kind=="偏好")&&book.Context("怎么写提纲").Contains("结论放在开头"),"quick pinned preference applies across features");
        var study=new Study{Title="海洋风电研究",Overview="实验对比与后续方向",Model=Data.Astra};
        study.Items.Add(new StudyItem{Title="风电预测的评测方法",Url="https://example.org/wind"});
        quick.CommitStudy(study);
        Expect(book.Cards.Any(c=>c.Id=="study:"+study.Id)&&book.Context("海洋风电论文").Contains("评测方法"),"quick study to persistent recall");
        quick.Undo();
        Expect(!book.Cards.Any(c=>c.Id=="study:"+study.Id),"research undo removes derived memory");
        Directory.Delete(Path.Combine(Storage.Folder,"research"));
        book.Activity(h.Log,DateTime.Now);
        quick.TestMessage("查看长期记忆");
        Expect(h.Panel.Current==8&&h.Panel.TestMemoryPane(),"quick route opens memory and retains unsaved draft");
        Render((FrameworkElement)h.Panel.Content,Path.Combine(path,"memory.png"),864,690);
        h.Open(0);h.Quick=null;
        var chat=book.Cards.First(c=>c.Kind=="快捷对话");
        Expect(book.Edit(chat.Id,"项目更正为河流采样")&&book.Pin(chat.Id)&&new MemoryBook(()=>d).Context("河流采样").Contains("河流采样"),"manual correction and pin persist");
        d.AutoCompress=false;Expect(!book.Ready(DateTime.Now.AddDays(2)),"automatic compression can be switched off");
        d.AutoCompress=true;d.Remember=false;int count=book.Cards.Count;
        book.Conversation("对话","不要保存这一条");book.Write("不能写入",true);
        Expect(book.Context("银滩")==""&&book.Cards.Count==count&&!book.Ready(DateTime.Now.AddDays(1)),"memory master stops writes, use, and automatic packing");
        d.Remember=true;
        var deleted=book.Cards.First(c=>c.Kind=="对话");
        book.Remove(deleted.Id);
        Expect(book.Merge(new[]{deleted},Digest("stale summary"))==0,"deleted entry cannot reappear through an in-flight batch");
        d.Notes.Remove(note);d.Plans.Remove(plan);h.Save();
        Expect(!new MemoryBook(()=>d).Cards.Any(c=>c.Id=="note:"+note.MemoryId||c.Id=="plan:"+plan.MemoryId),"delete source, forget derived note and plan");
        book.Clear();h.Save();restored=new MemoryBook(()=>d);restored.Start(new ActivityLog());
        Expect(restored.Cards.Count==0&&Data.Load().Notes.Count>0,"clear survives restart, source notes retained");
        var previous=Data.Root;
        Data.Root=Path.Combine(previous,"legacy-index");
        try{
            var legacy=new Data();legacy.Notes.Add(new Entry{Title="旧资料",Body="既有实验记录，优先在本地保存。"});
            var local=new MemoryBook(()=>legacy);local.Start(new ActivityLog());
            Expect(local.Pending==1&&!local.Ready(DateTime.Now.AddDays(2))&&local.Cards[0].Historical,"historical data indexed locally, no automatic upload");
            File.WriteAllText(Path.Combine(Storage.Folder,"memory.json"),"{");
            var unreadable=new MemoryBook(()=>legacy);
            Expect(unreadable.ReadOnly&&!unreadable.Write("不覆盖",false)&&File.ReadAllText(Path.Combine(Storage.Folder,"memory.json"))=="{","corrupt memory protected");
            File.Delete(Path.Combine(Storage.Folder,"memory.json"));Directory.Delete(Storage.Folder);Directory.Delete(Data.Root);
        }finally{Data.Root=previous;}
    }
}
}