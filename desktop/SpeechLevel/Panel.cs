using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenSpeechLevel()
        {
            var panel=PanelView("Speech reference");
            Add(panel,Note("Measure ten seconds of existing mic meter readings. Only the reference level and input selection are saved.",Muted),0);
            Add(panel,Note("A disarmed board can still pass your microphone to other apps. Use a private test.",Gold,12),6);
            var prior=Note("",Mint);
            Add(panel,prior);
            Add(panel,Note("Stay quiet for the first 1.5 seconds. When prompted, speak in short phrases at your usual distance."));
            var status=Note("",Ink);
            var countdown=T("",28,Mint,true);
            var progress=new ProgressBar{Minimum=0,Maximum=SpeechWindow.Length,Height=6,Foreground=B(Mint),Background=B(Tile)};
            Add(panel,status);
            Add(panel,countdown,2);Add(panel,progress,4);
            var start=Btn("Measure · 10 s",null,"wave",Mint,MintInk);
            var cancel=Btn("Cancel",null);
            var save=Btn("Use reference",null,"check",Mint,MintInk);
            var clear=Btn("Clear reference",null);
            Add(panel,Pair(start,cancel));
            Add(panel,Pair(save,clear));
            Add(panel,Note("This estimates speech peaks. Noise can resemble speech. Both channels use an average of their peaks. Repeat after changing inputs or gain.",Muted,12));
            Footer(Btn("Audio setup",OpenRoutes));
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
            var elapsed=new Stopwatch();
            SpeechWindow window=null;
            SpeechReference candidate=null;
            int session=0,channel=0,rate=0;
            string input=null;
            bool closed=false;
            Func<bool> valid=()=>app.CanMeasureSpeech&&app.SpeechSession==session&&S.Channel==channel&&
                Live.Rate==rate&&SpeechReference.InputOf(S)==input&&WindowState!=WindowState.Minimized;
            Action draw=()=>{
                var saved=S.SpeechLevel;
                prior.Text=saved==null?"No reference saved.":!saved.Matches(S)?"Measure a reference for this mic channel first.":
                    Loc.Text("Saved level")+"   "+saved.PeakDb.ToString("0.#",Inv)+" dBFS";
                start.IsEnabled=window==null&&app.CanMeasureSpeech;
                cancel.IsEnabled=window!=null||candidate!=null;
                save.IsEnabled=candidate!=null&&valid();
                clear.IsEnabled=window==null&&saved!=null;
            };
            Action<string> reset=reason=>{
                timer.Stop();elapsed.Stop();window=null;candidate=null;
                countdown.Text="";progress.Value=0;
                status.Text=reason;status.Foreground=B(Muted);draw();
            };
            const string need="Connect, choose a mic channel, disarm and stop previews or recording.";
            Action refresh=()=>{
                if(closed)return;
                if((window!=null||candidate!=null)&&!valid()){reset("Route changed. Start a new measurement.");return;}
                if(window==null&&candidate==null&&!app.CanMeasureSpeech)status.Text=need;
                else if(window==null&&candidate==null&&status.Text==Loc.Text(need))status.Text="Ready";
                draw();
            };
            Action samples=()=>{
                if(closed||window==null)return;
                if(!valid()){reset("Route changed. Start a new measurement.");return;}
                long ms=elapsed.ElapsedMilliseconds;
                if(ms<SpeechWindow.Length)window.Add((int)ms,Live.Left,Live.Right);
            };
            timer.Tick+=(s,e)=>{
                if(closed||window==null)return;
                if(!valid()){reset("Route changed. Start a new measurement.");return;}
                long ms=elapsed.ElapsedMilliseconds;
                progress.Value=Math.Min(SpeechWindow.Length,ms);
                if(ms<SpeechWindow.Length){
                    status.Text=ms<SpeechWindow.Quiet?"Stay quiet":"Speak normally";
                    countdown.Text=((SpeechWindow.Length-ms)/1000d).ToString("0.0",Inv)+" s";
                    return;
                }
                timer.Stop();elapsed.Stop();
                double level;
                var error=window.Finish(out level);window=null;
                if(error!=null){reset(error);status.Foreground=B(Gold);return;}
                candidate=new SpeechReference{PeakDb=level,Channel=channel,Input=input};
                status.Text="Typical active peak";status.Foreground=B(Mint);
                countdown.Text=level.ToString("0.#",Inv)+" dBFS";draw();
            };
            start.Click+=(s,e)=>{
                if(window!=null||!app.CanMeasureSpeech)return;
                session=app.SpeechSession;channel=S.Channel;rate=Live.Rate;input=SpeechReference.InputOf(S);
                candidate=null;window=new SpeechWindow(channel);progress.Value=0;
                status.Text="Stay quiet";countdown.Text="10.0 s";status.Foreground=B(Mint);
                elapsed.Restart();timer.Start();draw();
            };
            cancel.Click+=(s,e)=>reset("Ready");
            clear.Click+=(s,e)=>{if(window==null&&app.StoreSpeechReference(null))reset("No reference saved.");};
            save.Click+=(s,e)=>{
                if(candidate==null||!valid()||!app.StoreSpeechReference(candidate)){reset("Reference unavailable. Measure again.");return;}
                reset("Reference saved. Choose Match speech level in a pad editor.");
            };
            app.Meters+=samples;
            panelCleanup=()=>{closed=true;timer.Stop();elapsed.Stop();app.Meters-=samples;window=null;candidate=null;};
            panelTick=refresh;
            reset(app.CanMeasureSpeech?"Ready":need);
        }
        void AddSpeechMatch(StackPanel panel,Pad draft,Action<double> setGain)
        {
            if(S.SpeechLevel==null||!S.SpeechLevel.Matches(S))return;
            double offset=3;
            double original=draft.GainDb,last=double.NaN;
            var options=Col();
            var toggle=Btn("Match speech level",()=>Ui.Show(options,options.Visibility!=Visibility.Visible),"wave");
            Add(panel,toggle);
            Add(options,Note(Loc.Text("Saved level")+"   "+S.SpeechLevel.PeakDb.ToString("0.#",Inv)+" dBFS",Mint),6);
            Add(options,Tune("Below speech",0,12,offset,1,x=>x.ToString("0",Inv)+" dB",x=>offset=x));
            Add(options,Note("Uses the full source peak and send levels. Boost is capped at 6 dB. Check the preview and save the pad to keep the gain.",Muted,12),4);
            var result=Note("",Muted,12);
            Add(options,Btn("Set draft gain",()=>{
                // Repeated clicks use the same starting gain until the user moves the slider.
                if(draft.GainDb!=last)original=draft.GainDb;
                var basis=draft.Clone();basis.GainDb=original;
                double gain;
                string error=SpeechMatch.Estimate(S,basis,offset,out gain);
                if(error!=null){result.Text=error;result.Foreground=B(Gold);return;}
                setGain(gain);last=gain;
                result.Text=Loc.Text("Gain")+"   "+Db(gain);
                result.Foreground=B(Mint);
            },"check"));
            Add(options,result,3);
            Ui.Show(options,false);Add(panel,options,0);
        }
    }
}
