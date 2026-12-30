using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // Use real archives and disposable SQLite profiles. Never start the audio engine.
    internal static class PackManifestTests
    {
        static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pack-"+Guid.NewGuid().ToString("N"));
        static Controller app;
        static int result=1;
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{Syntax();await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        static void Syntax(){
            PackManifest.Validate("\ufeff \r\n{\"\\u00e9\": [true, false,null,-2.5e+2,1.0E-9,0,[],{}], \"a\":{\"a\":1}}");
            PackManifest.Validate(Wire.Json(new {Transcript="\"Hash\":{}, \"Hash\": [ ] \\ / \n 🎧"}));
            PackManifest.Validate("{\"Pads\":["+string.Join(",",Enumerable.Repeat("{\"Id\":1}",5000))+"]}");
            Console.WriteLine("PASS separate object scopes, Unicode, quoted text and numeric formats");
            foreach(string bad in new[]{
                "{\"a\\/b\":1,\"a/b\":2}","{\"a\\nb\":0,\"a\\u000ab\":1}",
                "{\"\\uD83C\\uDFA7\":1,\"🎧\":2}","{\"A\":{\"B\":[{\"X\":1,\"x\":2}]}}",
                "{\"a\":1e}","{\"a\":01}","{\"a\":-}","{\"a\":1,}","{\"x\":\"\\u12\"}",
                "{\"a\":[]","{\"a\":[1,]}","{} {}","{\"a\":"+new string('[',100)+"0"+new string(']',100)+"}"
            }){
                try{PackManifest.Validate(bad);}
                catch(InvalidDataException){continue;}
                throw new Exception("Bad JSON accepted "+bad);
            }
            Console.WriteLine("PASS duplicate nested and escaped names, broken syntax and excessive depth refused");
        }

        static async Task Run(){
            var src=new Media(Path.Combine(root,"src"));
            var author=new Controller();author.Initialize(src.Root,true);
            string clean=Path.Combine(root,"clean.relaypack");
            Pad pad;
            try{
                pad=src.Store(Enumerable.Repeat(.12345f,9600).ToArray(),"Title","PRIVATE_ORIGIN","SOURCE_SENTINEL");
                pad.Id=28;pad.Key="Ctrl+F10";pad.LastUsed=1313113311;pad.Transcript="Quoted \"Hash\": 🎧";
                var linked=pad.Clone();linked.Id=29;
                author.WritePack(clean,"Favorites",new List<Pad>{pad,linked});
                using(var zip=ZipFile.OpenRead(clean))
                using(var reader=new StreamReader(zip.GetEntry("manifest.json").Open())){
                    string json=reader.ReadToEnd();
                    Check(zip.Entries.Count==2&&!json.Contains("SOURCE_SENTINEL")&&!json.Contains("PRIVATE_ORIGIN")&&
                        !json.Contains("Ctrl+F10")&&!json.Contains("1313113311"),"one shared asset without local metadata");
                }
            }finally{author.Shutdown();}
            var receiver=new Media(Path.Combine(root,"receiver"));
            app=new Controller();app.Initialize(receiver.Root,true);
            int before=app.Pads.Count;
            string asset=receiver.Content(pad.Hash);
            bool offered=false;
            app.ReviewPack=(name,rows)=>{offered=true;return false;};
            string row=Wire.Json(new {Id=8,Hash=pad.Hash,Name="Pad"});
            string good="{\"Version\":1,\"Board\":\"Favorites\",\"Pads\":["+row+"]}";
            async Task Reject(string label,string json){
                string path=Path.Combine(root,label+".relaypack");
                using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)){
                    byte[] data=Encoding.UTF8.GetBytes(json);
                    using(var w=zip.CreateEntry("manifest.json").Open())w.Write(data,0,data.Length);
                    zip.CreateEntryFromFile(src.Content(pad.Hash),"Media/"+pad.Hash+".f32");
                }
                bool refused=false;
                try{await app.ReviewImport(path);}
                catch(InvalidDataException){refused=true;}
                Check(refused&&!offered&&app.Pads.Count==before&&!File.Exists(asset),"refused before review · "+label);
            }
            await Reject("duplicate-version",good.Replace("\"Version\":1","\"Version\":2,\"Version\":1"));
            await Reject("case-board",good.Replace("\"Board\":","\"BOARD\":\"First\",\"Board\":"));
            await Reject("escaped-hash",good.Replace("\"Hash\":","\"h\\u0061sh\":\"bad\",\"Hash\":"));
            await Reject("nested-object",good.Replace("\"Name\":","\"extra\":[{\"x\":1,\"X\":2}],\"Name\":"));
            await Reject("missing-board",good.Replace("\"Board\":\"Favorites\",",""));
            await Reject("empty-board",good.Replace("Favorites","  "));
            await Reject("empty-pads",good.Replace(row,""));
            await Reject("null-pad",good.Replace(row,"null"));
            await Reject("duplicate-id",good.Replace(row,row+","+row));
            await Reject("missing-id",good.Replace("\"Id\":8,",""));
            foreach(int id in new[]{-1,0,Storage.FirstPreviewId})
                await Reject("invalid-id-"+id,good.Replace("\"Id\":8","\"Id\":"+id));
            Check(!await app.ReviewImport(clean)&&offered&&app.Pads.Count==before&&!File.Exists(asset)&&
                !Directory.GetFiles(Path.Combine(receiver.Root,"Cache"),"*.f32").Any(),"review cancellation leaves no staged content");
            app.ReviewPack=(name,rows)=>name=="Favorites 2"&&rows.Count==2&&rows[0].Id==1&&rows[1].Id==2;
            Check(await app.ReviewImport(clean)&&app.Board=="Favorites 2"&&app.Pads.Count==before+2,"conflict creates a fresh board");
            app.Shutdown();app=new Controller();app.Initialize(receiver.Root,true);
            var saved=app.Pads.Where(p=>p.Board=="Favorites 2").ToArray();
            Check(saved.Length==2&&saved.All(p=>p.Hash==pad.Hash&&p.Transcript==pad.Transcript&&
                String.IsNullOrEmpty(p.Key)&&!p.Missing)&&Media.Digest(asset)==pad.Hash,"linked pads and transcript survive restart");
        }
    }
}
