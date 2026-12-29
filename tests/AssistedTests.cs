// Isolated generated audio fixture. No engine connection.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class AssistedTests
    {
        static Controller app;
        static Media media;
        static CancellationToken none=CancellationToken.None;
        static int result=1;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();
            return result;
        }
        static float[] Triggers(bool bed){
            int frames=144000;
            var a=new float[frames*2];
            for(int i=0;i<frames;i++){
                double x=bed?.045*Math.Sin(i*Math.PI*2*180/48000):0;
                foreach(int onset in new[]{9600,52800,96000}){
                    int j=i-onset;
                    if(j>=0&&j<19200)x+=Math.Sin(Math.PI*j/12)*(bed?.5:.2);
                }
                a[2*i]=a[2*i+1]=(float)x;
            }
            return a;
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assist-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);media=new Media(root);
            var input=media.Store(Triggers(false),"Three phrases","Favorites","");
            input.SceneVoice=3;input.Mode="Hold";input.Group="test";input.Key="F6";input.Id=app.Pads.First().Id;
            app.Save(input.Clone());
            var timer=Stopwatch.StartNew();
            var audio=await app.AnalyseEdits(input,none);
            var cuts=audio.Regions(0,-45,220,8);
            Check(cuts.Count==3&&cuts[0].Start==9360&&cuts[2].End==116160&&cuts.All(c=>c.End-c.Start==20400),
                "Silence detector found three phrases with pre-roll and release in "+timer.ElapsedMilliseconds+" ms");
            Check(audio.Suggestions.Contains("pauses")&&audio.Suggestions.Contains("mono")&&input.Tags==""&&app.Pads.First().Tags=="",
                "Suggested tags have no automatic side effects");
            var bed=await app.AnalyseEdits(media.Store(Triggers(true),"Transients","Favorites",""),none);
            var hits=bed.Regions(1,-45,200,8);
            Check(bed.Regions(0,-45,200,8).Count==1&&hits.Count==4&&hits[1].Start==9360&&hits[2].Start==52560&&hits[3].Start==95760,
                "Three transients over continuous sound and one leading bed region");
            var raw=audio.Render(cuts[0],0,100,false,none);
            var level=audio.Render(cuts[0],0,100,true,none);
            Check(Math.Abs(level.Variant.Loudness+23)<.12&&level.Variant.PeakDb< -2&&level.Samples[0]==0&&level.Samples.Last()==0,
                "Optional leveling and new cut fades");
            Check(raw.Variant.Pitch==0&&raw.Variant.SceneVoice==-1&&raw.Variant.Key==""&&raw.Variant.Mode=="Restart",
                "Previews never inherit cue or live shortcut settings");
            var pcm=new float[96000];
            for(int i=0;i<pcm.Length/2;i++){
                double m=.16*Math.Sin(i*.062),s=.11*Math.Sin(i*.19);
                pcm[2*i]=(float)(m+s);pcm[2*i+1]=(float)(m-s);
            }
            var stereo=media.Store(pcm,"Stereo","Favorites","");stereo.FadeInMs=stereo.FadeOutMs=0;
            var image=await app.AnalyseEdits(stereo,none);
            var whole=image.Whole(0,100);
            var center=image.Render(whole,1,100,false,none).Samples;
            var side=image.Render(whole,2,100,false,none).Samples;
            var wide=image.Render(whole,0,180,false,none).Samples;
            var mono=image.Render(whole,0,0,false,none).Samples;
            var left=image.Render(whole,3,100,false,none).Samples;
            var right=image.Render(whole,4,100,false,none).Samples;
            for(int i=0;i<pcm.Length;i+=2){
                if(Math.Abs(center[i]+side[i]-pcm[i])>1e-6||Math.Abs(center[i]-side[i]-pcm[i+1])>1e-6||
                    Math.Abs(wide[i]-center[i]-1.8*side[i])>1e-6||Math.Abs(wide[i+1]-center[i]+1.8*side[i])>1e-6||
                    left[i+1]!=pcm[i]||right[i]!=pcm[i+1]||mono[i]!=center[i]||mono[i+1]!=center[i+1])
                    throw new Exception("Stereo result mismatch at "+i/2);
                pcm[i+1]=-pcm[i];
            }
            Check(true,"48,000 sample-level mid/side, width, mono, left and right checks");
            var inverted=media.Store(pcm,"Inverted","Favorites","");inverted.GainDb=12;
            var phase=await app.AnalyseEdits(inverted,none);
            var corrected=phase.Render(whole,5,100,false,none);
            var hot=phase.Render(whole,0,200,false,none);
            Check(phase.Correlation< -.999&&phase.MonoDb< -100&&phase.Suggestions.Contains("phase-risk")&&
                corrected.Samples[650]==corrected.Samples[651]&&hot.Variant.PeakDb<0&&hot.Variant.PeakDb> -1,
                "Mono cancellation warning, right inversion and proportional peak protection");
            var quiet=await app.AnalyseEdits(media.Store(new float[19200],"Silent","Favorites",""),none);
            Check(quiet.Regions(0,-45,100,8).Count==0&&quiet.Regions(1,-45,100,8).Count==0&&quiet.Suggestions.Single()=="silent",
                "Silence creates no phantom cuts");
            var reversed=input.Clone();reversed.Start=.2;reversed.End=1.5;reversed.Speed=1.25;reversed.Reverse=true;
            var edited=await app.AnalyseEdits(reversed,none);
            Check(edited.Frames==49920&&Math.Abs(edited.View.Duration-1.04)<1e-6,"Rendered edits drive analysis and waveform");
            bool stopped=false,invalid=false;
            try{await app.SaveEdits(audio,cuts.ToArray(),0,100,false,new CancellationToken(true));}
            catch(OperationCanceledException){stopped=true;}
            try{audio.Render(new ClipRegion(-1,500,"Bad"),0,100,false,none);}
            catch(ArgumentOutOfRangeException){invalid=true;}
            Check(stopped&&invalid&&app.Pads.Count==8,"Cancelled saves and malformed cuts leave the board unchanged");
            var pads=await app.SaveEdits(audio,cuts.ToArray(),0,100,true,none);
            Check(app.Pads.Count==11&&pads.Count==3&&pads.All(p=>File.Exists(p.File)&&p.Group==""&&p.Key==""&&p.SceneVoice==-1&&
                p.FadeInMs==0&&Math.Abs(p.Duration-.425)<1e-6)&&Media.Digest(input.File)==input.Hash&&!app.State.Attached,
                "Save three new pads with no sends, no duplicate gain or edits and unchanged original");
            app.Undo();
            Check(app.Pads.Count==8,"Single undo removes whole batch");
            Check(app.AcceptSuggestedTags(input,"reviewed matte")&&app.Search("matte").Single().Id==input.Id&&
                !app.AcceptSuggestedTags(input,"stale"),"Manual tag review and stale edit protection");
        }
    }
}
