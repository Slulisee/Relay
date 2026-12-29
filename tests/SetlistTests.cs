using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class SetlistTests
    {
        static Controller app;
        static int result=1,checks;
        static void Check(bool success,string label)
        {
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app?.State.Phase+" / "+app?.State.Note);
            checks++;Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> done,string label,int ms=4000)
        {
            var clock=Stopwatch.StartNew();
            while(!done()&&clock.ElapsedMilliseconds<ms)await Task.Delay(20);
            Check(done(),label);
        }
        [STAThread] public static int Main(string[] args)
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{Plan();if(!args.Contains("--plan"))await Run();Console.WriteLine("PASS "+checks+" setlist checks.");result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }

        static void Plan()
        {
            var list=new Setlist{Name="Bag",Order="Weighted shuffle",Cycles=4,Avoid=1};
            list.Tracks.Add(new SetTrack{Pad=1,Weight=3,Alternates={10,11}});
            list.Tracks.Add(new SetTrack{Pad=2,Weight=1});
            list.Tracks.Add(new SetTrack{Pad=3,Weight=2});
            list.Tracks.Add(new SetTrack{Pad=4,Role="Intro"});
            list.Tracks.Add(new SetTrack{Pad=5,Role="Outro"});
            list.Tracks.Add(new SetTrack{Pad=6,Role="Bed"});
            var first=SetPlanner.Build(list,937,false).Select(x=>x.Id).ToArray();
            Check(first.SequenceEqual(SetPlanner.Build(list,937,false).Select(x=>x.Id)),"fixed seed repeats");
            Check(!first.SequenceEqual(SetPlanner.Build(list,23,false).Select(x=>x.Id)),"different seed permutes");
            Check(first[0]==4&&first.Last()==5&&first.Length==26&&!first.Contains(6),"intro/outro once and independent bed");
            Check(first.Count(x=>x==2)==4&&first.Count(x=>x==3)==8,"exact weighted tickets");
            Check(first.Where(x=>x==1||x>=10).SequenceEqual(Enumerable.Range(0,4).SelectMany(x=>new[]{1,10,11})),"round-robin takes");
            var fair=new Setlist{Name="Balanced",Order="Shuffle",Avoid=2,Cycles=4};
            foreach(var id in new[]{1,2,3})fair.Tracks.Add(new SetTrack{Pad=id});
            Check(Enumerable.Range(0,250).All(seed=>{
                var bag=SetPlanner.Build(fair,seed,false);
                return Enumerable.Range(2,bag.Count-2).All(i=>bag[i].Id!=bag[i-1].Id&&bag[i].Id!=bag[i-2].Id);
            }),"avoid last two across 250 seeded orders");
            fair.Tracks.RemoveRange(1,2);
            Check(SetPlanner.Build(fair,112,false).Count==4,"single item can repeat without spinning");
            var tooMany=list.Copy();tooMany.Tracks[0].Loops=16;tooMany.Cycles=16;
            Check(SetPlanner.Issue(tooMany)!=null,"reject unbounded playlist");
            Check(SetPlanner.Snap(1126,125,120,2)==2125&&SetPlanner.Snap(1125,125,120,2)==1125,"beat edge and rounding");
            Check(Enumerable.Range(40,201).All(tempo=>{
                var p=new Setlist{Bpm=tempo,CountIn=1,GridBeats=1};
                return SetPlanner.First(100,100,p)==100+(long)Math.Round(60000d/tempo);
            }),"one-beat count-in across all legal tempos");
            var taps=new TapClock();
            Check(taps.Tap(100)==0&&taps.Tap(600)==120&&taps.Tap(1100)==120&&taps.Tap(2000)==120&&taps.Tap(4200)==0,"tap tempo median and reset");
        }
        static async Task Run()
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Notify+=s=>Console.WriteLine("notice | "+s);
            var pads=app.Pads;
            foreach(var pad in pads.Take(6)){pad.End=.32;pad.Mode="Restart";}
            var show=new Setlist{Name="Show",DelayMs=90,CountIn=1,Bpm=240,GridBeats=1};
            show.Tracks.Add(new SetTrack{Pad=pads[0].Id,Role="Intro"});
            show.Tracks.Add(new SetTrack{Pad=pads[1].Id,Loops=2});
            show.Tracks.Add(new SetTrack{Pad=pads[2].Id,Role="Outro"});
            show.Tracks.Add(new SetTrack{Pad=pads[7].Id,Role="Bed"});
            Check(app.SaveSetlist(show),"saved setlist");
            var broken=show.Copy();broken.Name="Other";broken.Tracks[1].Pad=999;
            Check(!app.SaveSetlist(broken),"missing sound rejected before save");
            app.Start();await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"isolated simulated engine");
            Check(await app.ConnectAsync(),"connected synthetic planes");
            Check(!app.StartSetlist(show,false)&&app.ActiveSetlist==null,"disarmed run blocked without queued playback");
            Check(app.StartSetlist(show,true)&&app.PrivateSetlist,"start private countdown");
            await Task.Delay(150);Check(!app.State.Preview&&app.State.Playing==0,"count-in silence");
            await Wait(()=>app.State.Preview&&!app.State.Armed&&app.State.Playing==0&&app.State.A1>0,"private preview skips live bed");
            app.StopPreview();await Wait(()=>app.ActiveSetlist==null&&!app.State.Preview,"stop private playlist");
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"armed simulator");
            await Wait(()=>app.State.Armed,"live simulator status");
            long anchor=app.SetlistClock;
            Check(app.StartSetlist(show,false,anchor),"scheduled live start");
            long due=app.SetlistTarget;
            Check(due-anchor==500,"90 ms talk delay plus one count-in beat quantizes to the 500 ms grid line");
            Check(app.QueueNext(pads[3].Id)&&app.QueueNext(pads[4].Id)&&app.QueueSize==2,"two queue-next requests");
            await Wait(()=>app.IsPlaying(pads[0])&&app.IsPlaying(pads[7]),"intro and looping bed share the start");
            long late=app.SetlistClock-due;
            Console.WriteLine("First observed start relative to target "+late+" ms");
            Check(late>=0&&late<200,"start within the dispatcher tolerance");
            await Wait(()=>app.CurrentTrack==pads[3].Id&&app.IsPlaying(pads[3]),"first queued pad before main track");
            await Wait(()=>app.CurrentTrack==pads[4].Id&&app.IsPlaying(pads[4]),"second queued pad is FIFO");
            await Wait(()=>app.CurrentTrack==pads[1].Id&&app.IsPlaying(pads[1]),"main loop");
            await Task.Delay(410);
            Check(app.CurrentTrack==pads[1].Id&&app.IsPlaying(pads[1]),"loop plays beyond one source duration");
            await Wait(()=>app.CurrentRole=="Outro"&&app.IsPlaying(pads[2])&&!app.IsPlaying(pads[7]),"bed stops before outro");
            await Wait(()=>app.ActiveSetlist==null&&app.State.Playing==0,"natural completion");
            var fast=show.Copy();fast.DelayMs=fast.GridBeats=fast.CountIn=0;
            app.StartSetlist(fast,false);await Wait(()=>app.IsPlaying(pads[0])&&app.IsPlaying(pads[7]),"restart setlist");
            await Task.Delay(50);
            app.AdvanceSetlist(false);
            await Wait(()=>app.IsPlaying(pads[1]),"skip jumps forward");
            app.QueueNext(pads[4].Id);app.AdvanceSetlist(true);
            await Wait(()=>app.CurrentRole=="Outro"&&app.IsPlaying(pads[2])&&app.QueueSize==0,"finish skips queue and plays outro");
            app.CancelSetlist();await Wait(()=>app.ActiveSetlist==null&&app.State.Playing==0,"cancel releases current track");
            app.Play(pads[6]);await Wait(()=>app.IsPlaying(pads[6]),"independent playback started");
            app.StartSetlist(fast,false);await Wait(()=>app.IsPlaying(pads[0]),"playlist while unrelated pad is active");
            app.CancelSetlist();Check(app.IsPlaying(pads[6]),"cancel leaves unrelated pad active");
            app.Stop();await Wait(()=>app.State.Playing==0,"global stop clears unrelated pad");
            app.StartSetlist(show,false);app.Stop();await Task.Delay(610);
            Check(app.ActiveSetlist==null&&app.State.Playing==0,"stop cancels count-in");
            var oldVoice=pads[1].SceneVoice;
            pads[1].SceneVoice=3;
            app.Voice(2);await Wait(()=>app.State.Voice==2,"voice before setlist Clean");
            app.StartSetlist(show,false);app.Voice(0);
            await Wait(()=>app.IsPlaying(pads[1])&&app.IsPlaying(pads[7]),"Clean preserves pending setlist and bed");
            await Task.Delay(90);
            Check(app.State.Voice==0,"linked voice in previously started setlist stays cancelled");
            app.CancelSetlist();await Wait(()=>app.State.Playing==0,"cleaned setlist releases normally");
            pads[1].SceneVoice=oldVoice;
            app.StartSetlist(show,false);await app.ArmAsync(false);
            await Wait(()=>!app.State.Armed&&app.ActiveSetlist==null,"disarm cancels schedule");
            await app.ArmAsync(true);await Wait(()=>app.State.Armed,"rearmed after disarm");
            app.StartSetlist(fast,false);await Wait(()=>app.State.Playing>0,"active setlist before mute");app.Mute(true);
            await Wait(()=>app.State.Muted&&!app.State.Armed&&app.ActiveSetlist==null&&app.State.Playing==0,"mute cancels playing list");
            app.Shutdown();app=new Controller();app.Initialize(root,true);
            Check(app.ActiveSetlist==null&&app.Settings.Setlists.Single().Tracks[1].Loops==2,"restart keeps definitions only");
        }
    }
}
