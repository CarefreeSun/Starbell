using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Starbell {
public partial class Board {
    static CheckBox Switch(string label,bool value,Action<bool> change){
        var c=new CheckBox{Content=label,IsChecked=value,FontSize=14,Foreground=B(Ink),VerticalAlignment=VerticalAlignment.Center};
        c.Click+=(s,e)=>change(c.IsChecked==true);return c;
    }
    static ComboBox Choices(double width){
        return new ComboBox{Width=width,Height=35,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,3,4,3),FontSize=13,MaxDropDownHeight=320};
    }
    string[] available {get{return D.ModelCache;}set{D.ModelCache=value;}}
    static string Explain(string value){
        var values=new[]{"auto","none","minimal","low","medium","high","xhigh","max"};
        var labels=new[]{"模型默认","关闭推理","极低","低","中","高","超高","最高"};
        return labels[Array.IndexOf(values,value)]+(value=="auto"?"":"  ·  "+value);
    }
    ComboBox modelBox,effortBox;
    StackPanel Pickers(){
        var models=modelBox=Choices(200);var efforts=effortBox=Choices(133);
        models.ItemsSource=(available??Brain.Defaults).Concat(new[]{D.Model}).Distinct().ToArray();models.SelectedItem=D.Model;
        models.ToolTip=available==null?"内置候选 · 可在设置中刷新项目列表":"项目通用模型与当前选择";
        string[] levels=null;bool filling=false;
        Action fill=()=>{
            filling=true;levels=Brain.Efforts(D.Model);
            efforts.ItemsSource=levels.Select(Explain).ToArray();efforts.SelectedIndex=Math.Max(0,Array.IndexOf(levels,D.Effort));
            efforts.IsEnabled=levels.Length>1;
            efforts.ToolTip=efforts.IsEnabled?"强度越高可能耗时更久、费用更高":"此模型使用默认设置";
            filling=false;
        };fill();
        models.SelectionChanged+=(s,e)=>{
            if(models.SelectedItem==null||models!=modelBox)return;
            D.Model=(string)models.SelectedItem;
            if(!Brain.Efforts(D.Model).Contains(D.Effort))D.Effort="auto";
            fill();ConnectionChanged();
        };
        efforts.SelectionChanged+=(s,e)=>{
            if(filling||efforts.SelectedIndex<0||efforts!=effortBox)return;
            D.Effort=levels[efforts.SelectedIndex];ConnectionChanged();
        };
        return Row(Gap(T("模型",13,Muted),0,8),models,Gap(T("推理",13,Muted),0,8,0,16),efforts);
    }
    TextBlock connectionState;
    void ConnectionChanged(){
        H.Save();if(H.Quick!=null)H.Quick.Mode();
        if(H.Active)H.ResetSense();
        if(connectionState!=null)connectionState.Text=H.saveError?"保存失败":"选择已保存，点击「验证连接」可实测。";
    }
    void Connection(){
        var file=Input(D.KeyFile);file.MaxLength=512;
        var state=connectionState=T(available!=null?"已加载上次查询的项目列表，可刷新。":"内置候选 · 刷新可查看项目模型，验证会发送一道算术题。",13,Green);
        var select=Btn("浏览…",()=>{var f=new OpenFileDialog{Filter="密钥文件|*.txt;*.key|所有文件|*.*"};if(f.ShowDialog()==true)file.Text=f.FileName;});
        Func<bool> save=()=>{
            var v=file.Text.Trim();
            try{
                if(v.Length==0||v.StartsWith("sk-")||!File.Exists(Path.IsPathRooted(v)?v:Path.Combine(Data.Root,v))){state.Text="请选择存在的 TXT 密钥文件，不要填入密钥。";return false;}
                if(v!=D.KeyFile){D.KeyFile=v;available=null;ConnectionChanged();}
                state.Text="已保存路径，密钥仅在请求时读取。";return true;
            }catch{state.Text="请检查文件路径。";return false;}
        };
        var picker=Stack(Pickers());
        var actions=Row();
        Action<bool> perform=async verify=>{
            if(!save())return;
            string keyFile=D.KeyFile;actions.IsEnabled=picker.IsEnabled=false;
            state.Text=verify?"正在验证模型和推理设置…":"正在获取可用模型…";
            try{
                if(verify)state.Text=await Brain.Probe(D,CancellationToken.None);
                else{
                    var list=await Brain.Models(D,CancellationToken.None);
                    if(keyFile!=D.KeyFile)return;
                    available=list;H.Save();
                    if(Current==5&&state==connectionState){picker.Children.Clear();picker.Children.Add(Pickers());}
                    state.Text="项目返回 "+list.Length+" 个通用模型。"+(list.Contains(D.Model)?"选择后自动保存。":"当前模型不在列表中，请重新选择。");
                }
            }catch(Exception e){state.Text=Brain.Error(e);}
            finally{actions.IsEnabled=picker.IsEnabled=true;}
        };
        actions.Children.Add(Btn("保存路径",()=>save()));actions.Children.Add(Btn("刷新模型",()=>perform(false),2));actions.Children.Add(Btn("验证连接",()=>perform(true),1));
        Add(Card(Stack(T("密钥文件路径",13,Muted),Gap(Pair(file,Gap(select,0,0,0,8)),6),Gap(picker,13),Gap(actions,12),Gap(state,9),
            Gap(T("发送至 api.openai.com，按所选模型计费。长期记忆可单独关闭。屏幕分析需另行开启。",12,Muted),7))),10);
    }
    TextBlock senseStatus;
    StackPanel charts;
    TextBlock review;
    int days=7;
    CancellationTokenSource summarizing;
    internal void UpdateSense(){
        if(Current==6&&senseStatus!=null)senseStatus.Text=H.Status+(H.Active&&!H.BusySampling&&H.NextSample>DateTime.Now?"     下次 "+H.NextSample.ToString("HH:mm:ss"):"");
    }
    void Activity(){
        var interval=Choices(106);
        var choices=new[]{1,2,5,10,15,30,60,D.Interval}.Distinct().OrderBy(v=>v).ToArray();
        interval.ItemsSource=choices.Select(x=>x+" 分钟").ToArray();interval.SelectedIndex=Array.IndexOf(choices,D.Interval);
        Action update=()=>{
            bool stopped=D.Sampling&&!H.Active;
            if(stopped)D.Sampling=false;
            H.ResetSense();H.Save();
            if(stopped)Open(6);
        };
        interval.SelectionChanged+=(s,e)=>{if(interval.SelectedIndex>=0){D.Interval=choices[interval.SelectedIndex];update();}};
        var toggle=Btn(D.Sampling?"关闭采样":"开启采样",()=>{
            if(D.Sampling){H.PauseScreen();return;}
            if(!D.LogActivity&&!D.Avoid&&!D.Pace){senseStatus.Text="请先选择至少一项用途。";return;}
            if(!File.Exists(D.PathToKey())){senseStatus.Text="请先到设置中选择密钥文件。";return;}
            if(MessageBox.Show("开启后，每 "+D.Interval+" 分钟将桌宠所在屏幕工作区的缩略图发送到 api.openai.com，使用 "+D.Model+" 分析，可能产生费用。画面可能含私人、科研或保密信息。请在查看敏感内容前关闭。重启后保留开关，可点击桌宠上方的采样标记立即关闭。\n\n确认开启？","定时屏幕分析",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            D.Sampling=true;update();Open(6);
        },D.Sampling?3:1);
        senseStatus=T("",13,Green,true);UpdateSense();
        var config=Stack(Pair(Row(T("定时屏幕分析",16,Ink,true),Gap(T("每",13,Muted),0,8,0,20),interval),toggle),
            Gap(senseStatus,8),Gap(T("启用后将当前显示器工作区缩略图发给 OpenAI，可能含敏感内容并产生费用。本地不保存图片。隐藏桌宠、空闲或操作面板时暂缓。",13,Muted),8));
        Add(Card(config,"#E5F5F1"),0);
        var log=Switch("保留分类统计",D.LogActivity,x=>{D.LogActivity=x;update();});
        var avoid=Switch("避让重要内容",D.Avoid,x=>{D.Avoid=x;update();});
        var pace=Switch("自适应动作频率",D.Pace,x=>{D.Pace=x;update();});
        Add(Card(Stack(Row(log,Gap(avoid,0,0,0,22),Gap(pace,0,0,0,22)),
            Gap(T("科研和会议时减少动作，休闲时更活跃。避让会沿当前高度寻找空位，受衣橱「自动散步」开关和专注计时限制。关闭全部用途即停止采集。",13,Muted),10))),12);
        var time=Choices(108);var spans=new[]{1,7,30,90};
        time.ItemsSource=new[]{"今天","近 7 天","近 30 天","近 90 天"};time.SelectedIndex=Array.IndexOf(spans,days);
        time.SelectionChanged+=(s,e)=>{if(time.SelectedIndex>=0){CancelSummary();days=spans[time.SelectedIndex];RefreshStats();review.Text="";}};
        charts=Stack();review=T("",14,Ink);
        var summarize=Btn("AI 总结",Summarize,2);summarize.ToolTip="仅发送每天各类别的估算分钟数";
        var clear=Btn("清空统计",()=>{
            if(MessageBox.Show("永久清空所有本地分类记录？","屏幕活动",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            CancelSummary();H.ResetSense();
            try{H.Log.Clear();H.Mem.ClearActivity();RefreshStats();review.Text="已清空本地统计。";}catch{review.Text="清空失败，请检查目录权限。";}
        },3);
        Add(Pair(T("活动分布",17,Ink,true),Row(Gap(time,0,9),summarize,clear)),18);
        Add(Card(Stack(charts,Gap(review,7),Gap(T("保留分类统计时，长期记忆仅同步每日分类时长，最多 90 天。分钟数为抽样估算。AI 总结只发送每日分类合计。",12,Muted),7))),10);
        RefreshStats();
    }
    internal void RefreshStats(){
        if(Current!=6||charts==null)return;
        charts.Children.Clear();var list=H.Log.Range(days);
        if(H.Log.Unreadable){charts.Children.Add(T("activity.json 无法读取，已暂停写入。",14,Muted));return;}
        if(list.Count==0){charts.Children.Add(T("这段时间暂无记录。开启采样并保留分类统计后，这里会显示活动分布。",14,Muted));return;}
        var total=list.Sum(x=>x.Minutes);
        charts.Children.Add(T(list.Count+" 次采样   ·   约 "+total+" 分钟   ·   最近 "+new DateTime(list.Last().At).ToString("MM-dd HH:mm")+"  "+list.Last().Category,13,Green,true));
        if(days>1){
            var trend=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=days,Height=46};
            var byDay=list.GroupBy(x=>new DateTime(x.At).Date).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Minutes));
            double peak=byDay.Values.Max();
            for(int k=1-days;k<=0;k++){
                var day=DateTime.Today.AddDays(k);int value;
                byDay.TryGetValue(day,out value);
                var bar=new Border{Height=value>0?Math.Max(3,44*value/peak):2,Background=B(value>0?"#4BADA0":"#DDE7E8"),
                    CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(days>30?1:3,0,days>30?1:3,0)};
                trend.Children.Add(new Border{Child=bar,Background=B("Transparent"),ToolTip=day.ToString("M 月 d 日")+(value>0?"   约 "+value+" 分钟":"   无记录")});
            }
            charts.Children.Add(Gap(trend,12));
            charts.Children.Add(Gap(Pair(T(DateTime.Today.AddDays(1-days).ToString("MM/dd")+"     每日活动估算",12,Muted),T("今天",12,Muted)),4));
        }
        foreach(var g in list.GroupBy(x=>x.Category).OrderByDescending(x=>x.Sum(y=>y.Minutes))){
            int m=g.Sum(x=>x.Minutes);
            var bar=new ProgressBar{Minimum=0,Maximum=total,Value=m,Height=8,Width=282,Foreground=B("#319E8F"),Background=B("#E9F3F3"),BorderThickness=new Thickness(0)};
            charts.Children.Add(Gap(Pair(Row(T(g.Key,14),Gap(bar,0,4,0,18)),T(m+" 分钟    "+(100.0*m/total).ToString("F0")+"%",13,Muted)),11));
        }
    }
    void CancelSummary(){if(summarizing!=null)summarizing.Cancel();}
    async void Summarize(){
        if(summarizing!=null||H.Log.Range(days).Count==0){if(summarizing==null)review.Text="请先积累活动记录。";return;}
        var source=summarizing=new CancellationTokenSource();var target=review;
        target.Text="正在总结…";
        bool ok=false;
        H.Reactions.Start(source);
        try{
            var text=await H.Log.Review(D,days,source.Token);
            if(!source.IsCancellationRequested){target.Text=text;ok=true;}
        }
        catch(Exception e){if(!source.IsCancellationRequested)target.Text=Brain.Error(e);}
        finally{
            H.Reactions.End(source,source.IsCancellationRequested?Cue.Cancel:ok?Cue.Ready:Cue.Error);
            source.Dispose();summarizing=null;
        }
    }
}
}
