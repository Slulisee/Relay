// Real TLS over loopback, with the controller and simulated native audio.
using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    static class PhoneTests
    {
        static RemoteBridge phone;
        static Controller app;
        static int result=1;
        static void Check(bool ok,string name){
            if(!ok)throw new Exception("FAIL "+name);
            Console.WriteLine("PASS "+name);
        }
        [STAThread] public static int Main(string[] args){
            var d=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(d));
            d.BeginInvoke(new Action(async()=>{
                try{await Run(args);result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{phone?.Dispose();app?.Shutdown();d.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Wait(Func<bool> ready,string name){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<5000)await Task.Delay(20);
            Check(ready(),name);
        }
        static Task<string> Call(string path,int status=200,string auth=null,string code=null,string client="fixture",string origin=null,string extra="",bool plain=false,string method=null){
            var session=phone.Phone;
            var req=(method??(path=="/"||path=="/v1/state"?"GET":"POST"))+" "+path+" HTTP/1.1\r\nHost: "+
                (plain?RemoteBridge.Host:session.Host)+"\r\nOrigin: "+(origin??(plain?RemoteBridge.Address:session.Address))+
                "\r\nX-Relay-Client: "+client+"\r\n"+(auth==null?"":"Authorization: Bearer "+auth+"\r\n")+
                (code==null?"":"X-Relay-Code: "+code+"\r\n")+extra+"\r\n";
            return Task.Run(()=>{
                using(var conn=new TcpClient("127.0.0.1",plain?RemoteBridge.Port:PhoneSession.Port))
                using(var tls=plain?null:new SslStream(conn.GetStream(),false,(s,c,ch,e)=>{
                    using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(c.GetRawCertData())).Replace("-","")==session.Fingerprint;
                })){
                    conn.ReceiveTimeout=conn.SendTimeout=4500;
                    tls?.AuthenticateAsClient("127.0.0.1",null,SslProtocols.Tls12,false);
                    Stream stream=(Stream)tls??conn.GetStream();
                    var bytes=Encoding.ASCII.GetBytes(req);stream.Write(bytes,0,bytes.Length);
                    using(var reader=new StreamReader(stream)){
                        string raw=reader.ReadToEnd();
                        if(!raw.StartsWith("HTTP/1.1 "+status+" "))throw new Exception(path+" expected "+status+" got "+raw.Split('\r')[0]);
                        return raw.Substring(raw.IndexOf("\r\n\r\n",StringComparison.Ordinal)+4);
                    }
                }
            });
        }
        sealed class QuickPad {
            public string id {get;set;}
            public string name {get;set;}
            public bool missing {get;set;}
            public bool playing {get;set;}
            public string action {get;set;}
        }
        sealed class Transport {
            public string id {get;set;}
            public string current {get;set;}
            public string next {get;set;}
            public int queued {get;set;}
            public bool skip {get;set;}
            public bool finish {get;set;}
        }
        sealed class Snapshot {
            public int page {get;set;}
            public string output {get;set;}
            public Transport transport {get;set;}
            public bool more {get;set;}
            public QuickPad[] pads {get;set;}
            public object[] voices {get;set;}
        }
        static async Task SetControls(string auth)
        {
            await Task.Delay(1050);
            Check(Controller.OutputKind(true,false,"")=="simulation"&&Controller.OutputKind(false,false,"private")=="b1"&&
                Controller.OutputKind(false,true,"")=="headphones"&&Controller.OutputKind(false,true,"private")=="output",
                "Route categories use no device names");
            async Task<Snapshot> ReadState()=>Wire.Read<Snapshot>(await Call("/v1/state",auth:auth));
            var first=app.Pads[1];var second=app.Pads[5];var last=app.Pads[3];
            var plan=new Setlist{Name="Desktop only",Tracks={
                new SetTrack{Pad=first.Id,Loops=12},new SetTrack{Pad=second.Id,Loops=12},
                new SetTrack{Pad=last.Id,Role="Outro",Loops=12}}};
            Check((await ReadState()).output=="simulation"&&app.StartSetlist(plan,true),"Simulation route and private start");
            Check((await ReadState()).transport==null,"No rehearsal transport on the phone");
            await Call("/v1/set/stop?id=0",409,auth);
            Check(app.PrivateSetlist,"Private playback remains on the desktop");
            app.CancelSetlist();
            await Call("/v1/set/start",404,auth);
            await Call("/v1/set/skip",400,auth);
            await Call("/v1/set/stop?id=1&source=foo",400,auth);
            await Call("/v1/set/finish?id=1",405,auth,method:"GET");
            Check(app.StartSetlist(plan,false),"Desktop starts the performance");
            await Wait(()=>app.CanSkipSetlist,"First cue playing");
            var before=(await ReadState()).transport;
            Check(before.current==first.Name&&before.next==second.Name&&before.skip&&before.finish,"Current and next from the live order");
            Check(app.QueueNext(first.Id),"Queue the same sound twice");
            await Call("/v1/set/skip?id="+before.id,409,auth);
            var revised=(await ReadState()).transport;
            Check(revised.queued==1&&revised.next==first.Name,"Changed queue invalidates old snapshot");
            await Call("/v1/set/skip?id="+revised.id,200,auth);
            await Call("/v1/set/skip?id="+revised.id,409,auth);
            await Wait(()=>app.CanSkipSetlist&&app.QueueSize==0&&app.CurrentTrack==first.Id,"Skip reaches the next copy exactly once");
            var copy=(await ReadState()).transport;
            await Call("/v1/set/finish?id="+copy.id,200,auth);
            await Wait(()=>app.CurrentRole=="Outro"&&app.CanSkipSetlist,"Finish jumps to outro");
            var outro=(await ReadState()).transport;
            Check(!outro.finish&&outro.current==last.Name,"Outro cannot be finished twice");
            await Call("/v1/set/finish?id="+outro.id,409,auth);
            await Call("/v1/set/stop?id="+outro.id,200,auth);
            Check(app.ActiveSetlist==null&&app.State.Armed,"Stop setlist keeps the route armed");
            Check(app.StartSetlist(plan,false),"New performance starts on PC");
            await Call("/v1/set/stop?id="+outro.id,409,auth);
            Check(app.ActiveSetlist!=null,"Stale stop cannot cancel a new run");
            app.CancelSetlist();
            await Wait(()=>app.State.Playing==0,"Setlist released");
            await Task.Delay(1050);
        }
        static async Task QuickPads(RemoteBridge local,string auth,int firstFixture){
            const string state="/v1/state",header="X-Relay-Pads: ";
            const string selection="99999,50011,75000,50001,50000,50009";
            string list=header+selection+"\r\n";
            var last=app.Pads.Last();
            last.File=@"C:\private-quick-file\fixture.wav";last.Source="private-quick-source";
            app.Pads[firstFixture].Missing=true;
            foreach(bool plain in new[]{false,true}){
                string key=plain?local.Token:auth;
                string body=await Call(state,auth:key,extra:list+"X-Relay-Search: \r\n",plain:plain);
                var view=Wire.Read<Snapshot>(body);
                Check(view.page==0&&!view.more&&view.voices.Length==Controller.Voices.Length&&body.Length<10000&&
                    view.pads.Select(p=>p.id).SequenceEqual(selection.Split(','))&&view.pads[0].name=="Écho été"&&
                    view.pads[4].missing&&!body.Contains("private-quick")&&!body.Contains("Fixture 16"),
                    (plain?"Local":"Phone")+" ordered six from 50,008, with ordinary metadata and no paths");
                await Call(state,401,extra:list,plain:plain);
                await Call(state,400,key,extra:list+"X-Relay-Page: 1\r\n",plain:plain);
                await Call(state,400,key,extra:list+"X-Relay-Search: Fixture\r\n",plain:plain);
                await Call(state,400,key,extra:list,method:"POST",plain:plain);
                await Call("/v1/down?id=1&source=fixture",400,key,extra:list,plain:plain);
            }
            app.Pads.RemoveAt(app.Pads.Count-1);
            var remaining=Wire.Read<Snapshot>(await Call(state,auth:auth,extra:list+"X-Relay-Page: 0\r\n"));
            var empty=Wire.Read<Snapshot>(await Call(state,auth:auth,extra:"x-relay-pads:99999,2147483647\r\n"));
            Check(!remaining.more&&remaining.pads.Select(p=>p.id).SequenceEqual(selection.Split(',').Skip(1))&&
                !empty.more&&empty.pads.Length==0,"Deleted and unknown IDs disappear without reordering or page fallback");
            foreach(string value in new[]{"","0","-1","+1","01","2147483648","1,,2","1,2,1","1,2,3,4,5,6,7",
                                          "1, 2"," 1","1 ","1,","%31",",1","2.1","1\r\nx-relay-pads: 2"})
                await Call(state,400,local.Token,extra:header+value+"\r\n",plain:true);
            await Call(state,400,auth,extra:header+"1,1\r\n");
            await Call("/",400,extra:list);
            Check(phone.Phone.Paired,"Malformed selections rejected without losing pairing");
        }
        static async Task Run(string[] args){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            var pad=app.Pads[0];pad.Mode="Hold loop";pad.SceneVoice=1;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated simulated audio");
            Check(!PhoneSession.Private(IPAddress.Any)&&!PhoneSession.Private(IPAddress.Loopback)&&!PhoneSession.Private(IPAddress.Parse("172.32.0.1"))&&
                  PhoneSession.Private(IPAddress.Parse("172.31.5.1"))&&PhoneSession.Private(IPAddress.Parse("10.0.4.1"))&&PhoneSession.Private(IPAddress.Parse("192.168.10.1")),"Private address filter");
            using(var local=new RemoteBridge(app)){
                phone=new RemoteBridge(app,IPAddress.Loopback);
                string original=phone.Phone.Fingerprint,code=phone.Phone.Code;
                var html=await Call("/");
                Check(!html.Contains(code)&&!html.Contains(phone.Token)&&!html.Contains(pad.Name),"TLS page has no private state or key");
                await Call("/v1/state",401,phone.Token);
                await Call("/v1/pair",403,code:code,origin:"https://other.invalid");
                for(int i=0;i<5;i++)await Call("/v1/pair",401,code:code=="11111111"?"22222222":"11111111");
                await Wait(()=>phone.Closed,"Five bad codes revoke listener");
                phone=new RemoteBridge(app,IPAddress.Loopback);
                Check(phone.Phone.Fingerprint!=original,"New key for new session");
                code=phone.Phone.Code;
                string auth=phone.Token;
                await Call("/v1/pair",400,code:code,extra:"X-Relay-Pads: 1\r\n");
                Check((await Call("/v1/pair",code:code)).Contains(auth)&&phone.Phone.Paired&&phone.Phone.Code=="","Pair once and clear code");
                await Call("/v1/pair",401,code:code);
                await Call("/v1/state",401,local.Token);
                await Call("/v1/state",401,auth,client:"other");
                int count=app.Pads.Count;
                try{
                    for(int i=0;i<50000;i++)app.Pads.Add(new Pad{Id=50000+i,Name=i==49999?"Écho été":"Fixture "+i});
                    string first=await Call("/v1/state",200,auth);
                    string next=await Call("/v1/state",200,auth,extra:"X-Relay-Page: 1\r\n");
                    string hit=await Call("/v1/state",200,auth,extra:"X-Relay-Search: %C3%A9t%C3%A9\r\n");
                    Check(first.Length<10000&&first.Contains("\"more\":true")&&!first.Contains("Fixture 16")&&
                        next.Contains("Fixture 16")&&!next.Contains("Écho été")&&hit.Contains("Écho été")&&
                        !hit.Contains("Fixture 0")&&hit.Contains("\"more\":false"),"50,008 pads, bounded pages and Unicode search across pages");
                    await Call("/v1/state",400,auth,extra:"X-Relay-Page: -1\r\n");
                    await Call("/v1/state",400,auth,extra:"X-Relay-Search: %0A\r\n");
                    await QuickPads(local,auth,count);
                    app.Pads.RemoveRange(count+24,app.Pads.Count-count-24);
                    var legacy=Wire.Read<Snapshot>(await Call("/v1/state",auth:local.Token,plain:true));
                    var regular=Wire.Read<Snapshot>(await Call("/v1/state",auth:auth));
                    Check(legacy.page==-1&&!legacy.more&&legacy.pads.Length==count+24&&
                        regular.page==0&&regular.more&&regular.pads.Length==24,"Legacy local full list and phone paging preserved");
                }finally{app.Pads.RemoveRange(count,app.Pads.Count-count);}
                await Call("/v1/arm",404,auth);await Call("/v1/unmute",404,auth);
                await Call("/v1/voice?id=2",409,auth);
                Check(!app.State.Attached,"Local token, second client, replay, arm and unmute rejected");
                Check(await app.ConnectAsync(),"Connected to isolated simulation");
                app.Settings.Channel=1;app.ApplySettings();
                Check(await app.ArmAsync(true),"PC arms simulation");
                await Wait(()=>app.State.Armed,"Simulation ready");
                await SetControls(auth);
                await Call("/v1/voice?id=3",200,auth);
                await Wait(()=>app.State.Voice==3,"Phone sets voice");
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold starts sound and its scene voice");
                string quick="X-Relay-Pads: "+pad.Id+"\r\n";
                var active=Wire.Read<Snapshot>(await Call("/v1/state",auth:auth,extra:quick+"X-Relay-Held: pressed\r\n"));
                Check(active.pads.Single().playing&&active.pads.Single().action=="hold"&&phone.HeldCount==1,"Quick pad reports live hold");
                await Call("/v1/up?source=pressed",400,auth,extra:quick,method:"GET");
                await Call("/v1/up?source=%2F",401,auth,client:"other");
                Check(phone.HeldCount==1&&app.IsPlaying(pad),"Malformed release from a different client cannot cut the hold");
                await Call("/v1/up?source=%2F",400,auth);
                await Wait(()=>phone.HeldCount==0&&!app.IsPlaying(pad)&&app.State.Voice==3,"Malformed authenticated release ends this client's hold");
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold before invalid Quick header");
                await Call("/v1/up?source=pressed",400,auth,extra:quick);
                await Wait(()=>phone.HeldCount==0&&!app.IsPlaying(pad)&&app.State.Voice==3,"Invalid Quick header still retires authenticated hold");
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold before request burst");
                await Task.Delay(1050);
                // Fill the counter without timing a burst of 40 TLS handshakes.
                for(int i=0;i<40;i++)if(!phone.Phone.Check("127.0.0.1","fixture",true))throw new Exception("Unexpected rate limit");
                await Call("/v1/state",429,auth);
                await Call("/v1/up?source=pressed",200,auth);
                await Call("/v1/up?source=pressed",400,auth,extra:quick);
                for(int i=0;i<6;i++)if(!phone.Phone.Check("127.0.0.1","fixture",true,out _,true))throw new Exception("Missing release reserve");
                Check(!phone.Phone.Check("127.0.0.1","fixture",true,out bool limited,true)&&limited&&phone.Phone.Paired,"Reserve bounded and 429 does not unpair");
                await Wait(()=>phone.HeldCount==0&&!app.IsPlaying(pad)&&app.State.Voice==3,"Release remains available at normal request limit");
                await Task.Delay(1050);
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold before disconnect");
                await Call("/v1/leave",200,auth);
                await Wait(()=>phone.Closed&&!app.IsPlaying(pad)&&app.State.Voice==3,"Leaving releases holds and restores preceding voice");
                phone=new RemoteBridge(app,IPAddress.Loopback);
                await Call("/v1/state",401,auth);
                if(args.Length>1){
                    using(var p=Process.Start(new ProcessStartInfo(args[0],"\""+args[1]+"\""){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true})){
                        p.StandardInput.WriteLine(phone.Phone.Code);p.StandardInput.Close();
                        var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
                        if(!await Task.Run(()=>p.WaitForExit(90000))){p.Kill();throw new TimeoutException("Browser fixture");}
                        Console.WriteLine(await stdout);Console.Error.WriteLine(await stderr);
                        Check(p.ExitCode==0,"Browser remote");
                    }
                }
                phone.Dispose();
                Check(!local.Closed,"Local bridge survives phone revocation");
            }
        }
    }
}
