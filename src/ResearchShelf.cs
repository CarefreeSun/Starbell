using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Starbell {
public sealed class StudyItem {
    public string Title="", Url="", Meta="", Summary="", Evidence="";
    internal string PaperBasis {get{return string.IsNullOrWhiteSpace(Evidence)?"仅题录":"附摘要节选";}}
}
public sealed class Study {
    public string Id=Guid.NewGuid().ToString("N"), Kind="topic", Query="", Title="", Overview="", Scope="", Model="";
    public long Created=DateTime.Now.Ticks;
    public List<StudyItem> Items=new List<StudyItem>();

    internal Study Without(int index){
        var next=(Study)MemberwiseClone();
        next.Items=new List<StudyItem>(Items);
        next.Items.RemoveAt(index);
        next.Overview=""; // A synthesis may cite or identify the removed paper.
        return next;
    }
}

internal static class ResearchShelf {
    const int MaxBytes=8*1024*1024;
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    static string Folder {get{return Path.Combine(Storage.Folder,"research");}}

    // Only canonical filenames can identify an archive. Never use a title,
    // a query, or an embedded path from a JSON file as a filesystem path.
    static string Location(string id){
        Guid guid;
        if(id==null||id.Length!=32||!Guid.TryParseExact(id,"N",out guid))throw new InvalidDataException();
        return Path.Combine(Folder,guid.ToString("N")+".json");
    }
    static void CheckPath(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
    }
    static void CheckFolder(bool create=false){
        string data=Storage.Folder;
        if(create)Directory.CreateDirectory(data);
        CheckPath(data);
        if(create)Directory.CreateDirectory(Folder);
        CheckPath(Folder);
    }
    static void Validate(Study s){
        if(s==null||(s.Kind!="topic"&&s.Kind!="web")||s.Created<=0||s.Created>DateTime.MaxValue.Ticks||
           s.Items==null||s.Items.Count==0||s.Items.Any(i=>i==null))throw new InvalidDataException();
    }
    internal static void Save(Study study){
        Validate(study);
        string path=Location(study.Id);
        byte[] bytes=Utf8.GetBytes(Data.Json().Serialize(study));
        if(bytes.Length>MaxBytes)throw new InvalidDataException();
        CheckFolder(true);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(bytes,0,bytes.Length);f.Flush(true);
            }
            if(File.Exists(path)){CheckPath(path);File.Replace(tmp,path,null);}
            else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static List<Study> Load(out int unreadable){
        var found=new List<Study>();unreadable=0;
        if(!Directory.Exists(Folder))return found;
        string[] files;
        try{CheckFolder();files=Directory.GetFiles(Folder,"*.json");}
        catch(IOException){unreadable++;return found;}
        catch(UnauthorizedAccessException){unreadable++;return found;}
        foreach(string path in files){
            try{
                var file=new FileInfo(path);
                if(file.Length>MaxBytes||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
                var study=Data.Json().Deserialize<Study>(File.ReadAllText(path,Utf8));
                Validate(study);
                if(!String.Equals(path,Location(study.Id),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                found.Add(study);
            }catch(Exception e){
                // JavaScriptSerializer may wrap malformed field conversions
                // in a plain Exception. Quarantine only the offending file.
                if(e is OutOfMemoryException)throw;
                unreadable++;
            }
        }
        return found.OrderByDescending(s=>s.Created).ThenBy(s=>s.Id).ToList();
    }
    internal static void Delete(Study study){
        string path=Location(study.Id);
        if(!Directory.Exists(Folder))return;
        CheckFolder();
        File.Delete(path);
    }
    internal static void DeleteItem(Study study,int index){
        var next=study.Without(index);
        if(next.Items.Count==0)Delete(study);
        else Save(next);
        study.Items=next.Items;
        study.Overview=next.Overview;
    }
    internal static bool Matches(Study study,string query){
        string q=(query??"").Trim();
        if(q.Length==0)return true;
        Func<string,bool> match=value=>!String.IsNullOrEmpty(value)&&value.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
        return match(study.Title)||match(study.Query)||match(study.Scope)||match(study.Overview)||match(study.Model)||
            match(study.Kind=="topic"?"主题论文":"网页")||
            study.Items.Any(p=>match(p.Title)||match(p.Url)||match(p.Meta)||match(p.Summary)||match(p.Evidence));
    }
    // Only the exporter creates Markdown markup. User inputs, website text
    // and model output are rendered as text, never as images or HTML.
    static string Plain(string text,bool singleLine=false){
        var output=new StringBuilder();
        foreach(char ch in (text??"").Replace("\r\n","\n").Replace('\r','\n')){
            if(ch=='\n'){output.Append(singleLine?" ":"  \n");continue;}
            if(char.IsControl(ch)){output.Append(' ');continue;}
            if(ch=='&'){output.Append("&amp;");continue;}
            if(ch=='<'){output.Append("&lt;");continue;}
            if(ch=='>'){output.Append("&gt;");continue;}
            if("\\`*_{}[]#!|~".IndexOf(ch)>=0)output.Append('\\');
            output.Append(ch);
        }
        return output.ToString();
    }
    static string Source(string url){
        Uri uri;
        if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https")||
           uri.Host.Length==0||uri.UserInfo.Length!=0)return "";
        string link=uri.AbsoluteUri.Replace("<","%3C").Replace(">","%3E").Replace("\\","%5C");
        return "<"+link+">";
    }
    internal static string Markdown(Study study){
        var b=new StringBuilder();
        b.AppendLine("# "+Plain(study.Title,true)).AppendLine();
        b.AppendLine((study.Kind=="topic"?"主题检索":"网页分析")+" · "+new DateTime(study.Created).ToString("yyyy-MM-dd HH:mm")+" · "+Plain(study.Model,true)).AppendLine();
        b.AppendLine((study.Kind=="topic"?"主题  ":"网址  ")+Plain(study.Query,true)).AppendLine();
        if(!String.IsNullOrEmpty(study.Scope))b.AppendLine(Plain(study.Scope)).AppendLine();
        bool web=study.Kind=="web";
        if(!web){
            b.AppendLine("本报告基于检索题录和可用摘要。AI 分析未经全文核验，引用前请核对原文。").AppendLine();
            if(!String.IsNullOrEmpty(study.Overview))b.AppendLine("## AI 综合分析").AppendLine().AppendLine(Plain(study.Overview)).AppendLine();
        }
        int n=0;
        foreach(var item in study.Items){
            if(web&&n==1)b.AppendLine("## 补充检索").AppendLine().AppendLine(Plain(study.Overview)).AppendLine();
            b.AppendLine("## "+(web?(n==0?"网页正文分析":"〔"+n+"〕 "+Plain(item.Title,true)):((n+1)+". "+Plain(item.Title,true)))).AppendLine();
            n++;
            if(!web)b.AppendLine("资料范围  "+item.PaperBasis).AppendLine();
            if(!String.IsNullOrEmpty(item.Meta))b.AppendLine(Plain(item.Meta)).AppendLine();
            string source=Source(item.Url);
            if(source!="")b.AppendLine("来源  "+source).AppendLine();
            if(!String.IsNullOrEmpty(item.Summary)){
                if(!web)b.AppendLine(string.IsNullOrWhiteSpace(item.Evidence)?"### 题录说明":"### AI 分析").AppendLine();
                b.AppendLine(Plain(item.Summary)).AppendLine();
            }
            if(!String.IsNullOrWhiteSpace(item.Evidence)){
                if(!web)b.AppendLine("### 数据库摘要节选").AppendLine();
                b.AppendLine(Plain(item.Evidence)).AppendLine();
            }
        }
        return b.ToString();
    }
}
}
