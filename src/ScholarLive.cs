using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starbell {
internal static class ScholarLive {
    // Opt-in checks use a fixed public query and article. Never open the real journal.
    internal static async Task<int> Run(string dir){
        Directory.CreateDirectory(dir);
        var file=Path.Combine(dir,"research-live.txt");
        File.WriteAllText(file,"Research live verification · public samples only\n");
        Action<string> log=s=>File.AppendAllText(file,s+"\n");
        var d=new Data{Model=Data.Astra,Effort="auto"};Data.Root=Path.Combine(dir,"scholar-"+Guid.NewGuid().ToString("N"));
        log("Model "+d.Model);
        int fails=0;
        using(var cts=new CancellationTokenSource(TimeSpan.FromMinutes(4))){
            for(int i=0;i<2;i++)try{
                string literal=i==0?"想请你调研一下图神经网络，找近一年有代表性的三篇论文并归档。":"分析这个网址并归档 https://arxiv.org/abs/1706.03762";
                var intent=i==0?await Intent.Parse(d,literal,DateTime.Now,cts.Token):Intent.StudyShortcut(literal);
                intent.ValidateStudy(literal);
                if(i==0?(intent.action!="papers"||intent.count!=3||intent.months!=12):(intent.action!="web"||intent.body!="https://arxiv.org/abs/1706.03762"))throw new ApplicationException("快捷对话路由识别失败");
                log("PASS quick intent "+intent.action);
                var s=await Scholar.Run(d,i==1,i==0?intent.title:intent.body,intent.months,intent.count,step=>log(step.Detail),cts.Token);
                ResearchShelf.Save(s);
                int bad;
                var loaded=ResearchShelf.Load(out bad).Single(t=>t.Id==s.Id);
                log(loaded.Scope);
                foreach(var row in loaded.Items)log(Scholar.Clip(row.Title,122)+"  "+row.Url);
                if(bad>0||loaded.Model!=Data.Astra||loaded.Items.Count==0||loaded.Items[0].Summary.Length<55||
                    !loaded.Items.All(t=>PublicPage.ValidUrl(t.Url)))throw new InvalidDataException();
                if(i==0&&(loaded.Items.Count>3||loaded.Overview.Length<25))throw new InvalidDataException();
                if(i==1&&(loaded.Items.Count<2||string.IsNullOrWhiteSpace(loaded.Overview)))throw new ApplicationException("未收到带来源的补充搜索");
                if(i==0&&loaded.Items.Count>1)ResearchShelf.DeleteItem(loaded,0);
                ResearchShelf.Delete(loaded);
                if(ResearchShelf.Load(out bad).Any(t=>t.Id==s.Id))throw new InvalidDataException();
                log("PASS "+s.Kind+" analysis, references, save, read, delete");
            }catch(Exception ex){fails++;log("FAIL "+i+" "+ex.GetType().Name+" "+Scholar.Explain(ex));}
        }
        log("Failures "+fails);return fails==0?0:1;
    }
}
}