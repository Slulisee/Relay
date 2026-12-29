using System;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    // All four numbers belong to a single native mixer block. A missing block
    // clears every row, including the decaying level bars.
    internal sealed class SignalLevels
    {
        internal readonly Border View;
        readonly LevelMeter[] bars=new LevelMeter[4];
        readonly TextBlock[] values=new TextBlock[4];
        internal SignalLevels(bool windows){
            var panel=Col(Split(T("Mixer levels",14,Ink,true),T("dBFS",12,Muted)));
            var names=new[]{"Speech","Pads",windows?"Mix":"Mix · B1",windows?"Monitor":"Monitor · A1"};
            for(int i=0;i<names.Length;i++){
                var row=Columns(92,-1,62);
                Put(row,T(names[i],12,Ink));
                bars[i]=Put(row,new LevelMeter(names[i],i==3?Lilac:Mint),1);
                values[i]=Put(row,Loc.Raw("—",13,Ink,true),2);
                values[i].TextAlignment=TextAlignment.Right;
                panel.Children.Add(Space(row,0,i==2?12:6));
            }
            panel.Children.Add(Space(Note(windows
                ?"These levels are before Windows output. Sending requires a destination and live output."
                :"Speech and pads are measured before summing. The B1 mix includes limiting.",Muted,12),0,10));
            View=Box(panel,Bg,12,10);
        }
        void Set(int row,double value){
            bars[row].Sample(value);
            values[row].Text=value<=0?"−∞":(20*Math.Log10(value)).ToString("0.0",Inv);
            values[row].Foreground=B(value>=1?Red:Ink);
        }
        internal void Clear(){
            for(int i=0;i<4;i++){bars[i].Sample(0);values[i].Text="—";values[i].Foreground=B(Muted);}
        }
        internal void Update(SignalHealth health){
            View.Visibility=health.HasSignal?Visibility.Visible:Visibility.Collapsed;
            if(!health.Valid){Clear();return;}
            Set(0,health.Speech);Set(1,health.Pads);Set(2,health.Mix);Set(3,health.Monitor);
        }
    }
}
