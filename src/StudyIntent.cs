using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Starbell {
public partial class Intent {
    public int months,count;
    internal const string UnsafeAddress="请只使用公开的 HTTP 或 HTTPS 网址，去掉登录信息、令牌或私有地址。该消息未发送。";
    static readonly Regex addresses=new Regex(@"(?:https?|ftp|file)://[^\s<>""“”‘’《》「」【】（），。！？、；]*",RegexOptions.IgnoreCase);
    static readonly Regex noStudy=new Regex(@"别(?:再|帮|给|查|搜|找|做|分析|归档|保存)|(?:不|无)(?:用|要|需|必|想|能|许|查|搜|找|分析|存|保存|归档)|仅聊|只聊|举例|比如|例如|假如|假设|如果|怎么|如何|能否|是否|什么是|是什么|为什么|意思|多少钱|演示|测试一下|删掉|删除|取消|撤销|移除|改成|更改|修改|提醒|日程|专注|笔记|记录一下|记下|^\s*(?:解释|介绍|说说|请问)|\b(?:don't|do not|never|remove|delete|example|remind)\b",RegexOptions.IgnoreCase);
    static readonly Regex readWeb=new Regex(@"分析|总结|汇总|归档|精读|提炼|提取|阅读|解读|读一下|读下|研究一下|概括|摘要|查一下|检索|搜索|\b(?:summarize|analyse|analyze|archive|read)\b",RegexOptions.IgnoreCase);
    const string paperNoun=@"(?:论文|文献|文章|papers?)";
    const string digits=@"(?:\d+|[零〇一二两三四五六七八九十百]+)";
    static readonly Regex window=new Regex(@"(?:最近|过去|近|过去的|最近的)\s*(?<n>半|"+digits+@")\s*(?:个\s*)?(?<unit>月|年)(?:内|来)?");
    static readonly Regex amount=new Regex(@"(?<n>"+digits+@")\s*篇");
    static readonly Regex search=new Regex(@"^(?:麻烦|请|我想|帮我|给我|帮忙|为我|\s)*(?:(?:自动|联网|检索|搜索|查找|查阅|查询|搜集|收集|调研|查查|找找|搜搜|查|找|搜|推荐|整理|总结|汇总|归纳|并|和|一下|几篇|下|\s)+|(?:论文|文献|科研)(?:检索|搜索|调研)[：: ]+)");

    // Never take a target URL from the model's JSON, earlier assistant replies
    // or a page. Preserve balanced parentheses in paths (e.g. Wikipedia).
    static string CleanLink(Match match){
        string url=match.Value.TrimEnd('.',',','!',';',':','\'');
        url=Regex.Replace(url,@"(?:并|然后|再)(?:自动)?(?:归档|总结|分析|保存)+$","");
        int extra=url.Count(c=>c==')')-url.Count(c=>c=='('),end=url.Length;
        while(extra-->0&&end>0&&url[end-1]==')')end--;
        return url.Substring(0,end);
    }
    static string[] Links(string text){
        return addresses.Matches(text??"").Cast<Match>().Select(CleanLink).Distinct().ToArray();
    }
    internal static bool ContainsPrivateLink(string literal){
        return Links(literal).Any(u=>!PublicPage.ValidUrl(u));
    }
    static string WithoutLinks(string literal){
        return addresses.Replace(literal??""," ").Trim(' ','\t','\r','\n','。','！','，','：',';',':',',','!','<','>','(',')','（','）','“','”','「','」');
    }
    static int Quantity(string text){
        int result;
        if(Int32.TryParse(text,out result))return result;
        text=text.Replace('两','二');
        if(text=="十")return 10;
        const string nums="零一二三四五六七八九";
        if(text.Length==1)return nums.IndexOf(text[0]);
        var parts=text.Split('十');
        if(parts.Length!=2||parts.Any(p=>p.Length>1))return -1;
        return 10*(parts[0]==""?1:nums.IndexOf(parts[0]))+(parts[1]==""?0:nums.IndexOf(parts[1]));
    }
    static int SpanMonths(Match m){
        string n=m.Groups["n"].Value;
        if(n=="半")return m.Groups["unit"].Value=="年"?6:-1;
        int size=Quantity(n);
        return size<1||size>60?-1:size*(m.Groups["unit"].Value=="年"?12:1);
    }
    static Intent AskForStudy(string prompt){return new Intent{action="clarify",reply=prompt};}
    // Fast path for literal commands. More involved phrasing is left to the
    // structured intent parser, with the same validation before execution.
    internal static Intent StudyShortcut(string literal){
        string raw=(literal??"").Trim();
        string[] links=Links(raw);
        if(links.Any(u=>!PublicPage.ValidUrl(u)))return new Intent{action="chat",reply=UnsafeAddress};
        string words=WithoutLinks(raw);
        if(noStudy.IsMatch(words)||words.Contains("?")||words.Contains("？"))return null;
        if(links.Length>0){
            if(words!=""&&!readWeb.IsMatch(words))return null;
            if(links.Length!=1)return AskForStudy("请一次只发一个需要分析的公开网址。");
            if(Regex.IsMatch(words,@"(?:再|并|同时).*(?:搜|找|检索).*?(?:论文|文献)"))return AskForStudy("要查找论文还是分析网页？请一次只提交一项。");
            return new Intent{action="web",body=links[0]};
        }
        if(words.Length==0||words.Length>360||!search.IsMatch(words)||
           !Regex.IsMatch(words,paperNoun)||Regex.IsMatch(words,@"[\n，,；;]|近\d+天|近\d+周|\d{4}年|篇以上|篇以下|到\d+篇|前沿进展|数据库"))return null;
        string text=search.Replace(words,"",1);
        if(text==words||window.Matches(text).Count>1||amount.Matches(text).Count>1)return null;
        var span=window.Match(text);var total=amount.Match(text);
        string subject=window.Replace(amount.Replace(text,""),"");
        subject=Regex.Replace(subject,@"(?:并|及|再|然后)?\s*(?:自动)?(?:做)?(?:分析|归档|总结|汇总|保存|整理|精读|入库|一下|\s)+$","");
        subject=Regex.Replace(subject,@"^(?:最近|近期|最新|关于|有关|的|代表性?|重要|相关|几篇|[:：]|\s)+","");
        subject=Regex.Replace(subject,@"(?:近期|最近|最新|相关|方向|领域|方面|代表性?|最?有代表性的|研究|经典|重要|的|\s)*"+paperNoun+@"\s*$","");
        subject=Regex.Replace(subject,@"\s+"," ").Trim(' ','“','”','「','」','《','》','"','\'');
        if(Regex.IsMatch(subject,@"^(?:这|那|上|下|该|刚才|以上|以下|下面|这几|这两)(?:一)?篇?$|(?:论文|文献|文章|并且|帮我|一下|[：:，,；;])"))return null;
        var intent=new Intent{action="papers",title=subject,months=span.Success?SpanMonths(span):12,count=total.Success?Quantity(total.Groups["n"].Value):5};
        intent.ValidateStudy(raw);
        return intent;
    }
    internal void ValidateStudy(string literal){
        if(action!="web"&&action!="papers")return;
        string words=WithoutLinks(literal);
        string[] links=Links(literal);
        body="";
        if(links.Any(u=>!PublicPage.ValidUrl(u))){action="chat";reply=UnsafeAddress;return;}
        if(noStudy.IsMatch(words)){
            action="chat";reply="没有执行检索或新增归档。";return;
        }
        if(action=="web"){
            title="";
            if(links.Length!=1){action="clarify";reply="请提供一个需要分析的公开网址。";return;}
            if(words!=""&&!readWeb.IsMatch(words)){action="clarify";reply="需要我分析这个网页并归档吗？";return;}
            body=links[0];return;
        }
        title=(title??"").Trim();
        if(links.Length!=0||addresses.IsMatch(title)){
            action="clarify";reply="要查找主题论文，还是分析网页？请一次只提交一项。";return;
        }
        if(title==""||title.Length>280||!Regex.IsMatch(title,@"[\p{L}\p{N}]")||
            !Regex.IsMatch(words,@"检索|搜|查|找|推荐|调研|整理|汇总|归纳|总结|研究主题|文献综述|学术检索|\b(?:search|find|review|survey)\b",RegexOptions.IgnoreCase)){
            action="clarify";reply="想查找哪个研究主题的代表论文？";return;
        }
        if(months==0)months=12;
        if(count==0)count=5;
        var span=window.Match(words);var total=amount.Match(words);
        if(span.Success&&window.Matches(words).Count==1)months=SpanMonths(span);
        if(total.Success&&amount.Matches(words).Count==1)count=Quantity(total.Groups["n"].Value);
        if(months<1||months>60||count<1||count>10){
            action="clarify";reply="可检索近 1 到 60 个月的论文，每次最多 10 篇。请选择时间范围和篇数。";
        }
    }
}
}
