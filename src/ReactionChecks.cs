using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;

namespace Starbell {
internal partial class Animator {
    internal static void ReactionPicture(Raster r,Rig rig,Cue cue,double t,double weight=1){
        var f=Sample(Act.Idle,t,t,8,1);
        FeedbackPose.Apply(ref f,cue,t,weight);
        f.Signal=cue;f.SignalAge=t;f.SignalWeight=weight;
        PaintPose(r,rig,Act.Idle,t,t,1,f);
    }
    internal Motion PreviewPose {get{return lastPose;}}
}

public static partial class Tests {
    static void CheckReactions(Host h,string path){
        if(!h.Check)throw new InvalidOperationException();
        var original=h.D;var oldPlayer=h.Player;var previous=h.Quick;var oldBoard=h.Panel;
        var memory=h.Mem;var image=h.Sprite.Source;
        var p=h.Pet;double width=p.Width,height=p.Height;
        try{
            var d=h.D=new Data{Size=220,Auto=false,Roam=false,IdleGestures=false,FollowPointer=false,Remember=false,
                KeyFile=Path.Combine(Data.Root,"offline-test-no-key")};
            h.Panel=null;h.Mem=null;h.Quick=null;
            p.Width=d.Size;p.Height=d.Size*1.25;
            var a=h.Player=new Animator(h);a.Begin(Act.Idle);
            var r=h.Reactions;
            Expect(ChatReaction.Decode("hello")==Cue.Hello&&ChatReaction.Decode("comfort")==Cue.Comfort&&
                ChatReaction.Decode("neutral")==Cue.None&&ChatReaction.Decode("shy")==Cue.Shy&&
                ChatReaction.Decode("curious")==Cue.Curious&&ChatReaction.Decode("encourage")==Cue.Encourage,
                "AI chat expression accepts mapped conversational poses");
            Expect(!ChatReaction.Decode("FocusDone").HasValue&&!ChatReaction.Decode("alarm").HasValue&&
                !ChatReaction.Decode(null).HasValue&&!ChatReaction.Decode("1").HasValue,
                "AI chat expression cannot request an operational cue or an arbitrary ID");
            var safe=ChatReply.Read(@"{""reply"":""正文"",""reaction"":""alarm"",""action"":""reminder""}");
            Expect(safe.reply=="正文"&&!ChatReaction.Decode(safe.reaction).HasValue,
                "unrecognized suggestions preserve plain text without activating commands");
            object one=new object(),two=new object();
            r.Start(one);r.Start(two,true);r.Start(two,true);
            Expect(r.ActiveCount==2&&r.Current==Cue.Reading,"linked concurrent owners do not multiply on progress");
            r.End(two,Cue.Filed);r.End(two,Cue.Error);
            Expect(r.Current==Cue.Filed&&r.ActiveCount==1,"linked late completion cannot mask a different active task");
            a.Tick(2.1);a.PreviewFrame();
            Expect(a.DisplayedCue==Cue.Thinking&&a.PreviewPose.Signal==Cue.Thinking,"linked unfinished work resumes after receipt");
            d.TaskMotion=false;r.OptionsChanged();a.Tick(.25);
            Expect(a.DisplayedCue==Cue.None&&r.ActiveCount==1,"linked switching off leaves real work intact");
            d.TaskMotion=true;r.OptionsChanged();a.Tick(.25);
            Expect(a.DisplayedCue==Cue.Thinking,"linked switching back on reflects current work");
            a.PickUp(.5,.13);a.Tick(.3);r.End(one,Cue.Error);a.Tick(2.2);
            Expect(a.Current==Act.Carry&&a.DisplayedCue==Cue.None,"linked outcome never takes over a drag");
            a.PutDown();a.Tick(.8);a.Tick(.2);
            Expect(a.Current==Act.Idle&&a.DisplayedCue==Cue.None,"linked stale errors are not replayed on landing");
            a.Begin(Act.Sleep);r.Notify(Cue.Happy);a.Tick(1);
            Expect(a.Sleeping&&r.Current==Cue.None,"linked response never wakes the sleeping pet");
            a.Begin(Act.Idle);d.PauseMotion=true;r.Notify(Cue.Hello);r.Start(one);
            a.Tick(.3);Expect(a.DisplayedCue==Cue.None,"linked actions respect pause");
            d.PauseMotion=false;a.Tick(.4);r.End(one,Cue.Error);a.Tick(.5);
            Expect(a.DisplayedCue==Cue.Error,"linked error is distinct from success");
            d.LinkedMotion=false;r.OptionsChanged();a.Tick(.1);
            Expect(a.DisplayedCue==Cue.None,"linked master switch stops active response");
            d.LinkedMotion=true;d.ChatMotion=false;r.Notify(Cue.Happy);
            Expect(r.Current==Cue.None,"linked chat switch independent of task switch");
            d.ChatMotion=true;r.Notify(Cue.Comfort);a.Tick(.6);a.PreviewFrame();double turn=Math.Abs(a.PreviewPose.Turn);
            d.ActivityLevel=-1;a.Tick(.01);a.PreviewFrame();
            Expect(turn>.055&&Math.Abs(a.PreviewPose.Turn)<turn*.72,"linked quiet reactions have less movement");
            d.ActivityLevel=0;r.ClearPulse();
            var w=h.Quick=new QuickWindow(h);
            w.TestMessage("十分钟后提醒我复核样本");
            var plan=d.Plans.Single();
            Expect(r.Current==Cue.Planned&&r.ActiveCount==0,"linked local reminder confirmed without an AI job");
            r.Start(one,true);plan.When=DateTime.Now.AddSeconds(-1).Ticks;h.Tick();a.Tick(.31);
            Expect(a.DisplayedCue==Cue.Alarm&&h.Ringing==plan,"linked due reminder takes priority over research");
            r.End(one,Cue.Ready);a.Tick(5.2);a.PreviewFrame();
            Expect(a.DisplayedCue==Cue.Alarm&&a.PreviewPose.Mouth==0,"linked alarm settles while task completion stays quiet");
            d.PlanMotion=false;r.OptionsChanged();a.Tick(.21);
            Expect(h.Ringing==plan&&a.DisplayedCue==Cue.None,"linked reminder switch leaves the alert and data intact");
            d.PlanMotion=true;h.Snooze(plan);Expect(r.Current==Cue.Snoozed,"linked snooze");
            h.Finish(plan);Expect(r.Current==Cue.Done&&plan.Done,"linked plan completion");
            w.Commit(new Intent{action="focus",minutes=15},"");
            var focus=d.Timer;
            Expect(r.Current==Cue.FocusStart&&focus!=null,"linked focus begins after commit");
            r.Start(one);r.Notify(Cue.Hello);a.Tick(2.2);a.PreviewFrame();
            Expect(a.DisplayedCue==Cue.Focus&&a.PreviewPose.Nod>6,"linked quiet focus takes precedence over chat and AI");
            d.FocusMotion=false;r.OptionsChanged();a.Tick(.22);
            Expect(a.DisplayedCue==Cue.None&&d.Timer==focus,"linked focus switch never alters the timer");
            d.FocusMotion=true;focus.When=DateTime.Now.AddSeconds(-1).Ticks;h.Tick();a.Tick(.6);
            Expect(a.DisplayedCue==Cue.FocusBell,"linked focus deadline");
            h.Finish(focus);r.End(one,Cue.Cancel);
            Expect(r.Current==Cue.FocusDone&&d.Timer==null,"linked focus completion wins over unrelated task cancellation");
            r.ClearPulse();a.Tick(.3);
            CheckReactionArt(h,path);
            if(Environment.GetCommandLineArgs().Contains("--feedback-preview"))Demo.Linked(h,path);
        }finally{
            if(h.Ringing!=null)h.HideBubble();
            h.D=original;h.Player=oldPlayer;h.Quick=previous;h.Mem=memory;h.Panel=oldBoard;
            p.Width=width;p.Height=height;h.Sprite.Source=image;original.Save();
        }
    }
    static void CheckReactionArt(Host h,string path){
        var actions=Enum.GetValues(typeof(Cue)).Cast<Cue>().Where(c=>c!=Cue.None).ToArray();
        Expect(actions.All(c=>!String.IsNullOrWhiteSpace(ReactionHub.Label(c)))&&
            actions.Select(ReactionHub.Label).Distinct().Count()==actions.Length,"linked wardrobe identifies every reaction by name");
        double[] at={.63,.63,.64,.64,.73,.64,.74,.62,.86,.34,.42,.51,.67,.99,.58,.41,.46,.64,.64,.56,1.03,.89,.64,.50};
        var grid=new UniformGrid{Columns=8,Rows=3,Background=Theme.B("#EDF3F7")};
        var chat=new UniformGrid{Columns=8,Rows=3,Background=Theme.B("#EFF5F6")};
        var shots=new UniformGrid{Columns=5,Rows=3,Background=Theme.B("#E9F3F3")};
        var frame=new Raster(224);
        for(int i=0;i<3;i++){
            var rig=h.Player.Get(i,Pose.Stand);
            for(int j=0;j<actions.Length;j++){
                var cue=actions[j];bool varied=false;
                string clipped="";
                foreach(double t in new[]{.19,at[j],1.19,1.46}){
                    Animator.ReactionPicture(frame,rig,cue,t);
                    clipped+=Clipping(frame);
                    if(t!=at[j])continue;
                    frame.Publish();var pic=frame.Bitmap.Clone();pic.Freeze();
                    if(i==0)grid.Children.Add(Theme.Picture(pic,240,192));
                    if(cue<=Cue.Listen)chat.Children.Add(Theme.Picture(pic,200,160));
                    if(cue==Cue.Hello||cue==Cue.Reading||cue==Cue.Alarm||cue==Cue.Focus||cue==Cue.FocusDone)
                        shots.Children.Add(Theme.Picture(pic,280,224));
                    var pixels=(uint[])frame.Pixels.Clone();
                    Animator.Paint(frame,rig,Act.Idle,t,t,8,1);
                    varied=!pixels.SequenceEqual(frame.Pixels);
                }
                Expect(clipped==""&&varied,"linked visible pose without edge cuts "+i+" "+cue+" "+clipped);
            }
        }
        Render(grid,Path.Combine(path,"feedback-index.png"),1536,720);
        Render(chat,Path.Combine(path,"chat-expressions.png"),1280,600);
        Render(shots,Path.Combine(path,"feedback-skins.png"),1120,840);
    }
}
}
