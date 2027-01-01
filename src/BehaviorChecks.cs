using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace Starbell {
public static partial class Tests {
    static void CheckBehavior(Host h,string path){
        var d=h.D;
        var p=h.Pet;
        var old=h.Player;
        double originalX=p.Left,originalY=p.Top;
        var area=h.Work();
        double home=area.Left+(area.Width-p.Width)*.5;
        var report=new List<string>{"Simulated 30 min at each activity level, offline, no personal data."};
        d.Roam=d.IdleGestures=true;
        int[] walks=new int[3],gestures=new int[3];
        for(int j=0;j<3;j++){
            d.ActivityLevel=j-1;
            d.X=p.Left=home;
            var player=h.Player=new Animator(h);
            player.Begin(Act.Idle);player.UserPlaced();
            var seen=new List<Act>();var stops=new List<double>();
            bool radius=true,rest=true,quiet=true,stepSizes=false;
            int lastEnd=0;Act prev=Act.Idle;
            for(int i=1;i<=18000;i++){
                player.Tick(.1);
                var now=player.Current;
                if(now!=prev){
                    if(now==Act.Idle){
                        lastEnd=i;
                        if(prev==Act.Walk){
                            walks[j]++;stops.Add(p.Left);
                            radius&=Math.Abs(p.Left-home)<p.Width*(j==0?.92:j==1?1.76:2.45)+1;
                            if(stops.Count==1)rest&=i>750;
                        }
                    }else{
                        rest&=i-lastEnd>=59;
                        if(now!=Act.Walk)seen.Add(now);
                        if(now==Act.Armor||j==0&&(now==Act.Leap||now==Act.Breeze||now==Act.Chase||now==Act.Sway))quiet=false;
                    }
                    prev=now;
                }
            }
            var journeys=new HashSet<int>();
            double last=home;
            foreach(double x in stops){journeys.Add((int)Math.Round(Math.Abs(x-last)/10));last=x;}
            stepSizes=journeys.Count>=2;
            bool variety=seen.Count>=3;
            for(int i=1;i<seen.Count;i++)variety&=seen[i]!=seen[i-1]&&(i<2||seen[i]!=seen[i-2]);
            gestures[j]=seen.Count;
            Expect(variety&&quiet,"two-action memory, no unsolicited armor or distracting study effects "+j);
            Expect(radius&&rest&&stepSizes,"bounded variable trips, post-action rest and no instant walk after drag "+j);
            report.Add(player.Mode+"  walks="+walks[j]+"   ambient gestures="+gestures[j]+"   distinct="+seen.Distinct().Count()+"   route lengths (10px bins)="+journeys.Count);
        }
        Expect(walks[0]<walks[1]&&walks[1]<walks[2],"walk frequency responds to pace");
        Expect(gestures[0]<gestures[1]&&gestures[1]<gestures[2],"ambient frequency responds to pace");
        d.X=p.Left=home;d.ActivityLevel=0;
        var bot=h.Player=new Animator(h);bot.Begin(Act.Idle);
        h.MenuOpen=true;bot.Tick(200);h.MenuOpen=false;
        bot.Tick(.05);Expect(bot.Current==Act.Idle,"no backlog on menu dismissal");
        h.Say("test",null);bot.Tick(140);h.HideBubble();bot.Tick(.1);Expect(bot.Current==Act.Idle,"no backlog on reminder dismissal");
        var plan=new Plan{Title="test",Focus=true,When=DateTime.Now.AddMinutes(5).Ticks};d.Plans.Add(plan);
        bot.Tick(600);d.Plans.Remove(plan);bot.Tick(8);
        Expect(bot.Current==Act.Idle,"timer suppresses motion with a grace period");
        d.PauseMotion=true;bot.StopOptional();bot.Tick(200);
        Expect(bot.Current==Act.Idle,"pause stops autonomous actions");
        bot.Begin(Act.Look);bot.Tick(.9);Expect(bot.Current==Act.Look,"manual pose still plays under pause");
        d.PauseMotion=false;bot.Begin(Act.Idle);
        bot.GoTo(home+75);bot.Tick(.62);
        d.Roam=false;bot.StopOptional();
        Expect(!bot.Moving&&p.Left>home&&p.Left<home+75,"disable walk interrupts a trip");
        d.Roam=true;d.Sampling=true;d.Avoid=true;d.Pace=true;d.LogActivity=false;
        d.X=p.Left=area.Left+area.Width*.14;d.Y=p.Top=area.Top+area.Height*.68;
        double blocked=p.Left;
        bot=h.Player=new Animator(h);bot.Begin(Act.Idle);
        var scene=new Scene{Result=new Finding{important=new[]{9},category="论文阅读"}};
        h.Accept(scene,DateTime.Now,area,p.Left,p.Top);
        Expect(bot.Pace<0,"research scene reduces pace");
        for(int i=0;i<200;i++)bot.Tick(.1);
        Expect(!bot.Moving&&p.Left>blocked&&p.Left+.6>=area.Left+area.Width*.25,"deferred avoidance completes on a single route");
        double safe=p.Left;bot.UserPlaced();h.Accept(scene,DateTime.Now,area,safe,p.Top);
        bot.Tick(15);Expect(!bot.Moving&&p.Left==safe,"placing pet inhibits automatic relocation");
        h.PauseScreen();d.LogActivity=true;
        bot=h.Player=new Animator(h);bot.Begin(Act.Idle);bot.Tick(30);
        bot.Begin(Act.Wink);bot.Tick(.3);
        bot.React(.41,.12);Expect(bot.Current==Act.Pat,"direct interaction preempts a gesture");
        Motion previous=Animator.Sample(Act.Wink,.3,.3,8,1);
        Motion fresh=Animator.Sample(Act.Pat,.3,0,8,-1);
        fresh.ContinueFrom(previous,0);
        Expect(Math.Abs(previous.Turn-fresh.Turn)<.0001&&previous.RightEye==fresh.RightEye,"same rig interruption starts from last expression");
        h.Player=old;d.X=p.Left=originalX;d.Y=p.Top=originalY;
        d.ActivityLevel=0;old.Select();
        File.WriteAllLines(Path.Combine(path,"behavior.txt"),report);
        if(Environment.GetCommandLineArgs().Contains("--motion-preview"))Demo.Movement(h,path);
    }
}
}