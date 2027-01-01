using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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
            var clip=new Pad{Duration=3,Start=.5,End=2.5,LoopCrossfadeMs=100};
            Check(SetPlanner.PlayLengthMs(clip,3)==5800&&SetPlanner.PlayLengthMs(clip,1)==2000,
                "trimmed loop subtracts one overlap per wrap, single play unaffected");
            clip.Speed=2;
            Check(SetPlanner.PlayLengthMs(clip,3)==2800,"loop timing uses the rendered playback speed");
            clip.End=.75;clip.LoopCrossfadeMs=200;
            Check(SetPlanner.PlayLengthMs(clip,3)==250,"loop overlap cannot exceed half the rendered selection");
            var longPad=new Pad{Duration=14400};
            Check(SetPlanner.PlayLengthMs(longPad,16)==230400000,"long playlist arithmetic stays in range");
            var taps=new TapClock();
            Check(taps.Tap(100)==0&&taps.Tap(600)==120&&taps.Tap(1100)==120&&taps.Tap(2000)==120&&taps.Tap(4200)==0,"tap tempo median and reset");
        }
        static IEnumerable<T> Elements<T>(DependencyObject node) where T:DependencyObject
        {
            if(node is T item)yield return item;
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                foreach(var element in Elements<T>(child))yield return element;
        }
        // Exercise the real WPF controls off screen, including stale controls
        // from an earlier draw and identical pad IDs in the request list.
        static void QueuePanel(Setlist original)
        {
            var pads=app.Pads;
            var order=original.Copy();order.DelayMs=3000;order.Cycles=3;order.Order="Weighted shuffle";
            order.Tracks[1].Loops=1;order.Tracks[1].Weight=2;
            order.Tracks[1].Alternates.Add(pads[5].Id);
            order.Tracks.Add(new SetTrack{Pad=pads[4].Id});
            var expected=SetPlanner.Build(order,order.Seed,true).Select(x=>x.Id).ToArray();
            Check(app.StartSetlist(order,true)&&app.PrivateSetlist,"isolated rehearsal for queue editing");
            var initial=app.UpcomingSetlist().ToArray();
            int run=app.ActiveSetlistToken;
            Check(run>0&&!app.CanSkipSetlist&&app.CanFinishSetlist&&app.NextTrack==expected[0]&&
                initial.Select(c=>c.Id).SequenceEqual(expected)&&expected.Contains(pads[5].Id),
                "upcoming order shows the actual seeded draws and alternate takes");
            int a=pads[3].Id,b=pads[4].Id;
            Check(app.QueueNext(a)&&app.QueueNext(b)&&app.QueueNext(a)&&app.NextTrack==expected[0],
                "requests during count-in preserve the scheduled opener");
            var queue=app.UpcomingSetlist().Where(x=>x.Role=="Queue").ToArray();
            Check(!app.MoveQueued(queue[0],-1)&&!app.MoveQueued(queue[2],1)&&!app.RemoveQueued(initial[1]),
                "edits are bounded to pending requests");
            int lookups=0;
            Loc.Init(null,"en");
            var view=new SetlistQueueView(app,id=>{lookups++;return id==a?"Stop · Next":pads.First(p=>p.Id==id).Name;});
            view.Update();view.View.Measure(new Size(285,Double.PositiveInfinity));
            view.View.Arrange(new Rect(0,0,285,view.View.DesiredSize.Height));
            Func<string,Button> button=label=>Elements<Button>(view.View).Single(x=>AutomationProperties.GetName(x)==label);
            Action<Button> press=control=>{control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));view.Update();};
            int before=lookups;view.Update();
            Check(before==7&&lookups==before&&view.View.DesiredSize.Width<=285&&
                !button("Move earlier · 02 · Stop · Next").IsEnabled&&!button("Move later · 04 · Stop · Next").IsEnabled,
                "narrow queue renders four draws and all requests, stable on meter ticks");
            var stale=button("Remove from queue · 04 · Stop · Next");
            press(button("Move earlier · 04 · Stop · Next"));
            Check(app.UpcomingSetlist().Skip(1).Take(3).SequenceEqual(new[]{queue[0],queue[2],queue[1]})&&lookups==before,
                "move earlier reuses rows and targets just the second occurrence");
            press(button("Move later · 02 · Stop · Next"));
            Check(app.UpcomingSetlist().Skip(1).Take(3).SequenceEqual(new[]{queue[2],queue[0],queue[1]}),
                "move later exchanges two occurrences of the same sound");
            press(stale);press(stale);
            Check(app.QueueSize==2&&app.UpcomingSetlist().Skip(1).Take(2).SequenceEqual(queue.Take(2)),
                "remove follows the moved occurrence and stale clicks are harmless");
            foreach(string code in new[]{"de","fr","es","en"}){
                Loc.Init(null,code);view.Update();
                Check(button(Loc.Text("Remove from queue")+" · 02 · Stop · Next").IsEnabled&&
                    Elements<Button>(view.View).Count()==7&&(code=="en"||Loc.Text("Up next")!="Up next"),
                    "queue controls localize once and preserve literal pad names in "+code);
            }
            press(button("Clear queue"));
            Check(app.QueueSize==0&&app.UpcomingSetlist().SequenceEqual(initial),"clear preserves all scheduled draws");
            Check(Enumerable.Range(3,SetPlanner.MaxQueue-3).All(_=>app.QueueNext(a))&&!app.CanQueueSetlist&&!app.QueueNext(a),
                "removal and clearing preserve the per-run request bound");
            app.AdvanceSetlist(true);
            Check(app.ActiveSetlistToken==run&&!app.CanFinishSetlist&&!app.CanQueueSetlist&&app.QueueSize==0&&
                app.NextTrack==expected.Last()&&app.UpcomingCount==1,"finish during count-in targets the outro and clears requests");
            app.AdvanceSetlist(true);
            Check(app.ActiveSetlistToken==run,"repeating Finish leaves the outro scheduled");
            app.CancelSetlist();view.Update();
            Check(app.ActiveSetlistToken==0&&!app.CanSkipSetlist&&!app.CanFinishSetlist&&!app.CanQueueSetlist&&
                app.UpcomingCount==0&&view.View.Visibility==Visibility.Collapsed,"idle queue has no transport or stale rows");
            Check(app.StartSetlist(order,true)&&app.ActiveSetlistToken!=run&&app.QueueNext(a)&&
                !app.RemoveQueued(queue[0])&&!app.MoveQueued(queue[0],1)&&app.QueueSize==1,
                "old run callbacks cannot change a new run");
            app.CancelSetlist();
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
            QueuePanel(show);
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
            var firstRequest=app.UpcomingSetlist().Skip(1).First();
            Check(app.NextTrack==pads[0].Id&&!app.CanSkipSetlist,"count-in reports opener before live requests");
            await Wait(()=>app.IsPlaying(pads[0])&&app.IsPlaying(pads[7]),"intro and looping bed share the start");
            long late=app.SetlistClock-due;
            Console.WriteLine("First observed start relative to target "+late+" ms");
            Check(late>=0&&late<200,"start within the dispatcher tolerance");
            await Wait(()=>app.CurrentTrack==pads[3].Id&&app.IsPlaying(pads[3]),"first queued pad before main track");
            Check(!app.RemoveQueued(firstRequest)&&!app.MoveQueued(firstRequest,1)&&app.QueueSize==1&&app.NextTrack==pads[4].Id,
                "consumed occurrence cannot remove its successor");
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
            Check(!app.CanSkipSetlist,"skip immediately locks out a double tap");
            await Wait(()=>app.IsPlaying(pads[1]),"skip jumps forward");
            app.QueueNext(pads[4].Id);app.AdvanceSetlist(true);
            await Wait(()=>app.CurrentRole=="Outro"&&app.IsPlaying(pads[2])&&app.QueueSize==0,"finish skips queue and plays outro");
            app.AdvanceSetlist(true);
            Check(!app.CanFinishSetlist&&app.CurrentRole=="Outro","Finish during the outro keeps it playing");
            app.CancelSetlist();await Wait(()=>app.ActiveSetlist==null&&app.State.Playing==0,"cancel releases current track");
            var overlap=fast.Copy();
            overlap.Tracks.RemoveAll(t=>t.Role=="Bed"||t.Role=="Intro");
            overlap.Tracks[0].Loops=4;
            pads[1].LoopCrossfadeMs=100;
            Check(app.StartSetlist(overlap,false),"start a live synthetic crossfaded loop");
            await Wait(()=>app.CanSkipSetlist&&app.CurrentTrack==pads[1].Id,"crossfaded loop confirmed");
            long intended=SetPlanner.PlayLengthMs(pads[1],4);
            long scheduled=app.SetlistTarget-app.SetlistClock+app.SetlistElapsed;
            Check(intended==980&&scheduled>=intended-2&&scheduled<intended+175,
                "next cue accounts for all three 100 ms overlaps on four 320 ms passes");
            await Wait(()=>app.CurrentRole=="Outro"&&app.IsPlaying(pads[2]),"crossfaded loop hands off to the outro");
            app.CancelSetlist();pads[1].LoopCrossfadeMs=0;
            await Wait(()=>app.State.Playing==0,"crossfaded run stopped");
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
