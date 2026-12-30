// Standalone generated audio, disposable profile, local engine in simulation.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class SharePackTests
    {
        static int checks;
        static Controller app;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);
            checks++;Console.WriteLine("PASS "+label);
        }
        static void Reject(Action run,string label){
            try{run();}catch(InvalidDataException){Check(true,label);return;}
            throw new Exception("Accepted "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<6000)await Task.Delay(13);
            Check(ready(),label);
        }
        [STAThread] public static int Main(){
            int result=1;
            var d=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(d));
            d.BeginInvoke(new Action(async()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();d.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static string Manifest(string path){
            using(var zip=ZipFile.OpenRead(path))
            using(var reader=new StreamReader(zip.GetEntry("manifest.json").Open(),Encoding.UTF8))
                return reader.ReadToEnd();
        }
        static async Task Run(){
            string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            string root=Path.Combine(home,"sender"),outFile=Path.Combine(home,"review.relaypack");
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var media=new Media(root);
            string orphan=Path.Combine(media.Work,"RelayMixCheck-"+Guid.NewGuid().ToString("N")+".f32");
            string keep=Path.Combine(media.Work,"RelayMixCheck-unrelated.f32");
            File.WriteAllBytes(orphan,new byte[16]);File.WriteAllBytes(keep,new byte[16]);
            app=new Controller();app.Initialize(root,true);app.Settings.GlobalKeys=false;
            Check(!File.Exists(orphan)&&File.Exists(keep),"recover interrupted preview and preserve unrelated files");
            File.Delete(keep);
            const int start=1293,frames=48000;
            var src=new float[2*(start+frames+179)];
            for(int i=0;i<src.Length/2;i++){
                bool inside=i>=start&&i<start+frames;
                src[i*2]=inside?.5f:.9375f;src[i*2+1]=inside?-.25f:-.875f;
            }
            var p=media.Store(src,"SecretName","SecretBoard","SecretPath");
            p.Id=71041;p.Transcript="SecretWords";p.Group="SecretGroup";p.Tags="SecretTags";
            p.Key="F7";p.Uses=157;p.LastUsed=159;p.Favorite=true;p.LiveSend=0;p.MonitorSend=0;
            p.Mode="Loop";p.SceneVoice=3;p.LoopCrossfadeMs=70;p.OtherPads=2;p.ProtectPlayback=true;
            p.Pan=.25;p.Start=(start-.49)/48000;p.End=(start+frames+.49)/48000;
            p.FadeInMs=4;p.FadeOutMs=8;
            var slow=p.Clone();slow.Id=71042;slow.Reverse=true;slow.Speed=.75;slow.Pitch=5;
            var copy=p.Clone();copy.Id=71043;copy.Name="Another name";
            var plan=app.ReviewExport(new[]{p,slow,copy});
            Check(plan.Frames==160000&&plan.FramesAt(0)==48000&&plan.FramesAt(1)==64000,"exact duration after speed");
            Check(plan.Label(0,false)=="Sound 001"&&plan.Label(1,true)==p.Name,"stable labels");
            p.Start=0;p.End=0;p.Name="Edited later";
            Check(plan.Pads[0].Name=="SecretName"&&plan.Pads[0].Start>0,"review snapshot independent of later edits");
            Reject(()=>app.ReviewExport(Array.Empty<Pad>()),"empty review");
            Reject(()=>app.ReviewExport(Enumerable.Repeat(copy,5001)),"oversized review");
            var missing=copy.Clone();missing.Missing=true;
            Reject(()=>app.ReviewExport(new[]{missing}),"unavailable sound");
            var tiny=copy.Clone();tiny.Start=0;tiny.End=.4/48000;tiny.Speed=.25;
            Reject(()=>app.ReviewExport(new[]{tiny}),"empty source window");
            Check(!await app.ExportReviewedAsync(Path.Combine(root,"inside.relaypack"),plan,false,false),"cannot replace files in library");
            Check(await app.ExportReviewedAsync(outFile,plan,false,false),"shared archive saved");
            string text=Manifest(outFile);
            Check(!text.Contains("Secret")&&!text.Contains("Another name")&&!text.Contains(p.Hash)&&
                !text.Contains("71041")&&!text.Contains("F7")&&!text.Contains("Favorites"),"no source identity, original hash, private labels or metadata");
            using(var zip=ZipFile.OpenRead(outFile))
                Check(zip.Entries.Count==3&&zip.Entries.Sum(x=>x.FullName.EndsWith(".f32")?x.Length:0)==112000*8,
                    "only two distinct rendered clips and one manifest");
            string receiver=Path.Combine(home,"receiver");
            var other=new Controller();other.Initialize(receiver,true);
            try{
                other.ReviewPack=(name,rows)=>name=="Shared sounds"&&rows.Count==3;
                Check(await other.ReviewImport(outFile),"import and confirm in separate library");
                var items=other.Pads.Where(x=>x.Board=="Shared sounds").OrderBy(x=>x.Name).ToList();
                Check(items.Count==3&&items.All(x=>x.Start==0&&x.End==0&&!x.Reverse&&x.Speed==1&&x.Pitch==0&&
                    x.Pan==0&&x.GainDb==0&&!x.Normalize&&x.FadeInMs==0&&x.FadeOutMs==0&&x.Mode=="Restart"&&
                    x.Transcript==""&&x.Group==""&&x.Tags==""&&x.Source==""&&x.Key==""&&!x.Favorite&&x.Uses==0&&
                    x.SceneVoice==-1&&x.LiveSend==1&&x.MonitorSend==1&&!x.ProtectPlayback&&x.OtherPads==0),
                    "reset cannot recover original edits or routing");
                Check(items[0].Hash==items[2].Hash&&items[0].Hash!=items[1].Hash&&items.All(x=>x.Hash==Media.Digest(x.File)),
                    "deduplication and digests cover delivered audio");
                var first=new Media(receiver).Render(items[0]);
                Check(first.Length==frames*2&&items[0].Duration==1&&Math.Abs(items[1].Duration-4d/3)<1e-8,"reset trim exposes only the intended length");
                for(int i=0;i<frames;i++){
                    var fade=Math.Min(1,Math.Min(i/192d,(frames-1-i)/384d));
                    if(first[2*i]!=(float)(.375*fade)||first[2*i+1]!=(float)(-.25*fade))
                        throw new Exception("Unexpected stereo sample at "+i);
                }
                Check(true,"96000 independent stereo sample comparisons with pan and fades");
                var cropped=media.Store(src.Skip(start*2).Take(2*frames).ToArray(),"Cropped","Reference","");
                cropped.Reverse=true;cropped.Pitch=5;cropped.Speed=.75;cropped.Pan=.25;
                var expected=media.Render(cropped);
                var actual=new Media(receiver).Render(items[1]);
                Check(expected.Length==actual.Length,"isolated transform length");
                for(int i=0;i<expected.Length/2;i++){
                    var fade=Math.Min(1,Math.Min(i/192d,(expected.Length/2-1-i)/384d));
                    if((float)(expected[2*i]*.75*fade)!=actual[2*i]||(float)(expected[2*i+1]*fade)!=actual[2*i+1])
                        throw new Exception("Unexpected transformed sample at "+i);
                }
                Check(true,"128000 pitch, speed and reverse comparisons against isolated source");
                Check(!File.Exists(new Media(receiver).Content(p.Hash)),"recipient never received the original");
                var pending=new System.Collections.Generic.Dictionary<string,string>();
                other.ReadPack(outFile,pending);
                Check(pending.Count==2&&pending.Keys.All(File.Exists),"stage a second pack without accepting it");
                other.Shutdown();other=new Controller();other.Initialize(receiver,true);
                Check(!pending.Keys.Any(File.Exists),"restart clears interrupted import files");
                var reopened=other.Pads.Where(x=>x.Board=="Shared sounds").OrderBy(x=>x.Name).ToArray();
                Check(reopened.Length==3&&new Media(receiver).Render(reopened[0]).SequenceEqual(first)&&
                    new Media(receiver).Render(reopened[1]).SequenceEqual(actual),"only the reviewed audio survives receiver restart");
                File.Delete(reopened[0].File);
                other.Shutdown();other=new Controller();other.Initialize(receiver,true);
                Check(other.Pads.Count(x=>x.Missing)==2,"both links report missing on reopen");
                other.ReviewPack=(name,rows)=>true;
                Check(await other.ReviewImport(outFile)&&other.Pads.All(x=>!x.Missing)&&
                    !other.Search("missing:true").Any(),"reimport repairs both original links without another restart");
            }finally{other.Shutdown();}
            Check(await app.ExportReviewedAsync(outFile,plan,false,true),"replace existing file with labels enabled");
            text=Manifest(outFile);
            Check(text.Contains("SecretName")&&text.Contains("Another name")&&!text.Contains("SecretBoard")&&
                !text.Contains("SecretWords")&&!text.Contains("SecretTags")&&!text.Contains("SecretPath"),"only selected labels opt in");
            Check(await app.ExportReviewedAsync(outFile,plan,true,false),"editable pack saved separately");
            text=Manifest(outFile);
            Check(text.Contains("SecretWords")&&text.Contains("SecretTags")&&text.Contains(p.Hash)&&
                !text.Contains("SecretBoard")&&!text.Contains("SecretPath")&&!text.Contains("F7"),"editable originals with tags and transcript, without local paths or source boards");
            string digest=Media.Digest(outFile);
            app.Offline.SetPaused(true);
            var held=app.ExportReviewedAsync(outFile,plan,false,false);
            Check(app.ExportPending&&!await app.ExportReviewedAsync(outFile,plan,true,true),"one active pack job");
            Check(app.CancelExport()&&!await held&&!app.ExportPending&&!app.CancelExport(),"cancel while parked without resuming");
            app.Offline.SetPaused(false);
            Check(Media.Digest(outFile)==digest,"cancel never touches destination");
            var large=app.ReviewExport(Enumerable.Repeat(copy,5000));
            var running=app.ExportReviewedAsync(outFile,large,false,false);
            Check(app.CancelExport()&&!await running&&Media.Digest(outFile)==digest,"cancel during active work preserves existing pack");
            string many=Path.Combine(home,"many.relaypack");
            var elapsed=Stopwatch.StartNew();
            Check(await app.ExportReviewedAsync(many,large,false,false),"5000 shared copies within limits");
            using(var zip=ZipFile.OpenRead(many))
                Check(zip.Entries.Count==2&&zip.Entries.Single(x=>x.FullName.EndsWith(".f32")).Length==frames*8,
                    "5000 differently numbered sounds share one rendered asset");
            Console.WriteLine("Shared 5000 pads in "+elapsed.ElapsedMilliseconds+" ms");
            var pan=copy.Clone();pan.Pan=-.25;
            var faded=copy.Clone();faded.FadeOutMs=0;
            var lower=copy.Clone();lower.GainDb=-5;
            var shifted=copy.Clone();shifted.Start+=1d/48000;
            var varied=app.ReviewExport(new[]{copy,pan,faded,lower,shifted,copy});
            Check(await app.ExportReviewedAsync(many,varied,false,false),"exported distinct edits of one asset");
            using(var zip=ZipFile.OpenRead(many))Check(zip.Entries.Count==6,"gain, pan, fades and source frames are distinct");
            var invalid=media.Store(new float[4800],"Damaged","Missing","");
            var damaged=app.ReviewExport(new[]{copy,invalid});
            using(var f=File.OpenWrite(invalid.File))f.WriteByte(3);
            Check(!await app.ExportReviewedAsync(outFile,damaged,false,false)&&Media.Digest(outFile)==digest,
                "late damaged asset preserves destination");
            Check(!Directory.EnumerateFiles(home,"*.tmp").Any()&&!Directory.EnumerateFiles(media.Work,"*.f32").Any(),"temporary render and archive removed");
            Check(Media.Digest(p.File)==p.Hash&&app.Pads.Count==8,"sender source and library unchanged");
            app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"simulator ready");
            Check(await app.ConnectAsync(),"connected simulated monitor");
            await Wait(()=>app.State.Attached,"attached");
            app.Mute(true);
            await Wait(()=>app.State.Muted&&app.State.B1==0,"app mute before preview");
            int token=app.PreviewShare(plan,0);
            Check(token>0&&app.StudioPlaying(token),"preview owns the rendering token");
            await Wait(()=>app.State.Preview&&app.State.A1>.015&&app.State.B1==0&&app.State.Muted,"share audition on A1 only");
            app.StopDraft(token);
            await Wait(()=>!app.State.Preview&&!app.StudioPlaying(token),"stop audition");
            token=app.PreviewShare(plan,1);app.StopDraft(token);
            await Task.Delay(350);
            Check(!app.State.Preview&&!app.StudioPlaying(token)&&app.State.B1==0,"stop during preparation cannot revive playback");
            await Wait(()=>!Directory.EnumerateFiles(media.Work,"*.f32").Any(),"no leftover preview files");
            app.Mute(false);
            await Wait(()=>!app.State.Muted&&!app.State.Armed&&app.State.B1>.005,"dry marker restored without arming");
            app.ConfirmInputChannel(1,false,true);
            Check(await app.ArmAsync(true),"armed synthetic channel before audition");
            await Wait(()=>app.State.Armed,"live simulator confirmed");
            token=app.PreviewShare(plan,1);
            await Wait(()=>app.State.Preview&&app.State.A1>.015,"audible private preview with armed output");
            for(int i=0;i<12;i++){
                await Task.Delay(20);
                if(!app.State.Preview||!app.State.Armed||app.State.B1<.004||app.State.B1>.10001||
                   Math.Abs(app.State.Left-app.State.B1)>1e-6||app.State.Playing!=0||app.State.Voice!=0)
                    throw new Exception("Dry pilot changed during private audition");
            }
            Check(true,"armed B1 stays at dry marker level throughout private preview");
            app.StopDraft(token);await Wait(()=>!app.State.Preview,"armed preview stops");
            app.SimulateStripMute(true);
            await Wait(()=>app.State.StripMuted&&!app.State.Armed,"simulated strip mute");
            app.SavePadsWhileMuted(true);
            Check(await app.ArmPadsAsync(),"explicit pads-only session");
            await Wait(()=>app.State.PadsOnly&&app.State.B1==0,"silent pads-only bus");
            token=app.PreviewShare(plan,0);
            await Wait(()=>app.State.Preview&&app.State.A1>.015&&app.State.B1==0&&app.State.PadsOnly,
                "rendered share audition stays off pads-only B1");
            app.Stop();
            await Wait(()=>!app.State.Preview&&!app.StudioPlaying(token)&&app.State.B1==0,"Stop clears private audition");
            Console.WriteLine("Share pack checks "+checks);
        }
    }
}
