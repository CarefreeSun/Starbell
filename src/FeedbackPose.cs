using System;

namespace Starbell {
// Standing reactions use the same joints on all three outfits. All timing is
// relative to the event, so no extra animation clock or per-frame state is needed.
internal static class FeedbackPose {
    const double Smile=18.0/14;

    static double Beat(double t,double start,double peak,double end){
        return Gestures.Hold(t,start,peak,peak,end);
    }
    static void Dip(ref Motion m,double depth){
        m.Nod+=26*depth;
        m.Knees+=13*depth;
        m.Bend+=5*depth;
        m.Breath-=.23*depth;
    }
    // The shoulders shift after the head. Hair and hems trail the change in load.
    static void Tilt(ref Motion m,double head,double weight){
        m.Turn+=.123*head;
        m.Lean+=33*weight;
        m.Wind+=21*(weight-head);
    }
    // Short fixations along a line of text and a faster return at the margin.
    // Both value and slope agree at the loop boundary.
    static double Scan(double t){
        double u=t%2.92;
        return -1+.64*Gestures.Ease(u,.33,.52)+.78*Gestures.Ease(u,1.06,1.24)
            +.58*Gestures.Ease(u,1.92,2.11)-2*Gestures.Ease(u,2.58,2.84);
    }
    static void Bell(ref Motion m,double t,bool finished){
        // Two calls for attention, then a quiet waiting pose even if the
        // reminder remains open for a long time.
        double call=Beat(t,0,.31,.82)+.63*Beat(t,.83,1.15,1.74);
        double settle=1-Gestures.Ease(t,1.39,2.48);
        double look=Gestures.Hold(t,.02,.21,.8,1.28);
        m.Gaze=3+13*look;m.GazeY=-2-8*look;
        m.Nod=-3-13*call+7*Beat(t,.49,.74,1.04);
        m.Breath=.32*call;
        Tilt(ref m,.21+.57*look,.15+.55*Gestures.Hold(t,.15,.49,.89,1.47));
        if(finished){
            m.LeftEye=m.RightEye=Smile*Gestures.Hold(t,.49,.7,1.16,1.44);
            m.Mouth=.74*settle;m.Blush=.18+.58*settle;
            m.Knees=16*Beat(t,.34,.58,.96)+9*Beat(t,1.19,1.45,1.82);
        }else{
            m.Mouth=-(.32*settle+.38*call);
            m.Turn+=.055*settle*Math.Sin(10.4*t);
        }
    }
    internal static void Apply(ref Motion f,Cue cue,double t,double strength){
        if(cue==Cue.None||strength<=0)return;
        var m=new Motion();
        double attention=.52;
        double a,b;
        switch(cue){
        case Cue.Hello:
            // A small curtsy opens into a one-eyed greeting.
            Dip(ref m,.72*Beat(t,.01,.29,.64));
            Tilt(ref m,Gestures.Hold(t,.22,.55,.91,1.34),Gestures.Hold(t,.31,.68,.96,1.43));
            m.RightEye=Smile*Gestures.Hold(t,.28,.44,.78,1.01);
            m.Blush=.66;m.Mouth=.71*Gestures.Hold(t,.18,.43,1.05,1.42);
            break;
        case Cue.Happy:
            a=Math.Sin(5.6*t-.19);b=Math.Sin(5.6*t-.86);
            Tilt(ref m,.87*a,.96*b);
            m.Knees=11+10*Math.Cos(11.2*t);m.Bend=6;
            m.LeftEye=m.RightEye=Smile*Gestures.Hold(t,.09,.26,.97,1.29);
            m.Mouth=.82+.09*a;m.Blush=.93;
            break;
        case Cue.Comfort:
            Tilt(ref m,-.74*Gestures.Ease(t,0,.54),-.57*Gestures.Ease(t,.1,.7));
            Dip(ref m,.64*Beat(t,.16,.67,1.38));
            m.LeftEye=m.RightEye=Smile*Gestures.Hold(t,.27,.55,.93,1.21);
            m.Mouth=.43;m.Blush=.72;
            break;
        case Cue.Rest:
            a=Gestures.Hold(t,.03,.48,.73,1.38);
            m.Breath=.98*a-.42*Beat(t,.78,1.22,1.66);
            m.Nod=-13*a+13*Beat(t,.86,1.32,1.74);
            m.LeftEye=m.RightEye=Gestures.Hold(t,.1,.36,1.16,1.51);
            m.Mouth=-.41*Gestures.Hold(t,.59,.88,1.19,1.49);
            m.Blush=.25;
            break;
        case Cue.Listen:
            Tilt(ref m,-.93*Gestures.Ease(t,.05,.44),-.83*Gestures.Ease(t,.14,.64));
            m.Gaze=6;m.Nod=-8+15*Beat(t,.68,.91,1.24);
            m.Blush=.29;m.Mouth=-.32*Beat(t,.23,.51,.89);
            attention=.32;
            break;
        case Cue.Encourage:
            // Draw a breath, nod firmly, then straighten and meet the user's gaze.
            a=Beat(t,.16,.41,.72);
            b=Beat(t,.43,.73,1.17);
            Dip(ref m,1.08*a+.44*Beat(t,.84,1.04,1.34));
            m.Breath+=.42*Beat(t,0,.19,.42)+.72*b;
            m.Nod-=10*b;
            Tilt(ref m,-.45*b,-.39*Beat(t,.48,.8,1.24));
            m.LeftEye=m.RightEye=Gestures.Hold(t,.21,.33,.42,.55);
            m.Mouth=.84*Gestures.Hold(t,.37,.61,.94,1.44);m.Blush=.46;
            attention=.25;
            break;
        case Cue.Curious:
            // The eyes move first. The head leads the shoulders into the tilt.
            a=Gestures.Hold(t,.02,.21,.72,1.1);
            b=Gestures.Hold(t,.1,.55,.92,1.44);
            m.Gaze=15*a;m.GazeY=-9*a;
            Tilt(ref m,-1.22*b+.24*Beat(t,.97,1.27,1.55),-.76*Gestures.Hold(t,.25,.69,1.04,1.55));
            m.Nod=-11*b+9*Beat(t,.86,1.14,1.48);
            m.Mouth=-.52*Gestures.Hold(t,.18,.45,.76,1.09)+.39*Beat(t,.98,1.28,1.59);
            attention=.91;
            break;
        case Cue.Shy:
            // Look away, tuck the chin, then peek back before standing upright.
            a=Gestures.Hold(t,.03,.26,.88,1.26);
            b=Gestures.Hold(t,.19,.65,.97,1.5);
            m.Gaze=-14*a;m.GazeY=9*a-5*Beat(t,1,1.24,1.51);
            Dip(ref m,.92*b);
            Tilt(ref m,.84*b,.63*Gestures.Hold(t,.28,.73,1.1,1.57));
            m.LeftEye=m.RightEye=Gestures.Hold(t,.39,.52,.77,.97);
            m.Blush=Gestures.Hold(t,.05,.38,1.21,1.69);
            m.Mouth=.39*Gestures.Hold(t,.53,.88,1.18,1.52);
            attention=.87;
            break;
        case Cue.Thinking:
            // Glance towards the indicator at upper right, then look back
            // towards the user. The smaller weight shifts have a slower cycle.
            a=Gestures.Hold(t%6.7,.03,.31,2.36,2.91)+.58*Gestures.Hold(t%6.7,4.17,4.46,5.03,5.6);
            b=Gestures.Hold(t%6.7,.17,.78,2.47,3.26);
            m.Gaze=2+13*a;m.GazeY=-3-7*a;
            m.Nod=-4-7*b;
            Tilt(ref m,.43+.32*b,.38+.19*Math.Sin(t*1.32));
            m.Mouth=-.38*Gestures.Hold(t%6.7,.26,.61,1.44,2.17);
            attention=.88;
            break;
        case Cue.Reading:
            m.Gaze=13*Scan(t);m.GazeY=8+2*Math.Sin(t*1.21);
            m.Nod=14+3*Math.Sin(t*1.42);
            m.Turn=.039*Scan(Math.Max(0,t-.17));
            m.Lean=4*Math.Sin(t*1.1);m.Knees=4;
            attention=.95;
            break;
        case Cue.Ready:
            a=Beat(t,.06,.32,.91);
            m.Breath=.57*a;m.Nod=-14*a;
            Tilt(ref m,.56*Gestures.Ease(t,.12,.54),.72*Gestures.Ease(t,.19,.64));
            m.Mouth=.58;m.Blush=.48;
            m.Gaze=10*a;m.GazeY=-7*a;
            break;
        case Cue.Filed:
            Dip(ref m,Gestures.Hold(t,.11,.45,.58,1.04)-.18*Beat(t,.93,1.16,1.48));
            m.LeftEye=m.RightEye=Gestures.Hold(t,.2,.37,.59,.82);
            m.Turn=-.055;m.Blush=.44;m.Mouth=.46*Gestures.Ease(t,.27,.66);
            break;
        case Cue.Question:
            a=Gestures.Ease(t,.07,.47);
            Tilt(ref m,1.2*a-.29*Beat(t,.73,.99,1.37),.95*Gestures.Ease(t,.19,.65));
            m.Gaze=13;m.GazeY=-9;m.Nod=-11*a;m.Mouth=-.61;
            attention=.91;
            break;
        case Cue.Error:
            // A restrained double take followed by an apologetic bow.
            a=1-Gestures.Ease(t,.62,1.18);
            Tilt(ref m,.75*Math.Sin(9*t)*a,.52*Math.Sin(9*t-.78)*a);
            Dip(ref m,.78*Beat(t,.61,1.03,1.62));
            m.LeftEye=m.RightEye=Gestures.Hold(t,.72,.91,1.05,1.25);
            m.Mouth=-.58;m.Blush=.28;
            break;
        case Cue.Cancel:
            a=Gestures.Hold(t,.09,.39,.64,1.22);
            m.Gaze=-11*a;m.GazeY=6*a;
            m.Turn=-.064*a;m.Lean=-18*Beat(t,.14,.62,1.35);
            m.Breath=-.37*a;m.Nod=10*a;
            break;
        case Cue.Planned:
            a=Beat(t,.07,.4,.72);b=Beat(t,.68,.92,1.27);
            Dip(ref m,.92*a+.63*b);
            m.Gaze=13*a;m.GazeY=10*a;
            m.Turn=.072*(a+b);m.Lean=14*(a+b);
            m.Mouth=.55*Gestures.Ease(t,.25,.79);m.Blush=.41;
            break;
        case Cue.Alarm:
        case Cue.FocusBell:
            Bell(ref m,t,cue==Cue.FocusBell);attention=.86;
            break;
        case Cue.Snoozed:
            a=Gestures.Hold(t,.13,.62,.96,1.54);
            Dip(ref m,1.07*a);
            Tilt(ref m,-.77*a,-.57*Beat(t,.2,.84,1.62));
            m.LeftEye=m.RightEye=Gestures.Hold(t,.11,.44,.96,1.32);
            m.Mouth=-.35*a;
            break;
        case Cue.Done:
            Dip(ref m,.82*Beat(t,.04,.3,.56));
            Tilt(ref m,-.99*Gestures.Hold(t,.2,.53,.91,1.38),-.88*Beat(t,.28,.69,1.52));
            m.LeftEye=Smile*Gestures.Hold(t,.22,.42,.88,1.12);
            m.Blush=.84;m.Mouth=.75;m.Breath+=.42*Beat(t,.37,.67,1.08);
            break;
        case Cue.FocusStart:
            m.Breath=.54*Beat(t,0,.26,.58);
            Dip(ref m,1.06*Beat(t,.26,.58,1.07));
            m.GazeY=9*Gestures.Ease(t,.34,.74);
            m.LeftEye=m.RightEye=Gestures.Hold(t,.19,.33,.51,.72);
            attention=.95;
            break;
        case Cue.Focus:
            m.GazeY=6;m.Gaze=3*Math.Sin(t*.58);
            m.Nod=9;m.Turn=-.023;m.Lean=-4;
            attention=.9;
            break;
        case Cue.FocusDone:
            Dip(ref m,.98*Beat(t,.04,.27,.57)+.69*Beat(t,.73,.98,1.32));
            a=Beat(t,.29,.63,.95);
            m.Breath+=.72*a;m.Nod-=10*a;
            m.LeftEye=m.RightEye=Smile*Gestures.Hold(t,.19,.41,1.03,1.29);
            m.Mouth=.86;m.Blush=.88;
            break;
        case Cue.FocusStop:
            a=Gestures.Hold(t,.07,.47,.86,1.54);
            m.LeftEye=m.RightEye=Gestures.Hold(t,.09,.3,.59,.88);
            m.Breath=-.58*a;m.Nod=10*a;m.Lean=11*a;
            m.Turn=.073*a;m.Mouth=-.31*a;
            break;
        default:
            return;
        }
        // Blend out only the amount of cursor tracking needed for this glance.
        // The underlying breath clock, normal blink and both feet are untouched.
        double k=Math.Min(1,strength);
        f.Gaze+=k*(m.Gaze-attention*f.Gaze);
        f.GazeY+=k*(m.GazeY-attention*f.GazeY);
        f.Turn+=k*(m.Turn-attention*f.Turn);
        f.Lean+=k*(m.Lean-attention*f.Lean);
        f.Nod+=k*(m.Nod-attention*f.Nod);
        f.Knees+=k*m.Knees;f.Bend+=k*m.Bend;
        f.Wind+=k*m.Wind;f.Breath+=k*m.Breath;
        f.LeftEye=Math.Max(f.LeftEye,k*m.LeftEye);
        f.RightEye=Math.Max(f.RightEye,k*m.RightEye);
        f.Blush+=k*m.Blush;f.Mouth+=k*m.Mouth;
    }
}
}
