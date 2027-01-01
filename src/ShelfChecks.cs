using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Starbell {
public static partial class Tests {
    static void CheckShelf(){
        // Tests.Run already supplies a temporary root. Use another unique
        // directory to avoid sharing state with other UI and import tests.
        string previous=Data.Root;
        string root=Path.Combine(previous,"shelf-"+Guid.NewGuid().ToString("N"));
        string data=Path.Combine(root,"data"),dir=Path.Combine(data,"research");
        var group=new Study{Title="视觉模型",Query="视觉模型",Overview="对比两篇",Scope="近 90 天",Model="测试模型"};
        group.Items.Add(new StudyItem{Title="甲",Meta="测试作者",Summary="比较不同数据集",Url="https://example.org/a"});
        group.Items.Add(new StudyItem{Title="乙",Evidence="基准 XyZ",Url="https://doi.org/10.1234/abc"});
        var page=new Study{Kind="web",Query="https://example.org/",Title="网页\n# 标题",Created=group.Created+1};
        page.Items.Add(new StudyItem{Title="[x](file:///a)",Summary="<script>bad</script> ![img](https://example.org/img)",Url="javascript:bad()"});
        string corrupt=Path.Combine(dir,Guid.NewGuid().ToString("N")+".json");
        string mismatch=Path.Combine(dir,Guid.NewGuid().ToString("N")+".json");
        string first=Path.Combine(dir,group.Id+".json"),second=Path.Combine(dir,page.Id+".json");
        Data.Root=root;
        try{
            int skipped;
            Expect(ResearchShelf.Load(out skipped).Count==0&&skipped==0&&!Directory.Exists(dir),"empty research shelf without creating directories");
            ResearchShelf.Save(group);ResearchShelf.Save(page);
            File.WriteAllText(corrupt,"{");
            File.WriteAllText(mismatch,Data.Json().Serialize(group));
            var saved=ResearchShelf.Load(out skipped);
            Expect(skipped==2&&saved.Count==2&&saved[0].Id==page.Id&&saved[1].Items.Count==2&&saved[1].Scope=="近 90 天","ordered research groups survive corruption and mismatched IDs");
            Expect(ResearchShelf.Matches(group,"  xyz ")&&ResearchShelf.Matches(group,"测试作者")&&ResearchShelf.Matches(group,"10.1234")&&
                ResearchShelf.Matches(group,"90")&&!ResearchShelf.Matches(page,"xyz"),"research search includes metadata, DOI and evidence");
            string text=ResearchShelf.Markdown(page);
            Expect(!text.Contains("<script>")&&!text.Contains("![img]")&&!text.Contains("javascript:")&&!text.Contains("\n# 标题")&&
                ResearchShelf.Markdown(group).Contains("<https://doi.org/10.1234/abc>"),"research Markdown keeps trusted source links and escapes untrusted text");
            var invalid=new Study{Id=@"..\journal",Items=new List<StudyItem>(group.Items),Overview=group.Overview};
            bool rejected=false;
            try{ResearchShelf.DeleteItem(invalid,0);}catch(InvalidDataException){rejected=true;}
            Expect(rejected&&invalid.Items.Count==2&&invalid.Overview==group.Overview&&!File.Exists(Data.FileName),"archive rejects traversal without changing the study");
            ResearchShelf.DeleteItem(group,0);
            var remaining=ResearchShelf.Load(out skipped).Single(x=>x.Id==group.Id);
            Expect(remaining.Items.Count==1&&remaining.Items[0].Title=="乙"&&group.Items.Count==1&&remaining.Overview==""&&group.Overview=="","single-paper deletion persists and invalidates synthesis");
            ResearchShelf.DeleteItem(group,0);
            Expect(!File.Exists(first)&&File.Exists(second)&&group.Items.Count==0&&ResearchShelf.Load(out skipped).Count==1,"last paper removes its group only");
            ResearchShelf.Delete(page);
            Expect(!File.Exists(second)&&ResearchShelf.Load(out skipped).Count==0&&Directory.GetFiles(dir).Length==2,"delete web archive without deleting unrelated files or leaving sidecars");
        }finally{
            Data.Root=previous;
            foreach(string file in new[]{first,second,corrupt,mismatch})if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(dir))Directory.Delete(dir);
            if(Directory.Exists(data))Directory.Delete(data);
            if(Directory.Exists(root))Directory.Delete(root);
        }
    }
}
}
