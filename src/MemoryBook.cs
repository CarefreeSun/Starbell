using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Starbell {
public sealed class MemoryCard {
    public string Id="", Kind="", Title="", Text="", Summary="", Tags="", Version="";
    public long Changed;
    public bool Pinned,Pending,Historical;
    internal MemoryCard Copy(){return (MemoryCard)MemberwiseClone();}
}

// One card per editable source. A revision replaces the old card, including
// its derived summary. Unchanged records never recreate a forgotten card.
internal sealed partial class MemoryBook {
    internal readonly List<MemoryCard> Cards=new List<MemoryCard>();
    readonly Func<Data> settings;
    readonly string path;
    readonly Dictionary<string,string> observed=new Dictionary<string,string>();
    internal string Status="";
    internal bool ReadOnly;
    bool fresh,dirty;
    internal Action Changed;
    Data D {get{return settings();}}
    internal MemoryBook(Func<Data> config){
        settings=config;path=Path.Combine(Storage.Folder,"memory.json");
        try{
            fresh=!File.Exists(path);
            if(fresh)return;
            var file=new FileInfo(path);
            if(file.Length>30000000||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            var entries=Data.Json().Deserialize<List<MemoryCard>>(File.ReadAllText(path,Encoding.UTF8));
            if(entries==null||entries.Any(c=>c==null||String.IsNullOrWhiteSpace(c.Id)||String.IsNullOrWhiteSpace(c.Kind)||
                c.Changed<1||c.Changed>DateTime.MaxValue.Ticks||c.Title==null||c.Text==null||c.Summary==null||c.Tags==null)
                ||entries.Select(c=>c.Id).Distinct().Count()!=entries.Count)throw new InvalidDataException();
            Cards.AddRange(entries);
        }catch{ReadOnly=true;Status="记忆文件无法读取，已暂停写入，请检查 memory.json。";}
    }
    void Notify(){if(Changed!=null)Changed();}
    bool Persist(){
        if(ReadOnly)return false;
        if(!dirty)return true;
        string temp=path+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string json=Data.Json().Serialize(Cards);
            if(Encoding.UTF8.GetByteCount(json)>30000000)throw new InvalidDataException();
            if(File.Exists(temp)&&(File.GetAttributes(temp)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            File.WriteAllText(temp,json,new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            dirty=false;fresh=false;
        }catch{Status="记忆未能写入磁盘，请检查数据目录和可用空间。";Notify();return false;}
        Notify();return true;
    }
    internal bool Flush(){return Persist();}
    void Drop(string id){dirty|=Cards.RemoveAll(c=>c.Id==id)>0;}
    internal bool Remove(string id){
        if(ReadOnly)return false;
        Drop(id);return Persist();
    }
    internal bool Clear(){
        Cancel();
        if(ReadOnly)return false;
        Cards.Clear();dirty=true;Status="已清空记忆，原始资料仍保留。";return Persist();
    }
    internal bool Pin(string id){
        int i=Cards.FindIndex(c=>c.Id==id);if(i<0||ReadOnly)return false;
        var card=Cards[i].Copy();card.Pinned=!card.Pinned;Cards[i]=card;dirty=true;
        return Persist();
    }
    internal bool Edit(string id,string text){
        int i=Cards.FindIndex(c=>c.Id==id);
        string clean=Recall.Scrub(text,2200);
        if(i<0||clean==""||ReadOnly||!D.Remember)return false;
        var card=Cards[i].Copy();
        card.Title=Recall.Scrub(clean,55);card.Text=clean;card.Summary=card.Tags="";
        card.Changed=DateTime.Now.Ticks;card.Pending=card.Historical=false;
        Cards[i]=card;dirty=true;Status="已更正记忆，原始记录未改动。";return Persist();
    }
    internal bool Write(string text,bool preference){
        if(!D.Remember||ReadOnly)return false;
        string clean=Recall.Scrub(text,2000);
        if(clean==""){Status="请输入需要记住的内容。";return false;}
        if(Cards.Any(c=>(c.Kind=="手记"||c.Kind=="偏好")&&c.Text==clean)){
            // A failed save leaves an in-memory card pending. Retry that write
            // before acknowledging a duplicate or allowing the editor to clear.
            Status=dirty?"已记住。":"这条记忆已存在。";
            return Persist();
        }
        Put("manual:"+Guid.NewGuid().ToString("N"),preference?"偏好":"手记",Recall.Scrub(clean,55),clean,
            "",false,DateTime.Now.Ticks,false,preference);
        Status="已记住。";return Persist();
    }
    void Put(string id,string kind,string title,string detail,string version,bool canPack,long at,bool old=false,bool pin=false){
        if(ReadOnly)return;
        var prev=Cards.FirstOrDefault(c=>c.Id==id);
        if(!D.Remember){Drop(id);return;}
        string a=Recall.Scrub(title,130),b=Recall.Scrub(detail,2200);
        if(a==""&&b=="")return;
        var card=new MemoryCard{Id=id,Title=a,Kind=kind,Text=b,Changed=at>0&&at<=DateTime.MaxValue.Ticks?at:DateTime.Now.Ticks,
            Version=version,Pinned=pin||prev!=null&&prev.Pinned,Pending=canPack&&b.Length>0,Historical=old};
        Drop(id);Cards.Add(card);dirty=true;
        if(card.Pending&&!old)due=DateTime.Now.AddSeconds(65);
    }
    static string Stamp(Plan p){return p.When+"/"+p.Snooze+"/"+p.Repeat+"/"+p.Done+"/"+p.Focus+"/"+Recall.Scrub(p.Title,115);}
    static string PlanDetail(Plan p,string action){
        return action+" · "+new DateTime(p.Due).ToString("yyyy-MM-dd HH:mm")+" · "+(p.Done?"已完成":p.Snooze>0?"已推迟":p.Focus?"计时中":"待办")+" · "+p.Repeat;
    }
    // Called only after journal.json was saved. Includes changes made by
    // reminders, the focus timer, quick actions, and the full editor.
    internal void Journal(bool startup=false){
        if(ReadOnly)return;
        var present=new HashSet<string>();
        foreach(var p in D.Plans){
            string key="plan:"+p.MemoryId,version=Stamp(p),prior;present.Add(key);
            bool known=observed.TryGetValue(key,out prior);observed[key]=version;
            if(known&&prior==version)continue;
            if(startup&&!fresh){
                var saved=Cards.FirstOrDefault(c=>c.Id==key);
                if(saved==null||saved.Version==version)continue;
            }
            string action=startup?"已有记录":p.Done?"完成":p.Snooze>0?"推迟":known?"更新":"新增";
            Put(key,p.Focus?"专注":"日程",p.Title,PlanDetail(p,action),version,false,DateTime.Now.Ticks,startup);
        }
        foreach(var n in D.Notes){
            string key="note:"+n.MemoryId,version=n.Edited.ToString(),prior;present.Add(key);
            bool known=observed.TryGetValue(key,out prior);observed[key]=version;
            if(known&&prior==version)continue;
            if(startup&&!fresh){
                var saved=Cards.FirstOrDefault(c=>c.Id==key);
                if(saved==null||saved.Version==version)continue;
            }
            Put(key,"笔记",n.Title,n.Group+" · "+(startup?"记录":known?"更新":"新建")+"  "+n.Body,version,true,n.Edited,startup);
        }
        dirty|=Cards.RemoveAll(c=>(c.Id.StartsWith("plan:")||c.Id.StartsWith("note:"))&&!present.Contains(c.Id))>0;
        foreach(var key in observed.Keys.Where(k=>!present.Contains(k)).ToArray())observed.Remove(key);
        if(!startup)Persist();
    }
    void AddResearch(Study study,bool old){
        bool web=study.Kind=="web";
        string text=web?study.Items[0].Summary:
            "归档 "+study.Items.Count+" 篇  "+study.Overview+"\n"+string.Join("\n",study.Items.Select(s=>s.Title));
        Put("study:"+study.Id,web?"网页":"论文",study.Title,text,study.Items.Count.ToString(),true,
            old?study.Created:DateTime.Now.Ticks,old);
    }
    internal void Research(Study study){AddResearch(study,false);Persist();}
    internal void Activity(ActivityLog log,DateTime day,bool old=false){
        if(ReadOnly)return;
        string key="activity:"+day.ToString("yyyyMMdd");
        var records=log.Items.Where(s=>new DateTime(s.At).Date==day.Date).ToList();
        if(records.Count>0){
            string detail=String.Join("，",records.GroupBy(s=>s.Category).Select(g=>g.Key+"约 "+g.Sum(x=>x.Minutes)+" 分钟"));
            Put(key,"活动",day.ToString("yyyy-MM-dd")+" 屏幕活动估算",detail,"",false,records.Max(s=>s.At),old);
        }
        dirty|=Cards.RemoveAll(c=>c.Kind=="活动"&&c.Changed<DateTime.Now.AddDays(-90).Ticks)>0;
        if(!old)Persist();
    }
    internal void ClearActivity(){dirty|=Cards.RemoveAll(c=>c.Kind=="活动")>0;Persist();}
    internal void Start(ActivityLog log){
        if(ReadOnly)return;
        Journal(true);
        int bad;var available=ResearchShelf.Load(out bad);
        if(bad==0){
            var ids=new HashSet<string>(available.Select(s=>"study:"+s.Id));
            dirty|=Cards.RemoveAll(c=>c.Id.StartsWith("study:")&&!ids.Contains(c.Id))>0;
        }
        foreach(var s in available){
            var card=Cards.FirstOrDefault(c=>c.Id=="study:"+s.Id);
            if(fresh||card!=null&&card.Version!=s.Items.Count.ToString())AddResearch(s,true);
        }
        if(!log.Unreadable){
            var days=log.Items.Select(s=>new DateTime(s.At).Date).Distinct().ToList();
            var valid=new HashSet<string>(days.Select(day=>"activity:"+day.ToString("yyyyMMdd")));
            dirty|=Cards.RemoveAll(c=>c.Kind=="活动"&&!valid.Contains(c.Id))>0;
            if(fresh)foreach(var day in days)Activity(log,day,true);
        }
        if(fresh&&D.Remember)dirty=true;
        Persist();
    }
    internal void Conversation(string channel,string question){
        if(!D.Remember||!D.RememberChats||ReadOnly)return;
        var clean=Recall.Scrub(question,1700);
        if(clean.Length==0||Regex.IsMatch(clean,@"不要记|不记录|不要保存|别记|不保存|不要存|不要归档"))return;
        if(Cards.Any(x=>x.Kind==channel&&x.Text==clean))return;
        Put("chat:"+Guid.NewGuid().ToString("N"),channel,Recall.Scrub(clean,54),clean,"",true,DateTime.Now.Ticks);
        // Retain recent exchanges, never evict pinned cards or actual records.
        var excess=Cards.Where(c=>c.Id.StartsWith("chat:")&&!c.Pinned).OrderByDescending(c=>c.Changed).Skip(1200).ToList();
        foreach(var c in excess)Cards.Remove(c);
        Persist();
    }
    internal void Outfit(string style,string mode){
        if(!D.Remember||ReadOnly)return;
        Put("pet:look","偏好","桌宠换装","最近切换为 "+style+" · "+mode,"",false,DateTime.Now.Ticks);
        Persist();
    }
    internal string Context(string question,bool research=false,bool includeChats=true){
        if(!D.Remember||!D.RecallMemory||ReadOnly)return "";
        var pool=Cards.Where(c=>includeChats&&D.RememberChats||!c.Id.StartsWith("chat:"));
        if(research)pool=pool.Where(c=>c.Kind=="偏好"||c.Kind=="手记"||c.Kind=="论文"||c.Kind=="网页"||c.Kind=="笔记");
        return Recall.Context(pool,question,DateTime.Now);
    }
}
}
