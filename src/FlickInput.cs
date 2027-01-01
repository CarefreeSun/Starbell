using System;
using System.Collections.Generic;
using System.Windows;

namespace Starbell {
// Measure the hand in desktop DIPs, independently of character size and render
// rate. Times are relative unsigned millisecond stamps so TickCount may wrap.
internal sealed class FlickInput {
    struct Sample {internal Point Point;internal uint Time;}
    readonly List<Sample> recent=new List<Sample>(128);
    int began;
    internal static double Threshold(double size){return 520;}

    internal void Start(Point p,int time){
        began=time;recent.Clear();Add(p,time);
    }
    internal void Add(Point p,int time){
        uint now=unchecked((uint)(time-began));
        if(recent.Count>0){
            var last=recent[recent.Count-1];
            if(now<last.Time||last.Point==p)return;
            if(now==last.Time)recent.RemoveAt(recent.Count-1);
        }
        while(recent.Count>0&&now-recent[0].Time>120)recent.RemoveAt(0);
        recent.Add(new Sample{Point=p,Time=now});
    }

    // Interpolate the start of each observation window. A coalesced mouse
    // event spanning the boundary should not change the measured speed.
    Vector Speed(int end,uint window){
        var last=recent[end];
        int i=end-1;
        while(i>0&&last.Time-recent[i].Time<window)i--;
        var first=recent[i];
        uint span=last.Time-first.Time;
        if(span<=window)return (last.Point-first.Point)*(1000.0/span);
        var next=recent[i+1];
        var at=first.Point+(next.Point-first.Point)*((double)(span-window)/(next.Time-first.Time));
        return (last.Point-at)*(1000.0/window);
    }

    internal bool Release(int time,double size,out Vector velocity,int sensitivity=1){
        velocity=new Vector();
        int end=recent.Count-1;
        if(end<1)return false;
        uint now=unchecked((uint)(time-began));
        double threshold=sensitivity==0?360:sensitivity==2?820:Threshold(size);
        int grace=sensitivity==0?78:sensitivity==2?50:68;
        // Ignore a couple of pixels of button-up jitter. A stationary hand
        // must not regain its old momentum from one late mouse message.
        var tip=recent[end].Point;
        while(end>1&&(tip-recent[end-1].Point).LengthSquared<=4)end--;
        var last=recent[end];
        if(now<last.Time||now-last.Time>grace)return false;
        int start=end-1;
        while(start>0&&last.Time-recent[start].Time<76)start--;
        double ms=last.Time-recent[start].Time;
        Vector delta=last.Point-recent[start].Point;
        double length=delta.Length;
        if(ms<8||length<(sensitivity==0?14:sensitivity==2?32:20))return false;
        if(start==end-1){
            // During a busy frame, down and up may be the only usable points.
            // Require a confident flick and rule out pointer discontinuities.
            double speed=length*1000/ms;
            if(length<(sensitivity==0?30:sensitivity==2?55:38)||
                speed<threshold*1.45||speed>6500)return false;
            velocity=delta*(1000/ms);return true;
        }
        double distance=0,largest=0,largestTime=0;
        for(int i=start+1;i<=end;i++){
            double step=(recent[i].Point-recent[i-1].Point).Length;
            distance+=step;
            if(step>largest){largest=step;largestTime=recent[i].Time-recent[i-1].Time;}
        }
        if(length<distance*.60||largest>distance*.70&&largest>9*largestTime)return false;
        // Measure only moving samples, then gate on release age separately.
        // The shorter window follows a late acceleration. A real deceleration
        // or a reversal near the release still means "put her here".
        var tail=Speed(end,32);
        var broad=Speed(end,76);
        if(Vector.Multiply(tail,delta)<length*threshold*.50||
            Vector.Multiply(Speed(end,16),delta)<length*threshold*.38)return false;
        var estimate=.64*tail+.36*broad;
        if(estimate.Length<threshold||estimate.Length>7500)return false;
        velocity=estimate;
        return true;
    }
}
}
