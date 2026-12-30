using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    // One retained visual per waveform, including on the editing surface.
    sealed class Waveform : FrameworkElement
    {
        readonly float[] peaks;
        readonly Brush tint;
        readonly bool trim;
        readonly double duration;
        double low, high, zoom=1, origin, playhead=-1, grab;
        int handle;
        public event Action<double,double> SelectionChanged;
        public event Action<double> ZoomChanged;
        public double Low { get {return low;} }
        public double High { get {return high;} }
        public double Zoom { get {return zoom;} }
        public Waveform(Pad pad, bool editable=false)
        {
            peaks=pad.Peaks??new float[0];duration=Math.Max(1d/Media.Hz,pad.Duration);
            tint=B(Light?Blend(pad.Color,Ink,.43):pad.Color);trim=editable;
            low=Math.Min(duration,Math.Max(0,pad.Start));high=pad.End>low?Math.Min(duration,pad.End):duration;
            IsHitTestVisible=editable;Focusable=editable;ClipToBounds=true;
            if(editable)
            {
                Cursor=Cursors.SizeWE;
                Loc.Tip(this,"Drag the edges to trim. Scroll to zoom, hold Shift and scroll to pan. Left / right adjust the start, Shift adjusts the end.");
                Name(this,"Waveform selection. Arrow keys move the start. Shift with an arrow moves the end.");
                LiveRegion(this);
            }
        }
        protected override AutomationPeer OnCreateAutomationPeer()
        {
            // Decorative thumbnails are already represented by their pad.
            return trim?new TrimPeer(this):null;
        }
        sealed class TrimPeer:FrameworkElementAutomationPeer
        {
            internal TrimPeer(Waveform wave):base(wave){}
            protected override string GetClassNameCore(){return "Waveform";}
            protected override AutomationControlType GetAutomationControlTypeCore(){return AutomationControlType.Custom;}
            protected override string GetNameCore(){return base.GetNameCore()+" "+GetItemStatusCore();}
            protected override string GetItemStatusCore()
            {
                var wave=(Waveform)Owner;
                return Loc.Text("Start in seconds")+" "+wave.Low.ToString("0.#####",Inv)+" · "+
                    Loc.Text("End in seconds")+" "+wave.High.ToString("0.#####",Inv);
            }
        }
        public void Set(double start,double end, bool notify=false)
        {
            double gap=Math.Min(.01,duration);
            low=Math.Max(0,Math.Min(duration-gap,start));
            high=Math.Max(low+gap,Math.Min(duration,end));
            InvalidateVisual();
            if(notify)SelectionChanged?.Invoke(low,high);
        }
        // Text entry and imported trims may be shorter than the drag handle gap.
        // Reject ranges with no PCM frame instead of expanding a cut.
        internal bool TrySetCut(double start,double end){
            if(!(start>=0&&end<=duration&&Math.Round(end*Media.Hz)>Math.Round(start*Media.Hz)))return false;
            low=start;high=end;InvalidateVisual();return true;
        }
        public void Position(double t)
        {
            if(Math.Abs(playhead-t)<.001)return;
            playhead=t;InvalidateVisual();
        }
        public void Magnify(double value,double center=.5)
        {
            double t=origin+center/zoom;
            zoom=Math.Max(1,Math.Min(64,value));
            origin=Math.Max(0,Math.Min(1-1/zoom,t-center/zoom));
            InvalidateVisual();ZoomChanged?.Invoke(zoom);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(w<=1||h<=1)return;
            double vx=trim?origin:low/duration, span=trim?1/zoom:(high-low)/duration;
            if(trim)
            {
                dc.DrawRoundedRectangle(B(Bg),null,new Rect(0,0,w,h),8,8);
                for(int j=1;j<10;j++)dc.DrawRectangle(B(Sheet),null,new Rect(Math.Floor(w*j/10),0,1,h));
            }
            double step=trim?2:4;
            double x0=(low/duration-vx)/span*w, x1=(high/duration-vx)/span*w;
            bool available=peaks.Length>0;
            for(double x=0;x<w;x+=step)
            {
                double amp=0;
                if(available)
                {
                    int i=Math.Max(0,(int)((vx+span*x/w)*peaks.Length));
                    int last=Math.Min(peaks.Length,Math.Max(i+1,(int)((vx+span*(x+step)/w)*peaks.Length)));
                    for(;i<last;i++) if(!float.IsNaN(peaks[i]))amp=Math.Max(amp,Math.Abs(peaks[i]));
                }
                amp=Math.Min(1,amp);
                double a=Math.Max(1,Math.Sqrt(amp)*(h/2-1));
                var color=x<x0||x>x1||!available ? B(Line) : tint;
                dc.DrawRoundedRectangle(color,null,new Rect(x,h*.5-a,step*.62,a*2),1,1);
            }
            if(trim)
            {
                var shade=B("#78000000");
                if(x0>0)dc.DrawRectangle(shade,null,new Rect(0,0,x0,h));
                if(x1<w)dc.DrawRectangle(shade,null,new Rect(x1,0,w-x1,h));
                if(x0>=0&&x0<w)dc.DrawRectangle(B(Mint),null,new Rect(x0,0,3,h));
                if(x1>0&&x1<=w)dc.DrawRectangle(B(Mint),null,new Rect(x1-3,0,3,h));
                if(IsKeyboardFocused)dc.DrawRectangle(null,new Pen(B(Ink),2),new Rect(0,0,w,h));
                if(playhead>=0)dc.DrawRectangle(B(Ink),null,new Rect(x0+playhead*(x1-x0),0,2,h));
            }
        }
        double Seconds(double x){return (origin+x/Math.Max(1,ActualWidth)/zoom)*duration;}
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();CaptureMouse();double t=Seconds(e.GetPosition(this).X);
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&t>=low&&t<high){handle=3;grab=t-low;}
            else handle=(t<.5*(low+high))?1:2;
            Move(t);e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured)Move(Seconds(e.GetPosition(this).X));}
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){if(IsMouseCaptured)ReleaseMouseCapture();e.Handled=true;}
        protected override void OnLostMouseCapture(MouseEventArgs e){handle=0;}
        void Move(double t)
        {
            if(handle==1)Set(Math.Min(t,high-.01),high,true);
            if(handle==2)Set(low,t,true);
            if(handle==3){double len=high-low,s=Math.Max(0,Math.Min(duration-len,t-grab));Set(s,s+len,true);}
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                origin=Math.Max(0,Math.Min(1-1/zoom,origin-.12*Math.Sign(e.Delta)/zoom));InvalidateVisual();
            }
            else Magnify(zoom*Math.Pow(1.6,e.Delta/120.0),e.GetPosition(this).X/Math.Max(1,ActualWidth));
            e.Handled=true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.Key!=Key.Left&&e.Key!=Key.Right)return;
            double delta=(e.Key==Key.Right?1:-1)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?.001:.01);
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))Set(low,high+delta,true);
            else Set(Math.Min(high-.01,low+delta),high,true);
            Announce(this);
            e.Handled=true;
        }
    }

    sealed class LevelMeter : FrameworkElement
    {
        readonly Brush color;
        double level,signal;
        public LevelMeter(string name, string color=Mint)
        {
            Name(this,name);this.color=B(color);Height=9;MinWidth=38;VerticalAlignment=VerticalAlignment.Center;
        }
        public void Sample(double linear)
        {
            signal=linear;
            double v=linear>0?Math.Max(0,Math.Min(1,(20*Math.Log10(linear)+54)/54)):0;
            if(v<level && v>0) v=Math.Max(v,level-.045);
            if(Math.Abs(v-level)>.002||v==0&&level!=0){level=v;InvalidateVisual();}
        }
        protected override AutomationPeer OnCreateAutomationPeer(){return new MeterPeer(this);}
        // Samples remain numeric until a reader requests the current level.
        sealed class MeterPeer:FrameworkElementAutomationPeer
        {
            internal MeterPeer(LevelMeter meter):base(meter){}
            protected override string GetClassNameCore(){return "LevelMeter";}
            protected override AutomationControlType GetAutomationControlTypeCore(){return AutomationControlType.Text;}
            protected override string GetNameCore(){return base.GetNameCore()+" · "+GetItemStatusCore();}
            protected override string GetItemStatusCore()
            {
                double value=((LevelMeter)Owner).signal;
                return value>0&&!Double.IsInfinity(value)?(20*Math.Log10(value)).ToString("0.#",Inv)+" dBFS":Loc.Text("No signal");
            }
        }
        protected override void OnRender(DrawingContext dc)
        {
            int steps=Math.Max(1,(int)(ActualWidth/5));double dx=ActualWidth/steps;
            for(int i=0;i<steps;i++)
            {
                double x=(i+.5)/steps;
                dc.DrawRoundedRectangle(level<x?B(Line):x>.96?B(Red):x>.86?B(Gold):color,null,new Rect(i*dx,0,Math.Max(1,dx-1.6),ActualHeight),1.2,1.2);
            }
        }
    }
}
