using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Starbell {
public partial class Board {
    internal Button feedbackLink;
    internal Border feedbackCard;

    // A native CheckBox keeps tab, space and accessibility behavior. The entire
    // labelled row is clickable, including the short explanation.
    static readonly ControlTemplate feedbackTemplate=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
        <Border Name='Row' Padding='11,10' Background='{TemplateBinding Background}' BorderThickness='1' BorderBrush='Transparent' CornerRadius='9'>
            <DockPanel>
                <Border Name='Track' DockPanel.Dock='Right' Margin='14,0,0,0' Width='36' Height='20' CornerRadius='10' Padding='3' Background='#81949F'>
                    <Ellipse Name='Knob' Fill='White' Width='14' Height='14' HorizontalAlignment='Left'/>
                </Border>
                <ContentPresenter VerticalAlignment='Center'/>
            </DockPanel>
        </Border>
        <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='Track' Property='Background' Value='#087666'/>
                <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='#E5F5F1'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Row' Property='BorderBrush' Value='#087666'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Row' Property='Opacity' Value='0.55'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate>");

    void OpenFeedback(){
        Open(5);
        var card=feedbackCard;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(Current!=5||feedbackCard!=card)return;
            // Open() has a pending ScrollToHome. Use the actual layout, including
            // wrapped connection hints, rather than a fixed pixel offset.
            scroll.ScrollToVerticalOffset(Math.Max(0,card.TranslatePoint(new Point(),content).Y-10));
        }));
    }
    void FeedbackOptions(){
        var rows=Stack();
        var status=T("",13,Green,true);
        string[] labels={"动作联动","快捷对话","任务反馈","日程提醒","专注计时"};
        string[] details={"","AI 回复时结合本轮上下文与可用记忆选择表情和动作。","响应快捷任务、工作台 AI 对话和科研检索。",
            "提醒到点时做出动作，关闭后仍会正常通知。","回应专注的开始和结束，计时期间减少动作。"};
        var states=new[]{D.LinkedMotion,D.ChatMotion,D.TaskMotion,D.PlanMotion,D.FocusMotion};
        Action<bool>[] change={x=>D.LinkedMotion=x,x=>D.ChatMotion=x,x=>D.TaskMotion=x,x=>D.PlanMotion=x,x=>D.FocusMotion=x};
        var switches=new CheckBox[labels.Length];
        Action refresh=()=>{
            int count=switches.Skip(1).Count(s=>s.IsChecked==true);
            status.Text=D.LinkedMotion?"已开启 "+count+" 项":"已关闭，保留分项选择";
            status.Foreground=B(D.LinkedMotion?Green:Muted);
            foreach(var child in switches.Skip(1))child.IsEnabled=D.LinkedMotion;
        };
        for(int i=0;i<labels.Length;i++){
            int index=i;
            var item=switches[i]=Switch(labels[i],states[i],value=>{
                change[index](value);refresh();H.Reactions.OptionsChanged();H.Save();
            });
            item.Template=feedbackTemplate;item.Cursor=Cursors.Hand;
            item.Background=B(i==0?"#DEF3ED":"White");
            AutomationProperties.SetName(item,labels[i]);
            AutomationProperties.SetHelpText(item,i==0?"关闭后保留各项设置。":details[i]);
            if(i==0)item.Content=Pair(T(labels[i],16,Ink,true),status);
            else{
                var title=T(labels[i],14,Ink,true);title.Width=96;
                var line=new DockPanel();line.Children.Add(title);line.Children.Add(T(details[i],13,Muted));
                item.Content=line;
            }
            rows.Children.Add(item);
        }
        refresh();
        feedbackCard=Card(rows,"White",9,14);
        Add(feedbackCard);
    }
    internal bool FeedbackInView(FrameworkElement item){
        var p=item.TranslatePoint(new Point(),scroll);
        return item.ActualWidth>0&&item.ActualHeight>0&&p.X>=-2&&p.Y>=-2&&
            p.X+item.ActualWidth<=scroll.ViewportWidth+2&&p.Y+item.ActualHeight<=scroll.ViewportHeight+2;
    }
}

public static partial class Tests {
    static bool[] FeedbackValues(Data d){
        return new[]{d.LinkedMotion,d.ChatMotion,d.TaskMotion,d.PlanMotion,d.FocusMotion};
    }
    static void FlipFeedback(CheckBox item){
        if(!item.IsEnabled)throw new InvalidOperationException("Disabled feedback option");
        item.IsChecked=item.IsChecked!=true;
        item.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    internal static void CheckFeedbackOptions(Host h,string path){
        if(!h.Check)throw new InvalidOperationException();
        var legacy=Data.Json().Deserialize<Data>(@"{""Look"":2,""PauseMotion"":true,""TouchFeedback"":false}");
        Expect(FeedbackValues(legacy).All(x=>x)&&legacy.PauseMotion&&!legacy.TouchFeedback&&legacy.Look==2,
            "legacy settings enable linked actions without altering existing motion choices");
        var d=h.D;var old=FeedbackValues(d);
        int tab=h.Panel==null?-1:h.Panel.Current;
        try{
            d.LinkedMotion=d.ChatMotion=d.TaskMotion=d.PlanMotion=d.FocusMotion=true;
            h.Open(1);
            var board=h.Panel;
            var view=(FrameworkElement)board.Content;
            var size=new Size(846,450);
            Action layout=()=>{
                view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
                FlushQuickUI();view.UpdateLayout();FlushQuickUI();view.UpdateLayout();
            };
            layout();
            Expect(board.FeedbackInView(board.feedbackLink),"motion preferences link visible at minimum wardrobe size");
            board.feedbackLink.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            layout();
            var card=board.feedbackCard;
            var toggles=((StackPanel)card.Child).Children.OfType<CheckBox>().ToArray();
            Expect(board.Current==5&&toggles.Length==5&&board.FeedbackInView(card)&&toggles.All(t=>board.FeedbackInView(t)),
                "wardrobe link scrolls all five motion controls into view at minimum size");
            int w=(int)Math.Ceiling(card.ActualWidth),height=(int)Math.Ceiling(card.ActualHeight);
            var preview=new Border{Width=w,Height=height,Background=new VisualBrush(card)};
            Render(Theme.Card(preview,Theme.Paper,12),Path.Combine(path,"feedback-settings.png"),w+26,height+26);
            var expected=FeedbackValues(d);
            foreach(int n in new[]{1,2,3,4,1,3}){
                FlipFeedback(toggles[n]);expected[n]=!expected[n];
                Expect(FeedbackValues(Data.Load()).SequenceEqual(expected),"save independent feedback option "+n+" = "+expected[n]);
            }
            FlipFeedback(toggles[0]);expected[0]=false;
            Expect(toggles.Skip(1).All(c=>!c.IsEnabled)&&FeedbackValues(Data.Load()).SequenceEqual(expected),
                "master switch disables controls and retains mixed choices");
            board.Open(5);
            toggles=((StackPanel)board.feedbackCard.Child).Children.OfType<CheckBox>().ToArray();
            Expect(toggles.Select(t=>t.IsChecked==true).SequenceEqual(expected)&&toggles.Skip(1).All(t=>!t.IsEnabled),
                "reopening settings preserves linked action switches");
            FlipFeedback(toggles[0]);expected[0]=true;
            Expect(toggles.All(t=>t.IsEnabled)&&FeedbackValues(Data.Load()).SequenceEqual(expected),
                "re-enabling linked actions restores the individual selection");
        }finally{
            d.LinkedMotion=old[0];d.ChatMotion=old[1];d.TaskMotion=old[2];d.PlanMotion=old[3];d.FocusMotion=old[4];
            h.Reactions.OptionsChanged();h.Save();
            if(tab>=0)h.Panel.Open(tab);
        }
    }
}
}
