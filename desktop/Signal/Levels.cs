using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    // Keep the latest block separate from each channel's independent maximum.
    // A missing block clears every row, including the decaying level bars.
    internal sealed class SignalLevels
    {
        internal readonly Border View;
        readonly LevelMeter[] bars=new LevelMeter[4];
        readonly TextBlock[] values=new TextBlock[4];
        readonly TextBlock[] held=new TextBlock[4];
        readonly string[] names;
        readonly TextBlock now,maximum,description;
        bool selected,supported;
        internal bool Holding=>selected&&supported;
        internal SignalLevels(bool windows){
            var header=Columns(-1,62,0);
            Put(header,T("Mixer levels",14,Ink,true));
            now=Put(header,T("dBFS",12,Muted),1);
            maximum=Put(header,T("1 s peak",12,Mint),2);
            now.TextAlignment=maximum.TextAlignment=TextAlignment.Right;
            maximum.Width=62;
            var panel=Col(header);
            names=new[]{"Speech","Pads",windows?"Mix":"Mix · B1",windows?"Monitor":"Monitor · A1"};
            for(int i=0;i<names.Length;i++){
                var row=Columns(92,-1,62,0);
                Put(row,T(names[i],12,Ink));
                bars[i]=Put(row,new LevelMeter(names[i],i==3?Lilac:Mint),1);
                values[i]=Put(row,Loc.Raw("—",13,Ink,true),2);
                held[i]=Put(row,Loc.Raw("",13,Mint,true),3);
                held[i].Width=62;
                held[i].TextAlignment=values[i].TextAlignment=TextAlignment.Right;
                panel.Children.Add(Space(row,0,i==2?12:6));
            }
            description=Note("Each peak is the highest dBFS reading over the last second. Peaks can occur at different times.",Muted,12);
            panel.Children.Add(Space(description,0,8));
            panel.Children.Add(Space(Note(windows
                ?"These levels are before Windows output. Sending requires a destination and live output."
                :"Speech and pads are measured before summing. The B1 mix includes limiting.",Muted,12),0,10));
            View=Box(panel,Bg,12,10);
            SetHold(false);
        }
        internal void SetHold(bool on){
            selected=on;
            var show=Holding?Visibility.Visible:Visibility.Collapsed;
            now.Text=Holding?"Now":"dBFS";
            description.Visibility=maximum.Visibility=show;
            foreach(var value in held)value.Visibility=show;
        }
        static string Reading(double value)=>value<=0?"−∞":(20*Math.Log10(value)).ToString("0.0",Inv);
        void Set(int row,double value,double high){
            bars[row].Sample(value);
            values[row].Text=Reading(value);
            values[row].Foreground=B(value>=1?Red:Ink);
            if(!supported)return;
            string reading=Reading(high);
            if(held[row].Text==reading)return;
            held[row].Text=reading;
            held[row].Foreground=B(high>=1?Red:Mint);
            AutomationProperties.SetName(held[row],Loc.Text(names[row])+" · "+Loc.Text("1 s peak")+" · "+(high<=0?Loc.Text("No signal"):reading+" dBFS"));
        }
        internal void Clear(){
            for(int i=0;i<4;i++){
                bars[i].Sample(0);values[i].Text="—";values[i].Foreground=B(Muted);
                held[i].Text=Holding?"—":"";held[i].Foreground=B(Muted);
                AutomationProperties.SetName(held[i],"");
            }
        }
        internal void Update(SignalHealth health){
            View.Visibility=health.HasSignal?Visibility.Visible:Visibility.Collapsed;
            if(supported!=health.HasHold){supported=health.HasHold;SetHold(selected);Clear();}
            if(!health.Valid){Clear();return;}
            Set(0,health.Speech,health.SpeechHold);Set(1,health.Pads,health.PadsHold);
            Set(2,health.Mix,health.MixHold);Set(3,health.Monitor,health.MonitorHold);
        }
    }
}
