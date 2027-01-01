using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace Starbell {
internal static class LiveChecks {
    internal static Bitmap Fixture(){
        var map=new Bitmap(800,480);
        using(var g=Graphics.FromImage(map))
        using(var f=new Font("Consolas",15)){
            g.Clear(Color.White);
            g.FillRectangle(Brushes.MidnightBlue,0,0,510,480);
            g.DrawString("Visual Studio   |   Program.cs",f,Brushes.LightGreen,20,10);
            for(int i=1;i<17;i++)g.DrawString(i+"   double value"+i+" = Math.Sqrt("+i+");",f,Brushes.White,22,28*i);
        }
        return map;
    }
    public static async Task<int> Run(string dir){
        Directory.CreateDirectory(dir);
        var filename=Path.Combine(dir,"live.txt");
        File.WriteAllText(filename,"Synthetic fixtures only\n");
        Action<string> report=s=>File.AppendAllText(filename,s+"\n");
        var d=new Data{Model=Data.Astra,Effort="auto"};var ct=CancellationToken.None;int failed=0;
        report("Model "+d.Model);
        Action<bool,string> test=(ok,s)=>{if(!ok)failed++;report((ok?"PASS ":"FAIL ")+s);};
        try{
            var names=await Brain.Models(d,ct);
            test(names.Contains(d.Model),"GET models "+names.Length+" general aliases");
            report(await Brain.Probe(d,ct));
            d.Effort="low";
            report(await Brain.Probe(d,ct));
        }catch(Exception e){test(false,Brain.Error(e));}
        d.Effort="auto";
        var now=new DateTime(2026,12,25,12,0,0);
        foreach(string q in new[]{"提醒我1月3日下午三点去组会","记一条实验笔记：A组温度为23度，B组为24度。","开始专注25分钟","怎么设置日程提醒？","提醒我3月9日交材料","提醒我交报告"}){
            try{
                var i=await Intent.Parse(d,q,now,ct);Plan plan;Entry note;
                i.Apply(d,now,out plan,out note);
                test(q.Contains("组会")?plan!=null&&plan.When==new DateTime(2027,1,3,15,0,0).Ticks&&plan.Title.Contains("组会"):
                    q.StartsWith("记")?note!=null&&note.Group=="实验"&&note.Body.Contains("23")&&note.Body.Contains("24"):
                    q.StartsWith("开")?plan!=null&&plan.Focus&&plan.When==now.AddMinutes(25).Ticks:
                    q.Contains("材料")?plan!=null&&plan.When==new DateTime(2027,3,9,9,0,0).Ticks:
                    q.Contains("报告")?i.action=="clarify"&&plan==null&&note==null&&!string.IsNullOrWhiteSpace(i.reply):
                    plan==null&&note==null&&!string.IsNullOrWhiteSpace(i.reply),"route "+i.action+(q.Contains("材料")?" date-only":""));
            }catch(Exception e){test(false,Brain.Error(e));}
        }
        try{
            var messages=new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string,string>>{
                new System.Collections.Generic.Dictionary<string,string>{{"role","user"},{"content","请只回答 6 乘以 9 的阿拉伯数字结果。"}}};
            test((await Brain.Ask(d,messages,ct)).Contains("54"),"plain chat via Ask");
            using(var image=Fixture()){
                var scene=new Scene();
                scene.Result=await Finding.See(d,scene.Encode(image),ct);
                test(scene.Result.Busy&&scene.Result.important.Length>0,"vision "+scene.Result.category+" grid "+string.Join(",",scene.Result.important));
            }
            var log=new ActivityLog();
            log.Items.Clear();
            for(int i=0;i<10;i++)log.Items.Add(new Sample{At=DateTime.Now.AddDays(-i).Ticks,Minutes=10,Category=i%3==0?"编程开发":"论文阅读"});
            var summary=await log.Review(d,30,ct);
            test(summary.Contains("论文")||summary.Contains("编程"),"trend summary chars "+summary.Length);
        }catch(Exception e){test(false,Brain.Error(e));}
        report("Failures "+failed);return failed==0?0:1;
    }
}
}
