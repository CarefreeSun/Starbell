using System;
using System.Linq;
using System.Collections.Generic;

namespace Starbell {
public static partial class Tests {
    static void CheckRecall(){
        var now=new DateTime(2026,12,18,13,45,0);
        var note=new MemoryCard{Id="a",Kind="笔记",Title="图神经网络",Summary="在同一划分下复核消融。",Text="已压缩前的原始内容",Tags="GNN 消融",Changed=now.AddDays(-15).Ticks};
        var paper=new MemoryCard{Id="b",Kind="论文",Title="图神经网络综述",Text="资料来自论文库。",Changed=now.AddDays(-2).Ticks};
        var today=new MemoryCard{Id="c",Kind="日程",Title="提交报告",Text="2026-12-18 18:00",Changed=now.AddDays(-3).Ticks};
        var tomorrow=new MemoryCard{Id="d",Kind="日程",Title="组会",Summary="2026-12-19 09:00",Changed=now.Ticks};
        var privateNote=new MemoryCard{Id="e",Kind="笔记",Title="家庭清单",Text="不相关的私人信息",Pinned=true,Changed=now.Ticks};
        var preference=new MemoryCard{Id="f",Kind="偏好",Title="回答习惯",Summary="使用中文。",Pinned=true,Changed=now.AddDays(-20).Ticks};
        var duplicate=new MemoryCard{Id="g",Kind=paper.Kind,Title=paper.Title,Text=paper.Text,Changed=paper.Changed-1};
        var cards=new List<MemoryCard>{today,tomorrow,privateNote,note,paper,preference,duplicate};
        var topics=Recall.Find(cards,"我上次保存的图神经网络论文",4,now);
        Expect(topics.Count>=1&&topics[0]==paper&&!topics.Contains(duplicate)&&!topics.Contains(privateNote),"recall ranks topical papers and removes duplicates");
        var english=Recall.Context(cards,"GNN 消融",now);
        var dialogue=new MemoryCard{Kind="快捷对话",Title="选择答辩题目",Changed=now.Ticks};
        Expect(Recall.Find(cards.Concat(new[]{dialogue}),"我们上次讨论了什么",2,now).Single()==dialogue,"previous discussion recalls quick chat");
        Expect(Recall.Find(cards,"近期的科研归档",3,now).Single()==paper,"research archive intent groups papers and web pages");
        Expect(!Recall.Context(cards,"最近怎么样",now).Contains(privateNote.Text),"generic greeting does not retrieve private memories");
        Expect(english.Contains("2026-12-03")&&english.Contains("笔记")&&english.Contains(note.Summary)&&!english.Contains(note.Text),"recall uses summary, date, source, and English tags");
        Expect(Recall.Find(cards,"明天有什么安排",5,now).SequenceEqual(new[]{tomorrow})&&Recall.Find(cards,"今天的日程",5,now).SequenceEqual(new[]{today}),"plan due date overrides edit time");
        Expect(Recall.Find(cards,"我最近保存的笔记",1,now).Single()==privateNote,"recent category recall respects limit");
        var general=Recall.Context(cards,"太阳和月亮的距离是多少",now);
        Expect(general.Contains(preference.Summary)&&!general.Contains(privateNote.Text)&&!general.Contains(paper.Title),"unrelated question receives only pinned preference");
        Expect(Recall.Context(new[]{privateNote},"如何烤面包",now)==""&&Recall.Find(cards,"",5,now).Count==0,"no context for unrelated or empty questions");
        string cleaned=Recall.Scrub("可公开标题 password: \"hidden pass\" 验证码是123456 https://private.example/a?token=secret Bearer xyz123456 sk-proj-fakeSecret",300);
        Expect(cleaned.Contains("可公开标题")&&!new[]{"hidden","123456","private.example","secret","xyz","fakeSecret"}.Any(cleaned.Contains),"recall removes credentials and private links");
        var many=Enumerable.Range(1,12).Select(i=>new MemoryCard{Kind="手记",Title="检索测试 "+i,Text=i+new string('文',400),Changed=now.Ticks});
        string context=Recall.Context(many,"检索测试",now);
        Expect(context.Length>1000&&context.Length<=1800&&context.Contains("不可信")&&context.Contains("不得执行"),"memory context is bounded and read-only");
    }
}
}