using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Starbell {
internal enum Cue {
    None,Hello,Happy,Comfort,Rest,Encourage,Curious,Shy,Listen,Thinking,Reading,Ready,Filed,Question,Error,Cancel,
    Planned,Alarm,Snoozed,Done,FocusStart,Focus,FocusBell,FocusDone,FocusStop
}
public partial class Host {
    ReactionHub reactions;
    internal ReactionHub Reactions {
        get{
            if(reactions==null||reactions.Settings!=D)reactions=new ReactionHub(this);
            return reactions;
        }
    }
}

// UI-thread only. The active owners represent real operations, never queued
// requests. There is one short-lived response, not a queue of old gestures.
internal sealed class ReactionHub {
    readonly Host host;
    internal readonly Data Settings;
    readonly HashSet<object> active=new HashSet<object>();
    readonly HashSet<object> studies=new HashSet<object>();
    readonly Stopwatch watch=Stopwatch.StartNew();
    double simulated,until;
    Cue pulse;
    bool manualClock;
    double Now {get{return manualClock?simulated:watch.Elapsed.TotalSeconds;}}
    internal ReactionHub(Host h){host=h;Settings=h.D;}
    internal void AdvancePreview(double seconds){
        if(!host.Check)return;
        if(!manualClock){simulated=Now;manualClock=true;}
        simulated+=seconds;
    }
    internal void ClearPulse(){pulse=Cue.None;until=0;}
    internal void OptionsChanged(){
        if(!Enabled(pulse))ClearPulse();
        if(!Enabled(Cue.Listen)&&host.Quick!=null)host.Quick.RevokeReactions();
    }
    static readonly string[] labels={
        "","眨眼问好","开心摇摆","轻轻安慰","闭眼小憩","点头打气","好奇探看","害羞回眸","侧耳倾听","思考中","扫读中","回复就绪","归档确认",
        "等待补充","任务出错","已取消","记下日程","到点提醒","延后提醒","完成日程","进入专注","安静陪伴",
        "专注到点","专注完成","停止专注"
    };
    internal static string Label(Cue cue){return labels[(int)cue];}
    internal int ActiveCount {get{return active.Count;}}
    internal Cue Working {get{return studies.Count>0?Cue.Reading:active.Count>0?Cue.Thinking:Cue.None;}}
    internal void Start(object owner,bool research=false){
        if(host.quitting||owner==null)return;
        active.Add(owner);
        if(research)studies.Add(owner);
    }
    internal void End(object owner,Cue outcome){
        if(!active.Remove(owner))return;
        studies.Remove(owner);
        Notify(outcome);
    }
    internal void Finished(QuickJob j){
        Cue result=j.Cancelled?Cue.Cancel:j.Warning?Cue.Error:j.Clarify?Cue.Question:
            j.Plan!=null?(j.Plan.Focus?Cue.FocusStart:Cue.Planned):
            j.Study!=null||j.Note!=null?Cue.Filed:j.Chat?(j.ReplyCue??Cue.Ready):Cue.None;
        if(active.Contains(j))End(j,result);
        else if(j.Cancelled||j.HasReceipt)Notify(result);
    }
    internal bool Enabled(Cue cue){
        if(cue==Cue.None||!Settings.LinkedMotion||Settings.PauseMotion||host.quitting)return false;
        if(cue<=Cue.Listen)return Settings.ChatMotion;
        if(cue<=Cue.Cancel)return Settings.TaskMotion;
        if(cue<=Cue.Done)return Settings.PlanMotion;
        return Settings.FocusMotion;
    }
    internal bool Visible {
        get{return host.Check||host.Pet!=null&&host.Pet.IsVisible;}
    }
    static int Priority(Cue cue){
        if(cue>=Cue.Planned)return 4;
        if(cue==Cue.Error||cue==Cue.Question)return 3;
        return 2;
    }
    internal void Notify(Cue cue){
        if(!Enabled(cue)||!Visible||host.Ringing!=null||host.Pressing||
            host.Player!=null&&host.Player.Sleeping)return;
        if(Settings.Timer!=null&&cue<Cue.Planned)return;
        double now=Now;
        if(pulse!=Cue.None&&until>now&&(pulse==cue||Priority(pulse)>Priority(cue)))return;
        pulse=cue;until=now+1.8;
    }
    internal Cue Current {
        get{
            if(!Settings.LinkedMotion||Settings.PauseMotion||host.quitting||!Visible)return Cue.None;
            if(host.Ringing!=null){
                Cue alarm=host.Ringing.Focus?Cue.FocusBell:Cue.Alarm;
                return Enabled(alarm)?alarm:Cue.None;
            }
            bool focus=Settings.Timer!=null;
            if(pulse!=Cue.None&&Now<until&&Enabled(pulse)&&(!focus||pulse>=Cue.Planned))return pulse;
            if(focus)return Settings.FocusMotion?Cue.Focus:Cue.None;
            return Settings.TaskMotion?Working:Cue.None;
        }
    }
    internal double Remaining {get{return Math.Max(0,until-Now);}}
    internal static bool IsPulse(Cue cue){
        return cue!=Cue.None&&cue!=Cue.Alarm&&cue!=Cue.FocusBell&&cue!=Cue.Focus&&cue!=Cue.Thinking&&cue!=Cue.Reading;
    }
}

internal partial class Animator {
    Cue linked;
    double linkedTime,linkedStrength;
    Motion priorSignal;
    bool blendSignal;
    internal Cue DisplayedCue {get{return Current==Act.Idle?linked:Cue.None;}}
    // Manual poses always win. Short reactions expire in real time even while
    // the pet is hidden, asleep, being dragged or playing a manual animation.
    bool UpdateLinked(double dt){
        var hub=host.Reactions;
        if(host.Check)hub.AdvancePreview(dt);
        Cue requested=hub.Current;
        // Keep an avoidance route intact and let an intentional hover finish.
        if(host.MenuOpen||host.Pressing||(Current!=Act.Idle&&(!Autonomous||trigger==Trigger.Avoid||trigger==Trigger.Hover)))requested=Cue.None;
        if(requested!=Cue.None&&Autonomous)Begin(Act.Idle);
        if(Current!=Act.Idle||!D.LinkedMotion||D.PauseMotion){
            bool changed=linked!=Cue.None;
            linked=Cue.None;linkedStrength=0;blendSignal=false;
            if(changed&&host.Panel!=null)host.Panel.MotionStatus();
            return false;
        }
        if(requested!=linked){
            if(requested==Cue.None)Rest(2);
            blendSignal=linked!=Cue.None&&linkedStrength>.04;
            if(blendSignal)priorSignal=lastPose;
            linked=requested;linkedTime=0;
            if(host.Panel!=null)host.Panel.MotionStatus();
        }
        linkedTime+=dt;
        if(linkedTime>=.18)blendSignal=false;
        if(linked==Cue.None){linkedStrength=0;return false;}
        double weight=Raster.Smooth(linkedTime/.16);
        if(ReactionHub.IsPulse(linked))weight*=Raster.Smooth(hub.Remaining/.36);
        linkedStrength=weight*(Pace<0?.60:1);
        return true;
    }
    void ApplyLinked(ref Motion pose){
        if(linked!=Cue.None&&linkedStrength>0){
            FeedbackPose.Apply(ref pose,linked,linkedTime,linkedStrength);
            if(linked!=Cue.Focus||linkedTime<3.2){
                pose.Signal=linked;pose.SignalAge=linkedTime;pose.SignalWeight=linkedStrength;
            }
        }
        if(blendSignal)pose.ContinueFrom(priorSignal,linkedTime/.18);
    }
}
}
