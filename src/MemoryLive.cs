using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace Starbell {
internal static class MemoryLive {
    internal static async Task<int> Run(string folder){
        Directory.CreateDirectory(folder);
        var report=Path.Combine(folder,"memory-live.txt");
        File.WriteAllText(report,"Synthetic fixtures only. Model "+Data.Astra+"\n");
        Action<string> log=text=>File.AppendAllText(report,text+"\n");
        var original=Data.Root;
        Data.Root=Path.Combine(folder,"memory-live-"+Guid.NewGuid().ToString("N"));
        try{
            var d=new Data{Model=Data.Astra,Effort="low"};
            var book=new MemoryBook(()=>d);book.Start(new ActivityLog());
            var n=new Entry{Group="实验",Title="银滩项目标注方案",Body="银滩项目采用了新的标注流程。项目的内部代号为 ST-7315，约定每批抽查 37 条样本。这是组会明确通过的正式方案，下一步会给参与者分配各自的批次并按该数目核对。为了避免混淆，之前讨论的方案已经废弃，当前方案是唯一有效的流程。"};
            d.Notes.Add(n);d.Save();book.Journal();
            book.Conversation("快捷对话","下一次给我整理海洋风力发电的研究资料时，优先按数据集的开源情况来排，然后再按发布时间排序，并在最末尾单独列出不适合复现的工作。");
            int before=book.Cards.Sum(c=>c.Text.Length);
            int count=await book.Compress(false);
            if(count!=2){log(book.Status);throw new InvalidDataException("pack");}
            log("PASS Astra compacted "+count+" entries. Payload characters "+before+" -> "+book.Cards.Sum(c=>c.Summary.Length));
            d=Data.Load();
            book=new MemoryBook(()=>d);book.Start(new ActivityLog());
            string q="按我的银滩项目记录，项目代号和抽查条数分别是什么？请只回复代号和阿拉伯数字。";
            string injected=book.Context(q);
            if(!injected.Contains("ST-7315")||!injected.Contains("37")||injected.Contains("风力发电"))throw new InvalidDataException("recall");
            var answer=await Brain.Ask(d,new List<Dictionary<string,string>>{new Dictionary<string,string>{{"role","user"},{"content",q}}},CancellationToken.None,injected);
            if(!answer.Contains("ST-7315")||!answer.Contains("37"))throw new InvalidDataException("answer");
            log("PASS reload, relevant-only recall, notes to chat and exact facts");
            d.Notes.Clear();d.Save();book.Journal();
            if(new MemoryBook(()=>d).Context(q).Contains("ST-7315"))throw new InvalidDataException("deletion");
            log("PASS durable removal after source deletion");
            return 0;
        }catch(Exception e){
            log("FAIL "+e.GetType().Name+" "+(e is InvalidDataException?e.Message:Brain.Error(e)));return 1;
        }finally{
            Data.Root=original;
        }
    }
}
}