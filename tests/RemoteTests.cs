// Real loopback HTTP, disposable token, synthetic audio host and no external network.
using System;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class RemoteTests
    {
        static Controller app;
        static RemoteBridge bridge;
        static int result=1;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<5600)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args);result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{bridge?.Dispose();app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();
            return result;
        }
        static Task<string> Call(string path,int status=200,string method="POST",string client="deck.1",string token=null,
            string host=RemoteBridge.Host,string extra=""){
            string auth=token??bridge.Token;
            var request=method+" "+path+" HTTP/1.1\r\nHost: "+host+"\r\nConnection: close\r\n"+
                (client==null?"":"X-Relay-Client: "+client+"\r\n")+(auth==""?"":"Authorization: Bearer "+auth+"\r\n")+extra+"\r\n";
            return Task.Run(()=>{
                using(var conn=new TcpClient()){
                    conn.ReceiveTimeout=conn.SendTimeout=3500;
                    conn.Connect(IPAddress.Loopback,RemoteBridge.Port);
                    using(var stream=conn.GetStream()){
                        var bytes=Encoding.ASCII.GetBytes(request);
                        stream.Write(bytes,0,bytes.Length);
                        using(var reader=new StreamReader(stream,Encoding.UTF8)){
                            var raw=reader.ReadToEnd();
                            if(!raw.StartsWith("HTTP/1.1 "+status+" ",StringComparison.Ordinal)||
                               !raw.Contains("Cache-Control: no-store")||!raw.Contains("X-Frame-Options: DENY"))
                                throw new Exception("Unexpected HTTP response "+raw.Split('\r')[0]+" for "+path);
                            var body=raw.Substring(raw.IndexOf("\r\n\r\n",StringComparison.Ordinal)+4);
                            if(method=="POST"&&body!=(status==200?"{\"ok\":true}":"{\"ok\":false}"))throw new Exception("Unexpected response body");
                            return body;
                        }
                    }
                }
            });
        }
        static async Task Web(string node){
            string script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RemoteWeb.cjs");
            using(var child=Process.Start(new ProcessStartInfo(node,"\""+script+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true})){
                child.StandardInput.WriteLine(bridge.Token);child.StandardInput.Close();
                var stdout=child.StandardOutput.ReadToEndAsync();
                var stderr=child.StandardError.ReadToEndAsync();
                if(!await Task.Run(()=>child.WaitForExit(20000))){child.Kill();throw new TimeoutException("Test web controller timed out");}
                if(child.ExitCode!=0)throw new Exception("Browser script test failed "+await stderr);
                Console.Write(await stdout);
            }
        }
        static async Task Run(string[] args){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"remote-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            var pad=app.Pads.Last();pad.Mode="Hold loop";pad.Name="<b>über 音</b>";pad.SceneVoice=1;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated synthetic audio host");
            bridge=new RemoteBridge(app);
            bool collision=false;
            try{using(var other=new RemoteBridge(app)){} }catch(SocketException){collision=true;}
            Check(collision&&bridge.Token.Length==32,"Loopback bind is exclusive and uses a fresh 128-bit token");
            var html=await Call("/",method:"GET",token:"");
            var js=await Call("/controller.js",method:"GET",token:"");
            Check(!html.Contains(bridge.Token)&&!js.Contains(bridge.Token)&&!html.Contains(pad.Name)&&js.Contains("X-Relay-Client"),
                "Public controller assets contain no secret or library data");
            await Call("/v1/state",401,"GET",token:"");
            await Call("/v1/state",401,"GET",token:new string('X',32));
            await Call("/v1/state",403,"GET",host:"localhost:47632");
            await Call("/v1/state",403,"GET",extra:"Origin: null\r\n");
            await Call("/v1/state",403,"GET",extra:"Sec-Fetch-Site: cross-site\r\n");
            await Call("/v1/state",400,"GET",extra:"Host: "+RemoteBridge.Host+"\r\n");
            await Call("/v1/state",400,"GET",extra:"Transfer-Encoding: chunked\r\n");
            await Call("/v1/state",400,"GET",extra:"Content-Length: 1\r\n");
            await Call("/v1/state",405,"POST");
            await Call("/v1/down?id=1&source=a",405,"GET");
            await Call("/v1/arm",404);await Call("/v1/unmute",404);
            await Call("/v1/up?source=%00",400);await Call("/v1/up?source=%2F",400);
            await Call("/v1/up?source="+new string('a',65),400);
            await Call("/v1/up?source=one&source=two",400);
            await Call("/v1/voice?id=26",400);await Call("/v1/voice?id=-1",400);
            await Call("/v1/up?source=ok",400,client:"!");
            Check(true,"Authentication, browser origin, host, framing, method, command and source restrictions");
            string down="/v1/down?id="+pad.Id+"&source=deck%2Ekey-1_0",up="/v1/up?source=deck.key-1_0";
            await Call(down,409);await Call("/v1/voice?id=7",409);
            Check(!app.State.Attached&&!app.State.Armed,"Remote cannot connect or arm");
            Check(await app.ConnectAsync(),"Connected to isolated simulation");
            await Call(down,409);
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"Arm simulated B1 from desktop");
            await Wait(()=>app.State.Armed,"Synthetic host armed");
            var state=await Call("/v1/state",method:"GET",extra:"Origin: "+RemoteBridge.Address+"\r\n");
            Check(state.Contains("\"armed\":true")&&state.Contains("\"id\":\""+pad.Id+"\"")&&state.Contains("\"voices\":[")&&
                state.Contains("\"voice\":0")&&!state.Contains(root)&&!state.Contains(bridge.Token)&&!state.Contains(".f32"),
                "State exposes pad and voice choices without paths or credentials");
            await Call(down);
            await Wait(()=>app.IsPlaying(pad)&&app.State.Voice==1&&bridge.HeldCount==1,"Hold starts pad and paired scene voice");
            await Call(down,409);await Call(up,client:"other.client");
            Check(app.IsPlaying(pad)&&bridge.HeldCount==1,"Second client cannot release another client's hold");
            await Call(up);
            await Wait(()=>!app.IsPlaying(pad)&&app.State.Voice==0,"Button up releases exact pad token and scene voice");
            await Call(down);
            for(int i=0;i<5;i++){await Task.Delay(890);await Call("/v1/state",method:"GET");}
            Check(app.IsPlaying(pad)&&bridge.HeldCount==1,"Client heartbeat keeps a hold active beyond four seconds");
            for(int i=0;i<5;i++){await Task.Delay(890);await Call("/v1/state",method:"GET",client:"other.client");}
            Check(!app.IsPlaying(pad)&&bridge.HeldCount==0&&app.State.Voice==0,"Missing client heartbeat releases the hold and paired voice");
            await Call("/v1/voice?id=7");
            await Wait(()=>app.State.Voice==7,"Voice request forwarded on armed channel");
            await Call("/v1/voice?id=25");
            await Wait(()=>app.State.Voice==25,"Rack only forwarded as the last available voice");
            await Call("/v1/voice?id=0");
            await Wait(()=>app.State.Voice==0,"Clean restored");
            if(args.Length>0)await Web(args[0]);else Console.WriteLine("SKIP browser client test without Node");
            await Call(down);await Wait(()=>app.IsPlaying(pad),"Re-trigger after timeout");
            await Call("/v1/stop");
            await Wait(()=>app.State.Playing==0&&bridge.HeldCount==0,"Remote stop clears holds");
            await Call(down);await Wait(()=>app.IsPlaying(pad),"Hold before bridge shutdown");
            var old=bridge.Token;bridge.Dispose();
            await Wait(()=>app.State.Playing==0&&bridge.HeldCount==0,"Shutdown releases session holds");
            bridge=new RemoteBridge(app);
            await Call("/v1/state",401,"GET",token:old);
            Check(bridge.Token!=old,"Token rotation immediately invalidates previous session");
            await Call("/v1/mute");await Wait(()=>app.State.Muted,"Remote can mute");
            await Call("/v1/mute");await Call("/v1/unmute",404);await Call(down,409);
            Check(app.State.Muted,"Repeated mute never unmutes");
        }
    }
}
