using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Forms=System.Windows.Forms;

namespace Starbell {
// A separate, non-activating surface follows the pet. It owns no task and
// never replaces the ordinary greeting / alarm window.
internal sealed class QuickNotice:Theme {
    readonly TextBlock heading=T("",13,Green,true),time=T("",12,Green,true),link=T("",12,Muted);
    readonly TextBlock latest=T("",12,Green,true);
    readonly ProgressBar progress=new ProgressBar{Height=3,Foreground=B(Green),Background=B("#CFEEE6"),BorderThickness=new Thickness(0)};
    readonly Border card;
    internal QuickNotice(Action open){
        Title="星铃 · 任务状态";Width=208;SizeToContent=SizeToContent.Height;
        ShowActivated=false;ShowInTaskbar=false;WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        Cursor=Cursors.Hand;
        var arrow=T("›",17,Green,true);
        latest.Visibility=Visibility.Collapsed;
        card=Card(Stack(Pair(heading,Gap(time,0,0,0,4)),Gap(progress,6),Gap(latest,6),Gap(Pair(link,arrow),3)),"White",11,13);
        card.Padding=new Thickness(12,9,12,6);
        Content=card;
        MouseLeftButtonUp+=(s,e)=>{e.Handled=true;open();};
    }
    internal static string Counts(QuickWindow quick){
        if(!quick.Running)return quick.UnreadCount+" 条未读";
        return "执行 "+quick.ActiveCount+"   等待 "+quick.WaitingCount+"   未读 "+quick.UnreadCount;
    }
    internal void Update(QuickWindow quick){Update(quick,false);}
    internal void Update(QuickWindow quick,bool recent){
        bool running=quick.Running;
        string text=running?(string.IsNullOrEmpty(quick.Stage)?"等待执行":quick.Stage):quick.Outcome;
        if(heading.Text!=text){
            heading.Text=text;
            bool warning=!running&&quick.Warning;
            heading.Foreground=B(warning?"#AC4937":Green);
            card.BorderBrush=B(warning?"#E6C2B5":"#85C8BB");
        }
        time.Text=quick.Duration;
        link.Text=running?Counts(quick):"查看结果  ·  "+Counts(quick);
        // Never replace another task's progress with a newly finished receipt.
        latest.Visibility=running&&recent&&quick.Unread?Visibility.Visible:Visibility.Collapsed;
        if(latest.Visibility==Visibility.Visible&&latest.Text!=quick.Outcome){
            latest.Text=quick.Outcome;
            latest.Foreground=B(quick.Warning?"#AC4937":Green);
        }
        quick.MirrorProgress(progress);
        progress.Visibility=running?Visibility.Visible:Visibility.Collapsed;
    }
    internal void Anchor(Host h){
        var pet=h.Pet;
        var area=h.Work();
        double height=ActualHeight>0?ActualHeight:76;
        double x=pet.Left+(pet.Width-Width)/2,y=pet.Top-height-4;
        if(y<area.Top)y=pet.Top+pet.Height+4;
        Left=Math.Max(area.Left,Math.Min(area.Right-Width,x));
        Top=Math.Max(area.Top,Math.Min(area.Bottom-height,y));
    }
}

public partial class Host {
    QuickNotice notice;
    Forms.ToolStripItem quickMenu;
    readonly Stopwatch receiptAge=new Stopwatch();
    int notifiedVersion=-1;
    internal bool HasQuickStatus {get{return Quick!=null&&(Quick.Running||Quick.Unread);}}
    internal bool AllowQuickNotice {get{return HasQuickStatus&&D.QuickNotify&&!Talking&&Bubble==null&&!drag&&(Player==null||!Player.Flying);}}
    string QuickLabel {
        get{
            if(!HasQuickStatus)return "快捷对话";
            string status=Quick.Running?"查看进度 · "+Quick.Stage+"  "+Quick.Duration:"查看结果 · "+Quick.Outcome;
            return status+"  ·  "+QuickNotice.Counts(Quick);
        }
    }
    void BindQuickStatus(Forms.ContextMenuStrip menu){
        quickMenu=menu.Items.Add("快捷对话",null,(s,e)=>OpenQuick());
        Tray.BalloonTipClicked+=(s,e)=>{if(HasQuickStatus)OpenQuick();};
        Pet.LocationChanged+=(s,e)=>{if(notice!=null&&notice.IsVisible)notice.Anchor(this);};
        Pet.IsVisibleChanged+=(s,e)=>QuickStatus();
    }
    internal void QuickStatus(){
        if(quitting||Tray==null||quickMenu==null)return;
        string label=QuickLabel;
        if(quickMenu.Text!=label)quickMenu.Text=label;
        string tip=(Active?"星铃 · 屏幕分析已开启":"星铃 · 流萤")+(HasQuickStatus?"\n"+label:"");
        // The .NET Framework NotifyIcon tooltip is limited to 63 characters.
        if(tip.Length>63)tip=tip.Substring(0,62)+"…";
        if(Tray.Text!=tip)Tray.Text=tip;
        bool show=AllowQuickNotice;
        if(!HasQuickStatus||!Quick.Unread){
            notifiedVersion=-1;receiptAge.Reset();
        }else if(show&&notifiedVersion!=Quick.CompletionVersion){
            // Defer while an alarm is visible. Each completion starts a fresh
            // interval, even when a different job is still running.
            notifiedVersion=Quick.CompletionVersion;receiptAge.Restart();
            if(!Check&&!Pet.IsVisible){
                Tray.ShowBalloonTip(7000,"星铃 · 快捷对话",Quick.Outcome+"。"+QuickNotice.Counts(Quick)+"，点击查看结果。",
                    Quick.Warning?Forms.ToolTipIcon.Warning:Forms.ToolTipIcon.Info);
            }
        }
        show=show&&Pet.IsVisible&&(Quick.Running||receiptAge.Elapsed.TotalSeconds<12);
        if(!show){
            if(notice!=null&&notice.IsVisible)notice.Hide();
            return;
        }
        if(notice==null){
            notice=new QuickNotice(OpenQuick);
            if(Check){notice.Opacity=0;notice.IsHitTestVisible=false;}
            notice.Closing+=(s,e)=>{if(!quitting){notice=null;}};
            notice.SizeChanged+=(s,e)=>{if(notice!=null&&notice.IsVisible)notice.Anchor(this);};
        }
        notice.Update(Quick,receiptAge.IsRunning&&receiptAge.Elapsed.TotalSeconds<5);
        notice.Topmost=Pet.Topmost;
        if(!notice.IsVisible){notice.Anchor(this);notice.Show();}
        notice.Anchor(this);
    }
}
}
