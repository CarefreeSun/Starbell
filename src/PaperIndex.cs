using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Record=System.Collections.Generic.Dictionary<string,object>;

namespace Starbell {
internal sealed class PaperHit {
    public string Title="", Authors="", Venue="", Doi="", Url="", Abstract="", Source="";
    public DateTime Published;
    public int Citations=-1;
    internal int Precision=3;
    public string DateLabel {get{return Published.ToString(Precision==1?"yyyy":Precision==2?"yyyy-MM":"yyyy-MM-dd",CultureInfo.InvariantCulture);}}
}

internal static class PaperIndex {
    // Public indexes never receive the assistant's credentials, cookies or conversation.
    static readonly HttpClient client=new HttpClient(new HttpClientHandler{
        AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
    }){Timeout=TimeSpan.FromSeconds(16),MaxResponseContentBufferSize=5*1024*1024};
    static readonly SemaphoreSlim gate=new SemaphoreSlim(1);
    static DateTime nextBatch;
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static string Field(Record row,string name){
        object o;
        return row!=null&&row.TryGetValue(name,out o)&&o!=null?Convert.ToString(o,Inv):"";
    }
    static Record Child(Record row,string name){
        object o;
        return row!=null&&row.TryGetValue(name,out o)?o as Record:null;
    }
    static object[] Values(Record row,string name){
        object o;
        return row!=null&&row.TryGetValue(name,out o)&&o is object[]?(object[])o:new object[0];
    }
    static string Text(string s,int max){
        s=WebUtility.HtmlDecode(Regex.Replace(s??"",@"</?[a-zA-Z][^<>]{0,300}>"," "));
        s=Regex.Replace(s,@"[\s\p{Cc}]+"," ").Trim();
        return s.Length>max?s.Substring(0,max-1)+"…":s;
    }
    static string AuthorNames(IEnumerable<string> seq){
        var names=seq.Where(s=>!string.IsNullOrWhiteSpace(s)).Take(7).ToList();
        return Text(string.Join(", ",names.Take(6))+(names.Count>6?" et al.":""),360);
    }
    static int Count(string s){
        int n;return int.TryParse(s,out n)&&n>=0?n:-1;
    }
    static DateTime Iso(string s){
        DateTime date;
        return s.Length>=10&&DateTime.TryParseExact(s.Substring(0,10),"yyyy-MM-dd",Inv,DateTimeStyles.None,out date)?date:DateTime.MinValue;
    }
    static string Doi(string raw){
        string s=Regex.Replace(raw.Trim(),@"^(?:doi:\s*|https?://(?:dx\.)?doi\.org/)","",RegexOptions.IgnoreCase);
        return s.Length<=400&&Regex.IsMatch(s,@"^10\.[0-9]{4,9}/[^\s\p{Cc}]+$")?s:"";
    }
    static string Resolver(string doi){
        return "https://doi.org/"+Uri.EscapeDataString(doi).Replace("%2F","/");
    }

    internal static List<PaperHit> ParseCrossref(string json){
        var msg=Child(Data.Json().DeserializeObject(json) as Record,"message");
        if(msg==null||!msg.ContainsKey("items"))throw new InvalidDataException();
        var result=new List<PaperHit>();
        foreach(var row in Values(msg,"items").OfType<Record>()){
            string doi=Doi(Field(row,"DOI"));
            if(doi=="")continue;
            var hit=new PaperHit{
                Title=Text(Values(row,"title").FirstOrDefault() as string,500),
                Venue=Text(Values(row,"container-title").FirstOrDefault() as string,180),
                Authors=AuthorNames(Values(row,"author").OfType<Record>().Select(a=>
                    Field(a,"name")!=""?Field(a,"name"):(Field(a,"given")+" "+Field(a,"family")).Trim())),
                Source="Crossref",Doi=doi,Url=Resolver(doi),Abstract=Text(Field(row,"abstract"),5000),
                Citations=Count(Field(row,"is-referenced-by-count"))
            };
            if(Field(row,"type")=="posted-content")hit.Venue=(hit.Venue+" · 预发布内容").Trim(' ','·');
            foreach(string key in new[]{"published","published-online","published-print","issued"}){
                var parts=Values(Child(row,key),"date-parts").FirstOrDefault() as object[];
                if(parts==null||parts.Length==0)continue;
                int y=Count(Convert.ToString(parts[0],Inv)),m=parts.Length<2?1:Count(Convert.ToString(parts[1],Inv));
                int d=parts.Length<3?1:Count(Convert.ToString(parts[2],Inv));
                if(y<1||y>9999||m<1||m>12||d<1||d>DateTime.DaysInMonth(y,m))continue;
                hit.Precision=parts.Length;hit.Published=new DateTime(y,m,d);break;
            }
            if(hit.Title!=""&&hit.Published!=DateTime.MinValue)result.Add(hit);
        }
        return result;
    }

    internal static List<PaperHit> ParseEurope(string json){
        var obj=Child(Data.Json().DeserializeObject(json) as Record,"resultList");
        if(obj==null||!obj.ContainsKey("result"))throw new InvalidDataException();
        var result=new List<PaperHit>();
        foreach(var row in Values(obj,"result").OfType<Record>()){
            string doi=Doi(Field(row,"doi")),source=Field(row,"source"),id=Field(row,"id");
            if(doi==""&&(!Regex.IsMatch(source,"^[A-Z]{2,8}$")||!Regex.IsMatch(id,@"^[\w.-]{1,50}$")))continue;
            var hit=new PaperHit{
                Title=Text(Field(row,"title"),500),Published=Iso(Field(row,"firstPublicationDate")),
                Venue=Text(Field(Child(Child(row,"journalInfo"),"journal"),"title"),180),
                Authors=AuthorNames(Field(row,"authorString").Split(',')),Source="Europe PMC",Doi=doi,
                Url=doi!=""?Resolver(doi):"https://europepmc.org/article/"+source+"/"+id,
                Abstract=Text(Field(row,"abstractText"),5000),Citations=Count(Field(row,"citedByCount"))
            };
            if(hit.Venue=="")hit.Venue=Text(Field(row,"journalTitle"),180);
            if(source=="PPR")hit.Venue=(hit.Venue+" · 预印本").Trim(' ','·');
            if(hit.Title!=""&&hit.Published!=DateTime.MinValue)result.Add(hit);
        }
        return result;
    }

    static string Tag(XmlNode row,string tag){
        var n=row.SelectSingleNode("*[local-name()='"+tag+"']");
        return n==null?"":n.InnerText.Trim();
    }
    internal static List<PaperHit> ParseArxiv(string xml){
        var doc=new XmlDocument{XmlResolver=null};
        using(var rd=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{
            DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=5*1024*1024
        }))doc.Load(rd);
        if(doc.DocumentElement==null||doc.DocumentElement.LocalName!="feed")throw new InvalidDataException();
        var result=new List<PaperHit>();
        foreach(XmlNode row in doc.DocumentElement.SelectNodes("*[local-name()='entry']")){
            string link=Tag(row,"id");
            var id=Regex.Match(link,@"^https?://arxiv\.org/abs/((?:\d{4}\.\d{4,5}|[a-zA-Z.-]+/\d{7})(?:v\d+)?)$");
            if(!id.Success){
                if(Tag(row,"title")=="Error")throw new InvalidDataException();
                continue;
            }
            var hit=new PaperHit{
                Title=Text(Tag(row,"title"),500),Published=Iso(Tag(row,"published")),
                Venue="arXiv · 预印本",Source="arXiv",Url="https://arxiv.org/abs/"+id.Groups[1].Value,
                Authors=AuthorNames(row.SelectNodes("*[local-name()='author']").Cast<XmlNode>().Select(a=>Tag(a,"name"))),
                Abstract=Text(Tag(row,"summary"),5000),Doi=Doi(Tag(row,"doi"))
            };
            if(hit.Title!=""&&hit.Published!=DateTime.MinValue)result.Add(hit);
        }
        return result;
    }

    static string[] Terms(string words){
        return Regex.Matches(words??"",@"[\p{L}\p{N}]+(?:[-+.#][\p{L}\p{N}]+)*")
            .Cast<Match>().Select(m=>m.Value.ToLowerInvariant())
            .Where(s=>s.Length<=64&&!Regex.IsMatch(s,"^(the|an|a|and|or|of|in|to|with|for|on|from|using|by|at|is|as|not)$"))
            .Distinct().Take(12).ToArray();
    }
    static bool Mentions(string text,string term){
        if(term.Any(c=>c>127))return text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        return Regex.IsMatch(text,@"(?<![a-z0-9])"+Regex.Escape(term).Replace("-",@"[-\s]")+@"(?:s|es)?(?![a-z0-9])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal static List<PaperHit> Rank(IEnumerable<PaperHit> rows,string keywords,DateTime since,DateTime until){
        var terms=Terms(keywords);
        var selected=new List<PaperHit>();
        if(terms.Length==0)return selected;
        double span=Math.Max(1,(until.Date-since.Date).TotalDays);
        var candidates=rows.Where(h=>h.Published.Date>=since.Date&&h.Published.Date<=until.Date&&h.Title!=""&&h.Url!="")
            .Where(h=>!Regex.IsMatch(h.Title,@"^(?:retract(?:ed|ion)|withdrawn|corrigendum|erratum|correction|editorial)\b",RegexOptions.IgnoreCase))
            .Select(h=>{
                int main=terms.Count(t=>Mentions(h.Title,t));
                int total=terms.Count(t=>Mentions(h.Title,t)||Mentions(h.Abstract,t));
                // Coverage dominates. Count and recency only break close calls so
                // that fresh results without citation data still have a chance.
                double score=(4.0*main+4.0*total)/terms.Length+
                    (h.Abstract.Length>=80?1.15:0)+.48*(h.Published.Date-since.Date).TotalDays/span+
                    .24*Math.Log(1+Math.Max(0,Math.Min(100,h.Citations)))+(h.Doi!=""?.15:0);
                return new{Hit=h,Found=total,Score=score};
            }).Where(c=>c.Found*3>=terms.Length*2).OrderByDescending(c=>c.Score).ToList();
        // A single index should not take all the early slots merely because it
        // provides citation counts. Prefer the best version of each paper first.
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pool=candidates.Where(c=>{
            var h=c.Hit;
            string title="title:"+Regex.Replace(h.Title,@"[^\p{L}\p{N}]","");
            if(keys.Contains(title)||keys.Contains("url:"+h.Url)||h.Doi!=""&&keys.Contains("doi:"+h.Doi))return false;
            keys.Add(title);keys.Add("url:"+h.Url);
            if(h.Doi!="")keys.Add("doi:"+h.Doi);
            return true;
        }).ToList();
        while(pool.Count>0&&selected.Count<30){
            int least=pool.Select(c=>selected.Count(h=>h.Source==c.Hit.Source)).Min();
            var pick=pool.OrderByDescending(c=>c.Score-.40*Math.Min(3,selected.Count(h=>h.Source==c.Hit.Source)-least)).First();
            selected.Add(pick.Hit);pool.Remove(pick);
        }
        return selected;
    }

    // One request per source and one outstanding batch. Failed indexes do not
    // discard a successful response from another provider.
    static async Task<List<PaperHit>> Query(string url,Func<string,List<PaperHit>> parse,CancellationToken ct){
        try{
            using(var req=new HttpRequestMessage(HttpMethod.Get,url)){
                req.Headers.UserAgent.ParseAdd("Starbell/1.0");
                using(var res=await client.SendAsync(req,ct).ConfigureAwait(false)){
                    if(!res.IsSuccessStatusCode)return null;
                    var body=await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    return parse(body);
                }
            }
        }catch(Exception ex){
            ct.ThrowIfCancellationRequested();
            if(ex is HttpRequestException||ex is IOException||ex is OperationCanceledException||
                ex is ArgumentException||ex is InvalidOperationException||ex is XmlException||
                ex is FormatException||ex is InvalidDataException)return null;
            throw;
        }
    }
    internal static async Task<List<PaperHit>> Search(string keywords,DateTime since,DateTime until,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var words=Terms(keywords);
        if(words.Length==0||until.Date<since.Date)throw new ApplicationException("请填写研究关键词并检查检索日期范围。");
        string a=since.ToString("yyyy-MM-dd",Inv),b=until.ToString("yyyy-MM-dd",Inv);
        string cross="https://api.crossref.org/works?query.title="+Uri.EscapeDataString(string.Join(" ",words))+
            "&filter=from-pub-date:"+a+",until-pub-date:"+b+",type:journal-article,type:proceedings-article,type:posted-content"+
            "&rows=26&select=DOI,title,type,abstract,published,author,container-title,is-referenced-by-count";
        string europe=string.Join(" AND ",words.Select(w=>"TITLE_ABS:\""+w+"\""))+
            " AND FIRST_PDATE:["+a+" TO "+b+"] AND HAS_ABSTRACT:Y";
        string preprints="("+string.Join(" AND ",words.Select(w=>"all:\""+w+"\""))+") AND submittedDate:["+
            a.Replace("-","")+"0000 TO "+b.Replace("-","")+"2359]";
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try{
            TimeSpan wait=nextBatch-DateTime.UtcNow;
            if(wait>TimeSpan.Zero)await Task.Delay((int)Math.Min(3200,wait.TotalMilliseconds)+1,ct).ConfigureAwait(false);
            nextBatch=DateTime.UtcNow.AddMilliseconds(3100);
            var batches=await Task.WhenAll(
                Query(cross,ParseCrossref,ct),
                Query("https://www.ebi.ac.uk/europepmc/webservices/rest/search?query="+Uri.EscapeDataString(europe)+
                    "&resultType=core&format=json&pageSize=22",ParseEurope,ct),
                Query("https://export.arxiv.org/api/query?search_query="+Uri.EscapeDataString(preprints)+
                    "&max_results=22&sortBy=relevance",ParseArxiv,ct)).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var hits=Rank(batches.Where(batch=>batch!=null).SelectMany(batch=>batch),keywords,since,until);
            ct.ThrowIfCancellationRequested();
            if(hits.Count==0&&batches.Any(batch=>batch==null)){
                string[] names={"Crossref","Europe PMC","arXiv"};
                string failed=string.Join("、",names.Where((name,i)=>batches[i]==null));
                throw new ApplicationException(failed+" 暂时不可用，未获得匹配的论文。请稍后重试或调整检索词和时间范围。");
            }
            return hits;
        }finally{gate.Release();}
    }
}
}