using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        const double RulerPad=8;
        internal static int RulerTime(double width,double x,int length){
            double t=Wire.Clamp((x-RulerPad)/Math.Max(1,width-2*RulerPad),0,1);
            return Math.Min(length-1,(int)Math.Round(t*length));
        }
        internal static int NudgeTime(int at,int length,bool later,bool coarse){
            int step=coarse?10:1;
            return (int)Math.Max(0,Math.Min(length-1,(long)at+(later?step:-step)));
        }

        // Real values and shapes stay readable when the theme changes.
        // The text list below the strip exposes every overlapping cue.
        static void CueRuler(Canvas strip,Scene draft,int ms,Border cursor,
            Dictionary<string,string> names,Action<SceneCue> edit)
        {
            strip.Children.Clear();
            if(strip.ActualWidth<40)return;
            double width=strip.ActualWidth-2*RulerPad;
            Action<FrameworkElement,double,double> place=(el,x,y)=>{
                Canvas.SetLeft(el,x);Canvas.SetTop(el,y);strip.Children.Add(el);
            };
            var divisions=width<265?2:4;
            for(int i=0;i<=divisions*4;i++){
                double x=RulerPad+width*i/(divisions*4);
                bool main=i%4==0;
                place(new Border{Background=B(main?Line:Muted),Opacity=main?1:.4,
                    Width=1,Height=main?45:4,IsHitTestVisible=false},x,20);
                if(main){
                    double mark=ms*i/(4.0*divisions);
                    string text=ms<2000?mark.ToString("0.##",Inv)+" ms":(mark/1000).ToString("0.####",Inv)+" s";
                    var label=T(text,11,Muted,true);
                    label.Measure(new Size(Double.PositiveInfinity,18));
                    double half=label.DesiredSize.Width*.5;
                    place(label,Wire.Clamp(x-half,0,Math.Max(0,strip.ActualWidth-2*half)),0);
                }
            }
            place(new Border{Background=B(Line),Width=width,Height=1,IsHitTestVisible=false},RulerPad,20);
            foreach(var cue in draft.Cues){
                bool sound=cue.Kind=="Play"||cue.Kind=="Pick";
                bool voice=cue.Kind=="Voice"||cue.Kind=="Restore";
                bool fade=cue.Kind=="Ramp";
                bool stop=cue.Kind=="Stop";
                string color=sound||fade?Mint:voice?Lilac:Gold;
                double x=RulerPad+width*Wire.Clamp(cue.At/(double)ms,0,1);
                string action=names.FirstOrDefault(k=>k.Value==cue.Kind).Key??cue.Kind;
                string tip=Ms(cue.At)+"  ·  "+(fade?SceneRampLabel(cue):Loc.Text(action));
                if(fade||cue.Kind=="Prompt"){
                    int span=fade?cue.RampMs:cue.ShowMs;
                    double duration=width*Math.Max(0,Math.Min(span,ms-cue.At))/ms;
                    var bar=new Border{Width=Math.Max(2,duration),Height=5,Background=B(color),
                        CornerRadius=new CornerRadius(2),IsHitTestVisible=false};
                    place(bar,x,fade?55:41);
                }
                var head=new Border{Background=B(color),Width=9,Height=9,BorderBrush=B(Bg),BorderThickness=new Thickness(1),
                    CornerRadius=new CornerRadius(sound?5:1),RenderTransformOrigin=new Point(.5,.5)};
                if(voice||fade)head.RenderTransform=new RotateTransform(45);
                int y=sound?30:voice?39:stop?50:fade?57:43;
                var hit=new Canvas{Width=17,Height=18,Background=Brushes.Transparent,ToolTip=tip,
                    Cursor=Cursors.Hand,Tag=cue};
                var stem=new Border{Width=1.5,Height=sound?22:8,Background=B(color),IsHitTestVisible=false};
                Canvas.SetLeft(stem,8);Canvas.SetTop(stem,9);
                hit.Children.Add(stem);
                Canvas.SetLeft(head,4);Canvas.SetTop(head,4);hit.Children.Add(head);
                Ui.Name(hit,tip);
                hit.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;edit(cue);};
                place(hit,x-8.5,y-8.5);
            }
            strip.Children.Add(cursor);Ui.Show(cursor,false);
        }
    }
}
