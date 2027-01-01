using System;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;

namespace Starbell {
public static partial class Tests {
    static void CheckStride(Host h,string path){
        double slip=0;
        bool continuous=true,grounded=true;
        for(int steps=2;steps<=26;steps++){
            double duration=Gait.DurationFor(steps);
            foreach(double scale in new[]{.42,.85,1.0,1.16}){
                var last=Gait.At(0,scale,steps);
                for(int i=1;i<=steps*96;i++){
                    var g=Gait.At(duration*i/(steps*96),scale,steps);
                    continuous&=last.Travel<=g.Travel+1e-6&&g.Travel-last.Travel<6;
                    grounded&=g.Near.Planted||g.Far.Planted;
                    if(g.Near.Planted&&last.Near.Planted)slip=Math.Max(slip,Math.Abs(last.Travel+last.Near.X-g.Travel-g.Near.X));
                    if(g.Far.Planted&&last.Far.Planted)slip=Math.Max(slip,Math.Abs(last.Travel+last.Far.X-g.Travel-g.Far.X));
                    last=g;
                }
                continuous&=Math.Abs(last.Travel-(steps-1)*Gait.Stride*scale)<1e-6&&last.Near.Planted&&last.Far.Planted;
            }
        }
        Expect(continuous,"continuous 2-26 step paths reach exact endpoints");
        Expect(grounded&&slip<1e-6,"support foot remains planted on short, odd and long paths");
        var grid=new UniformGrid{Columns=7,Rows=3,Background=Theme.B("#E9F2F5")};
        var r=new Raster(176);
        for(int i=0;i<3;i++){
            var side=h.Player.Get(i,Pose.Walk).Side;
            foreach(var t in new[]{.060,.105,.145,.175,.205,.245,.31}){
                r.WalkFrame(side,t,1,t,.91,17);r.Publish();
                grid.Children.Add(Theme.Picture(r.Bitmap.Clone(),220,176));
            }
            r.WalkFrame(side,.176-.00001,1,0);
            uint[] a=(uint[])r.Pixels.Clone();
            r.WalkFrame(side,.176+.00001,1,0);
            int changed=0;
            for(int k=0;k<a.Length;k++)if(a[k]!=r.Pixels[k])changed++;
            Expect(changed<a.Length/10,"no abrupt profile switch "+i);
            r.WalkFrame(side,Gait.Duration,1,1,.88,17);
            a=(uint[])r.Pixels.Clone();
            r.WalkFrame(side,Gait.DurationFor(17),1,1,.88,17);
            Expect(!a.SequenceEqual(r.Pixels),"17 step path stays in profile through step 8, skin "+i);
        }
        Render(grid,Path.Combine(path,"turns.png"),1232,660);
    }
}
}
