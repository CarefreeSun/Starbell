using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Starbell {
public partial class Intent {
    // Intent.Apply trims the title in place. Keep a queued parser result immutable.
    internal Intent ForExecution(){return (Intent)MemberwiseClone();}
}

internal static class QuickTiming {
    static readonly Regex notCommand=new Regex(
        @"[?？“”「」『』]|不要|别再|别给|别帮|别提醒|不用|不必|不需要|取消|撤销|删除|修改|更改|改成|改为|推迟|延后|比如|例如|举例|示例|演示|如果|假如|假设|请问|如何|怎么|是否|能否|可否|能不能|可不可以|可以吗|有哪些|有没有|什么|几时|几点|哪天|什么时候|告诉我|查询|查看|列出|打开日程|翻译|解释|请教|[吗呢么][。！! ]*$");
    static readonly Regex noteCommand=new Regex(
        @"^(?:请|帮我|给我|麻烦你|记录|记下|记个|写个|新建|添加|存为|保存|一条|一篇|一份|\s)*(?:实验|生活|论文|研究|科研|灵感)?笔记|^(?:请|帮我)?记住");

    // Scheduling hint only. This is intentionally wider than the local command grammar.
    internal static bool Priority(string text){
        string q=(text??"").Trim();
        if(q==""||notCommand.IsMatch(q)||noteCommand.IsMatch(q))return false;
        return Regex.IsMatch(q,@"提醒我|(?:设置|设个|设一|添加|新增|新建|安排|创建|建立|加个|加一|记个|记录|记一|写入|保存到|放到|加入|记到|加到|加进|排进|定个|定一).{0,24}(?:提醒|日程|待办|闹钟|日历)|^(?:日程|提醒|待办)[：:]|^(?:请|帮我|麻烦你)*安排(?:今|明|后|本周|下周|周|星期|[0-9])");
    }

    const string NumberText=@"(?:[0-9]{1,6}|[零〇一二两三四五六七八九十]{1,3})";
    static readonly Regex relative=new Regex(
        @"^(?:(?<half>半)\s*(?:个)?\s*小时|(?<n>"+NumberText+@")\s*(?<unit>分钟|(?:个半|个)?小时半?))\s*(?:之)?后");
    static readonly Regex absolute=new Regex(
        @"^(?<day>今天|明天|后天)\s*(?<part>早上|上午|中午|下午|晚上|凌晨)?\s*(?<hour>"+NumberText+
        @")\s*(?:[:：](?<minute>[0-9]{2})|[点时](?:(?<half>半)|(?<minute>"+NumberText+@")分?)?)");

    static int Number(string value){
        int n;
        if(int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n))return n;
        value=value.Replace('两','二').Replace('〇','零');
        const string digits="零一二三四五六七八九";
        if(value=="十")return 10;
        if(value.Length==1)return digits.IndexOf(value[0]);
        if(value.Length==2&&value[0]=='零')return digits.IndexOf(value[1]);
        int ten=value.IndexOf('十');
        if(ten<0||ten>1||value.Length>ten+2)return -1;
        int tens=ten==0?1:digits.IndexOf(value[0]);
        int units=ten+1==value.Length?0:digits.IndexOf(value[ten+1]);
        return tens>0&&units>=0?tens*10+units:-1;
    }

    // Bypass a long-running study only for an unambiguous literal single reminder.
    // Split the command at 提醒我 before parsing, so a missing subject cannot be
    // manufactured by regex backtracking over a unit or the command itself.
    internal static Intent Immediate(string text,DateTime submitted){
        if(!Priority(text))return null;
        string q=Regex.Replace(text.Trim(),@"^(?:请帮我|麻烦你|帮我|请)?\s*","");
        int split=q.IndexOf("提醒我",StringComparison.Ordinal);
        if(split<0||split!=q.LastIndexOf("提醒我",StringComparison.Ordinal)||
            Regex.IsMatch(q,@"[\r\n;；""'《》]|://|每|重复|定期|工作日|隔天|日程|闹钟|再提醒|另外|同时|然后|顺便|并且|帮我|可不可以"))return null;
        string after=q.Substring(split+3).Trim();
        string spec=split==0?after:q.Substring(0,split).TrimEnd(' ', '，', ',');
        var m=relative.Match(spec);
        bool duration=m.Success;
        if(!duration)m=absolute.Match(spec);
        if(!m.Success||split!=0&&m.Length!=spec.Length)return null;
        string title=(split==0?spec.Substring(m.Length):after).TrimStart(' ', '，', ',', '：', ':').TrimEnd(' ','。','！','!');
        if(title.Length==0||title.Length>280||!Regex.IsMatch(title,@"[\p{L}\p{N}]")||
            Regex.IsMatch(title,@"^(?:[零〇一二两三四五六七八九十0-9]|时|点|分|秒|半|刻|左右|之前|之后|前|后|再|的|钟)|[，,]|今天|明天|后天|上午|下午|晚上|中午|提醒|分钟后|小时后"))return null;
        var result=new Intent{action="reminder",title=title};
        if(duration){
            if(m.Groups["half"].Success){result.minutes=30;return result;}
            int count=Number(m.Groups["n"].Value);
            string unit=m.Groups["unit"].Value;
            if(count<=0||unit=="个半小时半")return null;
            result.minutes=unit=="分钟"?count:count*60+(unit.Contains("半")?30:0);
            return result.minutes<=525600?result:null;
        }

        int hour=Number(m.Groups["hour"].Value);
        int minute=m.Groups["half"].Success?30:m.Groups["minute"].Success?Number(m.Groups["minute"].Value):0;
        string part=m.Groups["part"].Value;
        if(minute<0||minute>59||hour<0||hour>23)return null;
        if(part!=""){
            if(part=="下午"||part=="晚上"){
                if(hour<1||hour>11)return null;
                hour+=12;
            }else if(part=="中午"){
                if(hour==1)hour=13;
                else if(hour!=11&&hour!=12)return null;
            }else if(hour>=12)return null;
        }
        string day=m.Groups["day"].Value;
        int offset=day=="今天"?0:day=="明天"?1:2;
        if(submitted.Date>DateTime.MaxValue.Date.AddDays(-offset))return null;
        DateTime due=submitted.Date.AddDays(offset).AddHours(hour).AddMinutes(minute);
        if(due<=submitted)return null;
        result.when=due.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
        return result;
    }

    internal static string Apply(Intent intent,Data data,DateTime submitted,DateTime now,out Plan plan,out Entry note){
        var command=intent.ForExecution();
        if(command.action!="reminder"||!data.AutoFile)return command.Apply(data,now,out plan,out note);
        plan=null;note=null;
        string title=(command.title??"").Trim();
        if(title==""||Regex.IsMatch(title,@"^(?:提醒我|提醒|日|号|分|半|点|时)[。！! ]*$"))
            return "请补充要提醒的事项。";
        if(command.minutes==0)return command.Apply(data,now,out plan,out note);
        if(command.minutes<1||command.minutes>525600||command.repeat!="单次"||
            submitted>DateTime.MaxValue.AddMinutes(-command.minutes))
            return "请确认提醒时间和重复方式。";
        // Use the same clock origin for duplicate detection and the actual plan,
        // retaining sub-minute precision even if the queue crossed midnight.
        if(submitted.AddMinutes(command.minutes)<=now)
            return "等待期间提醒时间已过，请重新指定时间。";
        return command.Apply(data,submitted,out plan,out note);
    }
}
}
