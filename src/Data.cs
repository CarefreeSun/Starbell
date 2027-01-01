using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Globalization;

namespace Starbell {
public class Entry {
    public string MemoryId=Guid.NewGuid().ToString("N");
    public string Title="", Body="", Group="灵感";
    public long Edited=DateTime.Now.Ticks;
}
public class Plan {
    public string MemoryId=Guid.NewGuid().ToString("N");
    public string Title="", Repeat="单次";
    public long When, Snooze;
    public bool Done, Focus;
    public long Due { get {return Snooze>0 ? Snooze : When;} }
    public bool Ready(DateTime now){return !Done && Due<=now.Ticks;}
    public void Finish(DateTime now) {
        Snooze=0;
        if(Repeat=="单次"){Done=true;return;}
        DateTime next=new DateTime(When);
        do {next=next.AddDays(Repeat=="每周"?7:1);}
        while(next<=now || (Repeat=="工作日" && (next.DayOfWeek==DayOfWeek.Sunday || next.DayOfWeek==DayOfWeek.Saturday)));
        When=next.Ticks;
    }
}
public class Data {
    public const string DefaultPath=@"D:\Code\gamesAPIkey.txt";
    public const string Astra="gpt-6.3-astra";
    public string KeyFile=DefaultPath, Model=Astra;
    public bool Remember=true, RecallMemory=true, AutoCompress=true, RememberChats=true;
    public string Posture="stand"; public int Look=0, Size=180, Minutes=25, Count=0;
    public int ActivityLevel=0;
    public bool ResearchContext=true;
    public bool FollowPointer=true, HoverGlow=true, PauseMotion=false;
    public bool DragFeedback=true, IdleGestures=true, TouchFeedback=true, RareArmor=false;
    public bool ThrowEnabled=true;
    public int ThrowMode=0;
    public int ThrowSensitivity=1;
    public bool LinkedMotion=true, ChatMotion=true, TaskMotion=true, PlanMotion=true, FocusMotion=true;
    public bool Roam=true, QuickChat=true, QuickNotify=true, AutoFile=true;
    public string Effort="auto";
    public string[] ModelCache;
    public bool Sampling=false, LogActivity=true, Avoid=true, Pace=true;
    public int Interval=5;
    public bool OnTop=true, Auto=true, First=true;
    public string Day="";
    public double X=-99999, Y=-99999;
    public List<Plan> Plans=new List<Plan>();
    public List<Entry> Notes=new List<Entry>();
    public static string Root=AppDomain.CurrentDomain.BaseDirectory;
    public static string FileName {get{return Path.Combine(Storage.Folder,"journal.json");}}
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=32000000};}
    public static Data Load() {
        if(!File.Exists(FileName))return new Data();
        Data d=Json().Deserialize<Data>(File.ReadAllText(FileName));
        if(d==null || d.Plans==null || d.Notes==null || d.Look<0 || d.Look>2 || d.Size<60 || d.Size>600)throw new InvalidDataException();
        return d;
    }
    public void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        string tmp=FileName+".tmp";
        File.WriteAllText(tmp,Json().Serialize(this),new UTF8Encoding(false));
        if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");
        else File.Move(tmp,FileName);
    }
    public void NewDay(){
        string day=DateTime.Today.ToString("yyyy-MM-dd");
        if(Day!=day){Day=day;Count=0;}
    }
    public void Complete(Plan p,DateTime now){
        if(p.Done)return;
        if(p.Focus){NewDay(); Count++;}
        p.Finish(now);
    }
    public Plan Timer {get{foreach(var p in Plans)if(p.Focus&&!p.Done)return p;return null;}}
    public string PathToKey(){
        return Path.IsPathRooted(KeyFile)?KeyFile:Path.Combine(Root,KeyFile);
    }
    public static bool ParseTime(string date,string time,out DateTime when){
        return DateTime.TryParseExact(date.Trim()+" "+time.Trim(),new[]{"yyyy-M-d H:mm","yyyy/M/d H:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out when);
    }
}
public static partial class Brain {
    static readonly HttpClient Http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(100)};
    public static string Decode(string raw){
        var doc=(Dictionary<string,object>)Data.Json().DeserializeObject(raw);
        var parts=new List<string>();
        if(doc.ContainsKey("output"))
        foreach(Dictionary<string,object> item in (object[])doc["output"]){
            if(!item.ContainsKey("content"))continue;
            foreach(Dictionary<string,object> p in (object[])item["content"]){
                if(p.ContainsKey("text")) parts.Add((string)p["text"]);
                else if(p.ContainsKey("refusal"))parts.Add((string)p["refusal"]);
            }
        }
        if(parts.Count==0)throw new InvalidDataException();
        return string.Join("\n",parts);
    }
}
}
