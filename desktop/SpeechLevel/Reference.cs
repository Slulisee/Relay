using System;
using System.Collections.Generic;
using System.Linq;

namespace Relay
{
    // One level estimate, with the input selection needed to avoid reusing it on another route.
    public sealed class SpeechReference
    {
        public double PeakDb;
        public int Channel;
        public string Input;
        internal static string InputOf(Settings s){
            if(!String.IsNullOrEmpty(s.InputBinding))return (s.Standalone?"Windows/":"Voicemeeter/")+s.InputBinding;
            return s.Standalone?"Windows/"+(s.MicDevice??""):"Voicemeeter";
        }
        internal bool Matches(Settings s){
            return s!=null&&Channel>=1&&Channel<=3&&Channel==s.Channel&&Input==InputOf(s)
                &&(!s.Standalone||s.MicDevice!="none")&&PeakDb>=-46&&PeakDb<=-6;
        }
    }

    public sealed partial class Settings
    {
        public SpeechReference SpeechLevel;
        public string InputBinding;
    }

    // Existing UI meter readings only. Each 250 ms window receives equal weight
    // even if the UI polls more frequently for part of the ten-second interval.
    internal sealed class SpeechWindow
    {
        internal const int Length=10000,Quiet=1500;
        const int Span=250;
        readonly List<double>[] data=Enumerable.Range(0,Length/Span).Select(i=>new List<double>(10)).ToArray();
        readonly int channel;
        int previous=-25,count,clipped;
        internal SpeechWindow(int selected){
            if(selected<1||selected>3)throw new ArgumentOutOfRangeException("selected");
            channel=selected;
        }
        internal void Add(int elapsedMs,double left,double right){
            if(elapsedMs<0||elapsedMs>=Length||elapsedMs-previous<25)return;
            if(!(left>=0&&left<=16&&right>=0&&right<=16))return;
            double level=channel==1?left:channel==2?right:(left+right)*.5;
            if(level>=.995)clipped++;
            previous=elapsedMs;
            count++;
            data[elapsedMs/Span].Add(Media.Db(level));
        }
        static double Quantile(IEnumerable<double> list,double q){
            var v=list.OrderBy(n=>n).ToArray();
            double pos=q*(v.Length-1);
            int i=(int)pos;
            return v[i]+(pos-i)*(v[Math.Min(v.Length-1,i+1)]-v[i]);
        }
        internal string Finish(out double level){
            level=0;
            const int quiet=Quiet/Span;
            var baseline=data.Take(quiet).Where(x=>x.Count>=3).Select(x=>Quantile(x,.75)).ToList();
            var later=Enumerable.Range(quiet,data.Length-quiet).Where(i=>data[i].Count>=3).ToArray();
            if(count<120||baseline.Count<5||later.Length<28)return "Too few readings. Keep Relay visible for ten seconds.";
            if(clipped>1)return "Input is too loud. Lower the mic gain and repeat.";
            double floor=Quantile(baseline,.75);
            if(floor> -34)return "The quiet interval was loud. Reduce background noise and try again.";
            double threshold=Math.Max(-46,floor+12);
            var active=new List<double>();
            int first=-1,last=-1;
            foreach(int i in later){
                var value=Quantile(data[i],.75);
                if(value<threshold)continue;
                if(first<0)first=i;
                last=i;active.Add(value);
            }
            if(active.Count<12||last-first<15)return "Too little speech. Speak in several natural phrases.";
            if(Quantile(active,.9)-Quantile(active,.1)<3)
                return "Level too steady. Use natural speech and pause between phrases.";
            var median=Quantile(active,.5);
            if(median> -6)return "Input is too loud. Lower the mic gain and repeat.";
            level=median;
            return null;
        }
    }

    internal static class SpeechMatch
    {
        internal static string Estimate(Settings settings,Pad pad,double below,out double gain)
        {
            gain=pad.GainDb;
            if(pad.VolumeLocked)return "Unlock the pad volume first.";
            var reference=settings.SpeechLevel;
            if(reference==null||!reference.Matches(settings))return "Measure a reference for this mic channel first.";
            if(pad.Missing||!(pad.PeakDb>=-70&&pad.PeakDb<=30)||!(pad.LiveSend>0&&pad.LiveSend<=2))
                return "Use an audible source with a nonzero live send.";
            if(!(below>=0&&below<=12&&pad.MonitorSend>=0&&pad.MonitorSend<=2))
                return "Check the pad levels.";
            double auto=Media.AutoGain(pad);
            double live=Media.Db(pad.LiveSend)+Math.Min(settings.LiveDb,Media.Db(4));
            // Include the global local level on private preview, where the monitor send is ignored.
            double local=Math.Max(0,Media.Db(pad.MonitorSend))+Math.Min(settings.LocalDb,Media.Db(4));
            double raw=pad.PeakDb+auto;
            double target=reference.PeakDb-below;
            double remaining=Media.Db(.85-Media.Ratio(reference.PeakDb));
            double db=Math.Min(target,remaining)-raw-live;
            db=Math.Min(db,-6-raw-Math.Max(0,Math.Max(live,local)));
            db=Math.Min(db,Math.Min(6,Math.Min(6-auto,pad.GainDb+6)));
            // Round down to the actual editor step so rounding never consumes the margin.
            db=Math.Floor(db*2)/2;
            if(!(db>=-60&&db<=6))return "Check the pad levels.";
            gain=db;return null;
        }
    }

    public partial class Controller
    {
        internal int SpeechSession {get{return session;}}
        internal bool CanMeasureSpeech {
            get{return CanUseMic&&!closing&&!connecting&&!Hidden&&State.Attached&&State.Rate>0&&
                !State.Armed&&!State.Muted&&!State.Recording&&!State.Loopback&&!State.Preview&&State.Playing==0&&
                Settings.Channel>=1&&Settings.Channel<=3&&(!Settings.Standalone||Settings.MicDevice!="none")&&
                RouteKey()==connectedRoute;}
        }
        internal bool StoreSpeechReference(SpeechReference next)
        {
            if(next!=null&&(!CanMeasureSpeech||!next.Matches(Settings)))return false;
            var old=Settings.SpeechLevel;
            try{Settings.SpeechLevel=next;SaveSettings(true);return true;}
            catch(Exception e){Settings.SpeechLevel=old;Message(e.Message);return false;}
        }
    }
}
