using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class ClipStudioTests
    {
        static readonly string Output=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Folder=Path.Combine(Output,"fixture-"+Guid.NewGuid().ToString("N"));
        static readonly CancellationToken None=CancellationToken.None;
        static Controller app;
        static int checks,screens;
        static void Check(bool success,string detail)
        {
            if(!success)throw new Exception(detail+" / "+app?.State.Note);
            checks++;
        }
        static void Refused(Action work,string label)
        {
            bool refused=false;
            try{work();}catch(InvalidDataException){refused=true;}catch(OperationCanceledException){refused=true;}
            Check(refused,label);
        }
        static async Task Wait(Func<bool> done,string name)
        {
            int retries=200;
            while(!done()&&retries-->0)await Task.Delay(20);
            Check(done(),name);
        }
        static bool Near(double a,double b,double tolerance=1e-5){return Math.Abs(a-b)<tolerance;}

        static void Dsp()
        {
            var media=new Media(Folder);
            var pcm=new float[96000*2];
            for(int i=0;i<96000;i++)
            {
                double amp=i<48000?.25:.12;
                float sample=(float)(amp*Math.Sin(2*Math.PI*320*i/48000));
                pcm[2*i]=sample;pcm[2*i+1]=i<48000?sample:-sample;
            }
            var p=media.Store(pcm,"Synthetic stereo","Favorites","");
            p.FadeInMs=p.FadeOutMs=0;
            var audio=new StudioAudio(media,p,None);
            var basic=audio.Original.Copy();
            Check(audio.Frames==96000&&basic.Total==96000,"Stereo duration");
            var straight=audio.Render(basic,None);
            Check(straight.Samples.SequenceEqual(pcm),"Neutral render preserves samples");
            var aligned=audio.Phase(15,48000,false,100);
            var inverted=audio.Phase(48000,95991,false,100);
            Check(aligned.Correlation>.999&&aligned.MonoDb>-.001,"In-phase warning suppressed");
            Check(inverted.Correlation<-.999&&inverted.MonoDb< -90,"Anti-phase warning");
            Check(audio.Phase(48000,96000,true,100).Correlation>.999,"Phase fix");
            Check(audio.Peak(0,48000,0)>.249&&audio.Peak(48000,51500,1)>.119,"Waveform fine and block peaks");
            Check(Math.Abs(pcm[2*audio.Snap(366)])<.012,"Snap to crossing");
            var mono=StudioAudio.Mono(straight,None);
            Check(mono.Samples.Skip(96000).All(v=>v==0)&&mono.Samples[10]==pcm[10],"Mono leaves phase loss audible");
            var plan=basic.Copy();plan.Width=0;
            Check(audio.Render(plan,None).Samples.SequenceEqual(mono.Samples),"Width zero is mono");
            plan.Width=200;
            Check(Near(audio.Render(plan,None).Samples[98000],2*pcm[98000]),"Stereo width");
            plan.Invert=true;
            Check(Near(audio.Render(plan,None).Samples[98001],pcm[98000]),"Invert before width");
            plan=basic.Copy();plan.Mark(48000,"Second");plan.SplitMarked();
            Check(plan.Cuts.Count==2&&plan.Cuts[1].Name=="Second"&&plan.Cuts[0].FadeOut==4&&plan.Cuts[1].FadeIn==4,"Named split safety fades");
            Check(plan.Move(1,0)==0&&plan.Cuts[0].Start==48000,"Reorder");
            plan.Cuts[0].GapMs=50;
            var ordered=audio.Render(plan,None);
            Check(ordered.Samples.Length==196800&&ordered.Samples.Take(4800).All(x=>x==0),"Leading gap exact");
            Check(Near(ordered.Samples[4800+500],pcm[96000+500])&&Near(ordered.Samples[100800+500],pcm[500]),"Joined order");
            Check(audio.Render(plan,None,0).Samples.SequenceEqual(ordered.Samples.Take(100800)),"Independent first slice");
            plan=basic.Copy();plan.Cuts[0].Reverse=true;plan.Split(0,60000);
            Check(plan.Cuts[0].Start==60000&&plan.Cuts[1].End==60000&&Near(audio.Render(plan,None).Samples[0],pcm[pcm.Length-2]),"Reverse split preserves order");
            plan=basic.Copy();plan.Cuts[0].FadeIn=50;plan.Cuts[0].FadeOut=20;
            var fade=audio.Render(plan,None);
            Check(Near(fade.Samples[1202],pcm[1202]*601/2400)&&fade.Samples.Last()==0,"Exact fade envelope");
            plan=basic.Copy();plan.Cuts[0].Duck=-12;
            var duck=audio.Render(plan,None);
            Check(Near(duck.Samples[64000],pcm[64000]*Media.Ratio(-12))&&Near(duck.Samples[2000],pcm[2000]),"Duck envelope");
            plan=basic.Copy();plan.Cuts[0].Speed=2;plan.Cuts[0].Pitch=7;
            var pitch=audio.Render(plan,None);
            Check(pitch.Samples.Length==96000&&pitch.Variant.PeakDb> -30,"Independent speed and pitch");
            int crossings=0;
            for(int i=2;i<pitch.Samples.Length;i+=2)if(pitch.Samples[i-2]<0&&pitch.Samples[i]>=0)crossings++;
            Check(crossings>420&&crossings<530,"Pitch verification");
            plan=basic.Copy();plan.Cuts[0].Gain=-12;
            var pair=audio.Compare(plan,None);
            Check(pair.Matched&&Near(pair.Original.Variant.Loudness,pair.Edit.Variant.Loudness,.15),"LUFS-matched private A/B");
            Check(audio.Render(plan,None).Variant.PeakDb<straight.Variant.PeakDb-11.9,"Preview match never changes saved gain");
            plan=basic.Copy();plan.Width=200;plan.Cuts[0].Gain=12;
            Check(audio.Render(plan,None).Samples.All(x=>Math.Abs(x)<=1),"Peak protection");
            var h=new StudioHistory(basic,audio.Frames);
            h.Change(x=>x.Mark(8000,"First"));h.Change(x=>x.Mark(12000,"Next"));h.Change(x=>x.SplitMarked());
            Check(h.Plan.Cuts.Count==3,"Split all");
            h.Undo();Check(h.Plan.Cuts.Count==1&&h.Plan.Marks.Count==2,"Undo");
            h.Undo(true);Check(h.Plan.Cuts.Count==3,"Redo");
            string before=Wire.Json(h.Plan);
            Refused(()=>h.Change(x=>x.Cuts[2].Start=-99),"Reject invalid range");
            Refused(()=>h.Change(x=>x.Cuts[0].Speed=double.NaN),"Reject nonfinite speed");
            Refused(()=>h.Change(x=>x.Cuts[0].Duck=double.PositiveInfinity),"Reject nonfinite duck");
            Refused(()=>h.Change(x=>x.Cuts[0].From=100),"Reject invalid duck region");
            Refused(()=>h.Change(x=>{for(int j=0;j<66;j++)x.Mark(j,"m");}),"Reject too many markers");
            Refused(()=>h.Change(x=>{while(x.Cuts.Count<=64)x.Cuts.Add(x.Cuts[0].Copy());}),"Reject too many regions");
            Check(before==Wire.Json(h.Plan),"Rejected change leaves history untouched");
            var canceled=new CancellationToken(true);
            Refused(()=>audio.Render(plan,canceled),"Render cancellation");
            Refused(()=>new StudioAudio(media,p,canceled),"Load cancellation");
            var longPad=p.Clone();longPad.Duration=14400;
            Refused(()=>new StudioAudio(media,longPad,None),"Four-hour source refused before PCM allocation");
            longPad.Start=.125;longPad.End=.375;
            var trim=new StudioAudio(media,longPad,None);
            Check(trim.Frames==12000&&trim.Render(trim.Original,None).Samples.SequenceEqual(pcm.Skip(12000).Take(24000)),"Large metadata reads only the stored trim");
            var max=basic.Copy();max.Cuts[0].End=StudioProject.MaxFrames;max.Cuts[0].GapMs=1;
            Refused(()=>max.Validate(StudioProject.MaxFrames),"Joined duration bound");
            var silent=media.Store(new float[16000],"Silence","Favorites","");
            var quiet=new StudioAudio(media,silent,None);
            Check(!quiet.Compare(quiet.Original,None).Matched,"Silence never boosted");
            var tiny=basic.Copy();tiny.Cuts[0].Speed=.999991;
            Check(audio.Render(tiny,None).Samples.Length==pcm.Length,"Near-neutral rate remains bounded");
            var clipped=p.Clone();clipped.End=2.1;clipped.Duration=3;
            Refused(()=>new StudioAudio(media,clipped,None),"Short backing file rejected");
            var peak=basic.Copy();
            peak.Cuts[0].Gain=12;peak.Width=200;peak.Cuts[0].Reverse=true;
            peak.Cuts[0].Speed=.25;peak.Cuts[0].Pitch=12;
            var extreme=audio.Render(peak,None);
            Check(extreme.Samples.Length==pcm.Length*4&&extreme.Samples.All(x=>Math.Abs(x)<=1),"Slow maximum pitch remains finite");
            var limit=basic.Copy();
            for(int i=1;i<64;i++){limit.Mark(i*1200,"Slice "+i);}
            limit.SplitMarked();limit.Validate(audio.Frames);
            Check(limit.Cuts.Count==64&&limit.Total==audio.Frames,"64 region boundary");
            var full=audio.Render(limit,None);
            Check(full.Samples.Length==pcm.Length,"64 region render frame count");
            Check(Media.Digest(p.File)==p.Hash,"Source stays intact");
            Console.WriteLine("Synthetic DSP, safety and history checks passed.");
        }

        static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            {
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var e in Find<T>(child))yield return e;
            }
        }
        static void Press(MainWindow.StudioWindow editor,string name)
        {
            var btn=Find<Button>(editor.Surface).First(b=>AutomationProperties.GetName(b)==name);
            Check(btn.IsEnabled,"Enabled "+name);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Draw(MainWindow.StudioWindow editor,string name,int w=1090,int h=795)
        {
            var el=editor.Surface;
            for(int i=0;i<3;i++){el.Measure(new Size(w,h));el.Arrange(new Rect(0,0,w,h));el.UpdateLayout();}
            Check(el.ActualWidth==w&&el.ActualHeight==h,"Window bounds "+name);
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(el);var writer=new PngBitmapEncoder();writer.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(Output,name+".png")))writer.Save(f);
            screens++;
        }
        static async Task UI(bool engine)
        {
            app=new Controller();app.Initialize(Folder,true);app.Settings.Language="en";
            var p=app.Pads.First();int id=p.Id;var hash=p.Hash;
            var main=new MainWindow(app);
            var editor=new MainWindow.StudioWindow(main,p);
            await editor.Begin();
            Check(editor.Project!=null&&editor.Project.Cuts.Count==1&&!app.State.Attached,"Open with no engine");
            Draw(editor,"studio");
            editor.Wave.Seek(16000);Press(editor,"Split here");Draw(editor,"single-split");
            Check(editor.Project.Cuts.Count==2&&editor.Project.Cuts[0].End==16000,"Cursor split");
            Press(editor,"Undo");Draw(editor,"undo-split");
            editor.Wave.Seek(12000);Press(editor,"Marker");Draw(editor,"markers");
            editor.Wave.Seek(24000);Press(editor,"Marker");Draw(editor,"markers-two");
            Press(editor,"Split at markers");Draw(editor,"slices");
            Check(editor.Project.Cuts.Count==3&&editor.Project.Marks.Count==2,"WPF marker splitting");
            Press(editor,"Reset");Draw(editor,"reset");
            Check(editor.Project.Cuts.Count==1&&editor.Project.Marks.Count==0,"Reset clear");
            Press(editor,"Undo");Draw(editor,"reset-undo");
            Check(editor.Project.Cuts.Count==3&&editor.Project.Marks.Count==2,"Reset undo");
            Press(editor,"Region");Draw(editor,"region");
            Press(editor,"Move later");Draw(editor,"move");
            Check(editor.Project.Cuts[0].Start==12000,"WPF move later");
            Press(editor,"Duplicate");Draw(editor,"duplicate");
            Press(editor,"Remove");Draw(editor,"remove");
            Check(editor.Project.Cuts.Count==3,"WPF remove");
            Press(editor,"Undo");Draw(editor,"undo");Check(editor.Project.Cuts.Count==4,"WPF undo");
            Press(editor,"Redo");Draw(editor,"redo");Check(editor.Project.Cuts.Count==3,"WPF redo");
            Press(editor,"Fit");Check(editor.Wave.Scale>1,"Zoom fit");
            editor.Wave.Magnify(2048);Draw(editor,"zoom");
            Press(editor,"Mix");Draw(editor,"mix");
            var title=Find<TextBox>(editor.Surface).Single(x=>AutomationProperties.GetName(x)=="Variant name");
            title.Text="Session test ☀";
            Find<Slider>(editor.Surface).First(x=>AutomationProperties.GetName(x)=="Stereo width").Value=135;
            Press(editor,"Save draft");Draw(editor,"narrow",845,555);
            Check(editor.Project.Name==title.Text&&editor.Project.Width==135,"WPF mix controls");
            string saved=Wire.Json(editor.Project);
            int before=app.Pads.Count;
            await editor.Commit(false);
            Check(app.Pads.Count==before+1&&app.Pads.Last().Name==title.Text,"Save joined variant");
            var variant=app.Pads.Last();
            Check(variant.Key==""&&variant.SceneVoice== -1&&variant.FadeInMs==0&&variant.FadeOutMs==0,"Variant omits triggers and baked fades");
            await editor.Commit(true);
            Check(app.Pads.Count==before+4&&app.Pads.Last().Name.StartsWith("03"),"Three sliced pads");
            app.Undo();Check(app.Pads.Count==before+1,"One library undo for the batch");
            Check(app.Pads.Single(x=>x.Id==id).Hash==hash&&File.Exists(variant.File),"Original and variant independent");
            editor.Finish();app.Shutdown();
            app=new Controller();app.Initialize(Folder,true);app.Settings.Language="en";
            p=app.Pads.Single(x=>x.Id==id);
            main=new MainWindow(app);
            editor=new MainWindow.StudioWindow(main,p);
            await editor.Begin();
            Check(Wire.Json(editor.Project)==saved&&app.State.Playing==0&&!app.State.Preview,"Draft survives restart without playback");
            var audio=await app.StudioLoad(p,None);
            var pending=app.StudioSave(audio,editor.Project,false,new CancellationToken(true));
            try{await pending;throw new Exception("Save ignored cancellation");}catch(OperationCanceledException){}
            Check(app.Pads.Count==before+1,"Cancelled variant not added");
            var moved=p.Clone();moved.Start=.01;app.Save(moved);
            bool stale=false;try{await app.StudioSave(audio,editor.Project,false,None);}catch(InvalidOperationException){stale=true;}
            Check(stale&&app.Pads.Count==before+1,"Changed source rejects stale save");
            app.Undo();p=app.Pads.Single(x=>x.Id==id);
            editor.Finish();
            foreach(var language in new[]{"de","fr","es"})
            {
                app.Settings.Language=language;
                main=new MainWindow(app);editor=new MainWindow.StudioWindow(main,p);await editor.Begin();
                Draw(editor,"studio-"+language,920,690);
                Check(Loc.Text("Save variant")!="Save variant"&&Find<Button>(editor.Surface).Any(x=>AutomationProperties.GetName(x)==Loc.Text("Save variant")),"Localized save "+language);
                editor.Finish();
            }
            Console.WriteLine("WPF interaction, draft and variant checks passed.");
            if(!engine)return;
            app.Settings.Language="en";app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Simulated engine");
            Check(await app.ConnectAsync(),"Synthetic attachment");
            main=new MainWindow(app);editor=new MainWindow.StudioWindow(main,p);await editor.Begin();
            await Task.Delay(120);
            Check(!app.State.Preview&&!app.State.Armed&&app.State.Playing==0,"Attached editor never autoplays");
            for(int mode=0;mode<4;mode++){
                await editor.Hear(mode);
                await Wait(()=>app.State.Preview&&!app.State.Armed&&app.State.Playing==0&&app.State.A1>0,"Monitor-only preview "+mode);
                app.StopPreview();await Wait(()=>!app.State.Preview,"Preview stop "+mode);
            }
            long epoch=app.StudioEpoch;app.Stop();
            int token;
            Refused(()=>app.StudioPlay(audio,audio.Render(audio.Original,None),epoch,None,out token),"Global stop cancels a stale render");
            await editor.Hear(1);
            await Wait(()=>app.State.Preview,"Studio preview before handoff");
            var other=app.Pads.First(x=>x.Id!=id&&x.Duration>.6);
            app.Play(other,true);
            await Wait(()=>app.IsPreview(other),"Independent preview supersedes studio token");
            editor.Finish();
            Check(app.IsPreview(other)&&app.State.Playing==0,"Closing studio preserves another preview");
            app.StopPreview();await Wait(()=>!app.State.Preview,"Stop independent preview");
            editor=new MainWindow.StudioWindow(main,p);await editor.Begin();
            var rendering=editor.Hear(1);editor.Finish();await rendering;await Task.Delay(150);
            Check(!app.State.Preview&&app.State.Playing==0,"Close during render prevents delayed preview");
            editor=new MainWindow.StudioWindow(main,p);await editor.Begin();
            await editor.Hear(1);await Wait(()=>app.State.Preview,"Before close");
            editor.Finish();await Wait(()=>!app.State.Preview,"Close stops studio token");
            Console.WriteLine("Private simulated-engine checks passed.");
        }
        [STAThread] static int Main(string[] args)
        {
            var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Environment.SetEnvironmentVariable("RELAY_DATA",Folder);
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    Dsp();await UI(!args.Contains("--offline"));
                    Console.WriteLine(checks+" Clip Studio checks passed, "+screens+" offscreen views.");
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }
}
