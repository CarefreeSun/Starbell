using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Starbell {
public partial class Board {
    internal bool CheckChoices(){
        Open(5);
        if(modelBox.IsEditable||(string)modelBox.SelectedItem!=Data.Astra||!effortBox.IsEnabled||effortBox.SelectedIndex!=0)return false;
        int low=Array.IndexOf(Brain.Efforts(Data.Astra),"low");
        if(low<1||effortBox.Items.Count!=6)return false;
        effortBox.SelectedIndex=low;var saved=Data.Load();
        if(saved.Model!=Data.Astra||saved.Effort!="low")return false;
        Open(4);if(effortBox.SelectedIndex!=low)return false;
        // Exercise a no-effort dropdown locally, then restore the test default.
        modelBox.SelectedItem="gpt-4.1-mini";
        if(effortBox.IsEnabled||Data.Load().Effort!="auto")return false;
        modelBox.SelectedItem=Data.Astra;
        return effortBox.IsEnabled&&effortBox.SelectedIndex==0&&Data.Load().Model==Data.Astra;
    }
}
public static partial class Tests {
    static void CheckAssistant(Host h,string path){
        var d=h.D;var now=DateTime.Now;
        Expect(!Data.Json().Deserialize<Data>("{\"Look\":1}").Sampling&&!h.Active&&h.Log.Items.Count==0,"legacy data defaults to no capture");
        Expect(h.Panel.CheckChoices(),"model picker saves, chat mirrors, effort resets");
        Expect(!Brain.Suitable("gpt-4o-mini-tts")&&!Brain.Suitable("gpt-image-2")&&Brain.Suitable(Data.Astra),"filter specialized models");
        Expect(!Brain.Efforts(Data.Astra).Contains("none")&&Brain.Efforts(Data.Astra).Contains("max"),"allowed reasoning levels");
        h.Change(0);d.QuickChat=false;h.Talk();
        Expect(h.Quick==null&&h.Bubble!=null,"click reverts to greeting when quick chat off");
        h.HideBubble();h.Play(Act.Idle);d.QuickChat=true;h.Talk();var w=h.Quick;
        RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"quick.png"),(int)w.Width);
        var n=d.Plans.Count;
        var intent=Intent.Local("提醒我明天下午3点开组会",now);
        w.Commit(intent,"");
        Expect(Data.Load().Plans.Count==n+1&&d.Plans.Last().Title=="开组会"&&new DateTime(d.Plans.Last().When)==now.Date.AddDays(1).AddHours(15),"quick -> durable reminder");
        RenderQuick((FrameworkElement)w.Content,Path.Combine(path,"receipt.png"),(int)w.Width);
        Plan p;Entry e;intent.Apply(d,now,out p,out e);
        Expect(p==null&&d.Plans.Count==n+1,"duplicate reminder rejected");
        w.Undo();Expect(Data.Load().Plans.Count==n,"undo persists");
        var stamp=new DateTime(2026,12,25,11,0,0);
        Expect(Intent.Local("提醒我1月3日交报告",stamp).when=="2027-01-03 09:00","year rollover and visible 9 AM default");
        Expect(Intent.Local("提醒我2月31日交报告",stamp)==null&&Intent.Local("不要提醒我明天开会",stamp)==null,"invalid and negated offline requests");
        intent.when="1999-01-01 09:00";intent.Apply(d,now,out p,out e);
        Expect(p==null&&d.Plans.Count==n,"past reminder rejected");
        var notes=d.Notes.Count;
        var entry=Intent.Local("实验笔记：温度为23度",now);
        d.AutoFile=false;entry.Apply(d,now,out p,out e);Expect(e==null&&d.Notes.Count==notes,"auto filing disabled");
        d.AutoFile=true;w.Commit(entry,"");Expect(Data.Load().Notes.Last().Group=="实验","quick -> experiment note");
        w.Undo();Expect(Data.Load().Notes.Count==notes,"undo note");
        w.Commit(Intent.Local("开始专注25分钟",now),"");Expect(Data.Load().Timer!=null,"quick -> focus timer");
        w.Undo();Expect(d.Timer==null,"undo focus");
        w.Commit(Intent.Local("1分钟后提醒我复查",now),"");var task=d.Plans.Last();
        task.When=DateTime.Now.AddSeconds(-1).Ticks;h.Tick();Expect(h.Ringing==task,"quick reminder delivered by alarm");h.Finish(task);
        var scene=new Scene();
        using(var image=LiveChecks.Fixture())Expect(scene.Encode(image).Length>1000,"encode in-memory fixture");
        scene.Result=new Finding{category="编程开发",important=new[]{1,2,5,6,9,10}};
        var dest=scene.Target(.23,.62,.12,.25,.32,.67,.18,false);
        Expect(dest>=.50&&dest<=.88,"move away from code and cursor");
        Expect(scene.Target(.75,.62,.12,.25,.32,.67,.18,false)==.75,"hold a good position");
        h.Accept(scene,now,h.Work(),0,0);
        Expect(h.LastScene==null&&h.Log.Items.Count==0,"master switch blocks late capture results");
        d.Sampling=true;d.Pace=false;d.LogActivity=false;d.Avoid=false;
        Expect(!h.Active,"all uses off blocks capture");
        d.Avoid=true;h.ResetSense();h.Accept(scene,now,h.Work(),-500,-500);
        Expect(h.Protect&&h.Tempo==0&&h.Log.Items.Count==0,"avoid only, no history or pace");
        d.Pace=true;d.Avoid=false;h.Accept(scene,now,h.Work(),0,0);
        Expect(!h.Protect&&h.Tempo<0&&h.Log.Items.Count==0,"quiet mode without tracking");
        scene=new Scene{Result=new Finding{category="影音娱乐",important=new int[0]}};
        d.LogActivity=true;h.Accept(scene,now,h.Work(),0,0);
        Expect(h.Tempo>0&&new ActivityLog().Items.Count==1,"active mode and persisted activity");
        h.Log.Add(now.AddDays(-100),5,"日常办公");h.Log.Add(now.AddDays(-2),5,"论文阅读");h.Log.Add(now,5,"编程开发");
        Expect(h.Log.Range(7).Count==3&&h.Log.Range(1).Count==2&&h.Log.Items.Count==3,"history periods and pruning");
        var json=File.ReadAllText(Path.Combine(Data.Root,"data","activity.json"));
        Expect(!json.Contains("jpeg")&&!json.Contains("important")&&!json.Contains("Model")&&h.Log.Totals(7).Contains("编程开发"),"only category minutes timestamps stored");
        d.Save();var prefs=Data.Load();
        Expect(prefs.Sampling&&prefs.LogActivity&&!prefs.Avoid&&prefs.Pace,"independent switches persist");
        h.Open(6);Render((FrameworkElement)h.Panel.Content,Path.Combine(path,"activity.png"),864,690);
        h.Log.Clear();Expect(new ActivityLog().Items.Count==0,"delete local activity");
        h.Place(true);double target=h.Pet.Left-1.65*h.Pet.Height*Gait.Distance/Raster.Height;
        h.Player.GoTo(target);
        for(int j=0;j<680;j++)h.Player.Tick(.016);
        Expect(!h.Player.Moving&&Math.Abs(d.X-target)<2,"targeted walk reaches position");
        h.Player.GoTo(target+90);h.PauseScreen();
        Expect(!h.Player.Moving&&!h.Protect&&h.Tempo==0&&!Data.Load().Sampling,"pause cancels adaptive walk and saves");
    }
}
}
