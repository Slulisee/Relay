// Real TLS over loopback, with the controller and simulated native audio.
using System;
using System.IO;
using System.Net;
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
        static Task<string> Call(string path,int status=200,string auth=null,string code=null,string client="fixture",string origin=null,string extra=""){
            var session=phone.Phone;
            var req=(path=="/"||path=="/v1/state"?"GET ":"POST ")+path+" HTTP/1.1\r\nHost: "+session.Host+"\r\nOrigin: "+(origin??session.Address)+
                "\r\nX-Relay-Client: "+client+"\r\n"+(auth==null?"":"Authorization: Bearer "+auth+"\r\n")+
                (code==null?"":"X-Relay-Code: "+code+"\r\n")+extra+"\r\n";
            return Task.Run(()=>{
                using(var conn=new TcpClient("127.0.0.1",PhoneSession.Port))
                using(var tls=new SslStream(conn.GetStream(),false,(s,c,ch,e)=>{
                    using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(c.GetRawCertData())).Replace("-","")==session.Fingerprint;
                })){
                    conn.ReceiveTimeout=conn.SendTimeout=4500;
                    tls.AuthenticateAsClient("127.0.0.1",null,SslProtocols.Tls12,false);
                    var bytes=Encoding.ASCII.GetBytes(req);tls.Write(bytes,0,bytes.Length);
                    using(var reader=new StreamReader(tls)){
                        string raw=reader.ReadToEnd();
                        if(!raw.StartsWith("HTTP/1.1 "+status+" "))throw new Exception(path+" expected "+status+" got "+raw.Split('\r')[0]);
                        return raw.Substring(raw.IndexOf("\r\n\r\n",StringComparison.Ordinal)+4);
                    }
                }
            });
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
                }finally{app.Pads.RemoveRange(count,app.Pads.Count-count);}
                await Call("/v1/arm",404,auth);await Call("/v1/unmute",404,auth);
                await Call("/v1/voice?id=2",409,auth);
                Check(!app.State.Attached,"Local token, second client, replay, arm and unmute rejected");
                Check(await app.ConnectAsync(),"Connected to isolated simulation");
                app.Settings.Channel=1;app.ApplySettings();
                Check(await app.ArmAsync(true),"PC arms simulation");
                await Wait(()=>app.State.Armed,"Simulation ready");
                await Call("/v1/voice?id=3",200,auth);
                await Wait(()=>app.State.Voice==3,"Phone sets voice");
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold starts sound and its scene voice");
                await Call("/v1/up?source=%2F",401,auth,client:"other");
                Check(phone.HeldCount==1&&app.IsPlaying(pad),"Malformed release from a different client cannot cut the hold");
                await Call("/v1/up?source=%2F",400,auth);
                await Wait(()=>phone.HeldCount==0&&!app.IsPlaying(pad)&&app.State.Voice==3,"Malformed authenticated release ends this client's hold");
                await Call("/v1/down?id="+pad.Id+"&source=pressed",200,auth);
                await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1,"Hold before request burst");
                await Task.Delay(1050);
                // Fill the counter without timing a burst of 40 TLS handshakes.
                for(int i=0;i<40;i++)if(!phone.Phone.Check("127.0.0.1","fixture",true))throw new Exception("Unexpected rate limit");
                await Call("/v1/state",429,auth);
                await Call("/v1/up?source=pressed",200,auth);
                for(int i=0;i<7;i++)if(!phone.Phone.Check("127.0.0.1","fixture",true,out _,true))throw new Exception("Missing release reserve");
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
