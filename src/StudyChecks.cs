using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Collections.Generic;

namespace Starbell {
public partial class Board {
    internal bool TestDesk(){
        Open(7);topicBox.Text="图神经网络";ChooseMode(true);urlBox.Text="https://example.org/papers";
        ChooseMode(false);
        bool kept=topicBox.Text=="图神经网络"&&urlBox.Text=="https://example.org/papers"&&periodBox.SelectedIndex==3&&limitBox.SelectedIndex==1;
        archiveQuery.Text="Example.org";int n=archiveRows.Children.Count;
        archiveQuery.Clear();
        return kept&&n==1&&archiveRows.Children.Count==2;
    }
    internal bool Viewing(Study s){return Current==7&&currentStudy!=null&&currentStudy.Id==s.Id;}
    internal void PageMode(){ChooseMode(true);}
}
public static partial class Tests {
    static void CheckStudy(Host h,string path){
        CheckShelf();
        var a=Intent.StudyShortcut("帮我找近半年关于图神经网络的 5 篇代表论文");
        Expect(a!=null&&a.action=="papers"&&a.title=="图神经网络"&&a.months==6&&a.count==5,"quick topic months count parsed");
        a=Intent.StudyShortcut("帮我检索近三个月强化学习的三篇代表论文并归档");
        Expect(a!=null&&a.action=="papers"&&a.title=="强化学习"&&a.months==3&&a.count==3,"quick Chinese quantities");
        string url="https://example.org/article?q=transformers";
        a=Intent.StudyShortcut("分析这个网址并归档 "+url+"。");
        Expect(a.action=="web"&&a.body==url&&Intent.StudyShortcut(url).body==url,"quick valid literal website with query");
        a=new Intent{action="web",body="https://example.org/fake"};a.ValidateStudy("分析这个网址");
        Expect(a.action=="clarify"&&string.IsNullOrEmpty(a.body),"generated URL cannot be fetched");
        a=new Intent{action="papers",title="图学习"};a.ValidateStudy("不要帮我查图学习论文");
        Expect(a.action!="papers"&&Intent.StudyShortcut("比如帮我查强化学习论文")==null&&
            Intent.StudyShortcut("提醒我明天看论文 "+url)==null,"non-action examples and reminders do not trigger research");
        Expect(Intent.ContainsPrivateLink("分析 http://127.0.0.1/a")&&Intent.ContainsPrivateLink("https://example.org/article?token=private")
            &&!PublicPage.ValidUrl("file:///C:/Windows/")&&!PublicPage.ValidUrl("https://a:password@example.org/")&&
            !PublicPage.ValidUrl("https://[::1]/")&&!PublicPage.ValidUrl("http://192.168.10.4"),"private links rejected before routing");
        var html="<title>页面 &amp; 标题</title><script>hidden()</script><nav>not relevant</nav><article><p>图模型和特征聚合的对照实验有助于发现验证方法的问题。</p><p>研究者需要记录每次使用的数据、版本号、随机种子、特征和环境，便于其他人独立核对实验结果。</p></article>";
        var page=PublicPage.Parse(url,html);
        Expect(page.Body.Contains("版本号")&&!page.Body.Contains("hidden")&&!page.Body.Contains("not relevant")&&page.Title=="页面 & 标题","extract article without scripts or navigation");
        bool shortPage=false;
        try{PublicPage.Parse(url,"<title>Sign in</title>empty");}catch(ApplicationException){shortPage=true;}
        Expect(shortPage,"no silent archive on unreadable page");
        var cancel=new CancellationToken(true);bool stopped=false;
        try{Scholar.Run(h.D,false,"不会联网",6,5,s=>{},cancel).GetAwaiter().GetResult();}catch(OperationCanceledException){stopped=true;}
        Expect(stopped,"cancelled research did not start network");
        var cross=PaperIndex.ParseCrossref(@"{""message"":{""items"":[{""title"":[""Graph methods for networks""],""DOI"":""10.1234/fixture"",""published"":{""date-parts"":[[2025,11]]},""abstract"":""<p>Graph network learning with data checks.</p>""}]}}").Single();
        var europe=PaperIndex.ParseEurope(@"{""resultList"":{""result"":[{""title"":""New graph methods for networks"",""doi"":""10.1234/FIXTURE"",""firstPublicationDate"":""2025-10-22""}]}}").Single();
        var pre=PaperIndex.ParseArxiv("<feed xmlns='http://www.w3.org/2005/Atom'><entry><title>Network analysis using graph signals</title><id>http://arxiv.org/abs/2505.99999v1</id><published>2025-05-14T10:10:00Z</published></entry></feed>").Single();
        var other=new PaperHit{Title="Graph method",Published=new DateTime(2027,1,1),Url="https://example.org/other"};
        var since=new DateTime(2025,1,1);var until=new DateTime(2025,12,31);
        var rows=PaperIndex.Rank(new[]{cross,europe,pre,other},"graph network",since,until);
        Expect(rows.Count==2&&rows.Contains(pre)&&!rows.Contains(other)&&cross.DateLabel=="2025-11"&&cross.Abstract.StartsWith("Graph"),"three scholarly indexes, dates and DOI deduplication");
        var review=new Review{overview="演示数据。对照不同图建模方法时，需要核对数据划分、评测指标和输入特征。",papers=new[]{
            new Reading{id=1,why="该文直接比较多种图建模方法。",finding="测试样例，仅展示界面与引用核对流程。",limits="需要查阅论文全文以核对数据划分。"},
            new Reading{id=2,why="提供另一种研究路径。",finding="no evidence",limits="不可推断"}
        }};
        var study=Scholar.Assemble(h.D.Model,"图神经网络的可解释性","graph network",since,until,2,new List<PaperHit>{cross,pre},review);
        Expect(study.Items[0].Url==cross.Url&&!study.Items[1].Summary.Contains("no evidence")&&study.Items[1].Summary.Contains("仅有题录"),"study references are bound to retrieved metadata only");
        Expect(!study.Items[1].Summary.Contains(review.papers[1].why)&&!study.Items[1].Summary.Contains(review.papers[1].limits),
            "a title-only citation does not repeat unsupported model assertions");
        string originalAbstract=cross.Abstract;
        cross.Abstract=new string('x',1099)+"CHECKPOINT"+new string('y',420)+"outside";
        var sample=Scholar.Assemble(Data.Astra,"示例","graph",since,until,2,new List<PaperHit>{cross,pre},review);
        string payload=Data.Json().Serialize(sample);
        var roundTrip=Data.Json().Deserialize<Study>(payload);
        string evidence=roundTrip.Items[0].Evidence,markdown=ResearchShelf.Markdown(roundTrip);
        Expect(evidence==Scholar.AbstractExcerpt(cross)&&evidence.Contains("CHECKPOINT")&&!evidence.Contains("outside")&&
            !payload.Contains("PaperBasis"),"saved evidence matches the actual selection excerpt without a schema change");
        Expect(markdown.Contains("仅题录")&&markdown.Contains("附摘要节选")&&markdown.Contains("### AI 分析")&&
            markdown.Contains("### 数据库摘要节选")&&markdown.Contains("CHECKPOINT")&&markdown.Contains("未经全文核验"),
            "Markdown distinguishes abstracts, title-only citations and AI analysis");
        cross.Abstract=originalAbstract;
        bool blocked=false;review.papers[1].id=9;
        try{Scholar.Assemble("demo","topic","terms",since,until,2,rows,review);}catch(ApplicationException){blocked=true;}
        Expect(blocked,"unknown paper id rejected");
        var web=new Study{Kind="web",Title="公开论文页面的阅读方法",Query=url,Scope="正文分析",Model=h.D.Model};
        web.Items.Add(new StudyItem{Title=web.Title,Url=url,Summary="主要观点  逐项核对摘要中的数据，并记录方法和局限。",Meta="example.org",Evidence=page.Body});
        var raw=new{output=new object[]{new{type="web_search_call",status="completed"},new{type="message",content=new[]{new{
            type="output_text",text="公开资料参考[1]。",annotations=new[]{new{type="url_citation",start_index=6,end_index=9,title="论文索引",url="https://example.org/index"}}
        }}}}};
        Brain.AddReferences(web,Data.Json().Serialize(raw));
        Expect(web.Overview=="公开资料参考〔1〕。"&&web.Items[1].Url.EndsWith("/index")&&ResearchShelf.Markdown(web).Contains("〔1〕 论文索引"),"web references preserved as clickable citations and exported consistently");
        var repeat=new Study{Kind="web"};repeat.Items.Add(web.Items[0]);
        var repeated=Data.Json().Serialize(new{output=new object[]{new{type="web_search_call",status="completed"},new{type="message",content=new[]{new{
            type="output_text",text="甲①乙②",annotations=new[]{
                new{type="url_citation",start_index=1,end_index=2,title="原文",url=url+"&utm_source=openai"},
                new{type="url_citation",start_index=3,end_index=4,title="独立来源",url="https://example.org/review"}
            }
        }}}}});
        Brain.AddReferences(repeat,repeated);
        Expect(repeat.Items.Count==2&&repeat.Overview=="甲〔原文〕乙〔1〕","original link is not counted as an independent source");
        var fallback=new Study{Kind="web"};
        bool ignored=false;
        try{Brain.AddReferences(fallback,Data.Json().Serialize(new{output=new[]{new{type="web_search_call",status="completed",action=new{sources=new[]{new{url=url},new{url="http://127.0.0.1/"}}}}}}));
        }catch(ApplicationException){ignored=true;}
        Expect(ignored&&fallback.Items.Count==0,"discard consulted pages that are not cited");
        var quick=h.Quick=new QuickWindow(h);int bad;
        h.D.AutoFile=false;quick.CommitStudy(web);
        Expect(ResearchShelf.Load(out bad).Count==0,"quick research observes auto-file switch");
        h.D.AutoFile=true;ResearchShelf.Save(web);quick.CommitStudy(study);
        RenderQuick((FrameworkElement)quick.Content,Path.Combine(path,"quick-study.png"),(int)quick.Width);
        var board=h.Panel;
        Expect(board.TestDesk(),"switch study modes preserves input and filters archives");
        Render((FrameworkElement)board.Content,Path.Combine(path,"research.png"),864,675);
        board.PageMode();
        Render((FrameworkElement)board.Content,Path.Combine(path,"research-url.png"),864,675);
        quick.View();Expect(board.Viewing(study),"quick view opens correct archive");
        Render((FrameworkElement)board.Content,Path.Combine(path,"research-report.png"),864,715);
        quick.Undo();Expect(ResearchShelf.Load(out bad).Single().Id==web.Id&&!board.Viewing(study),"quick undo persists without affecting other research");
        board.ShowArchive(web);
        Render((FrameworkElement)board.Content,Path.Combine(path,"research-article.png"),864,715);
        ResearchShelf.Delete(web);board.ShowArchive(null);
        quick.CommitStudy(study);var changed=ResearchShelf.Load(out bad).Single();ResearchShelf.DeleteItem(changed,1);
        quick.Undo();Expect(ResearchShelf.Load(out bad).Single().Items.Count==1,"quick undo rejects changed study");
        ResearchShelf.Delete(changed);h.Quick=null;h.Open(3);
        Directory.Delete(Path.Combine(Data.Root,"data","research"));
    }
}
}
