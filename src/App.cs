using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using System.Diagnostics;
using Microsoft.Win32;

namespace Starbell {
public partial class Host:Application {
    public static string[] Styles={"原皮","春日手信","末光 · SP"};
    public static string[] Files={"original","spring","afterflare"};
    public Data D;
    public Window Pet;
    public Board Panel;
    public Image Avatar,Sprite;
    internal Animator Player;
    public Forms.NotifyIcon Tray;
    public BitmapSource[] Looks=new BitmapSource[3];
    public DispatcherTimer Clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    public Window Bubble;
    public Plan Ringing;
    DateTime hideAt, nextGreeting;
    string[] hello={"见到你啦。今天想先做哪件事？","记得把刚才的灵感写下来呀。","休息一小会儿，看看窗外吧。","等忙完这段，一起去找点好吃的吧！","不用赶，先把眼前这一步做好。"};
    int line=0;
    public bool saveError;
    public bool Check;
    [STAThread] public static int Main(string[] args){
        bool live=args.Contains("--verify-live");
        bool research=args.Contains("--verify-research");
        bool memoryTest=args.Contains("--verify-memory");
        bool quickTest=args.Contains("--verify-quick");
        bool queueTest=args.Contains("--verify-queue");
        bool check=args.Contains("--verify")||live||research||memoryTest||quickTest||queueTest;
        bool unique;
        string report=check?Storage.Report():null;
        using(var mutex=new Mutex(true,check?"Local\\Starbell.Check":"Local\\Starbell.Motion",out unique)){
            if(!unique){if(!check)MessageBox.Show("桌宠已经运行。双击任务栏通知区域的星形图标即可打开。","星铃");return 0;}
            try{
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                if(memoryTest)return MemoryLive.Run(report).GetAwaiter().GetResult();
                if(research)return ScholarLive.Run(report).GetAwaiter().GetResult();
                if(live){Data.Root=Path.Combine(report,Guid.NewGuid().ToString("N"));return LiveChecks.Run(report).GetAwaiter().GetResult();}
                var h=new Host{ShutdownMode=ShutdownMode.OnExplicitShutdown,Check=check};
                if(queueTest)return QueueLive.Run(h,report);
                if(quickTest)return QuickLive.Run(h,report);
                if(check){Tests.Run(h,report);return 0;}
#if STANDALONE
                // Download location and executable name may change between releases.
                Data.Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Starbell","Standalone");
                Directory.CreateDirectory(Data.Root);
#endif
                Storage.Initialize();h.D=Data.Load();
                h.D.NewDay();
                h.Init();
                if(args.Contains("--closet"))h.Open(1);
                if(args.Contains("--settings"))h.Open(5);
                if(args.Contains("--research"))h.Open(7);
                if(args.Contains("--memory"))h.Open(8);
                if(args.Contains("--walk"))h.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                    if(!h.quitting && h.Ringing==null)h.Play(Act.Walk);
                }));
                h.Run();
                return 0;
            }catch(Exception ex){
                if(check)File.WriteAllText(Path.Combine(report,"failure.txt"),ex.ToString());
                else MessageBox.Show("无法正常运行。请检查数据盘、art 目录中的立绘及数据目录下的 journal.json。若数据损坏，可从 journal.json.bak 恢复。\n"+ex.GetType().Name,"星铃");
                return 1;
            }
        }
    }
    public void Save(){
        try{D.Save();saveError=false;}
        catch{if(!saveError){saveError=true;MessageBox.Show("保存失败。请检查剩余空间与目录写权限，退出前请先复制未保存的内容。","星铃");}}
        if(!saveError&&Mem!=null)Mem.Journal();
    }
    public static string Art(int i){return Path.Combine(Data.Root,"art",Files[i]+".png");}
    public static string Custom(int i,string state="stand"){return Path.Combine(Storage.Folder,"looks",Files[i]+"-"+state+".png");}
    public void LoadLooks(){
        for(int i=0;i<3;i++)Looks[i]=Theme.ReadPic(File.Exists(Custom(i))?Custom(i):Art(i));
    }
    public static string[] Poses={"招手","阅读","小憩"};
    public static string Special(int i){return Path.Combine(Data.Root,"art",Files[i]+"-special.png");}
    public BitmapSource Still(int i,string pose){
        if(pose=="stand")return Looks[i];
        if(File.Exists(Custom(i,pose)))return Theme.ReadPic(Custom(i,pose));
        if(Theme.HasArt(Special(i)))return Theme.ReadPic(Special(i));
        return Looks[i];
    }
    public void Change(int i,string pose="stand"){
        D.Look=i;D.Posture=pose;
        Avatar.Source=Still(i,pose);Player.Select();Save();
        if(!saveError&&Mem!=null)Mem.Outfit(Styles[i],pose=="special"?Poses[i]:"待机");
    }
    public void Import(int i,string pose,string file){
        try{
            var pic=Theme.ReadPic(file);
            string dest=Custom(i,pose);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
            using(var f=File.Create(dest+".tmp"))enc.Save(f);
            if(File.Exists(dest))File.Replace(dest+".tmp",dest,dest+".bak");
            else File.Move(dest+".tmp",dest);
            LoadLooks();Change(i,pose);if(Panel!=null&&Panel.Current==1)Panel.Open(1);
        }catch{MessageBox.Show("未能导入。请选择有效的 PNG 或 JPG 图片，并确保目录可写。","星铃");}
    }
    public void Pick(int i,string pose="stand"){
        var f=new OpenFileDialog{Filter="静态立绘|*.png;*.jpg;*.jpeg;*.bmp"};
        if(f.ShowDialog()==true)Import(i,pose,f.FileName);
    }
    public void Reset(int i,string pose="stand"){
        var p=Custom(i,pose);
        if(File.Exists(p)){
            try{File.Copy(p,p+".bak",true);File.Delete(p);}
            catch{MessageBox.Show("文件正被占用，无法还原。");return;}
        }
        LoadLooks();Change(i,pose);if(Panel!=null)Panel.Open(1);
    }
    public Rect Area(){return SystemParameters.WorkArea;}
    public Rect Work(){
        if(Check&&PreviewWork.HasValue)return PreviewWork.Value;
        if(Check||!Pet.IsVisible)return Area();
        var src=PresentationSource.FromVisual(Pet);
        if(src==null)return Area();
        var refPoint=Pet.PointToScreen(new Point(Pet.Width/2,Pet.Height/2));
        var area=Forms.Screen.FromPoint(new Drawing.Point((int)refPoint.X,(int)refPoint.Y)).WorkingArea;
        var m=src.CompositionTarget.TransformFromDevice;
        return new Rect(m.Transform(new Point(area.Left,area.Top)),m.Transform(new Point(area.Right,area.Bottom)));
    }
    internal void Play(Act action){
        if(!Check&&!Pet.IsVisible)Pet.Show();
        if(action==Act.Sleep&&Player.Sleeping)action=Act.Idle;
        if(Ringing==null&&Bubble!=null)HideBubble();
        if(action!=Act.Read && (D.Posture=="special"||File.Exists(Custom(D.Look,D.Posture)))){
            D.Posture="stand";Avatar.Source=Looks[D.Look];Player.Select();Save();
        }
        Player.Begin(action);
    }
    public void Place(bool reset=false){
        if(reset&&Player!=null)Player.InterruptWalk();
        Rect a=Area();
        Pet.Width=D.Size;Pet.Height=D.Size*1.25;
        if(reset || double.IsNaN(D.X) || double.IsNaN(D.Y) || !new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight).IntersectsWith(new Rect(D.X,D.Y,D.Size,D.Size))){
            D.X=a.Right-Pet.Width-45;D.Y=a.Bottom-Pet.Height-14;
        }
        Pet.Left=D.X;Pet.Top=D.Y;Pet.Topmost=D.OnTop;
        if(Player!=null)Player.UserPlaced();
        Reposition();
    }
    public void Init(){
        LoadLooks();Raster.LoadArmor();
        Avatar=Theme.Picture(Still(D.Look,D.Posture),double.NaN);
        Sprite=Theme.Picture(null,double.NaN);RenderOptions.SetBitmapScalingMode(Sprite,BitmapScalingMode.HighQuality);
        Pet=new Window{Title="星铃 · 流萤",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=null,ShowInTaskbar=false,Content=Sprite,AllowDrop=true,Cursor=Cursors.Hand};
        Place();Player=new Animator(this);Player.Select();SetupSense();StartMemory();
        BindDrag();
        Pet.MouseWheel+=(s,e)=>{if(!drag)Resize(D.Size+(e.Delta>0?12:-12));};
        Pet.Drop+=(s,e)=>{
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            var imgs=(string[])e.Data.GetData(DataFormats.FileDrop);
            if(imgs.Length==1 && MessageBox.Show("将图片设为「"+Styles[D.Look]+"」的自定义立绘？","导入",MessageBoxButton.OKCancel)==MessageBoxResult.OK)Import(D.Look,"stand",imgs[0]);
        };
        Pet.MouseRightButtonUp+=(s,e)=>{if(!drag)Menu();};
        Pet.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;Toggle();}};
        nextGreeting=DateTime.Now.AddMinutes(60);
        if(Check)return;
        Tray=new Forms.NotifyIcon{Icon=Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Text="星铃 · 流萤动态版",Visible=true};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开工作台",null,(s,e)=>Open(0));
        BindQuickStatus(menu);
        var automatic=menu.Items.Add("暂停自主行动",null,(s,e)=>PauseAutomatic());
        menu.Opening+=(s,e)=>{MenuOpen=true;automatic.Text=D.PauseMotion?"恢复自主行动":"暂停自主行动";};
        menu.Closed+=(s,e)=>MenuOpen=false;
        menu.Items.Add("屏幕活动",null,(s,e)=>Open(6));
        pause=menu.Items.Add("关闭屏幕分析",null,(s,e)=>PauseScreen());
        ResetSense();
        menu.Items.Add("显示 / 隐藏立绘",null,(s,e)=>Toggle());
        menu.Items.Add("回到主屏幕",null,(s,e)=>{Place(true);Pet.Show();Save();});
        menu.Items.Add("退出星铃",null,(s,e)=>Quit());
        Tray.ContextMenuStrip=menu;Tray.DoubleClick+=(s,e)=>{Pet.Show();Open(0);};
        Exit+=(s,e)=>{Tray.Visible=false;Tray.Dispose();};
        Pet.Show();
        Clock.Tick+=(s,e)=>Tick();Clock.Start();
        if(D.First){D.First=false;Save();Open(1);}
        Tick();
    }
    internal void Touch(double x,double y){
        bool wake=Player.Sleeping;
        if(D.QuickChat||wake||D.TouchFeedback&&Player.Current==Act.Custom)Talk();
        if(!wake)Player.React(x,y);
    }
    public void Resize(int size){
        Player.InterruptWalk();
        int old=D.Size;
        D.Size=Math.Min(400,Math.Max(84,size));D.X+=(old-D.Size)/2.0;D.Y+=(old-D.Size)*1.25;Place();Save();
    }
    public void Toggle(){if(Pet.IsVisible){if(Talking)Quick.Dismiss();Pet.Hide();ResetSense();if(Ringing==null)HideBubble();}else Pet.Show();}
    public void Open(int page){
        if(Panel==null)Panel=new Board(this);
        Panel.Open(page);
        if(!Check){Panel.Show();Panel.WindowState=WindowState.Normal;Panel.Activate();}
    }
    public void Menu(){
        Player.InterruptWalk();
        var menu=new ContextMenu{FontFamily=Theme.Font,FontSize=14,Padding=new Thickness(5)};
        Action<string,Action> add=(name,fn)=>{var item=new MenuItem{Header=name,Padding=new Thickness(10,6,15,6)};item.Click+=(s,e)=>fn();menu.Items.Add(item);};
        if(D.QuickChat||HasQuickStatus)add(QuickLabel,OpenQuick);
        add("屏幕活动",()=>Open(6));if(D.Sampling)add("关闭屏幕分析",PauseScreen);
        add("打开工作台",()=>Open(0));add("换装与姿态",()=>Open(1));add("记录日程",()=>Open(2));add("科研笔记",()=>Open(3));add("科研检索",()=>Open(7));add("长期记忆",()=>Open(8));add("AI 对话",()=>Open(4));
        menu.Items.Add(new Separator());
        add("招手",()=>Play(Act.Wave));add("眨眼",()=>Play(Act.Blink));add("深呼吸",()=>Play(Act.Breathe));add("走一走",()=>Play(Act.Walk));add(Player.Sleeping?"醒来":"睡觉",()=>Play(Act.Sleep));
        var gestures=new MenuItem{Header="特色动作",Padding=new Thickness(10,6,15,6)};
        foreach(Act a in Gestures.Manual.Concat(new[]{Act.Glimmer})){
            Act chosen=a;
            var command=new MenuItem{Header=Gestures.Names[(int)a],Padding=new Thickness(10,6,15,6)};
            command.Click+=(s,e)=>Play(chosen);gestures.Items.Add(command);
        }
        menu.Items.Add(gestures);
        add("装甲变身",()=>Play(Act.Armor));
        add(D.PauseMotion?"恢复自主行动":"暂停自主行动",PauseAutomatic);
        add(D.Roam?"关闭自动散步":"开启自动散步",()=>{D.Roam=!D.Roam;Player.StopOptional();Save();if(Panel!=null&&Panel.Current==1)Panel.Open(1);});
        menu.Items.Add(new Separator());
        add("打个招呼",Greet);add("切换下一套",()=>{Change((D.Look+1)%3);if(Panel!=null&&(Panel.Current==1||Panel.Current==0))Panel.Open(Panel.Current);});
        add(D.OnTop?"取消置顶":"保持置顶",()=>{D.OnTop=!D.OnTop;Pet.Topmost=D.OnTop;Save();});
        add("隐藏到托盘",Toggle);add("退出",Quit);
        MenuOpen=true;menu.Closed+=(s,e)=>MenuOpen=false;
        menu.PlacementTarget=Pet;menu.IsOpen=true;
    }
    internal void PauseAutomatic(){
        D.PauseMotion=!D.PauseMotion;Reactions.OptionsChanged();Player.StopOptional();Save();
        if(Panel!=null&&Panel.Current==1)Panel.Open(1);
    }
    public void Greet(){
        if(Ringing!=null)return;
        if(Player.Sleeping){Play(Act.Idle);Say("睡醒啦，今天有什么安排？",null);return;}
        Play(Act.Wave);
        Say(hello[line++%hello.Length],null);
    }
    public void Tick(){
        var now=DateTime.Now;
        if(HasQuickStatus)Quick.Pulse();
        if(!Check&&!quitting&&!Talking&&!BusySampling&&Mem!=null&&Mem.Ready(now))OrganizeMemory(true);
        PollScreen();if(Panel!=null&&Panel.IsVisible){Panel.UpdateClock();Panel.MotionStatus();}
        if(Ringing!=null && !D.Plans.Contains(Ringing))HideBubble();
        if(Ringing!=null)return;
        var next=D.Plans.Where(p=>p.Ready(now)).OrderBy(p=>p.Due).FirstOrDefault();
        if(next!=null){if(Talking)Quick.Dismiss();Player.InterruptWalk();Say(next.Title,next);return;}
        if(Bubble!=null && now>=hideAt)HideBubble();
        if(!drag && !Talking && D.Auto && now>=nextGreeting && Pet.IsVisible && !Player.Moving && !Player.Flying && !Player.Sleeping){Say("喝口水，放松一下肩颈吧。",null);nextGreeting=now.AddHours(1);}
    }
    public void HideBubble(){
        if(Bubble!=null){var old=Bubble;Bubble=null;old.Close();}
        Ringing=null;
        QuickStatus();
    }
    void Reposition(){
        if(Talking)Quick.Position();
        if(Bubble==null)return;
        Rect a=Work();
        double x=Pet.IsVisible?Pet.Left+(Pet.Width-264)/2:a.Right-280;
        double y=Pet.IsVisible?Pet.Top-Bubble.ActualHeight-6:a.Bottom-Bubble.ActualHeight-20;
        if(y<a.Top)y=Pet.Top+Pet.Height+4;
        Bubble.Left=Math.Max(a.Left,Math.Min(a.Right-264,x));Bubble.Top=Math.Max(a.Top,Math.Min(a.Bottom-Bubble.ActualHeight,y));
    }
    internal void ShowReminder(Plan reminder){
        Open(reminder.Focus?0:2);
        if(!reminder.Focus)Panel.LocatePlan(reminder);
    }
    static Button AlarmButton(string label,Action action,double width,double gap=0,int style=0){
        var b=Theme.Btn(label,action,style);
        b.Width=width;b.Margin=new Thickness(0,0,gap,0);b.Padding=new Thickness(4,6,4,6);
        return b;
    }
    void AlarmActions(StackPanel body,Plan reminder){
        var extra=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Visibility=Visibility.Collapsed};
        foreach(int minutes in new[]{5,30,60}){
            int delay=minutes;
            extra.Children.Add(AlarmButton(delay==60?"1 小时后":delay+" 分钟后",()=>Snooze(reminder,delay),74,0,2));
        }
        Button more=null;
        more=AlarmButton("\uE70D",()=>{
            bool expand=extra.Visibility!=Visibility.Visible;
            extra.Visibility=expand?Visibility.Visible:Visibility.Collapsed;
            more.Content=expand?"\uE70E":"\uE70D";
        },30,6);
        more.FontFamily=new FontFamily("Segoe MDL2 Assets");more.FontSize=11;
        more.ToolTip="延后 5 分钟、30 分钟或 1 小时";
        System.Windows.Automation.AutomationProperties.SetName(more,"其他延后时间");
        body.Children.Add(Theme.Gap(Theme.Row(AlarmButton("完成",()=>Finish(reminder),53,6,1),
            AlarmButton("10 分钟后",()=>Snooze(reminder),83,2),more,
            AlarmButton("查看",()=>ShowReminder(reminder),53,0,5)),14));
        body.Children.Add(Theme.Gap(extra,7));
    }
    public void Say(string msg,Plan reminder){
        if(Ringing!=null)return;
        HideBubble();Ringing=reminder;
        if(reminder!=null)Reactions.ClearPulse();
        var el=Theme.T(msg,15);el.MaxHeight=138;el.TextTrimming=TextTrimming.CharacterEllipsis;
        var body=Theme.Stack(el);
        if(reminder!=null){
            body.Children.Insert(0,Theme.Gap(Theme.T(reminder.Focus?"专注结束":"日程提醒   "+new DateTime(reminder.Due).ToString("MM/dd HH:mm"),12,Theme.Green,true),0,0,9));
            AlarmActions(body,reminder);
        }
        var box=Theme.Card(body,"White",14);box.BorderBrush=Theme.B("#9CCFC4");
        var w=new Window{Title="星铃提醒",Width=264,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,Topmost=true,AllowsTransparency=true,WindowStyle=WindowStyle.None,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,ShowActivated=false,Content=box};
        Bubble=w;QuickStatus();
        w.SizeChanged+=(s,e)=>{if(Bubble==w&&w.IsVisible)Reposition();};
        if(reminder==null)w.MouseLeftButtonDown+=(s,e)=>HideBubble();
        w.Closing+=(s,e)=>{if(Bubble==w){Bubble=null;Ringing=null;}};
        hideAt=DateTime.Now.AddSeconds(8);
        if(!Check){w.Show();Reposition();}
    }
    public void Finish(Plan p){
        if(p.Done||!D.Plans.Contains(p))return;
        D.Complete(p,DateTime.Now);if(Ringing==p)HideBubble();Save();Refresh();
        if(!saveError)Reactions.Notify(p.Focus?Cue.FocusDone:Cue.Done);
    }
    public void Snooze(Plan p){Snooze(p,10);}
    void Snooze(Plan p,int minutes){
        if(Ringing!=p||p.Done||!D.Plans.Contains(p))return;
        // Only this occurrence moves. Recurrence remains based on Plan.When.
        p.Snooze=DateTime.Now.AddMinutes(minutes).Ticks;HideBubble();Save();Refresh();
        if(!saveError)Reactions.Notify(p.Focus?Cue.FocusStart:Cue.Snoozed);
    }
    public void Refresh(){if(Panel!=null)Panel.RefreshPlans();}
    public bool quitting;
    public void Quit(){
        if(Panel!=null&&!Panel.ConfirmExit())return;
        if(Quick!=null&&Quick.Running&&MessageBox.Show("快捷对话还有任务正在运行。退出星铃会中止全部未完成任务，仍要退出吗？","退出星铃",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        EndPress(false);Player.InterruptWalk();quitting=true;
        if(Quick!=null)Quick.CancelAll();
        if(Mem!=null){Mem.Cancel();Mem.Flush();}if(Panel!=null)Panel.CancelStudy();if(capture!=null)capture.Cancel();if(Talking)Quick.Dismiss();Clock.Stop();Save();HideBubble();Shutdown();
    }
}
}
