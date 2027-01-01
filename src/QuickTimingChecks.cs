using System;
using System.Linq;

namespace Starbell {
public static partial class Tests {
    static void CheckQuickTiming(){
        var submitted=new DateTime(2026,12,31,23,56,41).AddTicks(723);
        Expect(new[]{"十分钟后提醒我喝水","提醒我明早开会","帮我安排明天下午的组会","请往日程里添加单次提醒","每天提醒我记录进度"}
            .All(QuickTiming.Priority),"queue gives explicit scheduling commands priority");
        Expect(!new[]{"怎么设置日程提醒？","例如十分钟后提醒我喝水","不要提醒我复查","实验笔记：三分钟后提醒我喝水","查看日程","记住我喜欢你提醒我喝水"}
            .Any(QuickTiming.Priority),"questions, negations, examples and notes do not take priority");
        var command=QuickTiming.Immediate("十分钟后提醒我喝水",submitted);
        Expect(command!=null&&command.title=="喝水"&&command.minutes==10&&
            QuickTiming.Immediate("提醒我 2 分钟后 去组会",submitted).minutes==2&&
            QuickTiming.Immediate("半小时后提醒我休息",submitted).minutes==30&&
            QuickTiming.Immediate("请一个半小时后提醒我开会",submitted).minutes==90&&
            QuickTiming.Immediate("两小时后提醒我交报告",submitted).minutes==120,
            "literal relative reminders parse Arabic and Chinese minutes and hours");
        Expect(QuickTiming.Immediate("明天下午三点半提醒我开会",submitted).when=="2027-01-01 15:30"&&
            QuickTiming.Immediate("提醒我后天09:05交报告",submitted).when=="2027-01-02 09:05"&&
            QuickTiming.Immediate("提醒我明天上午九点零五分复核数据",submitted).when=="2027-01-01 09:05",
            "literal clock times use the local submission date across a year boundary");
        Expect(new[]{"10分钟后提醒我","提醒我十分钟后。","提醒我明天上午九点","提醒我明天复核","提醒我复核",
            "明天25:32提醒我开会","零分钟后提醒我休息","每天十分钟后提醒我喝水","明天下午三点提醒我喝水，然后再提醒我开会",
            "提醒我10分钟后喝水是什么意思","10分钟后提醒我看实验记录？","请往日程里添加单次提醒，时间为 2027-01-03 14:35，事项为复核样本。",
            "开始专注25分钟","提醒我今天上午八点复核数据","只是举例，明天三点提醒我喝水"}
            .All(s=>QuickTiming.Immediate(s,submitted)==null),"ambiguous or incomplete reminders never bypass the parser");
        var d=new Data();
        Plan plan;Entry note;
        var start=submitted.AddMinutes(6).AddSeconds(38);
        command.title="  喝水  ";
        QuickTiming.Apply(command,d,submitted,start,out plan,out note);
        Expect(plan!=null&&plan.Due==submitted.AddMinutes(10).Ticks&&plan.Title=="喝水"&&command.title=="  喝水  "&&note==null,
            "delayed reminders use original ticks without mutating the intent");
        QuickTiming.Apply(command,d,submitted,start.AddMinutes(1),out plan,out note);
        Expect(plan==null&&d.Plans.Count==1,"delayed duplicate reminders do not file twice");
        var expired=QuickTiming.Immediate("2分钟后提醒我开会",submitted);
        QuickTiming.Apply(expired,d,submitted,submitted.AddMinutes(2),out plan,out note);
        Expect(plan==null&&d.Plans.Count==1,"expired reminders never slip forward from execution time");
        var absolute=QuickTiming.Immediate("提醒我明天00:01查收邮件",submitted);
        QuickTiming.Apply(absolute,d,submitted,start,out plan,out note);
        Expect(plan==null&&d.Plans.Count==1,"absolute deadline is rechecked when work starts");
        d.AutoFile=false;
        QuickTiming.Apply(QuickTiming.Immediate("30分钟后提醒我休息",submitted),d,submitted,start,out plan,out note);
        Expect(plan==null&&d.Plans.Count==1,"filing switch wins over a queued reminder");
        d.AutoFile=true;
        QuickTiming.Apply(new Intent{action="focus",minutes=15},d,submitted,start,out plan,out note);
        Expect(plan!=null&&plan.Focus&&plan.Due==start.AddMinutes(15).Ticks,"focus keeps full duration from execution");
    }
}
}
