using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
namespace Starbell {
public partial class Intent {
    public string action="", title="", when="", repeat="单次", group="灵感", body="", reply="";
    public int minutes;
    public string reaction="";
    static string[] groups={"灵感","实验","论文","生活"},repeats={"单次","每天","工作日","每周"};
    public static async Task<Intent> Parse(Data d,string q,DateTime now,CancellationToken token,bool chooseReaction=false){
        if(ContainsPrivateLink(q))throw new ApplicationException(UnsafeAddress);
        object str=new {type="string"};
        var number=new {type="integer"};
        var fields=new {action=Brain.Options("chat","clarify","reminder","note","focus","papers","web"),title=str,when=str,
            repeat=Brain.Options(repeats),group=Brain.Options(groups),body=str,reply=str,minutes=number,months=number,count=number};
        var schema=chooseReaction?ChatReaction.Schema(fields):Brain.Schema(fields);
        var rules="你是星铃。当前本地时间 "+now.ToString("yyyy-MM-dd HH:mm:ss dddd",new CultureInfo("zh-CN"))+
        "。仅当前用户明确要求新增一项或执行科研检索时归档。举例、引用、咨询、假设、否定、撤销或更改都不能新增，聊天用 chat，reply 简短中文回答，不声称执行。若一次有多个任务或缺少要点用 clarify 追问。"+
        "明确要求查找、汇总某主题的代表论文或科研文献用 papers。title 只写研究主题，months 是回溯月份数（1 到 60，半年是 6，默认 12），count 是最多几篇（1 到 10，默认 5）。没有主题、超出范围则追问。不能自行编造任何论文。"+
        "给出公开 HTTP(S) 网址要求阅读、分析、总结或归档用 web，body 和 title 留空，应用将提取用户亲自提供的网址。仅提到链接、要记笔记、要设置提醒、要求不要保存或仅咨询时不得触发科研检索。不能凭聊天历史执行旧请求。"+
        "提醒或明确日程用 reminder，title 仅事项，when 为本地 yyyy-MM-dd HH:mm。无年份取下一次，指定日期未说时刻默认09:00，完全没时间或过去/不存在的日期追问。相对分钟可用 minutes，repeat 默认单次，重复事项给出第一次未来时间。"+
        "明确要求记录笔记用 note，group 按内容分类，title 概括，body 忠实保留原文和数字。开始专注用 focus 和 minutes 1-180。无关字段用空字符串、0、单次、灵感。";
        if(chooseReaction)rules+=ChatReaction.RoutingInstructions;
        string json=await Brain.Complete(d,q,rules,token,schema).ConfigureAwait(false);
        var intent=Data.Json().Deserialize<Intent>(json);
        if(intent==null||!new[]{"reminder","note","focus","chat","clarify","papers","web"}.Contains(intent.action))throw new InvalidDataException();
        return intent;
    }
    // Offline recognition is intentionally restricted to literal requests.
    public static Intent Local(string text,DateTime now){
        var q=text.Trim();
        if(Regex.IsMatch(q,"[？?]|例如|比如|不要|取消|如果|假如|删除|怎么|能否|是否|不用"))return null;
        var m=Regex.Match(q,@"^(?:请|帮我|请帮我)?(?:开始)?专注\s*(\d+)\s*分钟[。！! ]*$");
        if(m.Success)return new Intent{action="focus",minutes=Number(m.Groups[1].Value)};
        m=Regex.Match(q,@"^(?:请|帮我|请帮我)?(?:记录|记下|记个)?(实验|生活|论文|灵感)?笔记[：: ]+(.+)$",RegexOptions.Singleline);
        if(m.Success){
            var v=m.Groups[2].Value.Trim();
            return new Intent{action="note",title=v.Substring(0,Math.Min(22,v.Length)),body=v,group=m.Groups[1].Success?m.Groups[1].Value:"灵感"};
        }
        if(!q.Contains("提醒我"))return null;
        q=Regex.Replace(q,@"^(?:请帮我|请|帮我)?(?:提醒我)?\s*","");
        m=Regex.Match(q,@"^(\d{1,5})\s*分钟后\s*(?:提醒我)?\s*(.+)$");
        if(m.Success&&Number(m.Groups[1].Value)>0)return new Intent{action="reminder",title=m.Groups[2].Value,minutes=Number(m.Groups[1].Value)};
        m=Regex.Match(q,@"^(?:(今天|明天|后天)|(?:(\d{4})[年./-])?(\d{1,2})[月./-](\d{1,2})[日号]?)\s*(?:(上午|早上|下午|晚上|中午)?(\d{1,2})(?:[点时](半|\d{1,2}分?)?|[:：](\d{2})))?\s*[,，]?\s*(?:提醒我)?\s*(.+)$");
        if(!m.Success)return null;
        var g=m.Groups;
        int hour=g[6].Success?Number(g[6].Value):9,minute=g[7].Value=="半"?30:Number((g[7].Value+g[8].Value).TrimEnd('分'));
        if(hour<12&&new[]{"下午","晚上","中午"}.Contains(g[5].Value))hour+=12;
        if(hour>23||minute>59||Regex.IsMatch(g[9].Value,@"^(上午|下午|早|晚|中午|\d+[点时:：])"))return null;
        try{
            DateTime t=g[1].Success?now.Date.AddDays(g[1].Value=="今天"?0:g[1].Value=="明天"?1:2):
                new DateTime(g[2].Success?Number(g[2].Value):now.Year,Number(g[3].Value),Number(g[4].Value));
            t=t.AddHours(hour).AddMinutes(minute);
            if(!g[1].Success&&!g[2].Success&&t<=now)t=t.AddYears(1);
            return new Intent{action="reminder",title=g[9].Value,when=t.ToString("yyyy-MM-dd HH:mm")};
        }catch(ArgumentOutOfRangeException){return null;}
    }
    static int Number(string s){int n;return int.TryParse(s,out n)?n:0;}
    public string Apply(Data d,DateTime now,out Plan plan,out Entry note){
        plan=null;note=null;
        if(action=="chat"||action=="clarify")return reply;
        if(!d.AutoFile)return "自动归档已关闭，没有写入。";
        title=(title??"").Trim();
        if(action=="note"){
            if(title==""||title.Length>180||!groups.Contains(group)||string.IsNullOrWhiteSpace(body))return "请补充笔记内容。";
            if(d.Notes.Any(n=>n.Body==body&&n.Group==group))return "相同内容已在笔记中。";
            note=new Entry{Title=title,Group=group,Body=body};d.Notes.Add(note);
            return "已存到研究笔记 · "+group+"\n"+title;
        }
        if(action=="focus"){
            if(d.Timer!=null)return "已经有一轮专注在计时。";
            if(minutes<1||minutes>180)return "专注时间应为 1 至 180 分钟。";
            plan=new Plan{Title=minutes+" 分钟专注结束",Focus=true,When=now.AddMinutes(minutes).Ticks};d.Plans.Add(plan);
            return "已开始 "+minutes+" 分钟专注。";
        }
        if(action!="reminder"||!repeats.Contains(repeat)||title.Length==0||title.Length>280)return "请写明提醒事项和时间。";
        DateTime t;
        if(minutes>0&&minutes<=525600&&repeat=="单次")t=now.AddMinutes(minutes);
        else if(!DateTime.TryParseExact(when,"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out t)||t<=now||t.Year>=9999)return "请给一个有效的未来时间，尚未设置提醒。";
        if(repeat=="工作日")while(t.DayOfWeek==DayOfWeek.Saturday||t.DayOfWeek==DayOfWeek.Sunday)t=t.AddDays(1);
        if(d.Plans.Any(p=>!p.Done&&p.Title==title&&Math.Abs(p.When-t.Ticks)<TimeSpan.TicksPerMinute))return "这条提醒已经在日程里。";
        plan=new Plan{Title=title,When=t.Ticks,Repeat=repeat};d.Plans.Add(plan);
        return "已加入日程 · "+repeat+"\n"+t.ToString("yyyy-MM-dd HH:mm")+"  "+title;
    }
}
}
