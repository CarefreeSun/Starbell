using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Starbell {
public partial class Board {
    TextBox subject=Input(), manuscript=Input("",179), query=Input("",36,205);
    TextBlock noteState=T("",13,Green);
    ComboBox kind=new ComboBox{ItemsSource=new[]{"灵感","论文","实验","生活"},SelectedIndex=0,Height=36,Width=90,FontSize=14,Padding=new Thickness(8,4,4,4),VerticalContentAlignment=VerticalAlignment.Center};
    Entry editingNote;
    StackPanel results=Stack();
    bool wired;
    bool Dirty(){
        return subject.Text!=(editingNote==null?"":editingNote.Title)||manuscript.Text!=(editingNote==null?"":editingNote.Body)||(editingNote!=null && (string)kind.SelectedItem!=editingNote.Group);
    }
    bool Discard(){return !Dirty()||MessageBox.Show("放弃当前未保存的修改？","研究笔记",MessageBoxButton.OKCancel)==MessageBoxResult.OK;}
    void Notebook(){
        if(!wired){
            wired=true;
            query.TextChanged+=(s,e)=>ListNotes();
            manuscript.TextChanged+=(s,e)=>noteState.Text="编辑中";
            subject.TextChanged+=(s,e)=>noteState.Text="编辑中";
            subject.MaxLength=180;query.MaxLength=100;
            manuscript.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){SaveNote();e.Handled=true;}};
        }
        Detach(subject,manuscript,query,kind,results,noteState);
        Add(Pair(Row(Btn("＋  新笔记",()=>NewNote("灵感"),1),Btn("论文模板",()=>NewNote("论文"),5),Btn("实验模板",()=>NewNote("实验"),5),Btn("科研检索",()=>Open(7),2)),Btn("导出 Markdown",ExportNotes,2)),0);
        subject.ToolTip="笔记标题";manuscript.ToolTip="记录正文，可按 Ctrl + S 保存";
        Add(Card(Stack(T("标题与分类",13,Muted),Gap(Pair(subject,Gap(kind,0,0,0,8)),6),Gap(manuscript,10),Gap(Pair(Row(Btn("保存笔记",SaveNote,1),Btn("交给 AI 整理",()=>Draft("整理下面的笔记，列出要点、待验证问题和下一步行动，不要编造实验结果。\n\n"+subject.Text+"\n"+manuscript.Text),2)),noteState),10))));
        Add(Pair(T("本地笔记",16,Ink,true),Row(Gap(T("搜索",13,Muted),0,10),query)),18);Add(results,0);ListNotes();
    }
    void ListNotes(){
        results.Children.Clear();var term=query.Text.Trim();
        foreach(var n in D.Notes.Where(n=>(n.Title+" "+n.Body+" "+n.Group).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(n=>n.Edited)){
            var label=Stack(T(n.Title,14,Ink,true),Gap(T(n.Group+"   /   "+new DateTime(n.Edited).ToString("yyyy-MM-dd HH:mm"),12,Muted),4));
            var opts=Row(Btn("打开",()=>{if(Discard()){LoadNote(n);scroll.ScrollToHome();}},2),Btn("删除",()=>{
                if(MessageBox.Show("删除此笔记？","星铃",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
                D.Notes.Remove(n);if(editingNote==n)LoadNote(null);H.Save();ListNotes();
            },3));
            results.Children.Add(Gap(Card(Pair(label,opts),"White",13),9));
        }
        if(results.Children.Count==0)results.Children.Add(Gap(T(term==""?"保存后可以在这里按标题、分类和正文查找。":"没有匹配的笔记。",13,Muted),12));
    }
    void LoadNote(Entry n){
        editingNote=n;subject.Text=n==null?"":n.Title;manuscript.Text=n==null?"":n.Body;kind.SelectedItem=n==null?"灵感":n.Group;
        noteState.Text=n==null?"":"已打开";
    }
    void NewNote(string group){
        if(!Discard())return;LoadNote(null);kind.SelectedItem=group;
        if(group=="论文")manuscript.Text="文献与 DOI\n\n研究问题\n\n方法与数据\n\n核心结论和证据\n\n局限与复现要点\n\n";
        if(group=="实验")manuscript.Text="日期  "+DateTime.Today.ToString("yyyy-MM-dd")+"\n目标与假设\n\n环境 / 版本 / 随机种子\n\n对照与变量\n\n结果与异常\n\n下一步\n";
        subject.Focus();
    }
    public bool ConfirmExit(){return !Dirty()||MessageBox.Show("尚有笔记未保存，仍要退出吗？","星铃",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
    void SaveNote(){
        if(string.IsNullOrWhiteSpace(subject.Text)&&string.IsNullOrWhiteSpace(manuscript.Text)){noteState.Text="请先写点内容";return;}
        if(string.IsNullOrWhiteSpace(subject.Text))subject.Text=new string(manuscript.Text.Trim().Split('\n')[0].Take(25).ToArray()).Trim();
        var n=editingNote??new Entry();
        n.Title=subject.Text;n.Body=manuscript.Text;n.Edited=DateTime.Now.Ticks;n.Group=(string)kind.SelectedItem;
        if(editingNote==null)D.Notes.Add(n);editingNote=n;
        H.Save();ListNotes();noteState.Text=H.saveError?"未能写入文件":"已保存   "+DateTime.Now.ToString("HH:mm");
    }
    void ExportNotes(){
        var f=new SaveFileDialog{InitialDirectory=Storage.Exports(),RestoreDirectory=true,Filter="Markdown|*.md",FileName="研究笔记-"+DateTime.Now.ToString("yyyyMMdd")+".md"};
        if(f.ShowDialog()!=true)return;
        var text=new StringBuilder();
        foreach(var n in D.Notes.OrderByDescending(x=>x.Edited))text.AppendLine("# "+n.Title).AppendLine().AppendLine(n.Group+" · "+new DateTime(n.Edited).ToString("yyyy-MM-dd HH:mm")).AppendLine().AppendLine(n.Body).AppendLine().AppendLine("---").AppendLine();
        try{File.WriteAllText(f.FileName,text.ToString(),new UTF8Encoding(true));}catch{MessageBox.Show("无法写入文件。");}
    }
    List<Dictionary<string,string>> history=new List<Dictionary<string,string>>();
    TextBox prompt=Input("",98);
    StackPanel thread=Stack();
    ScrollViewer log=new ScrollViewer{Height=260,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    Button send,clear;
    TextBlock info=T("",12,Muted);
    CancellationTokenSource pending;
    void Draft(string text){
        if(prompt.Text.Trim().Length>0)text=prompt.Text+"\n\n"+text;
        prompt.Text=text;Open(4);prompt.CaretIndex=prompt.Text.Length;prompt.Focus();
    }
    void Chat(){
        if(send==null){
            log.Content=thread;
            send=Btn("发送",Send,1);clear=Btn("清空对话",()=>{ResetMemoryHistory();thread.Children.Clear();info.Text="";Open(4);});
            prompt.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control){Send();e.Handled=true;}};
        }
        Detach(log,prompt,send,clear,info);
        Add(Pair(Pickers(),clear),0);
        if(thread.Children.Count==0)thread.Children.Add(Card(T("可以贴入一段摘要、实验记录或英文草稿。点击下方工具将提示词放入输入框，确认后再发送。",14,Muted),"#EAF5F2",15));
        Add(Card(log,"White",11),10);
        Add(Row(Btn("论文精读",()=>Draft("请逐项分析以下材料的假设、方法、基线、消融、局限和可复现实验。标明证据缺口。\n\n"),2),Btn("英文润色",()=>Draft("按英文学术写作习惯润色以下文本，保留数据和引用，并用中文简述改动。\n\n"),2),Btn("实验设计",()=>Draft("根据以下研究目标，给出可检验假设、对照组、评价指标及潜在混杂因素。\n\n"),2),Btn("拆分待办",()=>Draft("把这些事项拆分为按优先级排序的待办，标注建议用时和需要我确认的日期。\n\n"),2)),10);
        Add(prompt,10);Add(Pair(info,Row(Btn("取消",()=>{if(pending!=null)pending.Cancel();}),send)),10);
        Add(T("Ctrl + Enter 发送。开启跨功能回忆后，会附带匹配的本地记忆。输入「查看长期记忆」可管理。",12,Muted),7);
        log.ScrollToBottom();
    }
    void Message(string who,string content,bool own){
        var words=Input(content);words.IsReadOnly=true;words.Height=double.NaN;words.TextWrapping=TextWrapping.Wrap;words.BorderThickness=new Thickness(0);words.Padding=new Thickness(0,5,0,0);words.Background=System.Windows.Media.Brushes.Transparent;
        var header=Stack(T(who,12,Green,true),words);
        if(!own)header.Children.Add(Gap(Row(Btn("复制",()=>{try{Clipboard.SetText(content);}catch{info.Text="剪贴板暂不可用";}}),Btn("存为笔记",()=>{
            D.Notes.Add(new Entry{Title="AI 摘录  "+DateTime.Now.ToString("MM/dd HH:mm"),Body=content});H.Save();
            info.Text=H.saveError?"摘录仅在内存中，请先复制备份。":"已保存到研究笔记";
        },2)),10));
        thread.Children.Add(Gap(Card(header,own?"#E3F5F0":"#F3F6F8",13),7,5));
        log.ScrollToBottom();
    }
    async void Send(){
        string q=prompt.Text.Trim();if(pending!=null||q=="")return;
        if(H.MemoryLookup(q)){prompt.Clear();return;}
        string memo;bool saved;
        if(H.MemoryCommand(q,out memo,out saved)){
            if(!saved){info.Text=memo;return;}
            prompt.Clear();info.Text="";Message("我",q,true);Message("星铃",memo,false);return;
        }
        var op=pending=new CancellationTokenSource();send.IsEnabled=clear.IsEnabled=false;info.Text="正在等待回复…";
        prompt.Clear();Message("我",q,true);
        var user=new Dictionary<string,string>{{"role","user"},{"content",q}};
        var request=history.Skip(Math.Max(0,history.Count-8)).ToList();request.Add(user);
        bool ok=false;int version=historyVersion;
        H.Reactions.Start(op);
        try{
            string response=await Brain.Ask(D,request,op.Token,H.Mem.Context(q));
            op.Token.ThrowIfCancellationRequested();
            if(version==historyVersion){
                if(!Host.RecallQuestion(q))H.Mem.Conversation("对话",q);
                history.Add(user);history.Add(new Dictionary<string,string>{{"role","assistant"},{"content",response}});
            }
            Message("星铃",response,false);info.Text="";ok=true;
        }catch(OperationCanceledException){info.Text=op.IsCancellationRequested?"已取消发送":"请求超时，请重试。";}
        catch(ApplicationException ex){info.Text=ex.Message;}
        catch{info.Text="无法取得回复，请检查网络或模型设置。";}
        finally{
            H.Reactions.End(op,op.IsCancellationRequested?Cue.Cancel:ok?Cue.Ready:Cue.Error);
            if(!ok){prompt.Text=q+(prompt.Text.Length>0?"\n"+prompt.Text:"");thread.Children.RemoveAt(thread.Children.Count-1);}
            op.Dispose();pending=null;send.IsEnabled=clear.IsEnabled=true;
        }
    }
}
}
