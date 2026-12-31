using System;
using System.Diagnostics;
using System.Globalization;

namespace Relay
{
    // Owned by the desktop dispatcher. No clip names, bindings, samples or
    // file paths. No sorting, allocations or UI work on the audio thread.
    internal sealed class PadResponse
    {
        const int Capacity=100;
        readonly double[] recent=new double[Capacity];
        readonly double[] sorted=new double[Capacity];
        int next;
        internal int Count {get;private set;}
        internal long Revision {get;private set;}
        internal long Rendered {get;private set;}
        internal long Pressed {get;private set;}
        internal int TakeOffset {get;private set;}=-1;
        internal double Last {get;private set;}
        internal double P95 {
            get {
                if(Count<20)return Double.NaN;
                Array.Copy(recent,sorted,Count);
                Array.Sort(sorted,0,Count);
                return sorted[(95*Count-1)/100];
            }
        }
        internal void Clear(){
            Count=next=0;
            Array.Clear(recent,0,recent.Length);
            Array.Clear(sorted,0,sorted.Length);
            Last=0;Rendered=Pressed=0;TakeOffset=-1;Revision++;
        }
        internal void Observe(long pressed,string[] result){
            if(!Stopwatch.IsHighResolution||result.Length!=4||(result[1]!="1"&&result[1]!="4"))return;
            if(!long.TryParse(result[2],NumberStyles.None,CultureInfo.InvariantCulture,out long rendered)||
                pressed<=0||rendered<pressed||rendered>Stopwatch.GetTimestamp()||
                !int.TryParse(result[3],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int offset)||offset< -1)return;
            Rendered=rendered;Pressed=pressed;TakeOffset=offset;
            Last=1000d*(rendered-pressed)/Stopwatch.Frequency;
            recent[next]=Last;
            next=(next+1)%Capacity;
            if(Count<Capacity)Count++;
            Revision++;
        }
        internal string Summary(){
            if(Count==0)return "";
            return String.Format(CultureInfo.InvariantCulture,
                "\nDirect pad to first rendered block (ms), last {0} confirmations · latest {1:F2}",Count,Last)
                +(Count<20?"":" · p95 "+P95.ToString("F2",CultureInfo.InvariantCulture));
        }
    }
    public partial class Controller
    {
        internal readonly PadResponse PadTimes=new PadResponse();
        bool legacyReceipts;
    }
}
