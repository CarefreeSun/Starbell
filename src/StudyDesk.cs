using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Starbell {
public partial class Board {
    readonly TextBox topicBox=Input(),urlBox=Input(),archiveQuery=Input("",35,196);
    readonly ComboBox periodBox=Choices(104),limitBox=Choices(92),archiveKind=Choices(101);
    static readonly int[] months={1,3,6,12,24,36,60}, limits={3,5,8,10};
    bool webpage,deskWired,studyFault;
    string studyStatus="";
    TextBlock studyLine;
    StackPanel archiveRows;
    int unreadable,archivePage;
    List<Study> archives=new List<Study>();
    Study currentStudy;
    CancellationTokenSource lookup;

    internal void ShowArchive(Study result){
        currentStudy=result;
        if(result==null){archiveQuery.Clear();archiveKind.SelectedIndex=0;archivePage=0;}
        Open(7);
    }
    internal void ArchiveChanged(string deleted=null){
        if(currentStudy!=null&&currentStudy.Id==deleted)currentStudy=null;
        if(Current==7&&currentStudy==null)Open(7);
    }
    void StudyDesk(){
        if(!deskWired){
            deskWired=true;
            periodBox.ItemsSource=months.Select(n=>"近 "+n+" 个月").ToArray();periodBox.SelectedIndex=3;
            limitBox.ItemsSource=limits.Select(n=>"最多 "+n+" 篇").ToArray();limitBox.SelectedIndex=1;
            archiveKind.ItemsSource=new[]{"全部类型","主题论文","网页分析"};archiveKind.SelectedIndex=0;
            archiveKind.SelectionChanged+=(s,e)=>{archivePage=0;ListStudies();};
            archiveQuery.TextChanged+=(s,e)=>{archivePage=0;ListStudies();};
            archiveQuery.MaxLength=140;
            topicBox.MaxLength=280;urlBox.MaxLength=4096;
            foreach(var field in new[]{topicBox,urlBox})field.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter){e.Handled=true;StartStudy();}
            };
        }
        subtitle.Text="科研检索  /  "+D.Model;
        if(currentStudy!=null){ShowStudy(currentStudy);return;}
        bool busy=lookup!=null;
        Detach(topicBox,urlBox,periodBox,limitBox,archiveQuery,archiveKind);
        var papers=Btn("主题论文",()=>ChooseMode(false),webpage?5:1);
        var pages=Btn("网址分析",()=>ChooseMode(true),webpage?1:5);
        papers.IsEnabled=pages.IsEnabled=!busy;
        var input=webpage?urlBox:topicBox;input.IsEnabled=!busy;
        var run=busy?Btn("取消检索",CancelStudy,3):Btn(webpage?"分析并归档":"检索并归档",StartStudy,1);
        var caption=webpage?"公开网址  ·  支持文章、纯文本和 arXiv 摘要页":"研究主题  ·  中英文均可，例如「图神经网络的可解释性」";
        var header=Pair(Row(papers,pages),Btn("模型设置",()=>Open(5),5));
        var card=Stack(header,Gap(T(caption,13,Muted),15),Gap(Pair(Gap(input,0,10),run),7));
        if(webpage){
            var check=Switch("补充联网检索",D.ResearchContext,b=>{D.ResearchContext=b;H.Save();});
            check.IsEnabled=!busy;
            card.Children.Add(Gap(Row(check,Gap(T("用公开标题、域名和主题词查找相关资料",13,Muted),0,0,0,13)),13));
        }else{
            periodBox.IsEnabled=limitBox.IsEnabled=!busy;
            card.Children.Add(Gap(Row(periodBox,Gap(limitBox,0,0,0,10),Gap(T("Crossref   /   Europe PMC   /   arXiv",12,Muted),0,0,0,14)),12));
        }
        string hint=webpage?"正文节选会交给 AI 分析。请勿输入私密链接。联网检索另计费用。":
            "按时间筛选、去重。开启回忆后，AI 比较候选论文时可参考相关记忆。";
        card.Children.Add(Gap(T(hint,12,Muted),12));
        studyLine=T("",13,Green);
        card.Children.Add(studyLine);SetStudyStatus(studyStatus,studyFault);
        Add(Card(card),0);
        archiveQuery.ToolTip="搜索标题、作者、DOI、网址或分析内容";
        Add(Pair(T("本地归档",17,Ink,true),Row(archiveKind,Gap(T("搜索",13,Muted),0,9,0,15),archiveQuery)),21);
        archiveRows=Stack();Add(archiveRows,0);
        archives=ResearchShelf.Load(out unreadable);
        ListStudies();
    }
    void ChooseMode(bool web){
        if(lookup!=null)return;
        webpage=web;studyStatus="";Open(7);
        (web?urlBox:topicBox).Focus();
    }
    void SetStudyStatus(string value,bool error=false){
        studyStatus=value;studyFault=error;
        if(studyLine==null)return;
        studyLine.Text=value;
        studyLine.Foreground=B(error?"#A03D32":Green);
        studyLine.Margin=new Thickness(0,value==""?0:10,0,0);
        studyLine.Visibility=value==""?Visibility.Collapsed:Visibility.Visible;
    }
    internal void CancelStudy(){if(lookup!=null){lookup.Cancel();SetStudyStatus("正在取消…");}}
    async void StartStudy(){
        if(lookup!=null)return;
        string entry=(webpage?urlBox:topicBox).Text.Trim();
        if(entry==""){SetStudyStatus(webpage?"请先粘贴公开网址。":"请先输入研究主题。",true);return;}
        if(!webpage&&(entry.StartsWith("http:",StringComparison.OrdinalIgnoreCase)||entry.StartsWith("https:",StringComparison.OrdinalIgnoreCase))){
            urlBox.Text=entry;ChooseMode(true);SetStudyStatus("已切换到网址分析，请确认网址后开始。");return;
        }
        if(webpage&&!PublicPage.ValidUrl(entry)){SetStudyStatus("请使用公开的 HTTP 或 HTTPS 网址，不能包含登录凭据或访问令牌。",true);return;}
        bool web=webpage;
        int span=months[periodBox.SelectedIndex],amount=limits[limitBox.SelectedIndex];
        var op=lookup=new CancellationTokenSource();var token=op.Token;
        IProgress<StudyStep> progress=new Progress<StudyStep>(msg=>{if(lookup==op&&!token.IsCancellationRequested)SetStudyStatus(msg.Detail);});
        SetStudyStatus("准备检索…");Open(7);
        bool filed=false;
        H.Reactions.Start(op,true);
        try{
            Study result=await Scholar.Run(D,web,entry,span,amount,progress.Report,token,web?"":H.Mem.Context(entry,true));
            token.ThrowIfCancellationRequested();
            if(H.quitting)return;
            try{ResearchShelf.Save(result);}
            catch{SetStudyStatus("分析完成，无法写入本地归档。请检查目录权限和磁盘空间。",true);return;}
            H.Mem.Research(result);
            filed=true;
            SetStudyStatus(web?"网页分析已归档。":"已归档 "+result.Items.Count+" 篇论文。");
            archivePage=0;archiveQuery.Clear();archiveKind.SelectedIndex=0;
            if(Current==7&&currentStudy==null)currentStudy=result;
        }catch(OperationCanceledException){SetStudyStatus(token.IsCancellationRequested?"已取消，没有新增归档。":"请求超时，请重试。");}
        catch(Exception ex){SetStudyStatus(Scholar.Explain(ex),true);}
        finally{
            H.Reactions.End(op,token.IsCancellationRequested||H.quitting?Cue.Cancel:filed?Cue.Filed:Cue.Error);
            op.Dispose();lookup=null;
            if(Current==7&&!H.quitting)Open(7);
        }
    }
    void ListStudies(){
        if(archiveRows==null)return;
        archiveRows.Children.Clear();
        if(unreadable>0)archiveRows.Children.Add(Gap(T("有 "+unreadable+" 份归档暂时无法读取，已保留原文件。",12,"#A03D32")));
        var found=archives.Where(s=>(archiveKind.SelectedIndex==0||(s.Kind=="web"?2:1)==archiveKind.SelectedIndex)
            &&ResearchShelf.Matches(s,archiveQuery.Text)).ToList();
        if(found.Count==0){
            string title=archives.Count==0?"还没有科研归档":"没有匹配的归档";
            string note=archives.Count==0?"检索完成后会自动保存在这里，可按标题、作者、DOI 或网址查找。":"请换一个关键词或选择全部类型。";
            archiveRows.Children.Add(Gap(Card(Stack(T(title,14,Green,true),Gap(T(note,13,Muted),5)),"#E5F4EF",17),12));
            return;
        }
        const int pageSize=12;
        int maxPage=(found.Count-1)/pageSize;archivePage=Math.Min(maxPage,Math.Max(0,archivePage));
        foreach(var record in found.Skip(archivePage*pageSize).Take(pageSize)){
            bool web=record.Kind=="web";
            var label=Stack(T(Scholar.Clip(record.Title,110),15,Ink,true),
                Gap(T((web?"网页分析":"主题论文  ·  "+record.Items.Count+" 篇")+"     "+new DateTime(record.Created).ToString("yyyy-MM-dd  HH:mm"),12,Green),5));
            var open=Btn("查看",()=>{currentStudy=record;Open(7);},2);
            var remove=Btn("删除",()=>EraseStudy(record,-1),3);
            archiveRows.Children.Add(Gap(Card(Pair(Gap(label,0,14),Row(open,remove)),"White",14),10));
        }
        if(maxPage>0){
            var prev=Btn("上一页",()=>{archivePage--;ListStudies();scroll.ScrollToHome();});
            var next=Btn("下一页",()=>{archivePage++;ListStudies();scroll.ScrollToHome();});
            prev.IsEnabled=archivePage>0;next.IsEnabled=archivePage<maxPage;
            archiveRows.Children.Add(Gap(Pair(T("第 "+(archivePage+1)+" / "+(maxPage+1)+" 页"),Row(prev,next))));
        }
    }
    void EraseStudy(Study study,int index){
        bool whole=index<0||study.Items.Count==1;
        string question=whole?"删除这份本地归档及其中的全部内容？":"删除这篇论文？为避免保留已删除的内容，本组综合分析也会清除，其他论文的分析仍会保留。";
        if(MessageBox.Show(this,question+"\n\n"+Scholar.Clip(index<0?study.Title:study.Items[index].Title,100),
                            "确认删除",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{
            if(whole)ResearchShelf.Delete(study);else ResearchShelf.DeleteItem(study,index);
            if(whole){currentStudy=null;H.Mem.Remove("study:"+study.Id);}else H.Mem.Research(study);
            if(lookup==null)SetStudyStatus("已删除。");
            Open(7);
        }catch{MessageBox.Show(this,"删除未完成，请检查本地文件是否可以写入。","科研检索");}
    }
    void VisitSource(string url){
        if(!PublicPage.ValidUrl(url)){MessageBox.Show(this,"该条目没有可打开的公开网址。","科研检索");return;}
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(new Uri(url).AbsoluteUri){UseShellExecute=true});}
        catch{MessageBox.Show(this,"无法打开默认浏览器。请使用导出文件中的来源链接。","科研检索");}
    }
    void ExportStudy(Study study){
        var file=new SaveFileDialog{InitialDirectory=Storage.Exports(),RestoreDirectory=true,Filter="Markdown|*.md",FileName="科研归档-"+new DateTime(study.Created).ToString("yyyyMMdd-HHmm")+".md"};
        if(file.ShowDialog(this)!=true)return;
        try{File.WriteAllText(file.FileName,ResearchShelf.Markdown(study),new UTF8Encoding(true));}
        catch{MessageBox.Show(this,"无法写入文件，请换一个位置。","科研检索");}
    }
    TextBlock Supplement(Study study){
        var text=T("",14);text.LineHeight=25;
        foreach(var piece in System.Text.RegularExpressions.Regex.Split(study.Overview,@"(〔(?:\d+|原文)〕)")){
            int index=0;
            if(piece=="〔原文〕"||(piece.StartsWith("〔")&&int.TryParse(piece.Trim('〔','〕'),out index)&&index>0&&index<study.Items.Count)){
                var item=study.Items[index];
                var link=new Hyperlink(new Run(piece)){ToolTip=item.Url,Foreground=B(Green)};
                link.Click+=(s,e)=>VisitSource(item.Url);text.Inlines.Add(link);
            }else text.Inlines.Add(new Run(piece));
        }
        return text;
    }
    void ShowStudy(Study study){
        bool web=study.Kind=="web";
        heading.Text=web?"网页分析":"主题论文";
        subtitle.Text="本地归档   /   "+new DateTime(study.Created).ToString("yyyy-MM-dd  HH:mm");
        Add(Pair(Btn("‹   返回检索与归档",()=>{currentStudy=null;Open(7);},2),
            Row(Btn("复制全文",()=>{try{Clipboard.SetText(ResearchShelf.Markdown(study));subtitle.Text="已复制 Markdown";}catch{subtitle.Text="剪贴板暂不可用";}},5),
                Btn("导出 Markdown",()=>ExportStudy(study),5),Btn(web?"删除归档":"删除整组",()=>EraseStudy(study,-1),3))),0);
        var intro=Stack(T(study.Title,18,Ink,true),Gap(T(study.Scope,13,Muted),8));
        if(!web&&!string.IsNullOrEmpty(study.Overview)){
            intro.Children.Add(Gap(T("AI 综合分析",14,Green,true),14));
            var paragraph=T(study.Overview,14);paragraph.LineHeight=24;intro.Children.Add(Gap(paragraph,6));
        }
        intro.Children.Add(Gap(T((web?"网页内容":"已归档 "+study.Items.Count+" 篇  ·  依据题录及可用摘要")+"  /  "+study.Model+"  ·  引用前请核对原文",12,Muted),13));
        Add(Card(intro,"#E4F4EE"),12);
        for(int i=0;i<(web?1:study.Items.Count);i++){
            int ix=i;var item=study.Items[ix];
            var box=Stack();
            if(!web)box.Children.Add(T((i+1)+".  "+item.Title,15,Ink,true));
            box.Children.Add(Gap(T(web?item.Meta:item.PaperBasis+"  ·  "+item.Meta,12,Muted),web?0:7));
            if(!web&&!string.IsNullOrWhiteSpace(item.Evidence))box.Children.Add(Gap(T("AI 分析",13,Green,true),10));
            var body=T(item.Summary,14);body.LineHeight=24;box.Children.Add(Gap(body,10));
            if(!string.IsNullOrWhiteSpace(item.Evidence))box.Children.Add(Gap(new Expander{
                Header=web?"查看正文节选":"查看摘要节选",FontSize=13,Foreground=B(Green),
                Content=Gap(T(item.Evidence,13,Muted),7)},12));
            var origin=Btn(web?"打开网页  ↗":"打开来源  ↗",()=>VisitSource(item.Url),2);
            origin.ToolTip=item.Url;
            var actions=Row(origin);
            if(!web)actions.Children.Add(Btn("删除这篇",()=>EraseStudy(study,ix),3));
            box.Children.Add(Gap(actions,13));
            Add(Card(box),12);
        }
        if(web&&study.Items.Count>1&&!string.IsNullOrWhiteSpace(study.Overview)){
            var sources=Stack(T("补充检索与引用",15,Green,true),Gap(Supplement(study),9));
            for(int i=1;i<study.Items.Count;i++){
                var item=study.Items[i];
                var line=T("",13);
                var link=new Hyperlink(new Run("〔"+i+"〕 "+item.Title+"  ·  "+item.Meta)){Foreground=B(Green),ToolTip=item.Url};
                link.Click+=(s,e)=>VisitSource(item.Url);line.Inlines.Add(link);sources.Children.Add(Gap(line,9));
            }
            Add(Card(sources),12);
        }
    }
}
}
