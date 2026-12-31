using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Diagnostics;
using static Relay.Ui;

namespace Relay
{
    internal sealed class SignalHealth
    {
        internal long Blocks,Misses,Drops,Overflows;
        internal int Median,P99,P999,Rate,Frames,Eq;
        internal long PeriodSamples=-1;
        internal int Period99,Period999;
        internal double Master,Guard,Correlation;
        internal bool HasSignal,Valid,Windows;
        internal double Speech,Pads,Mix,Monitor;
        internal bool HasHold;
        internal double SpeechHold,PadsHold,MixHold,MonitorHold;
        internal long Gaps,MicMissing,SendMissing,MicDiscarded,SendDiscarded;
        internal bool PacketIssue=>Windows&&(Gaps>0||MicMissing>0||SendMissing>0||MicDiscarded>0||SendDiscarded>0);
        internal string PacketLine=>!Windows?"":Loc.Text("Mic gap flags")+"   "+Gaps+"\n"+
            Loc.Text("Missing frames")+"   "+Loc.Text("Mic")+" "+MicMissing+"   ·   "+Loc.Text("Send")+" "+SendMissing+"\n"+
            Loc.Text("Discarded frames")+"   "+Loc.Text("Mic")+" "+MicDiscarded+"   ·   "+Loc.Text("Send")+" "+SendDiscarded;
        internal double Period {get{return Rate<=0?0:1000000.0*Frames/Rate;}}
        internal bool Late {get{return Misses>0||Drops>0||Overflows>0;}}
        internal bool Collecting=> (PeriodSamples<0?Blocks:PeriodSamples)<1000;
        internal bool NearBudget=>!Collecting&&(PeriodSamples>=0
            ?Period99>200||Period999>350
            :P99==0||P999==0||P99>Period*.20||P999>Period*.35);
        internal static string Fraction(int value)=>value>1000?">100%":(value/10d).ToString("0.0",CultureInfo.InvariantCulture)+"%";
        internal string BudgetLine=>PeriodSamples<=0?"":"p99 / p99.9   "+Fraction(Period99)+" / "+Fraction(Period999);
        internal static SignalHealth Parse(string[] raw){
            if(raw==null||!(raw.Length==15&&raw[1]=="1"||raw.Length==18&&raw[1]=="2"||raw.Length==29&&raw[1]=="3"||raw.Length==33&&raw[1]=="4")||raw[0]!="OK")throw new InvalidDataException();
            Func<int,long> n=i=>{long v;if(!long.TryParse(raw[i],NumberStyles.None,CultureInfo.InvariantCulture,out v))throw new InvalidDataException();return v;};
            Func<int,double> f=i=>{double v;if(!double.TryParse(raw[i],NumberStyles.Float,CultureInfo.InvariantCulture,out v)||double.IsInfinity(v)||double.IsNaN(v))throw new InvalidDataException();return v;};
            var s=new SignalHealth{Blocks=n(2),Median=checked((int)n(3)),P99=checked((int)n(4)),P999=checked((int)n(5)),
                Misses=n(6),Drops=n(7),Overflows=n(8),Guard=f(9),Master=f(10),Eq=raw[11]=="-1"?-1:checked((int)n(11)),
                Correlation=f(12),Rate=checked((int)n(13)),Frames=checked((int)n(14))};
            if(s.Eq>1||s.Guard<0||s.Guard>1||s.Master< -60||s.Master>12||s.Rate>192000||s.Frames>8192)throw new InvalidDataException();
            if(raw.Length>=18){
                s.PeriodSamples=n(15);
                var p99=n(16);var p999=n(17);
                if(p999>1001||p99>p999||s.PeriodSamples==0&&p999!=0)throw new InvalidDataException();
                s.Period99=(int)p99;s.Period999=(int)p999;
            }
            if(raw.Length>=29){
                if(n(22)>1||n(28)>1)throw new InvalidDataException();
                s.HasSignal=true;s.Valid=raw[22]=="1";s.Windows=raw[28]=="1";
                Func<int,double> peak=i=>{
                    double v=f(i);
                    if(v<0||v>float.MaxValue||!s.Valid&&v!=0)throw new InvalidDataException();
                    return v;
                };
                s.Speech=peak(18);s.Pads=peak(19);s.Mix=peak(20);s.Monitor=peak(21);
                s.Gaps=n(23);s.MicMissing=n(24);s.SendMissing=n(25);s.MicDiscarded=n(26);s.SendDiscarded=n(27);
                if(raw.Length==33){
                    s.HasHold=true;
                    s.SpeechHold=peak(29);s.PadsHold=peak(30);s.MixHold=peak(31);s.MonitorHold=peak(32);
                    if(s.SpeechHold<s.Speech||s.PadsHold<s.Pads||s.MixHold<s.Mix||s.MonitorHold<s.Monitor)
                        throw new InvalidDataException();
                }
            }
            return s;
        }
        internal string Summary(bool includeHold=false){
            return String.Format(CultureInfo.InvariantCulture,"Blocks {0} · p50/p99/p99.9 bounds (µs, 0 = unavailable) {1}/{2}/{3}\nMisses {4} · drops {5} · overflows {6}\nLimiter multiplier {7:0.000} · correlation {8:0.00}",
                Blocks,Median,P99,P999,Misses,Drops,Overflows,Guard,Correlation)
                +(PeriodSamples>0?"\nPeriod use · "+BudgetLine:"")
                +(Valid?String.Format(CultureInfo.InvariantCulture,"\nMixer peaks (linear) · speech {0:G5}, pads {1:G5}, mix {2:G5}, monitor {3:G5}",Speech,Pads,Mix,Monitor):"")
                +(includeHold&&Valid&&HasHold?String.Format(CultureInfo.InvariantCulture,"\n1 s maxima (linear) · speech {0:G5}, pads {1:G5}, mix {2:G5}, monitor {3:G5}",SpeechHold,PadsHold,MixHold,MonitorHold):"")
                +(Windows?"\n"+PacketLine:"");
        }
    }

    public partial class Controller
    {
        internal async Task<SignalHealth> ReadHealth(bool requireAttached=true,bool requestHold=false){
            if((requireAttached&&!State.Attached)||engine==null)throw new InvalidOperationException();
            var link=engine;
            if(requestHold){
                try{return SignalHealth.Parse(await link.Send("HEALTH","HOLD"));}
                catch(InvalidOperationException){/* Earlier four-meter engine. */}
            }
            try{return SignalHealth.Parse(await link.Send("HEALTH","SIGNAL"));}
            catch(InvalidOperationException){/* Older engines have timing only. */}
            try{return SignalHealth.Parse(await link.Send("HEALTH","PERIOD"));}
            catch(InvalidOperationException){return SignalHealth.Parse(await link.Send("HEALTH"));}
        }
    }

    public sealed partial class MainWindow
    {
        void OpenSignal(){
            var host=PanelView("Signal check");
            var panel=Col();
            var idle=Col();
            Add(host,idle,0);Add(host,panel,0);
            Add(idle,T("Connect your audio first.",16,Ink,true),0);
            Add(idle,Note("Connect in Audio setup. Keep pads disarmed while you check the mic and timing."));
            Section(idle,"Signal path");
            Add(idle,Note(S.Standalone?"Microphone → Relay → monitor":"Strip 1 → Relay → B1",Ink),6);
            Add(idle,Note("This panel reads levels and timing. It never plays a test sound.",Muted));
            var levels=new SignalLevels(S.Standalone);
            Add(panel,levels.View,0);
            bool requestHold=true;
            var hold=Switch("Hold peaks for 1 s",false,levels.SetHold);
            hold.Visibility=Visibility.Collapsed;
            Add(panel,hold,6);
            var result=Note("Connect your audio first.",Muted);
            var baseRow=Note("",Muted,13);
            Add(panel,result,16);Add(panel,baseRow,4);
            var meter=Columns(-1,-1,-1);
            var stats=Enumerable.Range(0,3).Select(i=>T("—",18,Ink,true)).ToArray();
            string[] labels={"p50","p99","p99.9"};
            for(int i=0;i<3;i++)Put(meter,Col(T(labels[i],12,Muted),Space(stats[i],0,5)),i);
            Add(panel,Box(meter,Bg,12,10));
            Add(panel,Note("Callback time in µs since connection. Upper bounds exclude the driver, device and chat delay.",Muted,12),6);
            var budget=Note("",Muted,12);Add(panel,budget,4);
            var totals=Note("",Ink);Add(panel,totals);
            var packets=Note("",Muted,12);Add(panel,packets,4);
            Section(panel,"Pad response");
            var times=app.PadTimes;
            var timing=Columns(-1,-1,-1);
            var padValues=Enumerable.Range(0,3).Select(i=>T("—",17,Ink,true)).ToArray();
            string[] headings={"Last pad","p95","Starts"};
            for(int i=0;i<3;i++)Put(timing,Col(T(headings[i],12,Muted),Space(padValues[i],0,5)),i);
            Add(panel,Box(timing,Bg,12,10),4);
            var hint=Note("Play a pad live to measure its response.",Muted,12);
            hint.Focusable=true;
            System.Windows.Input.KeyboardNavigation.SetIsTabStop(hint,false);
            Add(panel,hint,6);
            long displayed=-1;
            var reset=Btn("Reset pad timing",null);
            Add(panel,reset,7);
            Action showPads=()=>{
                if(times.Revision==displayed)return;
                displayed=times.Revision;
                padValues[0].Text=times.Count==0?"—":times.Last.ToString("0.0",Inv)+" ms";
                padValues[1].Text=times.Count<20?"—":times.P95.ToString("0.0",Inv)+" ms";
                padValues[2].Text=times.Count.ToString(Inv);
                hint.Text=Loc.Text(times.Count==0?"Play a pad live to measure its response.":
                    "Direct starts only, from desktop trigger to first rendered block. Includes loading. Excludes device and chat delay. p95 uses 20 to 100 starts.");
                if(times.Count==0&&reset.IsKeyboardFocusWithin)hint.Focus();
                reset.IsEnabled=times.Count>0;
            };
            reset.Click+=(s,e)=>{times.Clear();showPads();};
            showPads();
            Section(panel,"Signal path");
            var path=Note("",Ink);Add(panel,path,4);
            var bus=Note("",Muted);Add(panel,bus,7);
            var warning=Note("",Gold);Add(panel,warning,6);
            var post=Note("EQ and gain on the B1 master act after Relay. Confirm the final level with the Windows meter.",Muted,12);Add(panel,post);
            string last="";
            var copy=Btn("Copy anonymous report",()=>{
                try{Clipboard.SetText(app.SupportReport()+(last==""?"":"\n"+last+times.Summary()));Message("Copied the local activity report.");}
                catch(Exception e){Message(e.Message);}
            });
            Add(host,copy,16);
            var routes=Btn("Audio setup",OpenRoutes,"link");
            if(S.Standalone)Footer(routes);
            else Footer(Pair(routes,Btn("Check B1",OpenRouteCheck,"wave")));
            var next=Stopwatch.StartNew();
            bool busy=false,closed=false;
            Action clear=()=>{
                levels.Clear();
                last=baseRow.Text=budget.Text=totals.Text=path.Text=warning.Text=bus.Text=packets.Text="";
                foreach(var t in stats)t.Text="—";
            };
            Action draw=async ()=>{
                if(closed||busy)return;
                busy=true;
                try{
                    panel.Visibility=Live.Attached?Visibility.Visible:Visibility.Collapsed;
                    idle.Visibility=Live.Attached?Visibility.Collapsed:Visibility.Visible;
                    if(!Live.Attached){clear();result.Text="Connect your audio first.";result.Foreground=B(Gold);return;}
                    var s=await app.ReadHealth(requestHold:requestHold);if(closed)return;
                    if(!Live.Attached){clear();return;}
                    requestHold=s.HasHold;
                    hold.Visibility=s.HasHold?Visibility.Visible:Visibility.Collapsed;
                    levels.Update(s);
                    packets.Text=s.PacketLine;packets.Foreground=B(s.PacketIssue?Gold:Muted);
                    packets.Visibility=s.Windows?Visibility.Visible:Visibility.Collapsed;
                    last=s.Summary(levels.Holding);
                    showPads();
                    result.Text=s.Late?"Missed audio deadline or dropped work":s.PacketIssue?"Check Windows audio queues":s.NearBudget?"Above target":s.Collecting?"Collecting timing samples…":"Within timing targets";
                    result.Foreground=B(s.Late?Red:s.NearBudget||s.PacketIssue?Gold:s.Collecting?Muted:Mint);
                    budget.Text=s.BudgetLine==""?"":Loc.Text("Share of each block’s period")+"   ·   "+s.BudgetLine;
                    baseRow.Text=(app.Fake?Loc.Text("Simulation")+" · ":"")+s.Rate+" Hz · "+s.Frames+" · "+(s.Period/1000).ToString("0.00",Inv)+" ms";
                    int[] values={s.Median,s.P99,s.P999};
                    for(int i=0;i<3;i++)stats[i].Text=values[i]==0?"—":"≤ "+values[i];
                    totals.Text=Loc.Text("Callbacks")+"   "+s.Blocks.ToString("N0",Inv)+"\n"+Loc.Text("Misses")+"   "+s.Misses+"   ·   "+Loc.Text("Drops")+"   "+s.Drops+"   ·   "+Loc.Text("Overflows")+"   "+s.Overflows;
                    Func<double,string> peak=x=>x<=0?"−∞":(20*Math.Log10(x)).ToString("0.0",Inv);
                    path.Text="L  "+peak(Live.Left)+"   R  "+peak(Live.Right)+"   dBFS\n"+
                        (s.HasSignal?"":(S.Standalone?"OUT":"B1")+"  "+peak(Live.B1)+"    "+(S.Standalone?"MON":"A1")+"  "+peak(Live.A1)+"   dBFS\n")+
                        Loc.Text("Limiter")+"   "+peak(s.Guard)+" dB   ·   "+Loc.Text("Correlation")+"   "+s.Correlation.ToString("0.00",Inv);
                    post.Visibility=bus.Visibility=s.Eq<0?Visibility.Collapsed:Visibility.Visible;
                    bus.Text=s.Eq<0?"":"B1   "+Db(s.Master)+"   ·   EQ   "+Loc.Text(s.Eq==1?"On":"Off");
                    warning.Text=s.Eq>=0&&s.Master>0?"B1 gain adds level after limiting. Check for clipping.":s.Eq==1?"B1 EQ can change peak levels.":s.Correlation<-.65&&Live.Left>.001&&Live.Right>.001?"Check mono compatibility.":"";
                warning.Visibility=warning.Text==""?Visibility.Collapsed:Visibility.Visible;
                }catch(Exception){if(!closed){clear();result.Text="Timing unavailable";result.Foreground=B(Gold);}}
                finally{next.Restart();busy=false;}
            };
            panelTick=()=>{
                if(!Live.Attached&&panel.Visibility==Visibility.Visible){
                    clear();requestHold=true;panel.Visibility=Visibility.Collapsed;idle.Visibility=Visibility.Visible;
                }
                if(Live.Attached&&next.ElapsedMilliseconds>=(S.QuietMotion?250:55))draw();
            };
            panelCleanup=()=>closed=true;draw();
        }
    }
}
