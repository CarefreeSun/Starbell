using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Starbell {
public partial class Board:Theme {
    Host H; Data D;
    string[] names={"今日","衣橱","日程","研究笔记","AI 对话","设置","屏幕活动","科研检索","长期记忆"};
    string[] glyphs={"\uE80F","\uE790","\uE787","\uE8F1","\uE8BD","\uE713","\uE7F4","\uE721","\uE734"};
    string[] titles={"今天的安排","换装与姿态","日程提醒","研究笔记","AI 对话","偏好设置","屏幕活动","科研检索","长期记忆"};
    Button[] nav=new Button[9];
    TextBlock heading=T("",25,Ink,true),subtitle=T("",13,Muted);
    StackPanel content=Stack();
    ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public int Current=-1;
    public Board(Host host){
        H=host;D=H.D;
        Title="星铃   /   流萤桌面助手 · 动态版";Width=884;Height=Math.Min(702,SystemParameters.WorkArea.Height-18);MinWidth=846;MinHeight=450;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=Font;Background=B(Paper);UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        Closing+=(s,e)=>{if(!H.quitting){e.Cancel=true;Hide();}};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)Hide();};
        var shell=new DockPanel{Background=B(Paper)};
        var mark=T("✦",29,"#8AE9D2");mark.FontFamily=new FontFamily("Segoe UI Symbol");
        var sidebar=Stack(Gap(Row(mark,Gap(T("星铃",22,"White",true),0,0,0,9)),6,0,1,12),Gap(T("S T A R B E L L",10,"#96BABF",true),0,0,36,15));
        foreach(int i in new[]{0,1,2,3,7,4,8,5,6}){
            int k=i;var glyph=T(glyphs[i],17,"#98D4CB");glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
            var b=Btn("",()=>Open(k),4);b.Content=Row(glyph,Gap(T(names[i],15,"#F3FFFD",true),0,0,0,14));
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Height=43;b.Margin=new Thickness(0,0,0,5);
            nav[i]=b;sidebar.Children.Add(b);
        }
        var side=new DockPanel();
        var hide=Btn("收起面板    Esc",Hide,4);DockPanel.SetDock(hide,Dock.Bottom);side.Children.Add(hide);side.Children.Add(new ScrollViewer{Content=sidebar,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var bg=new Border{Width=174,Child=side,Background=B("#122F40"),Padding=new Thickness(16,23,16,20)};
        DockPanel.SetDock(bg,Dock.Left);shell.Children.Add(bg);
        var body=new DockPanel{Margin=new Thickness(28,24,18,16)};
        var top=Gap(Pair(heading,subtitle),0,12,18);DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
        content.Margin=new Thickness(0,0,12,8);scroll.Content=content;body.Children.Add(scroll);
        shell.Children.Add(body);Content=shell;
    }
    void Add(FrameworkElement el,double gap=14){content.Children.Add(Gap(el,gap));}
    void Header(string text){Add(T(text,16,Ink,true),19);}
    public void Open(int tab){
        Current=tab;heading.Text=titles[tab];subtitle.Text=DateTime.Now.ToString("yyyy 年 M 月 d 日   dddd",new System.Globalization.CultureInfo("zh-CN"));
        for(int i=0;i<nav.Length;i++)nav[i].Background=nav[i].BorderBrush=B(i==tab?"#205D60":"#122F40");
        content.Children.Clear();scroll.ScrollToHome();
        if(tab==0)Today();if(tab==1)Closet();if(tab==2)Schedule();if(tab==3)Notebook();if(tab==4)Chat();if(tab==5)Preferences();if(tab==6)Activity();if(tab==7)StudyDesk();if(tab==8)MemoryDesk();
    }
    TextBlock nowPlaying;
    internal void MotionStatus(){
        if(Current!=1||nowPlaying==null)return;
        var cue=H.Player.DisplayedCue;
        string action=H.Player.Flying?H.Player.FlightName:cue==Cue.None?Gestures.Names[(int)H.Player.Current]:ReactionHub.Label(cue);
        string label=Host.Styles[D.Look]+"  /  "+action+"  ·  "+H.Player.Mode;
        if(nowPlaying.Text!=label)nowPlaying.Text=label;
    }
    void Closet(){
        nowPlaying=T("",14,Green,true);MotionStatus();
        var roam=Switch("自动散步",D.Roam,x=>{D.Roam=x;H.Player.StopOptional();H.Save();});
        var idle=Switch("待机小动作",D.IdleGestures,x=>{D.IdleGestures=x;H.Player.StopOptional();H.Save();});
        var tap=Switch("点击反馈",D.TouchFeedback,x=>{D.TouchFeedback=x;H.Save();});
        var pace=Choices(86);
        pace.ItemsSource=new[]{"安静","自然","活泼"};pace.SelectedIndex=Math.Max(0,Math.Min(2,D.ActivityLevel+1));
        pace.ToolTip="设置日常节奏。安静优先。开启屏幕自适应后，科研时也会自动降低频率。";
        pace.SelectionChanged+=(s,e)=>{D.ActivityLevel=pace.SelectedIndex-1;H.Player.ResetAdaptation();H.Save();};
        var pause=Btn(D.PauseMotion?"恢复自主行动":"暂停自主行动",H.PauseAutomatic,D.PauseMotion?1:5);
        pause.ToolTip="同时暂停散步、避让、待机小动作和视线跟随，保留呼吸眨眼与手动操作。";
        feedbackLink=Btn("动作联动",OpenFeedback,2);
        feedbackLink.ToolTip="设置快捷对话、任务、日程和专注时的动作反馈";
        Add(Pair(nowPlaying,Row(Gap(feedbackLink,0,14),Gap(T("节奏",13,Muted),0,9),Gap(pace,0,10),Gap(pause,0))),0);
        var follow=Switch("视线跟随",D.FollowPointer,x=>{D.FollowPointer=x;H.Save();});
        follow.ToolTip="待机时先转眼、再轻轻偏头，指针移到桌宠窗口外也能跟随。拖动时会看向抓住的位置。只读取本机指针位置，无需截图。";
        var mode=Choices(112);
        mode.ItemsSource=Animator.Flights;mode.SelectedIndex=D.ThrowMode>=0&&D.ThrowMode<Animator.Flights.Length?D.ThrowMode:0;
        mode.ToolTip="自动选择时，普通甩动会惊慌扑腾，往上抛会滑翔，快速甩出会变身装甲。";
        mode.SelectionChanged+=(s,e)=>{if(mode.SelectedIndex>=0){D.ThrowMode=mode.SelectedIndex;H.Save();}};
        var sensitivity=Choices(100);
        sensitivity.ItemsSource=new[]{"轻松","标准","稳妥"};
        sensitivity.SelectedIndex=D.ThrowSensitivity>=0&&D.ThrowSensitivity<=2?D.ThrowSensitivity:1;
        sensitivity.ToolTip="轻松适合短促甩动，稳妥更方便精确放置。松手前稍停即可原地放下。";
        sensitivity.SelectionChanged+=(s,e)=>{if(sensitivity.SelectedIndex>=0){D.ThrowSensitivity=sensitivity.SelectedIndex;H.Save();}};
        var toss=Switch("甩出飞行",D.ThrowEnabled,x=>{D.ThrowEnabled=x;sensitivity.IsEnabled=mode.IsEnabled=x&&D.DragFeedback;H.Save();});
        toss.ToolTip="需要开启拖动反馈。按住桌宠快速甩动并松手，飞行中再次点击可接住。";
        toss.IsEnabled=D.DragFeedback;sensitivity.IsEnabled=mode.IsEnabled=D.ThrowEnabled&&D.DragFeedback;
        var carry=Switch("拖动反馈",D.DragFeedback,x=>{D.DragFeedback=x;toss.IsEnabled=x;sensitivity.IsEnabled=mode.IsEnabled=x&&D.ThrowEnabled;H.Save();});
        carry.ToolTip="试试拖头顶、脸颊、袖子、腰身、鞋子或两侧长发。抓哪里就绕哪里摆动，关闭后仍可移动位置。";
        var flags=new UniformGrid{Columns=5};
        foreach(var flag in new[]{idle,roam,tap,carry,follow})flags.Children.Add(flag);
        var tip=T("停稳放下，空中点击接住",12,Muted);
        var throwing=Pair(Row(toss,Gap(mode,0,0,0,10),Gap(T("灵敏度",13,Ink),0,7,0,15),sensitivity),tip);
        Add(Card(Stack(flags,Gap(throwing,8)),"#E6F4F1",11,10),9);
        var row=new UniformGrid{Columns=3};
        string[] colors={"#DFF3EE","#F3EDDF","#E5ECFF"};
        for(int i=0;i<3;i++){
            int k=i; bool selected=D.Look==k, extra=selected&&D.Posture=="special";
            var pic=Picture(H.Still(i,extra?"special":"stand"),134);pic.Cursor=Cursors.Hand;
            pic.MouseLeftButtonDown+=(s,e)=>{H.Change(k);Open(1);};
            var title=T(Host.Styles[i],16,Ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;
            var choices=Row(Btn("待机",()=>{H.Change(k);Open(1);},selected&&!extra?1:5),Gap(Btn(Host.Poses[i],()=>{H.Change(k,"special");Open(1);},extra?1:5),0));
            choices.HorizontalAlignment=HorizontalAlignment.Center;
            var card=Card(Stack(pic,Gap(title,11),Gap(choices,12)),colors[i],12,16);
            card.BorderThickness=new Thickness(2);card.BorderBrush=B(selected?Green:colors[i]);
            card.Margin=new Thickness(i==0?0:5,0,i==2?0:5,0);
            row.Children.Add(card);
        }
        Add(row,10);
        var commands=new UniformGrid{Columns=6};
        string[] captions={"待机","眨眼","深呼吸","走一走","招手","睡觉"};
        for(int n=0;n<captions.Length;n++){
            int a=n;var button=Btn(captions[n],()=>{H.Play((Act)a);Open(1);},n==0?1:5);
            if(n==5)button.Margin=new Thickness(0);commands.Children.Add(button);
        }
        Add(commands,12);
        var moves=new UniformGrid{Columns=6};
        foreach(Act action in Gestures.Manual){

            Act selected=action;var b=Btn(Gestures.Names[(int)action],()=>H.Play(selected),action==Act.Armor?1:2);
            b.Padding=new Thickness(5,7,5,7);
            b.Margin=new Thickness(0,0,moves.Children.Count%6==5?0:7,7);
            moves.Children.Add(b);
        }
        Add(moves,8);
        var rare=Switch("偶尔自动变身",D.RareArmor,x=>{D.RareArmor=x;H.Player.StopOptional();H.Save();});
        rare.ToolTip="需开启待机小动作，安静模式和专注时不触发";
        var glow=Switch("指尖萤光",D.HoverGlow,x=>{D.HoverGlow=x;H.Player.StopOptional();H.Save();});
        glow.ToolTip="待机时把指针轻放在头顶，萤光会从指尖飞起。移开后才能再次触发。专注、安静或暂停期间不自动触发。";
        var armor=Row(rare,Gap(glow,0,12,0,18),Btn("试播",()=>H.Play(Act.Glimmer),2));
        var files=Row(Btn("导入装甲图",()=>H.ChooseArmor(),5));
        if(Raster.Imported!=null)files.Children.Add(Btn("恢复内置",()=>H.ChooseArmor(true),5));
        Add(Card(Stack(Pair(armor,files),Gap(T("向上抛会滑翔，用力快甩会变身装甲。拖动中按 Esc 可回到原处。",13,Muted),8)),"#EAF3FA",12),1);
        var size=T(D.Size+" px",13,Green,true);
        var slider=new Slider{Minimum=84,Maximum=400,Value=D.Size,Width=145,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,10,0)};
        slider.ValueChanged+=(s,e)=>{H.Resize((int)slider.Value);size.Text=D.Size+" px";};
        var buttons=Row(Btn("导入图片",()=>H.Pick(D.Look,D.Posture),2));
        if(File.Exists(Host.Custom(D.Look,D.Posture)))buttons.Children.Add(Btn("恢复内置",()=>H.Reset(D.Look,D.Posture)));
        buttons.Children.Add(Gap(Btn("定位到主屏",()=>{H.Place(true);H.Pet.Show();H.Save();}),0));
        Add(Card(Stack(Pair(Row(T("大小",14,Ink,true),slider,size),buttons),Gap(T("暂停自主行动后保留呼吸、眨眼与手动动作。专注计时期间暂停随机动作和走动。",13,Muted),10))));
        Add(T("拖动后会在新位置停留一段时间。开启屏幕自适应后，科研时优先采用安静节奏。",13,Muted));
    }
    void Preferences(){
        var pin=new CheckBox{Content="立绘始终置顶",IsChecked=D.OnTop,FontSize=14};
        var water=new CheckBox{Content="每小时提醒喝水和休息",IsChecked=D.Auto,FontSize=14};
        pin.Click+=(s,e)=>{D.OnTop=H.Pet.Topmost=pin.IsChecked==true;H.Save();};
        water.Click+=(s,e)=>{D.Auto=water.IsChecked==true;H.Save();};
        Add(Card(Row(pin,Gap(water,0,0,0,24))),0);
        Header("OpenAI 连接");
        Connection();
        Header("快捷对话");
        var quick=Switch("单击桌宠打开对话",D.QuickChat,x=>{D.QuickChat=x;if(H.Talking)H.Quick.Dismiss();H.Save();});
        var auto=Switch("AI 自动归档",D.AutoFile,x=>{D.AutoFile=x;if(H.Quick!=null){H.Quick.ResetHistory();H.Quick.Mode();}H.Save();});
        var notice=Switch("后台任务提醒",D.QuickNotify,x=>{D.QuickNotify=x;H.QuickStatus();H.Save();});
        Add(Card(Stack(Row(quick,Gap(auto,0,0,0,24),Gap(notice,0,0,0,24)),
            Gap(T("快捷对话可连续提交任务。开启归档后优先处理日程，也能发送论文主题或公开网址。收起窗口不影响队列，关闭后台提醒后仍可从托盘查看。",13,Muted)))),10);
        FeedbackOptions();
        Header("本地数据");
#if STANDALONE
        const string hint="单文件版可直接替换程序。迁移到其他电脑前，请退出星铃并备份此目录。";
#else
        const string hint="迁移前退出星铃，将此 data 文件夹放在新程序旁。";
#endif
        Add(Card(Stack(T("日程、笔记、科研归档与记忆保存在 "+Storage.Folder+" 。"+hint,13,Muted),Gap(Row(Btn("打开数据目录",()=>System.Diagnostics.Process.Start("explorer.exe","\""+Storage.Folder+"\"")),Btn("导出笔记",ExportNotes),Btn("退出星铃",H.Quit,3)),14))),10);
    }
}
}
