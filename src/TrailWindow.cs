using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Starbell {
internal partial class Animator {
    TrailWindow wake;
    bool wakeUnavailable;
    internal string WakeError;
    internal bool WakeVisible {get{return wake!=null&&wake.IsVisible;}}
    internal bool WakeSafe {get{return wake!=null&&wake.Safe;}}
    void ShowWake(){
        var pet=host.Pet;
        if(wakeUnavailable)return;
        if(!Flying||flight==null||air.Style!=FlightStyle.Armor||host.quitting||!pet.IsVisible){
            HideWake();return;
        }
        try{
            Rect bounds=JetWake.Bounds(flight,air,pet.Width,pet.Height);
            if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0){HideWake();return;}
            if(wake==null)wake=new TrailWindow();
            wake.Draw(pet,bounds,flight,air,D.Look);
        }catch(Exception ex){if(host.Check)WakeError=ex.ToString();DisableWake();}
    }
    void HideWake(){
        if(!WakeVisible)return;
        try{wake.Hide();}catch(Exception){DisableWake();}
    }
    // The optional effect must never interrupt the flight or its landing.
    void DisableWake(){
        wakeUnavailable=true;
        var w=wake;wake=null;
        if(w!=null)try{w.Close();}catch(Exception){}
    }
}

internal sealed class TrailWindow:Window {
    const int GWL_EXSTYLE=-20;
    const int WS_EX_TRANSPARENT=0x20,WS_EX_TOOLWINDOW=0x80,WS_EX_LAYERED=0x80000,WS_EX_NOACTIVATE=0x08000000;
    const int Required=WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_LAYERED|WS_EX_NOACTIVATE;
    const uint SWP_NOSIZE=1,SWP_NOMOVE=2,SWP_NOACTIVATE=0x10,SWP_NOOWNERZORDER=0x200,GW_HWNDPREV=3;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
    static extern int SetWindowLong(IntPtr hwnd,int index,int style);
    [DllImport("user32.dll",EntryPoint="GetWindow")]
    static extern IntPtr NativeGetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);

    // Record synchronously on the existing animation clock. The visual is
    // reused and only covers the ink bounds, even on multi-monitor desktops.
    sealed class Surface:FrameworkElement {
        internal readonly DrawingVisual Ink=new DrawingVisual();
        internal Surface(){AddVisualChild(Ink);}
        protected override int VisualChildrenCount {get{return 1;}}
        protected override Visual GetVisualChild(int index){
            if(index!=0)throw new ArgumentOutOfRangeException("index");
            return Ink;
        }
    }
    readonly Surface surface=new Surface();
    IntPtr hwnd;
    bool activated;
    internal TrailWindow(){
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;
        ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
        HorizontalContentAlignment=HorizontalAlignment.Stretch;
        VerticalContentAlignment=VerticalAlignment.Stretch;
        Content=surface;
        Activated+=(s,e)=>activated=true;
    }
    internal bool Safe {
        get{return hwnd!=IntPtr.Zero&&!activated&&!IsActive&&!ShowActivated&&!Focusable&&!IsHitTestVisible
            &&(GetWindowLong(hwnd,GWL_EXSTYLE)&Required)==Required;}
    }
    void ApplyStyle(){
        SetWindowLong(hwnd,GWL_EXSTYLE,GetWindowLong(hwnd,GWL_EXSTYLE)|Required);
        if(!Safe)throw new InvalidOperationException("Unsafe trail "+GetWindowLong(hwnd,GWL_EXSTYLE).ToString("X8")+
            " activated "+activated+" visible "+IsVisible);
    }
    internal void Draw(Window pet,Rect bounds,FlightPath path,FlightFrame a,int skin){
        Opacity=pet.Opacity;Topmost=pet.Topmost;
        Left=bounds.Left;Top=bounds.Top;Width=bounds.Width;Height=bounds.Height;
        using(var c=surface.Ink.RenderOpen()){
            c.PushTransform(new TranslateTransform(-bounds.Left,-bounds.Top));
            JetWake.Paint(c,path,a,skin,pet.Width,pet.Height);
            c.Pop();
        }
        if(hwnd==IntPtr.Zero){
            // Set native hit testing before the first Show. WPF hit testing
            // alone would still block clicks through the painted pixels.
            hwnd=new WindowInteropHelper(this).EnsureHandle();
            ApplyStyle();
        }
        IntPtr above=new WindowInteropHelper(pet).Handle;
        if(above==IntPtr.Zero)throw new InvalidOperationException("No pet handle");
        if(!IsVisible)Show();
        if(!Safe)ApplyStyle();
        // An owned window would stay above its owner. Instead place only
        // this HWND immediately below the pet, respecting its topmost band.
        if(!Safe||(NativeGetWindow(hwnd,GW_HWNDPREV)!=above&&!SetWindowPos(hwnd,above,0,0,0,0,
            SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOOWNERZORDER)))throw new InvalidOperationException("Trail placement failed");
    }
}
}
