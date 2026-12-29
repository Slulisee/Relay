using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    internal static class StudioTime
    {
        internal static string Exact(int frame){return (frame/48000d).ToString("0.######",Inv);}
        internal static string Label(int frame){return (frame/48000d).ToString("0.000",Inv)+" s";}
        internal static void Text(Visual owner,DrawingContext dc,string label,double x,double y,string color,double size,double max=180){
            if(max<12)return;
            var text=new FormattedText(label,Inv,FlowDirection.LeftToRight,new Typeface(Ui.DefaultFont,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),size,B(color),VisualTreeHelper.GetDpi(owner).PixelsPerDip);
            text.MaxTextWidth=max;text.MaxLineCount=1;text.Trimming=TextTrimming.CharacterEllipsis;
            dc.DrawText(text,new Point(x,y));
        }
    }

    // Only the visible area is sampled. Peak blocks avoid walking every PCM frame
    // while moving a cursor on long sources. Close zoom uses individual samples.
    internal sealed class StudioWave:FrameworkElement
    {
        readonly StudioAudio audio;
        StudioProject plan;
        int index,cursor,drag,left,right,preview=-1;
        internal void Position(int frame){if(preview!=frame){preview=frame;InvalidateVisual();}}
        double origin,zoom=1;
        internal Action<int> Seeked;
        internal Action<int,int> Trimmed;
        internal Action<double> Zoomed;
        internal int Frame=>cursor;
        internal double Scale=>zoom;
        double Span=>audio.Frames/zoom;
        double Pixel(int frame){return (frame-origin)/Span*ActualWidth;}
        int FrameAt(double x){return (int)Math.Round(Wire.Clamp(origin+Span*x/Math.Max(1,ActualWidth),0,audio.Frames));}
        internal StudioWave(StudioAudio source)
        {
            audio=source;Height=150;Focusable=true;ClipToBounds=true;Cursor=Cursors.Cross;
            Ui.Name(this,"Source waveform");
            Loc.Tip(this,"Click to position the cursor. Drag either edge to trim. Scroll to zoom, Shift + scroll to pan.");
        }
        internal void Bind(StudioProject project,int region)
        {
            plan=project;index=region;
            left=plan.Cuts[region].Start;right=plan.Cuts[region].End;
            InvalidateVisual();
        }
        internal void Seek(int frame,bool reveal=true)
        {
            cursor=Math.Max(0,Math.Min(audio.Frames,frame));
            if(reveal&&(cursor<origin||cursor>origin+Span))
                origin=Wire.Clamp(cursor-Span*.5,0,audio.Frames-Span);
            InvalidateVisual();Seeked?.Invoke(cursor);
        }
        internal void Magnify(double value,double? where=null)
        {
            double at=where??Wire.Clamp((cursor-origin)/Span,0,1);
            double frame=origin+at*Span;
            zoom=Wire.Clamp(value,1,Math.Max(1,Math.Min(16384,audio.Frames/24d)));
            origin=Wire.Clamp(frame-at*Span,0,audio.Frames-Span);
            InvalidateVisual();Zoomed?.Invoke(zoom);
        }
        internal void Fit()
        {
            zoom=Math.Min(16384,Math.Max(1,audio.Frames/Math.Max(24,(right-left)*1.12)));
            origin=Wire.Clamp((left+right)*.5-Span*.5,0,audio.Frames-Span);
            InvalidateVisual();Zoomed?.Invoke(zoom);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(plan==null||w<12||h<64)return;
            dc.DrawRectangle(B(Bg),null,new Rect(0,0,w,h));
            var a=Pixel(left);var b=Pixel(right);
            double lo=Wire.Clamp(a,0,w),hi=Wire.Clamp(b,0,w);
            if(hi>lo)dc.DrawRectangle(B(MintDim),null,new Rect(lo,23,hi-lo,h-23));
            double unit=Span/48000d/Math.Max(2,(int)(w/92)),baseStep=Math.Pow(10,Math.Floor(Math.Log10(unit)));
            double step=(unit/baseStep<1.6?1:unit/baseStep<3.6?2:unit/baseStep<7.5?5:10)*baseStep;
            double pixels=w*step*48000/Span;
            for(double t=Math.Ceiling(origin/48000d/step)*step;t<(origin+Span)/48000d;t+=step)
            {
                double x=Math.Round(w*(t*48000-origin)/Span);
                dc.DrawRectangle(B(Line),null,new Rect(x,20,1,h-20));
                if(x<w-49)StudioTime.Text(this,dc,t.ToString("0.######",Inv)+" s",x+5,1,Muted,11,pixels-6);
            }
            double band=(h-24)*.5;
            for(int ch=0;ch<2;ch++){
                double middle=24+band*(ch+.5);
                dc.DrawRectangle(B(Line),null,new Rect(0,middle,w,1));
                if(Span<=w*2)
                {
                    var path=new StreamGeometry();
                    using(var ctx=path.Open()){
                        int first=(int)Math.Floor(origin),last=Math.Min(audio.Frames,(int)Math.Ceiling(origin+Span)+1);
                        for(int i=first;i<last;i++){
                            double sample=Wire.Clamp(audio.Sample(i,ch),-1,1);
                            var point=new Point(Pixel(i),middle-sample*(band*.5-5));
                            if(i==first)ctx.BeginFigure(point,false,false);else ctx.LineTo(point,true,false);
                        }
                    }
                    path.Freeze();
                    dc.DrawGeometry(null,new Pen(B(Soft),1.25),path);
                    dc.PushClip(new RectangleGeometry(new Rect(lo,24+ch*band,Math.Max(0,hi-lo),band)));
                    dc.DrawGeometry(null,new Pen(B(Mint),1.6),path);dc.Pop();
                }
                else for(double x=0;x<w;x+=3){
                    int first=Math.Min(audio.Frames-1,FrameAt(x));
                    int last=Math.Max(first+1,FrameAt(x+3));
                    double peak=audio.Peak(first,last,ch);
                    double height=Math.Max(.65,Math.Sqrt(Math.Min(1,peak))*(band*.5-5));
                    dc.DrawRoundedRectangle(B(x>=a&&x<b?Mint:Soft),null,new Rect(x,middle-height,2.1,height*2),1,1);
                }
                StudioTime.Text(this,dc,ch==0?"L":"R",6,23+ch*band,Ink,10);
            }
            foreach(double x in new[]{a,b})if(x>=0&&x<=w){
                dc.DrawRectangle(B(Mint),null,new Rect(x-1,22,2,h-22));
                dc.DrawRoundedRectangle(B(Mint),null,new Rect(x-4,h-15,8,15),2,2);
            }
            for(int i=0;i<plan.Marks.Count;i++){
                var m=plan.Marks[i];double x=Pixel(m.At);if(x<0||x>w)continue;
                dc.DrawRectangle(B(Lilac),null,new Rect(x,22,1,h-22));
                dc.DrawRoundedRectangle(B(Lilac),null,new Rect(x-4,18,8,8),2,2);
                double max=i+1<plan.Marks.Count?Pixel(plan.Marks[i+1].At)-x-5:w-x-4;
                StudioTime.Text(this,dc,m.Name.Length>0?m.Name:(i+1).ToString("00"),x+4,24,Lilac,11,Math.Min(145,max));
            }
            double needle=Pixel(cursor);
            if(needle>=0&&needle<=w){
                dc.DrawRectangle(B(Ink),null,new Rect(needle-1,16,2,h-16));
                dc.DrawEllipse(B(Ink),null,new Point(needle,18),4,4);
            }
            if(preview>=0)dc.DrawRectangle(B(Lilac),null,new Rect(Pixel(preview)-1.5,23,3,h-23));
            if(IsKeyboardFocused)dc.DrawRectangle(null,new Pen(B(Ink),1.5),new Rect(.75,.75,w-1.5,h-1.5));
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();CaptureMouse();
            var point=e.GetPosition(this);
            double dl=Math.Abs(point.X-Pixel(left)),dr=Math.Abs(point.X-Pixel(right));
            drag=point.Y>=22&&Math.Min(dl,dr)<8?(dl<dr?1:2):3;
            if(drag==3)Seek(FrameAt(point.X),false);
            e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p=e.GetPosition(this);
            Cursor=p.Y>=22&&(Math.Abs(p.X-Pixel(left))<8||Math.Abs(p.X-Pixel(right))<8)?Cursors.SizeWE:Cursors.Cross;
            if(!IsMouseCaptured)return;
            int at=FrameAt(p.X);
            if(drag==1)left=Math.Min(at,right-1);
            if(drag==2)right=Math.Max(at,left+1);
            Seek(drag==1?left:drag==2?right:at,false);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if(!IsMouseCaptured)return;
            int handle=drag;drag=0;ReleaseMouseCapture();
            if((handle==1||handle==2)&&(left!=plan.Cuts[index].Start||right!=plan.Cuts[index].End))Trimmed?.Invoke(left,right);
            e.Handled=true;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e){if(drag!=0){drag=0;Bind(plan,index);}}
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if((Keyboard.Modifiers&ModifierKeys.Shift)!=0){origin=Wire.Clamp(origin-Span*Math.Sign(e.Delta)*.15,0,audio.Frames-Span);InvalidateVisual();}
            else Magnify(zoom*Math.Pow(1.6,e.Delta/120d),e.GetPosition(this).X/Math.Max(1,ActualWidth));
            e.Handled=true;
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.Key==Key.Home)Seek(0);
            else if(e.Key==Key.End)Seek(audio.Frames);
            else if(e.Key==Key.Left||e.Key==Key.Right){
                int step=Keyboard.Modifiers==ModifierKeys.Control?1:Keyboard.Modifiers==ModifierKeys.Shift?48:480;
                Seek(cursor+(e.Key==Key.Right?step:-step));
            }else return;
            e.Handled=true;
        }
    }

    internal sealed class StudioTimeline:FrameworkElement
    {
        StudioProject plan;int selected,preview=-1;
        internal void Position(int frame){if(preview!=frame){preview=frame;InvalidateVisual();}}
        internal Action<int> Select;
        internal StudioTimeline(){
            Height=38;ClipToBounds=true;Cursor=Cursors.Hand;Ui.Name(this,"Output timeline");
        }
        internal void Bind(StudioProject p,int active){plan=p;selected=active;InvalidateVisual();}
        protected override void OnRender(DrawingContext dc)
        {
            if(plan==null||ActualWidth<2)return;
            dc.DrawRectangle(B(Bg),null,new Rect(0,0,ActualWidth,ActualHeight));
            double scale=ActualWidth/plan.Total;
            int frame=0;
            for(int i=0;i<plan.Cuts.Count;i++){
                var cut=plan.Cuts[i];
                frame+=cut.GapMs*48;
                double left=scale*frame,w=Math.Max(1,cut.Frames*scale-2);
                bool hit=i==selected;
                dc.DrawRoundedRectangle(B(hit?Ink:i%2==0?LilacDim:MintDim),null,new Rect(left,1,w,ActualHeight-2),5,5);
                if(w>30)StudioTime.Text(this,dc,(i+1).ToString("00")+"  "+(cut.Name.Length>0?cut.Name:StudioTime.Label(cut.Frames)),left+8,10,hit?Bg:Ink,12,w-14);
                frame+=cut.Frames;
            }
            if(preview>=0)dc.DrawRectangle(B(Lilac),null,new Rect(scale*preview-1.5,0,3,ActualHeight));
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
            if(plan==null)return;
            var t=plan.Total*e.GetPosition(this).X/Math.Max(1,ActualWidth);
            int pos=0;
            for(int i=0;i<plan.Cuts.Count;i++){pos+=plan.Cuts[i].WithGap;if(pos>=t){Select?.Invoke(i);break;}}
            e.Handled=true;
        }
    }
}
