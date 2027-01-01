using System;
using System.Drawing;
namespace Starbell {
public static partial class Tests {
    static void CheckRoutes(Host h,string path){
        var scene=new Scene{Result=new Finding{important=new[]{9}}};
        double x=scene.Target(.15,.75,.09,.2,.34,.8,.22,false);
        Expect(x==.15,"avoidance cannot cross the pointer to reach a better position");
        x=scene.Target(.15,.75,.09,.2,.36,.1,.22,false);
        Expect(x>=.25&&x<.28,"nearby gap chosen when pointer is outside the walking lane");
        Expect(scene.Target(x,.75,.09,.2,.36,.1,.22,false)==x,"hold the cleared position");
        scene.Result.important=new[]{10};
        Expect(scene.Target(.15,.75,.08,.2,.08,.82,.3,false)==.15,"no detour through a protected cell");
        Expect(scene.Target(.15,.75,.08,.2,.08,.82,.6,true)==.15,"no casual walk through a protected cell");
        scene.Result.important=new[]{9,10,11,12};
        Expect(scene.Target(.6,.75,.1,.2,.85,.1,.19,false)==.6,"fully protected lane stays put");
        scene.Result.important=new int[0];
        x=scene.Target(.08,.74,.09,.21,.26,.88,.55,true);
        Expect(x==.08,"short runway bounded by cursor and screen edge");
        using(var map=new Bitmap(160,96)){
            using(var g=Graphics.FromImage(map)){
                g.Clear(Color.White);
                for(int k=48;k<64;k+=2)g.FillRectangle(Brushes.Black,k,0,1,96);
            }
            scene.Encode(map);
        }
        x=scene.Target(.19,.65,.09,.24,.1,.1,.64,true);
        Expect(x==.19,"no crossing a dense text band to reach empty space");
        x=scene.Target(.54,.65,.1,.24,.1,.1,.14,true);
        Expect(Math.Abs(x-.54)>.04&&Math.Abs(x-.54)<=.14,"a clear route still allows roaming");
    }
}
}
