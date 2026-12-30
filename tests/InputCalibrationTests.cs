using System;
using System.Globalization;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal static class InputCalibrationTests
    {
        internal static void Check(bool success,string detail){
            if(!success)throw new InvalidOperationException(detail);
            Console.WriteLine("PASS "+detail);
        }
        // Generate deterministic sample windows in memory and compute the same
        // peak pair and normalized dot product as the native STATUS producer.
        internal static double[] Window(int ms,double l,double r,int direction){
            double left=0,right=0,ll=0,rr=0,lr=0;
            for(int i=0;i<512;i++){
                double x=Math.Sin((ms*48+i)*2*Math.PI*375/48000);
                double y=direction==0?Math.Cos((ms*48+i)*2*Math.PI*375/48000):direction*x;
                x*=l;y*=r;left=Math.Max(left,Math.Abs(x));right=Math.Max(right,Math.Abs(y));
                ll+=x*x;rr+=y*y;lr+=x*y;
            }
            return new[]{left,right,ll*rr==0?0:Math.Max(-1,Math.Min(1,lr/Math.Sqrt(ll*rr)))};
        }
        static InputVerdict Run(Func<int,double[]> speech,int interval=40,double floor=.001,int from=0,int to=6000){
            var probe=new InputCalibration();
            for(int ms=from;ms<to;ms+=interval){
                var block=ms<2000?Window(ms,floor,floor,1):speech(ms);
                probe.Add(ms,block[0],block[1],block[2]);
            }
            return probe.Finish();
        }
        static void Validate(){
            Check(Run(i=>Window(i,.08,0,1))==InputVerdict.Left,"left only");
            Check(Run(i=>Window(i,0,.08,1))==InputVerdict.Right,"right only");
            Check(Run(i=>Window(i,.08,.08,1))==InputVerdict.Mirrored,"identical channels");
            Check(Run(i=>Window(i,.08,.077,1))==InputVerdict.Mirrored,"same signal with small gain difference");
            Check(Run(i=>Window(i,.08,.08,-1))==InputVerdict.Opposite,"sustained phase inversion");
            Check(Run(i=>Window(i,.08,.08,0))==InputVerdict.Ambiguous,"unrelated channels");
            Check(Run(i=>Window(i,.08,.04,1))==InputVerdict.Ambiguous,"inconclusive two-to-one imbalance");
            Check(Run(i=>Window(i,.08,.01,0))==InputVerdict.Ambiguous,"two unrelated sources even if one is louder");
            Check(Run(i=>Window(i,.0399,.01,1))==InputVerdict.Left,"just above 12 dB lead");
            Check(Run(i=>Window(i,.0397,.01,1))==InputVerdict.Ambiguous,"just below 12 dB lead");
            Check(Run(i=>Window(i,.00397,0,1))==InputVerdict.Insufficient,"under 12 dB over own floor");
            Check(Run(i=>Window(i,0,0,1))==InputVerdict.Insufficient,"silence");
            Check(Run(i=>Window(i,i<2750?.2:0,0,1))==InputVerdict.Insufficient,"speech too short");
            Check(Run(i=>Window(i,.1,.1,1),250)==InputVerdict.Insufficient,"sparse snapshots");
            Check(Run(i=>Window(i,.1,.1,1),40,.001,1800)==InputVerdict.Insufficient,"missing quiet phase");
            Check(Run(i=>Window(i,.1,.1,1),40,.001,0,3800)==InputVerdict.Insufficient,"short measurement");
            Check(Run(i=>Window(i,1,1,1))==InputVerdict.Insufficient,"clipped");
            Check(Run(i=>new[]{.1,.1,double.NaN})==InputVerdict.Insufficient,"invalid correlation");
            Check(Run(i=>Window(i,.1,.1,i<4000?1:-1))==InputVerdict.Ambiguous,"changing polarity");
            Check(Run(i=>Window(i,i<4000?.1:0,i<4000?0:.1,1))==InputVerdict.Ambiguous,"alternating sides");
        }
        [STAThread] public static int Main(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    Validate();
                    var c=new Controller();c.CalibrationSeed();
                    var w=new MainWindow(c);await w.MeasureFixture();w.Close();
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }
    public partial class Controller
    {
        internal void CalibrationSeed(){
            simulated=State.Simulated=true;Settings.Language="en";Settings.Channel=3;connectedRoute=RouteKey();
            var legacy=Enumerable.Repeat("0",18).ToArray();
            legacy[1]="attached";legacy[2]="SIMULATION";legacy[3]="48000";legacy[4]="512";legacy[16]="";
            ApplyState(legacy);
            InputCalibrationTests.Check(double.IsNaN(State.InputCorrelation),"legacy STATUS has no inferred correlation");
            foreach(string bad in new[]{"bad","NaN","Infinity","1.2"}){
                ApplyState(legacy.Concat(new[]{bad}).ToArray());
                InputCalibrationTests.Check(double.IsNaN(State.InputCorrelation),"invalid STATUS "+bad);
            }
            CalibrationTick(1,.1,.1,-1);
            long count=InputSample;
            CalibrationTick(1,.1,.1,-1);
            InputCalibrationTests.Check(count==InputSample&&State.InputCorrelation==-1,"STATUS[18] decoded and duplicate callback skipped");
        }
        internal void CalibrationTick(int frame,double left,double right,double corr){
            var r=Enumerable.Repeat("0",22).ToArray();
            r[1]="attached";r[2]="SIMULATION";r[3]="48000";r[4]="512";r[16]="";
            r[7]=Wire.F(left);r[8]=Wire.F(right);r[18]=Wire.F(corr);r[21]=frame.ToString(CultureInfo.InvariantCulture);
            ApplyState(r);
        }
        internal void PendingArmCheck(bool awaiting,bool waitingForStatus){
            armRequests=awaiting?1:0;
            if(waitingForStatus)++armGeneration;
            else observedArmGeneration=armGeneration;
        }
        internal void ReplaceSource(){Settings.InputBinding=new string('a',64);BindInput(new[]{"OK",new string('b',64)});}
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> DescendantsForCalibration<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var inner in DescendantsForCalibration<T>(child))yield return inner;
            }
        }
        internal async Task MeasureFixture(){
            Action<bool,string> check=InputCalibrationTests.Check;
            Action draw=()=>{
                for(int i=0;i<2;i++){
                    chrome.Measure(new Size(1150,830));chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
                }
                panelTick();
            };
            OpenRoutes();draw();
            Action<string> press=label=>DescendantsForCalibration<Button>(openPanel).First(b=>AutomationProperties.GetName(b)==label)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var meter=DescendantsForCalibration<Button>(openPanel).First(b=>AutomationProperties.GetName(b)=="Check microphone");
            Live.Armed=true;press("Check microphone");
            check(!app.CheckingChannel&&meter.IsEnabled&&Live.Armed&&notice.Text==InputCalibration.Disable,
                "live mono rejects calibration without disarming or changing input");
            Live.Armed=false;app.PendingArmCheck(true,false);press("Check microphone");
            check(!app.CheckingChannel&&meter.IsEnabled,"pending enable prevents measurement");
            app.PendingArmCheck(false,true);press("Check microphone");
            check(!app.CheckingChannel&&meter.IsEnabled,"stale disarmed observation cannot start calibration");
            app.PendingArmCheck(false,false);press("Check microphone");
            check(app.CheckingChannel&&!meter.IsEnabled&&!await app.ArmAsync(true)&&notice.Text==InputCalibration.Waiting,
                "cannot enable output during calibration");
            Live.Armed=true;panelTick();
            check(!app.CheckingChannel&&meter.IsEnabled&&!app.MonoUnsafe,"unexpected live transition invalidates readings");
            Live.Armed=false;press("Check microphone");ClosePanel();
            check(!app.CheckingChannel,"panel close releases calibration guard");
            OpenRoutes();draw();
            int serial=1;
            foreach(int direction in new[]{-1,1}){
                press("Check microphone");
                var watch=Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<6200){
                    int ms=(int)watch.ElapsedMilliseconds;
                    double amp=ms<2100?.0002:.08+.03*Math.Sin(ms*.05);
                    var sample=InputCalibrationTests.Window(ms,amp,amp,direction);
                    app.CalibrationTick(++serial,sample[0],sample[1],sample[2]);
                    panelTick();await Task.Delay(32);
                }
                string text=direction<0?InputCalibration.PhaseWarning:InputCalibration.Pair;
                check(DescendantsForCalibration<TextBlock>(openPanel).Any(x=>x.Text==text),"real six-second WPF result · "+text);
                check(S.Channel==3&&!S.Center&&!Live.Armed&&!Live.Recording&&!app.CheckingChannel,"no automatic changes or recording");
                if(direction<0){
                    check(app.MonoUnsafe,"phase veto present");
                    press("Apply route");check(notice.Text==InputCalibration.PhaseWarning,"route application blocked");
                    check(!await app.ArmAsync(true)&&notice.Text==InputCalibration.PhaseWarning,"preselected mono cannot arm");
                    app.RecordMicAssessment(InputVerdict.Insufficient);
                    check(app.MonoUnsafe,"inconclusive retest preserves veto");
                    ClosePanel();OpenRoutes();draw();
                    check(DescendantsForCalibration<TextBlock>(openPanel).Any(x=>x.Text==InputCalibration.PhaseWarning),"veto persists on reopening");
                }else check(!app.MonoUnsafe,"positive reassessment clears veto");
            }
            app.RecordMicAssessment(InputVerdict.Opposite);app.ConfirmInputChannel(1,false,true);
            check(S.Channel==1,"explicit single side still allowed");
            app.ConfirmInputChannel(3,false,true);check(S.Channel==1,"unsafe mono confirmation rejected");
            app.ReplaceSource();panelTick();
            check(!app.MonoUnsafe&&S.Channel==0&&DescendantsForCalibration<TextBlock>(openPanel).Any(x=>x.Text==InputCalibration.Changed),"new identity clears measurement");
            ClosePanel();
            foreach(var language in new[]{"de","fr","es"}){
                Loc.Init(this,language);
                check(typeof(InputCalibration).GetFields().Where(x=>x.FieldType==typeof(string)).Select(x=>(string)x.GetValue(null)).All(x=>Loc.Text(x)!=x),"all guidance localized · "+language);
            }
        }
    }
}
