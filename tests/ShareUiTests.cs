using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class ShareUiTests
    {
        [STAThread] public static int Main(string[] args){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"share-ui-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                var app=new Controller();
                try{
                    app.Initialize(root,true);
                    app.Settings.Language="en";app.Settings.Channel=1;
                    // Never show the window, install input hooks or connect hardware.
                    var ui=new MainWindow(app);
                    await ui.CheckShareInterface(args.Contains("--frames")?root:null);
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static void ShareAssert(bool ok,string detail){
            if(!ok)throw new InvalidOperationException(detail);
            Console.WriteLine("PASS "+detail);
        }
        async Task AwaitShare(Func<bool> ready,string label){
            var wait=Stopwatch.StartNew();
            while(!ready()){
                if(wait.ElapsedMilliseconds>5000)throw new TimeoutException(label+" / "+Live.Note+" / "+notice.Text);
                await Task.Delay(10);
            }
            UpdateStatus(false);panelTick?.Invoke();
            ShareAssert(true,label);
        }
        static IEnumerable<T> ShareNodes<T>(DependencyObject root) where T:DependencyObject{
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is T found)yield return found;
                if(value is DependencyObject child)
                    foreach(var nested in ShareNodes<T>(child))yield return nested;
            }
        }
        bool ShareText(string label)=>ShareNodes<TextBlock>(openPanel).Any(x=>x.Text==label&&x.Visibility==Visibility.Visible);
        static string ShareCaption(Button b)=>AutomationProperties.GetName(b);
        Button ShareControl(string name)=>ShareNodes<Button>(openPanel).First(b=>ShareCaption(b)==Loc.Text(name));
        static void PressShare(Button b){
            if(!b.IsEnabled)throw new InvalidOperationException("Disabled control "+ShareCaption(b));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void ShareFrame(string dir,string key,int width=1150,int height=810){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            foreach(var b in new[]{arm,mute,stop}){
                if(b.ActualWidth<40||b.TransformToAncestor(chrome).Transform(new Point(b.ActualWidth,0)).X>width+1)
                    throw new Exception(key+" clipped "+ShareCaption(b));
            }
            if(dir==null)return;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(Path.Combine(dir,key+".png")))png.Save(f);
        }
        internal async Task CheckShareInterface(string dir){
            Width=1150;Height=810;
            Layout();UpdateStatus(true);RefreshBoard(true);
            ShareAssert(app.Fake&&!IsVisible,"synthetic profile and hidden visual tree");
            var source=app.Pads.OrderByDescending(x=>x.Duration).First().Clone();
            source.Name="Save · Preview";source.Tags="Private";source.Transcript="Do not share";
            source.Start=.1;source.End=source.Duration-.07;source.Speed=.75;source.Mode="Loop";
            var pads=new[]{source,app.Pads.First(x=>x.Id!=source.Id).Clone()};
            OpenPackReview(pads);
            const string firstCue="Preview Sound 001 in headphones";
            ShareAssert(!ShareControl(firstCue).IsEnabled&&ShareControl("Save copy…").IsEnabled&&
                ShareText("Connect a monitor to hear the private preview."),"offline review can save without enabling audio");
            app.Start();
            await AwaitShare(()=>Live.Phase=="ready"&&Live.Simulated,"simulator ready");
            ShareAssert(await app.ConnectAsync()&&Live.Attached,"attached to synthetic Potato");
            panelTick?.Invoke();
            ShareAssert(ShareControl(firstCue).IsEnabled&&!Live.Preview&&!Live.Armed,"monitor attachment never auto-plays");
            PressShare(ShareControl(firstCue));
            await AwaitShare(()=>Live.Preview&&Live.A1>.001&&Live.B1<=.1001&&!Live.Armed&&Live.Playing==0,
                "review plays privately on A1 with simulated dry signal alone on B1");
            ShareFrame(dir,"preview");
            PressShare(ShareControl("Stop preview"));
            await AwaitShare(()=>!Live.Preview,"stop owned preview");
            PressShare(ShareControl(firstCue));
            PressShare(ShareControl("Preview Sound 002 in headphones"));
            ShareAssert(ShareControl(firstCue).IsEnabled&&ShareControl("Stop preview of Sound 002").IsEnabled,
                "second cue replaces pending first render");
            PressShare(ShareControl("Editable pack"));
            await Task.Delay(150);
            ShareAssert(!Live.Preview&&Live.Playing==0&&ShareText(OriginalWarning),"switching to originals cancels preview and shows warning");
            ClosePanel();
            if(dir!=null){
                var sample=app.Pads.Take(3).Select(p=>p.Clone()).ToArray();
                sample[0].Start=.14;sample[0].End=sample[0].Duration-.16;
                sample[1].Start=.35;sample[1].End=sample[1].Duration-.19;
                foreach(string theme in new[]{"Paper","Graphite"}){
                    S.Theme=theme;Ui.ApplyTheme(S,this);UpdateStatus(true);
                    OpenPackReview(sample);
                    ShareFrame(dir,theme=="Paper"?"share-public":"share-dark");
                    ClosePanel();
                }
            }
            ExportPack();
            ShareAssert(ShareText("Sound "+app.Search("").Count().ToString("D3")),"board command opens anonymous review");
            ClosePanel();
            SelectionMode(true);Mark(0,false);Mark(1,false);BulkEditor();PressShare(ShareControl("Export pack…"));
            ShareAssert(ShareText("Sound 002")&&!ShareText("Sound 003"),"batch command includes selected pads only");
            ClosePanel();SelectionMode(false);
            foreach(string code in new[]{"en","de","fr","es"}){
                S.Language=code;Loc.Select(this,code);
                S.Theme=code=="de"||code=="es"?"Graphite":"Paper";
                Ui.ApplyTheme(S,this);UpdateStatus(true);
                OpenPackReview(pads);
                ShareFrame(dir,"share-"+code);
                string from=Loc.ActionLabel("From {0}",source.Name);
                ShareAssert(ShareText("Shared sounds")&&ShareText("Sound 001")&&ShareText(from)&&
                    ShareText(Loc.Text(RenderNotice))&&ShareControl("Keep pad names · Off").IsEnabled&&
                    (code=="en"||Loc.Text(RenderNotice)!=RenderNotice&&Loc.Text(OriginalWarning)!=OriginalWarning),
                    "anonymous defaults and local-only source label "+code);
                PressShare(ShareControl("Keep pad names · Off"));
                ShareFrame(dir,"names-"+code,612,520);
                ShareAssert(ShareText(source.Name)&&!ShareText(from)&&!ShareText("Sound 001"),"literal pad names "+code);
                PressShare(ShareControl("Editable pack"));
                ShareFrame(dir,"originals-"+code,612,520);
                ShareAssert(ShareText(Loc.Text(OriginalWarning))&&ShareControl("Save originals…").IsEnabled&&
                    !ShareText("Shared sounds"),"editable warning "+code);
                ClosePanel();
            }
            S.Language="en";Loc.Select(this,"en");UpdateStatus(true);
            var many=Enumerable.Range(1,5000).Select(n=>{var p=source.Clone();p.Id=n;return p;}).ToList();
            OpenPackReview(many);
            ShareFrame(dir,"many");
            ShareAssert(ShareText("Sound 024")&&!ShareText("Sound 025")&&panelScroll.ScrollableHeight>0,
                "5,000 pads use bounded controls in a scrollable review");
            PressShare(ShareControl("Next page"));
            ShareAssert(ShareText("Sound 025")&&!ShareText("Sound 024"),"next page preserves pack numbering");
            ClosePanel();
            await VerifyPackSaves(pads,many);
            VerifyTrimFields(source);
        }
        async Task VerifyPackSaves(Pad[] pads,List<Pad> many){
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"share-out-"+Guid.NewGuid().ToString("N")+".relaypack");
            bool originals=false;
            try{
                OpenPackReview(pads,full=>{originals=full;return path;});
                PressShare(ShareControl("Save copy…"));
                await AwaitShare(()=>!app.ExportPending,"copy saved");
                var copy=app.ReadPack(path);
                ShareAssert(!originals&&copy.Count==2&&copy[0].Name=="Sound 001"&&copy[0].Board=="Shared sounds"&&
                    copy[0].Transcript==""&&copy[0].Tags==""&&copy[0].Hash!=pads[0].Hash&&copy[0].Mode!="Loop"&&
                    Math.Round(copy[0].Duration*Media.Hz)==app.ReviewExport(pads).FramesAt(0),"saved anonymous copy matches reviewed render");
                PressShare(ShareControl("Editable pack"));
                PressShare(ShareControl("Save originals…"));
                await AwaitShare(()=>!app.ExportPending,"editable export completed");
                var fullPack=app.ReadPack(path);
                ShareAssert(originals&&fullPack[0].Name==pads[0].Name&&fullPack[0].Hash==pads[0].Hash&&
                    fullPack[0].Transcript==pads[0].Transcript&&fullPack[0].Tags==pads[0].Tags,"editable mode preserves media and descriptions");
                ClosePanel();
                var hash=Media.Digest(path);
                OpenPackReview(many,full=>path);
                PressShare(ShareControl("Save copy…"));
                PressShare(ShareControl("Cancel export"));
                await AwaitShare(()=>!app.ExportPending,"cancel control completes");
                ShareAssert(Media.Digest(path)==hash&&ShareControl("Save copy…").IsEnabled,"cancellation preserves prior file and restores save");
                PressShare(ShareControl("Save copy…"));
                ClosePanel();
                ShareAssert(cancelPack.Visibility==Visibility.Visible&&app.ExportPending,"cancel remains available after closing review");
                PressShare(cancelPack);
                await AwaitShare(()=>!app.ExportPending,"background cancellation completes");
                ShareAssert(Media.Digest(path)==hash&&cancelPack.Visibility==Visibility.Collapsed,
                    "background cancellation preserves prior file and hides control");
            }finally{if(!app.ExportPending&&File.Exists(path))File.Delete(path);}
        }
        void VerifyTrimFields(Pad source){
            var pad=source.Clone();pad.Speed=1;pad.Start=4800.499/Media.Hz;pad.End=4804.501/Media.Hz;
            Pad Saved()=>app.Pads.Single(p=>p.Id==pad.Id);
            ShareAssert(app.TrySavePad(pad),"seed sub-millisecond edit");
            OpenPad(Saved());
            ShareAssert(ShareText("5 frames selected"),"editor reports frame counts for short trims");
            PressShare(ShareControl("Save"));
            ShareAssert(openPanel==null&&Saved().Start==pad.Start&&Saved().End==pad.End,
                "untouched editor save retains exact sub-millisecond cut");
            OpenPad(Saved());
            TextBox FieldAt(string name)=>ShareNodes<TextBox>(openPanel).First(t=>AutomationProperties.GetName(t)==name);
            var low=FieldAt("Start in seconds");var high=FieldAt("End in seconds");
            low.Text="0";
            foreach(string value in new[]{"","0","0.000001","-1","NaN","invalid","25000"}){
                high.Text=value;
                PressShare(ShareControl("Preview"));PressShare(ShareControl("A · Original"));PressShare(ShareControl("Save"));
                ShareAssert(openPanel!=null&&Saved().End==pad.End&&!Live.Preview&&ShareText("Select a nonempty audio range."),
                    "reject invalid typed end ["+value+"] without widening");
            }
            low.Text="0,2";high.Text="0.1";PressShare(ShareControl("Save"));
            ShareAssert(openPanel!=null&&Saved().Start==pad.Start,"reject reversed trim");
            high.Text="0.20008";PressShare(ShareControl("Save"));
            ShareAssert(openPanel==null&&Saved().Start==.2&&Saved().End==.20008,"decimal comma and short custom range");
        }
    }
}
