using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class ResponsivenessTests
    {
        internal static readonly string Output=AppDomain.CurrentDomain.BaseDirectory;
        internal static readonly Stopwatch Watch=Stopwatch.StartNew();
        internal static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        internal static string Label,Folder;
        static Controller app;
        internal static void Require(bool good,string description)
        {
            if(!good)throw new InvalidOperationException(description);
        }
        internal static double Ms=>Watch.Elapsed.TotalMilliseconds;
        internal static string Elapsed()=>Ms.ToString("0.0",Inv)+" ms";
        internal static string Stats(List<double> values)
        {
            var order=values.OrderBy(x=>x).ToArray();
            return string.Join(" / ",new[]{.5,.95,.99,1}.Select(q=>order[(int)Math.Ceiling(q*order.Length)-1].ToString("0.00",Inv)));
        }
        static async Task Until(Func<bool> done,string name)
        {
            var start=Ms;
            while(!done()&&Ms-start<12000)await Task.Delay(1);
            Require(done(),name);
        }
        static List<string> Sql(Storage db,string sql,params string[] parameters){
            var method=typeof(Storage).GetMethod("Sql",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            return (List<string>)method.Invoke(db,new object[]{sql,parameters});
        }
        internal static void VerifyCache(Pad template){
            string fixture=Directory.CreateDirectory(Path.Combine(Output,"faults-"+Guid.NewGuid().ToString("N"))).FullName;
            var p=template.Clone();p.Id=1;p.File="";p.Name="Timbre 東京";p.Board="Warm";p.Favorite=true;
            p.LiveSend=.45;p.MonitorSend=1.6;p.DuckUnderSpeech=false;p.Priority=2;p.Artwork=6;
            p.LoopCrossfadeMs=83;p.OtherPads=2;p.VolumeLocked=true;p.ProtectPlayback=true;p.SceneVoice=3;
            p.Pan=-.25;p.LastUsed=638255012340056789;p.Normalize=p.Reverse=true;p.Transcript="🔔 quick";
            string reference=Wire.Json(p);
            using(var db=new Storage(Path.Combine(fixture,"Legacy.db"))){
                db.Tx(()=>db.Put(p)); // Pre-cache writer
                Require(db.CachedRows==0&&Wire.Json(db.Load().Single())==reference,"Legacy decode");
                db.EnablePadView();
                Require(Wire.Json(db.Load().Single())==reference&&db.CachedRows==1,"View field roundtrip");
                Sql(db,"UPDATE pad_view_1 SET payload=zeroblob(96)");
                Require(Wire.Json(db.Load().Single())==reference&&db.CachedRows==0,"Checksum fallback");
                db.EnablePadView();
                Require(db.Load().Count==1&&db.CachedRows==1,"Cache repair");
                if(db.Fts){
                    Sql(db,"DELETE FROM terms WHERE rowid=1");
                    Require(db.Load().Count==1&&db.Find("Timbre")==null,"An empty trigram index hid existing pads");
                }
                p.Name="Legacy writer";
                Sql(db,"UPDATE pads SET item=? WHERE id=1",Wire.Json(p));
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==0,"Legacy invalidation");
                db.EnablePadView();
                Sql(db,"UPDATE pads SET item='invalid-json' WHERE id=1");
                bool rejected=false;
                try{db.Load();}catch(Exception){rejected=true;}
                Require(rejected&&Sql(db,"SELECT item FROM pads")[0]=="invalid-json","Canonical corruption hidden");
                Console.WriteLine("Passed legacy upgrade, every pad field, cache repair, direct edit and unreadable JSON");
            }
            using(var db=new Storage(Path.Combine(fixture,"Optional.db"))){
                db.Load();db.EnablePadView();db.Tx(()=>db.Put(p));
                Require(db.Load().Count==1&&db.CachedRows==1,"Fixture cache");
                Sql(db,"CREATE TRIGGER reject_view BEFORE INSERT ON pad_view_1 BEGIN SELECT RAISE(ROLLBACK,'fixture cache failure'); END");
                p.Name="After rejected write";db.Tx(()=>db.Put(p));
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==0,"Optional rollback leaked");
                Sql(db,"ALTER TABLE pad_view_1 RENAME TO displaced");
                Sql(db,"CREATE TABLE pad_view_1(bad TEXT)");
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==0,"Malformed cache read");
                db.EnablePadView();
                p.Name="After malformed cache";db.Tx(()=>db.Put(p));
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==0,"Malformed cache write");
                Console.WriteLine("Passed rejected cache INSERT and malformed cache table");
            }
            using(var db=new Storage(Path.Combine(fixture,"Full.db"))){
                p.Name="Volume A";db.Load();db.EnablePadView();db.Tx(()=>db.Put(p));
                Sql(db,"CREATE TABLE test_spill(value BLOB)");
                Sql(db,"CREATE TRIGGER fill_cache BEFORE INSERT ON pad_view_1 BEGIN INSERT INTO test_spill VALUES(zeroblob(131072)); END");
                int pages=int.Parse(Sql(db,"PRAGMA page_count")[0]);
                Sql(db,"PRAGMA max_page_count="+(pages+7));
                p.Name="Volume B";db.Tx(()=>db.Put(p));
                Require(Sql(db,"SELECT count(*) FROM pad_view_1")[0]=="0","Expected full-cache miss");
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==0,"Full-cache write");
                Sql(db,"PRAGMA max_page_count=1000000");Sql(db,"DROP TRIGGER fill_cache");db.EnablePadView();
                Require(db.Load().Single().Name==p.Name&&db.CachedRows==1,"Full-cache recovery");
                Console.WriteLine("Passed SQLite page-limited cache failure, foreground save and repair");
            }
        }
        [STAThread] public static int Main(string[] args)
        {
            if(args[0]=="faults"){VerifyCache(new Pad{Id=1,Peaks=new float[]{0,.25f,.75f}});return 0;}
            Watch.Restart();
            Label=args[1];
            string pointer=Path.Combine(Output,"fixture-"+Label+".txt");
            bool seed=args[0]=="seed";
            string directory=seed?"fixture-"+Guid.NewGuid().ToString("N"):File.ReadAllText(pointer);
            if(!System.Text.RegularExpressions.Regex.IsMatch(directory,"^fixture-[0-9a-f]{32}$"))throw new InvalidDataException();
            Folder=Path.Combine(Output,directory);Environment.SetEnvironmentVariable("RELAY_DATA",Folder);
            int result=1;
            var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    app=new Controller();app.Initialize(Folder,true);
                    if(seed){
                        app.SeedFifty(args.Contains("legacy"),args.Contains("distinct"));File.WriteAllText(pointer,directory);
                        Console.WriteLine("Seeded 50,000 rows with peaks in "+Elapsed());result=0;return;
                    }
                    Console.WriteLine("Loaded "+app.Pads.Count+" pads in "+Elapsed());
                    Console.WriteLine("Valid cache hits "+app.ReadHits());
                    Require(app.Pads.Count==50000,"Expected 50,000 fixture records.");
                    var window=new MainWindow(app);
                    window.FirstDraw();
                    Console.WriteLine("First WPF board drawn at "+Elapsed());
                    if(args[0]=="distinct"){
                        app.Hidden=true;
                        await Task.Delay(1500);
                        app.CheckDistinct();
                        result=0;return;
                    }
                    if(args[0]=="pressure"){
                        app.Hidden=true;app.Start();
                        await app.ReferenceWorkload(window);
                        result=0;return;
                    }
                    if(args[0]=="simulated"){
                        app.Start();await Until(()=>app.State.Phase=="ready"&&app.State.Simulated,"Simulated engine");
                        Console.WriteLine("Simulation ready at "+Elapsed());
                        Require(await app.ConnectAsync(),"Synthetic attachment");
                        await Until(()=>app.PinnedReady(),"Pinned load");
                        Console.WriteLine("First pinned LOAD acknowledgement at "+Elapsed());
                        Require(!app.State.Armed&&app.State.Playing==0&&!app.State.Preview,"No autoplay");
                    }
                    if(app.IsRebuilding()){
                        Require(app.Search("01200").Single().Id==1201,"Lookup during cache refill");
                        await Until(()=>!app.IsRebuilding(),"Cache upgrade");
                        Console.WriteLine("Cache refill complete at "+Elapsed());
                    }
                    await window.MeasureQueries(false);
                    if(args.Contains("saturated"))await window.MeasureQueries(true);
                    await window.CheckInput();
                    window.CheckSearchCards();
                    app.VerifyChanges();
                    VerifyFilters();
                    VerifyCache(app.Pads[13]);
                    window.CheckSearchClose();
                    Console.WriteLine("Performance checks passed");result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        // Independent, non-indexed comparisons exercise both metadata paths.
        // Keep this outside the measured loops and use unmodified ordinal search
        // for the reference. Never infer the expected order from UI results.
        static void VerifyFilters(){
            var sample=new Controller();
            var words=new[]{"","AbAba","BEe","éCHo","echo","iI","İı","ſS","KK","ß","Σς","東京","👁","A_B",
                "A+B","_?[]!@","A B","A  B","e\u0301",new string('A',64)+"B",new string('b',257)+"Ū"};
            for(int i=0;i<words.Length;i++){
                sample.Pads.Add(new Pad{Id=i+1,Name="One "+words[i],Tags=words[i],Board=words[i],Group=words[i],
                    Mode=words[i],Key=words[i],Transcript="Two "+words[i],Source=@"S:\東京\ParentOnly\"+words[i]+".wav",
                    Uses=i%3,LastUsed=i%5,Favorite=i%4==0});
            }
            sample.Pads.Add(new Pad{Id=100,Name="AbAba",Tags=null,Key=null,Source=null,Transcript=null});
            sample.Pads.Add(new Pad{Id=101,Name="Later",Tags="right",Source="S:\\left\\A.wav"});
            int checks=0;
            foreach(var input in words.Concat(new[]{"AA","BA","e","WK","BEE","lo","ParentOnly","right Two","wAv","Later right","Ω"})){
                foreach(string field in new[]{"","tag","board","group","mode","key","file"}){
                    string query=(field==""?"":field+":")+"\""+input+"\"";
                    string term=input.ToLowerInvariant();
                    var expected=sample.Pads.Where(p=>{
                        if(field=="key")return String.Equals(p.Key,term,StringComparison.OrdinalIgnoreCase);
                        string value=field=="tag"?p.Tags:field=="board"?p.Board:field=="group"?p.Group:
                            field=="mode"?p.Mode:field=="file"?Storage.FileLabel(p.Source):Storage.Words(p);
                        return value!=null&&value.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
                    }).OrderByDescending(p=>p.Favorite).ThenByDescending(p=>p.LastUsed).ThenByDescending(p=>p.Uses);
                    Require(sample.Search(query).SequenceEqual(expected),"Ordinal metadata mismatch: "+query);
                    checks++;
                }
            }
            Require(sample.Search("ababa").Where(p=>!p.Favorite).First().Id==100,"Exact name lost priority");
            sample.Pads[1]=new Pad{Id=2,Name="Pair",Tags="新語"};
            Require(sample.Search("新語").Single().Id==2,"Replaced metadata retained its ASCII flag");
            Console.WriteLine("Passed "+checks+" field and phrase comparisons, exact names and row replacement");
        }
    }

    public partial class Controller
    {
        void TakeReading(string stage){
            using(var owner=Process.GetCurrentProcess()){
                audio.Refresh();owner.Refresh();
                var engineMiB=audio.PrivateMemorySize64/1048576d;
                var uiMiB=owner.PrivateMemorySize64/1048576d;
                Console.WriteLine(String.Format(CultureInfo.InvariantCulture,"{0} t={1:F0} ms UI={2:F2} engine={3:F2} combined={4:F2} managed={5:F2} MiB loaded={6}",stage,ResponsivenessTests.Ms,uiMiB,engineMiB,uiMiB+engineMiB,GC.GetTotalMemory(false)/1048576d,loaded.Count));
            }
        }
        internal async Task ReferenceWorkload(MainWindow ui){
            for(int i=0;i<350&&State.Phase!="ready";i++)await Task.Delay(20);
            ResponsivenessTests.Require(Fake&&State.Simulated&&State.Phase=="ready"&&Pads.Count==50000,"Expected 50k isolated simulation. "+State.Note);
            await Task.Delay(1200);
            TakeReading("Idle");
            await BeginPressure(60000);
            await Task.Delay(1650);
            TakeReading("Active");
            Console.WriteLine("Distinct waveform buffers "+Pads.Where(p=>!p.Deferred).Select(p=>p.Peaks).Distinct().Count()+" on demand "+Pads.Count(p=>p.Deferred));
            ResponsivenessTests.Require(State.Playing==16&&State.Armed&&State.Voice==1,"Lost reference work");
            Hidden=false;
            await ui.MeasureQueries(false);
            TakeReading("Search");
            await ui.MeasureQueries(true);
            TakeReading("Saturated");
            await Task.Delay(1000);
            TakeReading("After");
            var m=await ReadHealth();
            var s=await engine.Send("STATUS");
            Console.WriteLine("active={0} voice={1} blocks={2} p99={3} p999={4} peak={5} misses={6} drops={7} overflows={8}",s[11],s[12],m.Blocks,m.P99,m.P999,s[22],m.Misses,m.Drops,m.Overflows);
            ResponsivenessTests.Require(s[11]=="16"&&s[12]=="1"&&s[5]=="1"&&m.Blocks>300,"Reference work interrupted");
            await emergency.Send("MUTE",1);
            await Task.Delay(130);
            s=await engine.Send("STATUS");
            ResponsivenessTests.Require(s[5]=="0"&&s[6]=="1"&&s[11]=="0","Mute failed");
            Console.WriteLine("PASS 50,000 rows, 16 loops, 200 queries, Dispatch, mute");
            ResponsivenessTests.Require(!m.Late&&!m.NearBudget,"Callback budget exceeded");
        }
        internal bool PinnedReady(){return loaded.ContainsKey(1);}
        internal int ReadHits()=>db.CachedRows;
        internal bool IsRebuilding()=>db.Warming;
        // Each asset contains two impulses. The test only opens its own
        // media directory and database. It never starts an audio process.
        void DistinctMedia(Pad p,int i){
            var frames=new float[640];
            int x=i%320;
            frames[2*x]=frames[2*x+1]=.5f;
            frames[2*((x+41)%320)]=.000005f*(1+i);
            p.Duration=320d/48000;p.Start=p.End=0;
            Media.Analyse(p,frames);
            var bytes=new byte[frames.Length*4];
            Buffer.BlockCopy(frames,0,bytes,0,bytes.Length);
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                p.Hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            }
            p.File=media.Content(p.Hash);
            File.WriteAllBytes(p.File,bytes);
        }
        internal void CheckDistinct(){
            int cold=Pads.Count(p=>p.Deferred);
            using(var process=Process.GetCurrentProcess())
                Console.WriteLine("Hidden desktop only {0:F2} MiB, deferred {1}",process.PrivateMemorySize64/1048576d,cold);
            ResponsivenessTests.Require(Fake&&audio==null&&cold>=49000&&Pads.All(p=>!p.Missing)&&
                Pads.Select(p=>p.Hash).Distinct().Count()==50000,"Expected 50,000 unique warm files");
            Hidden=false;
            ResponsivenessTests.Require(Search("01200").Single().Id==1201&&Pads.Count(p=>p.Deferred)==cold,"Lookup read a shape");
            foreach(var p in Pads){
                int i=p.Id-1;
                var x=p.Peaks;
                ResponsivenessTests.Require(x.Length==320&&x[i%320]==1f&&Math.Abs(x[(i+41)%320]-.00001f*(i+1))<.000001f,"Wrong waveform "+p.Id);
            }
            Console.WriteLine("PASS 50,000 distinct files and restored waveforms");
        }
        internal void SeedFifty(bool legacy,bool distinct)
        {
            if(legacy){db.Dispose();db=new Storage(Path.Combine(Root,"Relay.db"));}
            Settings.Language="en";Settings.Theme="Paper";Settings.SelectedBoard=Board="Stage 00";
            Boards=Enumerable.Range(0,20).Select(i=>"Stage "+i.ToString("00")).ToList();
            var seed=Pads.ToArray();
            string[] tags={"bright","swell","alert","tweet","greeting","static","bleep","echo","bright blue","violet","click","short","fresh","sweet","deep","rare","air","pop","one","two","three","warm","jump","room"};
            var list=new List<Pad>();
            db.Tx(()=>{
                for(int i=0;i<50000;i++){
                    var p=seed[i%seed.Length].Clone();p.Id=i+1;p.Board=Boards[i%20];
                    p.Name=(i%2==0?"Library ":"Sample ")+tags[i%tags.Length]+" "+i.ToString("00000");
                    p.Favorite=i%73==0;p.Mode=i%19==0?"Loop":"Restart";p.Key=i<12?"Ctrl+Alt+F"+(i+1):"";
                    p.Group="zone "+(i%31);p.Tags="bank"+(i%63).ToString("00")+" "+tags[(i/11)%tags.Length];
                    p.Source=@"S:\Sounds\source-"+i.ToString("00000")+".wav";
                    p.Transcript=i%31==0?"Straße 東京 phrase "+i:"An example phrase "+(i%113);
                    p.Uses=i%6;p.LastUsed=i%3==0?1000000+i%307:0;
                    p.Start=(i%47)*.0001;p.End=0;
                    if(distinct)DistinctMedia(p,i);
                    list.Add(p);db.Put(p);
                    if(i%10000==9999)Console.WriteLine("Inserted "+(i+1)+" rows");
                }
                Pads=list;WriteOrder();
            });
            Console.WriteLine("FTS "+db.Fts+(distinct?", 50,000 distinct assets, ":", 8 shared assets, ")+list[0].Peaks.Length+" peaks per pad");
        }
        internal void VerifyChanges(){
            var broad=db.Find("library");
            if(broad!=null)ResponsivenessTests.Require(broad.Count==25000&&Search("library").Count()==broad.Count,"Broad indexed match count");
            var p=Pads[128];
            var edit=p.Clone();edit.Name="Visible Immediately";edit.Key="";edit.Tags="reply Écho";edit.Group="TÖne";edit.Transcript="Fresh Ωmega";
            var start=ResponsivenessTests.Ms;
            Save(edit);
            ResponsivenessTests.Require(Search("visible immediately").Single().Id==p.Id&&Search("tag:reply").Single().Id==p.Id,"New terms unavailable");
            ResponsivenessTests.Require(Search("Ωmega").Single().Id==p.Id,"Non-ASCII update");
            Console.WriteLine("Edit and three lookups "+(ResponsivenessTests.Ms-start).ToString("0.0",ResponsivenessTests.Inv)+" ms");
            ResponsivenessTests.Require(Search("tag:éCHO group:töne").Single().Id==p.Id,"Unicode case-folding failed");
            Undo();
            ResponsivenessTests.Require(!Search("visible immediately").Any(),"Undo left stale terms");
            var duplicate=p.Clone();duplicate.Name="Inserted immediately";duplicate.Key="";
            Append(new List<Pad>{duplicate},p.Board);
            ResponsivenessTests.Require(Search("inserted immediately").Single().Id==duplicate.Id,"Insert not indexed");
            Delete(duplicate);ResponsivenessTests.Require(!Search("inserted immediately").Any(),"Removal left stale results");
            SetBoard("Stage 00");
        }
    }

    public sealed partial class MainWindow
    {
        RenderTargetBitmap surface;
        const int W=1130,H=800;
        internal void FirstDraw(){
            Width=W;Height=H;
            surface=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
            Layout();UpdateStatus(true);RefreshBoard(true);DrawNow();
            ResponsivenessTests.Require(cells.Values.Any(c=>c.Pad?.Id==1&&c.Root.ActualWidth>50),"First pin missing");
        }
        void DrawNow(){
            chrome.Measure(new Size(W,H));chrome.Arrange(new Rect(0,0,W,H));chrome.UpdateLayout();
            surface.Clear();surface.Render(chrome);
        }
        static byte[] PrintPixels(Print art,int width,int height,int scale){
            art.Measure(new Size(width,height));
            art.Arrange(new Rect(0,0,width,height));art.UpdateLayout();
            var target=new RenderTargetBitmap(width*scale,height*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            target.Render(art);
            var pixels=new byte[target.PixelWidth*target.PixelHeight*4];
            target.CopyPixels(pixels,target.PixelWidth*4,0);
            return pixels;
        }
        internal void CheckSearchCards(){
            var p=app.Pads[0].Clone();
            var sig=new CardSignature(p);
            ResponsivenessTests.Require(sig.Matches(p.Clone()),"Unchanged card metadata");
            foreach(var edit in new Action<Pad>[]{
                x=>x.Id++,x=>x.Name+="?",x=>x.Key+="?",x=>x.Mode+="?",x=>x.Color+="?",x=>x.Favorite=!x.Favorite,
                x=>x.Duration+=.01,x=>x.Start+=.01,x=>x.End+=.01,x=>x.Speed+=.01,x=>x.Missing=!x.Missing,
                x=>x.SceneVoice++,x=>x.Hash+="?",x=>x.Tags+="?",x=>x.Board+="?",x=>x.Artwork++
            }){
                var changed=p.Clone();edit(changed);
                ResponsivenessTests.Require(!sig.Matches(changed),"Stale card display metadata");
            }
            var retained=new Print(0,"#FF191A17");
            foreach(int scale in new[]{1,2}){
                int w=scale==1?88:123,h=scale==1?52:61;
                var prior=new List<byte[]>();
                for(int index=0;index<16;index++){
                    string ink=index<8?"#FF191A17":"#FFFEFFFA";
                    retained.Bind(index%8,ink);
                    var pixels=PrintPixels(retained,w,h,scale);
                    ResponsivenessTests.Require(pixels.Any(b=>b!=0)&&pixels.SequenceEqual(PrintPixels(new Print(index%8,ink),w,h,scale)),
                        "Recycled artwork differs from a fresh print");
                    if(!SystemParameters.HighContrast||index<8)
                        ResponsivenessTests.Require(!prior.Any(a=>a.SequenceEqual(pixels)),"Repeated or stale artwork");
                    prior.Add(pixels);
                }
            }
            Console.WriteLine("Passed 16 card metadata changes and 32 artwork rebinds across two sizes at 96 and 192 dpi");
        }
        async Task DrawFiltered(){
            await Dispatcher.Yield(DispatcherPriority.Background);
            DrawNow();
            await Dispatcher.Yield(DispatcherPriority.Background);
            DrawNow();
            ResponsivenessTests.Require(!filtering.IsEnabled&&hits.SequenceEqual(app.Search(find.Text)),"Pending query or stale data");
            int first=(int)(viewport.VerticalOffset/cellHeight)*columns;
            int last=Math.Min(hits.Count,(int)Math.Ceiling((viewport.VerticalOffset+viewport.ViewportHeight)/cellHeight)*columns);
            for(int i=first;i<last;i++)
                ResponsivenessTests.Require(cells.ContainsKey(i)&&cells[i].Pad==hits[i]&&cells[i].Root.ActualHeight>=25,"Unrealized visible row "+i);
        }
        internal void CheckSearchClose(){
            lastTextCollection=-1;
            SearchEdited(Close);
            ResponsivenessTests.Require(searchClosed&&!cleaningText&&!filtering.IsEnabled,"Window close restarted a pending search");
            Console.WriteLine("Passed window close during cleanup");
        }
        internal async Task CheckInput(){
            // Burst changes without yielding must coalesce into exactly one render.
            int delivered=0;
            EventHandler counter=(s,e)=>delivered++;
            filtering.Tick+=counter;
            for(int i=0;i<64;i++)find.Text="tag:BANK"+(i%19).ToString("00");
            find.Text="tag:BANK00";
            await DrawFiltered();
            filtering.Tick-=counter;
            ResponsivenessTests.Require(delivered==1&&hits.Count==794,"Multiple deliveries from one input burst");

            // Reenter the actual change handler while releasing unused wrappers.
            // Simulate cancellation of that nested edit by a keyboard action too.
            lastTextCollection=-1;
            SearchEdited(()=>{find.Text="01200";filtering.Stop();RefreshBoard(true);});
            ResponsivenessTests.Require(!filtering.IsEnabled&&!cleaningText&&hits.Single().Id==1201,"Outer edit restarted a cancelled nested edit");
            lastTextCollection=-1;
            SearchEdited(()=>{find.Text="東京";});
            await DrawFiltered();
            ResponsivenessTests.Require(hits.Count==1613&&!cleaningText,"Unicode nested edit lost");
            lastTextCollection=-1;
            SearchEdited(()=>{throw new System.Runtime.InteropServices.COMException("simulated");});
            await DrawFiltered();
            ResponsivenessTests.Require(!cleaningText,"Cleanup failure stuck");
            var composition=new TextComposition(InputManager.Current,find,"東");
            find.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition){RoutedEvent=TextCompositionManager.PreviewTextInputStartEvent});
            lastTextCollection=-1;
            SearchEdited(()=>{throw new Exception("Cleaned up while composing");});
            ResponsivenessTests.Require(composingText,"Composition not tracked");
            find.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition){RoutedEvent=TextCompositionManager.PreviewTextInputEvent});
            ResponsivenessTests.Require(!composingText&&InputMethod.GetIsInputMethodEnabled(find),"Input methods disabled");

            find.Text="01200";find.SelectAll();find.SelectedText="key:Ctrl+Alt+F1";
            await DrawFiltered();
            ResponsivenessTests.Require(hits.Single().Id==1&&find.CanUndo,"Selection replacement");
            find.Undo();await DrawFiltered();
            ResponsivenessTests.Require(hits.Single().Id==1201&&find.CanRedo,"Text undo");
            find.Redo();await DrawFiltered();
            ResponsivenessTests.Require(hits.Single().Id==1,"Text redo");
            using(var target=new HwndSource(new HwndSourceParameters("Relay input fixture"){WindowStyle=0,Width=1,Height=1})){
                var escape=new KeyEventArgs(Keyboard.PrimaryDevice,target,Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent};
                find.RaiseEvent(escape);
                ResponsivenessTests.Require(escape.Handled&&find.Text=="","Escape did not clear search");
            }
            await DrawFiltered();
            find.Text="st";await DrawFiltered();
            viewport.ScrollToVerticalOffset(153.5*cellHeight);await DrawFiltered();
            FocusIndex(hits.Count-1);await DrawFiltered();
            ResponsivenessTests.Require(cells.ContainsKey(49999)&&selected==49999,"Keyboard navigation to final virtualized pad");
            find.Text="01200";await DrawFiltered();
            ResponsivenessTests.Require(cells.ContainsKey(0)&&cells[0].Pad.Id==1201,"Scrolled query did not reset");
            find.Clear();await DrawFiltered();
            ResponsivenessTests.Require(!Live.Armed&&Live.Playing==0&&!Live.Preview,"Search started playback");
            Console.WriteLine("Passed 65 edits, nested edits, cleanup failure, composition, text undo/redo, Escape, scrolling and last pad");
        }
        internal async Task MeasureQueries(bool saturated){
            Console.WriteLine(saturated?"Saturated render loop":"Dispatcher-pumped render loop");
            // Count and first result recorded against the original implementation
            // before introducing the read cache, ranking view or recycled controls.
            int[] counts={
                1,794,2500,1974,1,10277,49407,1613,1,685,
                1,794,2500,2632,1,4707,3973,1613,1,25000,
                1,794,2500,1974,1,428,7777,1613,1,0,
                1,794,2500,2632,1,428,3973,1613,1,1330,
                1,794,2500,1974,1,429,1613,1613,1,2632,
                1,794,2500,2632,1,429,3984,1613,1,25000,
                1,794,2500,1974,1,429,4162,1613,1,0,
                1,794,2500,2632,1,429,4162,1613,1,43750,
                1,794,2500,1974,1,428,25000,1613,1,50000,
                1,793,2500,2632,1,427,50000,1613,1,2500};
            int[] leaders={
                1201,4600,43582,37450,1,3067,34384,21463,23001,34384,
                1338,6936,38983,37450,2,29128,39859,4600,23072,35917,
                1475,4673,34384,37450,3,3067,7666,42049,23143,0,
                1612,2410,12265,37450,4,27595,46648,18397,23214,49714,
                1749,4746,7666,37450,5,2629,47524,1534,23285,37450,
                1886,2483,3067,37450,6,2410,22996,38983,23356,34384,
                2023,220,46648,37450,7,26938,3067,15331,23427,0,
                2160,2556,42049,37450,8,1972,4600,45991,23498,1534,
                2297,293,37450,37450,9,1753,34384,35917,23569,34384,
                2434,2629,15331,37450,10,1534,34384,12265,23640,1};
            var all=new List<double>();var cpu=new List<double>();var drawing=new List<double>();
            var report=new StringBuilder("query,count,elapsed_ms,query_ms,paint_ms,first_id,tick_ms,resume_ms,gen0,set_ms,yield_ms\n");
            await Task.Delay(200);
            for(int i=0;i<100;i++){
                int k=i/10;
                string[] search={
                    (1200+137*k).ToString("00000"),"tag:bank"+(k*5).ToString("00"),
                    "board:\"Stage "+(k+1).ToString("00")+"\"","loop:true "+(k%2==0?"<3s":">0.2s"),
                    "key:Ctrl+Alt+F"+(k+1),"\"example phrase "+(k*7+1)+"\"",
                    new[]{"le","room","bright","air","東京","alert","one","click","sample","st"}[k],
                    "group:\"zone "+(k+10)+"\"","file:"+(23000+71*k),new[]{"star:true","library","no-match-2","tag:echo <3s","mode:loop","sample","no-match-6","<4s","missing:false",""}[k]
                };
                string q=search[i%10];
                var signal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                double tick=0;
                EventHandler completed=(sender,args)=>{tick=ResponsivenessTests.Ms;signal.TrySetResult(true);};
                int gen0=GC.CollectionCount(0);
                filtering.Tick+=completed;
                var start=ResponsivenessTests.Ms;
                find.Text=q;
                var set=ResponsivenessTests.Ms;
                if(filtering.IsEnabled)await signal.Task;
                filtering.Tick-=completed;
                var paint=ResponsivenessTests.Ms;
                DrawNow();
                var finish=ResponsivenessTests.Ms;
                var reference=app.Search(q).ToList();
                var end=ResponsivenessTests.Ms;
                ResponsivenessTests.Require(hits.SequenceEqual(reference),"Results mismatch: "+q);
                ResponsivenessTests.Require(hits.Count==counts[i]&&(hits.FirstOrDefault()?.Id??0)==leaders[i],"Baseline mismatch: "+q);
                if(hits.Count>0)ResponsivenessTests.Require(cells.ContainsKey(0)&&cells[0].Pad==hits[0]&&cells[0].Name.Text==hits[0].Name&&cells[0].Root.ActualHeight>=25,"First card missing: "+q);
                foreach(var pair in cells){
                    var c=pair.Value;var p=hits[pair.Key];
                    ResponsivenessTests.Require(c.Pad==p&&c.Name.Text==p.Name&&c.Edit.ToolTip as string=="Pad menu for "+p.Name&&
                        System.Windows.Automation.AutomationProperties.GetName(c.Body)=="Play "+p.Name+" · "+p.Mode,"Stale label or action: "+q);
                }
                ResponsivenessTests.Require(cells.Count<=64,"Unbounded WPF elements");
                all.Add(finish-start);drawing.Add(finish-paint);cpu.Add(end-finish);
                if(!saturated)await Dispatcher.Yield(DispatcherPriority.Background);
                report.AppendFormat(ResponsivenessTests.Inv,"\"{0}\",{1},{2:0.000},{3:0.000},{4:0.000},{5},{6:0.000},{7:0.000},{8},{9:0.00},{10:0.00}\n",q.Replace("\"","\"\""),hits.Count,finish-start,end-finish,finish-paint,hits.FirstOrDefault()?.Id??0,tick-start,paint-tick,GC.CollectionCount(0)-gen0,set-start,ResponsivenessTests.Ms-end);
            }
            File.WriteAllText(Path.Combine(ResponsivenessTests.Output,ResponsivenessTests.Label+(saturated?"-saturated":"")+"-100.csv"),report.ToString());
            Console.WriteLine("Median / p95 / p99 / max in ms");
            Console.WriteLine("Text to WPF bitmap "+ResponsivenessTests.Stats(all));
            Console.WriteLine("Repeat full query  "+ResponsivenessTests.Stats(cpu));
            Console.WriteLine("Layout + bitmap    "+ResponsivenessTests.Stats(drawing));
            Console.WriteLine("Managed MB "+(GC.GetTotalMemory(false)/1048576d).ToString("0.0",ResponsivenessTests.Inv));
        }
    }
}
