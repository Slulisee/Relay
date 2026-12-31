using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal Pad RevisionMarker(string label,float level=.55f){
            var p=media.Store(Enumerable.Repeat(level,19200).ToArray(),label,Boards[0],"");
            p.FadeInMs=p.FadeOutMs=0;p.DuckUnderSpeech=false;p.Mode="Restart";
            if(!Append(new List<Pad>{p},Boards[0]))throw new Exception("Test pad unavailable");
            return p;
        }
        internal async Task<Action> RevisionBarrier(int id){
            if(!simulated||!State.Armed)throw new Exception("Isolated simulation required");
            await loading.WaitAsync();
            try{
                loaded.Remove(id);await loader.Send("UNLOAD",id);
                return ()=>loading.Release();
            }catch{loading.Release();throw;}
        }
        internal bool RevisionPending=>launching.Count!=0;
        internal bool RevisionIdle=>preloading==null&&!RevisionPending;
        internal async Task RevisionJobs(){if(!await jobs.WaitAsync(4000))throw new TimeoutException("Import timeout");jobs.Release();}
    }

    // Block the real loader after a cold press. Inspect the complete simulated
    // mix so a brief obsolete cue cannot slip between consecutive meter reads.
    internal static class PadRevisionTests
    {
        static Controller app;
        static int failed,exit=1;
        static readonly List<string> notices=new List<string>();
        static string replacement;
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();exit=failed==0?0:1;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return exit;
        }
        static void Check(bool ok,string label){
            if(!ok)failed++;
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
        }
        static async Task Until(Func<bool> ready,string label){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<5500)await Task.Delay(8);
            if(!ready())throw new TimeoutException(label+" / "+String.Join(" · ",notices));
        }
        static async Task Trial(string label,bool expected,Action<Pad> trigger,Func<Pad,Task> change,bool undo=false){
            var p=app.RevisionMarker(label);
            if(undo){var copy=p.Clone();copy.Start=.05;app.Save(copy);p=app.Pads.Last();}
            await Until(()=>app.RevisionIdle,"Preload");
            var capture=app.CheckMix(ReviewTap.Mix,1);
            await Until(()=>app.CheckSeconds>0,"Mix capture");
            var release=await app.RevisionBarrier(p.Id);
            notices.Clear();
            try{
                trigger(p);
                if(!app.RevisionPending)throw new Exception("Press was not blocked: "+label);
                await change(p);
                if(!expected&&app.Pads.Contains(p)&&!p.Missing)throw new Exception("Edit did not change the pad");
            }finally{release();}
            await Until(()=>!app.RevisionPending,"Dispatch");
            var take=await capture;
            try{
                var samples=take.Mix.Samples;
                int frames=0;
                for(int i=1;i<samples.Length;i+=2)if(samples[i]>.3f)frames++;
                Check((expected?frames>0:frames==0)&&p.Uses==(expected?1:0)&&
                    !notices.Any(x=>x==Link.ExpiredCue),label+" · marker frames "+frames+" · uses "+p.Uses);
            }finally{take.Clear();}
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Notify+=notices.Add;app.Initialize(root,true);
            replacement=Path.Combine(root,"other.wav");
            var other=app.RevisionMarker("Other",-.55f);new Media(root).Export(other,replacement);
            app.Start();await Until(()=>app.State.Phase=="ready"&&app.State.Simulated,"Simulated engine");
            if(!await app.ConnectAsync()||!await app.ArmAsync(true))throw new Exception("Simulation could not arm");
            await Until(()=>app.State.Armed,"Simulation arm");
            await Trial("edit silences the old send",false,p=>app.Play(p),p=>{
                var edit=p.Clone();edit.LiveSend=0;app.Save(edit);return Task.CompletedTask;
            });
            await Trial("relink during remote press",false,p=>app.RemoteDown(p,out _),async p=>{
                app.Relink(p,replacement);await app.RevisionJobs();
                if(app.Pads.Last().Hash==p.Hash)throw new Exception("Relink failed");
            });
            await Trial("undo of a changed cut",false,p=>app.Play(p),p=>{app.Undo();return Task.CompletedTask;},true);
            await Trial("undo of imported sound",false,p=>app.Play(p),p=>{app.Undo();return Task.CompletedTask;});
            await Trial("hold gesture loses its source",false,p=>app.RunGesture(new Gesture{
                Target="Play pad",Id=p.Id,Key="Ctrl+F7",Mode="While held"}),p=>{
                var edit=p.Clone();edit.GainDb=-60;app.Save(edit);return Task.CompletedTask;
            });
            await Trial("missing audio",false,p=>app.Play(p),p=>{p.Missing=true;return Task.CompletedTask;});
            await Trial("unchanged direct press",true,p=>app.Play(p),p=>Task.CompletedTask);
            await Trial("unrelated edit during remote press",true,p=>app.RemoteDown(p,out _),p=>{
                var edit=app.Pads[0].Clone();edit.Tags="new tag";app.Save(edit);return Task.CompletedTask;
            });
            await Trial("moving the same sound",true,p=>app.Play(p),p=>{app.Move(p,-1);return Task.CompletedTask;});
            var local=app.RevisionMarker("Preview");
            var draft=local.Clone();draft.Pitch=1;
            int token=app.PreviewDraft(draft,true);
            await Until(()=>app.State.Preview&&app.State.Playing==0&&app.State.A1>.02,"Draft monitor");
            app.StopDraft(token);await Until(()=>!app.State.Preview,"Stop draft");
            Check(local.Uses==0,"private draft keeps the original unplayed");
            var variant=local.Clone();variant.Priority=2;
            app.Play(variant);await Until(()=>variant.Uses==1,"Detached variant");
            Check(local.Uses==0,"detached priority variant retains its own play count");
            app.Stop();
            Check(await app.ArmAsync(false),"simulation disarmed");
        }
    }
}
