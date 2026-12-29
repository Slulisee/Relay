using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    internal static class RackTests
    {
        static Controller app;
        internal static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<7000)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(){
            int rc=1;
            var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();rc=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return rc;
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var random=new Random(423);
            for(int i=0;i<6;i++){
                var test=RackPatch.Recipe(i);
                for(int j=0;j<120;j++){
                    test.Vary(random);test.Move(random.Next(16),random.Next(2)==0?1:-1);
                    var txt=test.Encode();
                    if(RackPatch.Decode(txt).Encode()!=txt||test.Node(2)[1]!=0)throw new Exception("Bad variation");
                }
            }
            Check(RackPatch.Blocks.Length==16,"Six recipes, 720 bounded variations and reordered patches leave expander off");
            var sample=RackPatch.Recipe(0);var text=sample.Encode();
            string file=Path.Combine(root,"Été Stimme.relayrack");sample.Write(file);
            var second=RackPatch.Recipe(1);second.Write(file);
            Check(RackPatch.Read(file).Encode()==second.Encode(),"Unicode rack file and atomic overwrite");
            foreach(var bad in new[]{"","0",text+" ",text+",1",text.Replace("1,1,85","1,1,599"),new string('0',769)}){
                try{RackPatch.Decode(bad);throw new Exception("Accepted invalid rack");}
                catch(InvalidDataException){}
            }
            Check(RackPatch.ForVoice(new Settings{RackEnabled=true,RackData=text},0)=="-"&&
                RackPatch.ForVoice(new Settings{RackData=text},3)=="-"&&
                RackPatch.ForVoice(new Settings{RackData=text},25)==text,"Clean isolation, opt-in and rack-only defaults");
            app.RememberRack("Warm A",text);app.RememberRack("Warm B",text);app.RememberRack("Warm B",null);
            app.Settings.RackData=text;app.Shutdown();
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            Check(app.Settings.RackSets.Count==1&&app.Settings.RackSets["Warm A"]==text&&app.Settings.RackData==text&&
                app.Settings.Voice==0,"Library restores rack and favorite without enabling a voice");
            var source=new float[48000];
            for(int i=0;i<source.Length;i++)source[i]=(float)(.17*Math.Sin(i*.021)+.062*Math.Sin(i*.083)+.02*Math.Cos(i*.79));
            var trim=RackPatch.Recipe(5);trim.Node(11)[1]=1;trim.Node(11)[2]=-6;
            var settings=new Settings{RackData=trim.Encode(),RackEnabled=true};
            var rackOnly=(float[])source.Clone();
            CallerRenderer.Voice(rackOnly,25,settings,CancellationToken.None);
            Check(rackOnly.Zip(source,(a,b)=>Math.Abs(a-.50118723*b)).Max()<.00001,"Offline Rack only matches measured live trim");
            foreach(int id in new[]{3,21}){
                var reference=(float[])source.Clone();var effected=(float[])source.Clone();
                CallerRenderer.Voice(reference,id,new Settings(),CancellationToken.None);
                CallerRenderer.Voice(effected,id,settings,CancellationToken.None);
                Check(reference.Any(x=>Math.Abs(x)>.01)&&effected.Zip(reference,(a,b)=>Math.Abs(a-.50118723*b)).Max()<.00001,
                    "Post-source trim after "+Controller.Voices[id]);
            }
            var before=(float[])source.Clone();trim.Move(11,-15);
            CallerRenderer.Voice(before,3,new Settings{RackData=trim.Encode(),RackEnabled=true},CancellationToken.None);
            var input=(float[])rackOnly.Clone();CallerRenderer.Voice(input,3,new Settings(),CancellationToken.None);
            Check(before.SequenceEqual(input),"Source marker moves a stage before nonlinear voice processing");
            var pad=app.Pads.OrderByDescending(x=>Media.Seconds(x)).First();
            var render=await app.RenderRack(pad,text,CancellationToken.None);
            Check(render.Samples.Length>0&&render.Variant.PeakDb<1,"Offline draft rendered without audio hardware");
            new MainWindow(app).CheckRackUi();
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated synthetic audio host");
            Check(await app.ConnectAsync(),"Synthetic host connected");
            await app.PreviewCaller(render);
            await Wait(()=>app.State.Preview&&app.State.A1>.001&&!app.State.Armed&&app.State.Voice==0&&app.State.Playing==0,
                "Private draft preview while disarmed");
            app.StopPreview();
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"Arm simulated B1");
            await Wait(()=>app.State.Armed,"Simulator ready");
            app.Voice(25);
            await Wait(()=>app.State.Voice==25,"Controller selects rack-only voice");
            Check(!await app.Send("VOICE",25,1,0,"0.5","0.5",1,0,0,text+",")&&app.State.Voice==25,"Reject malformed patch without changing current rack");
            for(int i=0;i<6;i++){
                if(!await app.Send("VOICE",25,1,0,"0.5","0.5",1,0,0,RackPatch.Recipe(i).Encode()))throw new Exception("Recipe mismatch "+i);
            }
            app.Settings.RackEnabled=true;app.Voice(3);
            await Wait(()=>app.State.Voice==3,"All recipes accepted and controller applies a rack with a character voice");
            app.Voice(22);
            await Wait(()=>app.State.Voice==22&&app.State.Neural==1,"Local timbre worker active inside the live rack");
            Check(!await app.Send("VOICE",22,1,0,"0.5","0.5",1,0,0,"1,0")&&app.State.Voice==22,
                "A malformed rack never supersedes a locked worker");
            var reordered=RackPatch.Recipe(4);reordered.Move(11,-15);
            app.Settings.RackData=reordered.Encode();
            app.ApplySettings();
            await Task.Delay(180);
            Check(app.State.Voice==22&&app.State.Neural==1,"Reorder keeps the timbre worker available");
            app.Voice(0);
            await Wait(()=>app.State.Voice==0,"Clean command exits the rack");
            Check(await app.ArmAsync(false),"Disarm simulated host");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> RackButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in RackButtons(child))yield return b;
            }
        }
        internal void CheckRackUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));
                chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=label=>RackButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==label);
            Action<string> press=label=>{
                var b=button(label);if(b==null||!b.IsEnabled)throw new Exception("Missing rack action "+label);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            OpenRack();frame();
            RackTests.Check(!button("Rack only").IsEnabled,"Disconnected UI cannot select the live rack");
            var original=S.RackData;
            press("Move down");press("185 Hz");press("Match");press("A → B");press("B");press("Vary");press("A");
            RackTests.Check(S.RackData==original,"A/B, reorder, matched bypass and presets stay in the draft");
            press("Apply");
            var patch=RackPatch.Decode(S.RackData);
            RackTests.Check(patch.Rows[1][0]==1&&patch.Node(1)[1]==2&&patch.Node(1)[2]==185,"Apply commits the expected draft");
            foreach(string language in new[]{"en","de","fr","es"}){
                ClosePanel();Loc.Select(this,language);OpenRack();frame();
                RackTests.Check((language=="en"||Loc.Text("Voice rack")!="Voice rack")&&openPanel.ActualWidth>300,"Offscreen WPF rack "+language);
                var bmp=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rack-"+language+".png")))encoder.Save(file);
            }
            ClosePanel();Loc.Select(this,"en");Close();
        }
    }
}
