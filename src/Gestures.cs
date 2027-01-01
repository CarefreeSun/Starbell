using System;
using System.IO;
using System.Windows;

namespace Starbell {
public partial class Host {
    internal void ChooseArmor(bool reset=false){
        string path=Raster.ArmorFile;
        try{
            if(reset){
                if(File.Exists(path))File.Move(path,path+"."+DateTime.Now.Ticks+".bak");
            }else{
                var f=new Microsoft.Win32.OpenFileDialog{Title="导入变身形态 · 请选择透明全身 PNG",Filter="透明立绘|*.png"};
                if(f.ShowDialog()!=true)return;
                var pic=Theme.ReadPic(f.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pic));
                using(var stream=File.Create(path+".tmp"))encoder.Save(stream);
                if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
            }
            Raster.LoadArmor();Play(Act.Armor);if(Panel!=null)Panel.Open(1);
        }catch{MessageBox.Show("无法更换装甲。请检查图片和目录写入权限。","星铃");}
    }
}
internal static class Gestures {
    internal static readonly Act[] Manual={Act.Pat,Act.Wink,Act.Leap,Act.Bow,Act.Ponder,Act.Doze,Act.Chase,Act.Breeze,Act.Armor,Act.Look,Act.Sway,Act.Nod};
    internal static readonly string[] Names={"自然呼吸","眨眼","深呼吸","散步中","招手","睡眠中","阅读","自定义",
        "摸摸头","俏皮眨眼","雀跃","鞠躬","歪头思考","打哈欠","追逐萤光","风起","装甲变身","落地","左右张望","轻轻摇摆","点头回应","指尖萤光","被拎起","飞行中"};
    static readonly double[] lengths={1.84,1.36,1.56,2.36,2.65,3.58,4.36,3.72,6.4,.68,3.66,3.92,1.87,3.24};
    internal static double Duration(Act a){return a==Act.Carry||a==Act.Flight?double.PositiveInfinity:lengths[(int)a-(int)Act.Pat];}
    internal static double Ease(double x,double a,double b){return Raster.Smooth((x-a)/(b-a));}
    internal static double Hold(double x,double a,double b,double c,double d){return Ease(x,a,b)*(1-Ease(x,c,d));}
    internal static double BugX(double t){return 435*Math.Cos(t*1.55-.24);}
    internal static double BugY(double t){return 300+180*Math.Cos(t*3.1+.7)-58*Math.Sin(4*t);}
    internal static void PoseAt(ref Motion f,Act act,double t,int dir){
        double k=Hold(t,0,.3,Duration(act)-.42,Duration(act)),happy=18.0/14;
        double p=0;
        if(act==Act.Pat){
            p=Hold(t,0,.22,1.05,1.68);
            f.Nod=30*p+12*k*Math.Sin(8*t);f.Turn=dir*(.125*p+.053*k*Math.Sin(6*t));
            f.Lean=dir*25*p;f.Knees=23*Math.Sin(6*t)*k;f.Blush=k;
            f.LeftEye=f.RightEye=happy*Hold(t,.015,.16,1.21,1.46);
            f.Mouth=.7*p;f.Wind=-dir*18*k*Math.Sin(6*t-.5);
        }else if(act==Act.Wink){
            p=Hold(t,0,.23,.7,1.26);
            f.Turn=dir*.14*p;f.Lean=dir*36*p;f.Blush=k;f.Gaze=dir*7*p;
            double wink=happy*Hold(t,.04,.17,.65,.87);
            if(dir<0)f.LeftEye=wink;else f.RightEye=wink;
            f.Mouth=.74*p;
        }else if(act==Act.Leap){
            double flight=(t-.24)/.56;
            f.Jump=flight>0&&flight<1?54*4*flight*(1-flight):0;
            f.Knees=51*Hold(t,0,.17,.17,.26)+42*Hold(t,.76,.90,.90,1.18)-9*Hold(t,1.06,1.24,1.24,1.51);
            f.Turn=-dir*.086*k*Math.Sin(4*t);f.Nod=13*k*Math.Cos(7*t);
            f.LeftEye=f.RightEye=happy*Hold(t,.12,.28,.85,1.08);f.Blush=k;f.Mouth=k;
            f.Wind=dir*27*k*Math.Sin(6*t);f.Breath=.4*k;
            f.Bend=12*k*Math.Sin(5*t);f.Lift=dir*37*Hold(t,.26,.49,.55,.77);
        }else if(act==Act.Bow){
            p=Hold(t,.08,.69,1.25,2.13);
            f.Nod=49*p;f.Knees=39*p;f.Breath=-1.5*p;f.Turn=-.038*p;
            f.LeftEye=f.RightEye=Hold(t,.16,.34,1.54,1.84);f.Blush=.65*p;
            f.Wind=-12*Math.Sin(t*4.2)*k;f.Bend=14*p;
        }else if(act==Act.Ponder){
            p=Hold(t,.12,.66,1.69,2.45);
            f.Gaze=dir*14*Hold(t,0,.23,1.6,2.12);f.Nod=-16*p;
            f.Turn=dir*(.185*p-.032*Math.Sin(6*t)*k);
            f.Lean=dir*36*p;f.Mouth=-.52*p;
            f.LeftEye=f.RightEye=Hold(t,1.46,1.58,1.63,1.74);
        }else if(act==Act.Doze){
            p=Hold(t,.22,1.14,1.87,2.69);
            f.LeftEye=f.RightEye=Hold(t,.05,.96,2.29,2.81);
            f.Mouth=-p;f.Turn=dir*.092*p;f.Nod=-31*p+34*Hold(t,1.93,2.45,2.45,3.32);
            f.Breath=1.45*p;f.Knees=-12*p;f.Blush=.5*k;
        }else if(act==Act.Glimmer){
            Glimmer.Pose(ref f,t,dir);
        }else if(act==Act.Chase){
            double x=dir*BugX(t-.055),y=BugY(t-.055);
            f.Gaze=18*x/435*k;f.GazeY=13*Math.Tanh((y-416)/184)*k;f.Lean=.10*dir*BugX(t-.24)*k;
            f.Turn=.00029*dir*BugX(t-.12)*k;f.Nod=.09*(BugY(t-.16)-370)*k;
            f.Mouth=-.46*k;f.Wind=-16*k*Math.Sin(t*1.55);
        }else if(act==Act.Breeze){
            p=Hold(t,.08,.9,2.38,3.65);
            f.Turn=dir*.068*p;f.Nod=-22*p;f.Breath=1.12*p;
            f.Wind=dir*(42+8*Math.Sin(t*6))*p;f.Lean=-dir*21*p;
            f.LeftEye=f.RightEye=Hold(t,.59,.85,2.24,2.59);f.Blush=.56*p;
        }else if(act==Act.Armor){
            p=Hold(t,1.65,2.37,4.04,4.67);
            double brace=Hold(t,4.58,4.79,4.82,5.16);
            f.Knees=31*Hold(t,.01,.37,.38,.75)+22*Hold(t,1.39,1.58,1.62,1.84)+39*brace;
            f.Jump=(44+9*Math.Sin(4*t))*p;f.Nod=26*Hold(t,0,.31,.54,1.02)-7*p+12*brace;
            f.LeftEye=f.RightEye=Hold(t,.04,.22,.91,1.14)+.96*brace;
            f.Wind=22*p*Math.Sin(6*t);f.Lean=dir*13*p*Math.Sin(3*t);
            f.Turn=.036*dir*p*Math.Sin(3*t-.41);f.Mouth=.65*Hold(t,5.3,5.67,5.89,6.29);
            f.Blush=.38*Hold(t,5.33,5.61,5.96,6.3);
        }else if(act==Act.Land){
            f.Knees=48*Hold(t,0,.14,.14,.35)-13*Hold(t,.27,.44,.44,.67);
            f.Nod=25*k;f.Turn=.08*dir*k;f.LeftEye=f.RightEye=Hold(t,0,.08,.2,.34);
        }else if(act==Act.Look){
            // Eyes move first. The shoulders follow the slower turn of the head.
            double eyes=Hold(t,.03,.16,1.35,1.58)-Hold(t,1.43,1.63,2.9,3.16);
            double look=Hold(t,.14,.58,1.34,1.82)-Hold(t,1.59,2.07,2.83,3.44);
            double weight=Hold(t,.29,.78,1.49,1.95)-Hold(t,1.75,2.28,3.02,3.63);
            f.Gaze=dir*16*eyes;f.GazeY=-6*k;
            f.Lean=dir*32*weight;f.Turn=.095*dir*look;
            f.Nod=-11*look+6*weight;f.Wind=dir*23*(weight-look);
            f.LeftEye=f.RightEye=Hold(t,1.39,1.48,1.52,1.65);
        }else if(act==Act.Sway){
            double sway=2*Math.PI*t/1.89;
            p=Hold(t,0,.69,3.04,3.92);
            f.Lean=dir*45*p*Math.Sin(sway);
            f.Turn=dir*.115*p*Math.Sin(sway-.63);
            f.Nod=7*p*Math.Cos(sway*2-.53);f.Knees=10*p*(1+Math.Cos(sway*2));
            f.Wind=-dir*33*p*Math.Cos(sway-.42);
            f.Bend=10*p;f.Lift=-dir*23*p*Math.Sin(sway);
            f.LeftEye=f.RightEye=happy*Hold(t,.66,.91,2.36,2.7);f.Blush=.52*p;
            f.Mouth=.54*Hold(t,.67,.99,2.78,3.28);
        }else if(act==Act.Nod){
            p=Hold(t,.11,.37,.39,.71)+.63*Hold(t,.75,.99,1.07,1.45);
            f.Nod=31*p-8*k;f.Knees=10*p;f.Breath=-.36*p;f.Bend=7*p;
            f.Turn=dir*.043*k;f.Wind=dir*7*k*Math.Sin(10*t);
            f.LeftEye=f.RightEye=Hold(t,.15,.28,.97,1.22);
        }
        if(act!=Act.Chase&&act!=Act.Breeze&&act!=Act.Armor)f.Blink=0;
    }
}
internal partial class Animator {
    internal void React(double x,double y){
        if(!D.TouchFeedback||host.Ringing!=null||Sleeping||Current==Act.Armor||custom!=null)return;
        direction=x<.5?-1:1;
        Act a=y<.222?Act.Pat:y<.406?Act.Wink:y<.69?(x<.5?Act.Ponder:Act.Bow):Act.Leap;
        Begin(a);
    }
}
}
