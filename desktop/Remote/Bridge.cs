using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // One opt-in bridge per app session. No settings, background startup or system URL ACL.
    internal sealed class RemoteBridge : IDisposable
    {
        internal const int Port=47632;
        internal const string Host="127.0.0.1:47632", Address="http://"+Host;
        internal readonly string Token;
        readonly Controller app;
        readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Input);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly TcpListener listener=new TcpListener(IPAddress.Loopback,Port);
        readonly Dictionary<string,Held> held=new Dictionary<string,Held>();
        int busy;
        volatile bool closed;
        internal bool Closed {get{return closed;}}
        internal int HeldCount {get{return held.Count;}}
        sealed class Held {public Pad Pad;public int Token;public string Client;public long Time;}
        public RemoteBridge(Controller controller){
            app=controller;
            byte[] random=new byte[16];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(random);
            Token=BitConverter.ToString(random).Replace("-","");
            listener.ExclusiveAddressUse=true;
            try{listener.Start(12);}catch{listener.Stop();throw;}
            timer.Interval=TimeSpan.FromMilliseconds(200);
            timer.Tick+=Expire;timer.Start();
            Task.Run((Func<Task>)Accept);
        }
        public void Dispose(){
            if(closed)return;
            closed=true;listener.Stop();
            timer.Stop();timer.Tick-=Expire;
            ReleaseAll();
        }
        async Task Accept(){
            try{
                while(!closed){
                    var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if(closed||Volatile.Read(ref busy)>=12){client.Dispose();continue;}
                    Interlocked.Increment(ref busy);
                    ThreadPool.QueueUserWorkItem(_=>Serve(client));
                }
            }catch(SocketException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
            finally{if(!closed&&!ui.HasShutdownStarted)_=ui.BeginInvoke(new Action(Dispose));}
        }
        void Release(string key){
            Held h;
            if(held.TryGetValue(key,out h)){
                held.Remove(key);
                app.RemoteRelease(h.Pad,h.Token);
            }
        }
        void ReleaseAll(){foreach(string key in held.Keys.ToArray())Release(key);}
        void Expire(object sender,EventArgs args){
            long now=clock.ElapsedMilliseconds;
            foreach(var pair in held.ToArray()){
                var h=pair.Value;
                if(now-h.Time>=4000||!app.RemoteReady||!app.RemoteOwns(h.Pad,h.Token))Release(pair.Key);
            }
        }
        sealed class Response
        {
            public readonly int Status;
            public readonly object Body;
            public readonly string Type;
            public Response(int status=200,object body=null,string type=null){
                Status=status;Body=body??new{ok=status==200};Type=type;
            }
        }
        static readonly Response Bad=new Response(400),Denied=new Response(403),Missing=new Response(404),
            Conflict=new Response(409),Unavailable=new Response(503),Ok=new Response();
        static bool ValidKey(string s){
            return s!=null&&s.Length>=1&&s.Length<=64&&s.All(c=>c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_'||c=='.'||c=='-');
        }
        static bool Number(string s,out int n){
            return int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n.ToString(CultureInfo.InvariantCulture)==s;
        }
        Response Command(string path,string client,Dictionary<string,string> query,string[] heartbeat){
            if(closed)return Unavailable;
            string source,id;
            query.TryGetValue("source",out source);query.TryGetValue("id",out id);
            var key=client+"/"+source;
            int number;
            switch(path){
            case "/v1/state":
                if(query.Count!=0)return Bad;
                Expire(null,EventArgs.Empty);
                foreach(var entry in held){
                    var h=entry.Value;
                    if(h.Client==client&&(heartbeat==null||heartbeat.Contains(entry.Key.Substring(client.Length+1))))
                        h.Time=clock.ElapsedMilliseconds;
                }
                return new Response(200,app.RemoteState());
            case "/v1/down":
                if(query.Count!=2||!ValidKey(source)||!Number(id,out number))return Bad;
                if(!app.RemoteReady)return Conflict;
                var pad=app.Pads.FirstOrDefault(x=>x.Id==number);
                if(pad==null)return Missing;
                if(pad.Missing||held.ContainsKey(key)||held.Count>=32)return Conflict;
                int token;
                if(!app.RemoteDown(pad,out token))return Conflict;
                if(token!=0)held[key]=new Held{Client=client,Pad=pad,Token=token,Time=clock.ElapsedMilliseconds};
                return Ok;
            case "/v1/up":
                if(query.Count!=1||!ValidKey(source))return Bad;
                Release(key);return Ok;
            case "/v1/voice":
                if(query.Count!=1||!Number(id,out number)||number>=Controller.Voices.Length)return Bad;
                if(!app.RemoteReady||!app.CanUseMic||number!=0&&app.Settings.Channel==0)return Conflict;
                app.Voice(number);return Ok;
            case "/v1/stop":
            case "/v1/mute":
                if(query.Count!=0)return Bad;
                ReleaseAll();
                if(path=="/v1/stop")app.Stop();
                else{
                    if(!app.State.Attached)return Conflict;
                    app.Mute(true);
                }
                return Ok;
            default:return Missing;
            }
        }
        bool Authorized(string auth){
            if(auth==null||auth.Length!=7+Token.Length||!auth.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase))return false;
            int diff=0;
            for(int i=0;i<Token.Length;i++)diff|=auth[i+7]^Token[i];
            return diff==0;
        }
        Response Parse(string request){
            var lines=request.Split(new[]{"\r\n"},StringSplitOptions.None);
            if(lines.Length>64)return Bad;
            var first=lines[0].Split(' ');
            if(first.Length!=3||first[2]!="HTTP/1.1"||first[1].Length>512)return Bad;
            var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in lines.Skip(1)){
                int split=line.IndexOf(':');
                if(split<=0)return Bad;
                var header=line.Substring(0,split);
                if(!ValidKey(header)||headers.ContainsKey(header))return Bad;
                headers[header]=line.Substring(split+1).Trim(' ');
            }
            string host,origin,site,client,auth,length;
            if(!headers.TryGetValue("Host",out host)||host!=Host||
               headers.TryGetValue("Origin",out origin)&&origin!=Address||
               headers.TryGetValue("Sec-Fetch-Site",out site)&&site!="same-origin"&&site!="none")return Denied;
            if(headers.ContainsKey("Transfer-Encoding")||headers.ContainsKey("Expect")||
               headers.TryGetValue("Content-Length",out length)&&length!="0")return Bad;
            var target=first[1];
            if(first[0]=="GET"&&target=="/")return new Response(200,RemotePage.Html,"text/html");
            if(first[0]=="GET"&&target=="/controller.js")return new Response(200,RemotePage.Script,"text/javascript");
            if(!headers.TryGetValue("Authorization",out auth)||!Authorized(auth))return new Response(401);
            if(!headers.TryGetValue("X-Relay-Client",out client))client="default";
            if(!ValidKey(client))return Bad;
            var parts=target.Split('?');
            if(parts.Length>2)return Bad;
            var path=parts[0];
            if(first[0]!=(path=="/v1/state"?"GET":"POST"))return new Response(405);
            var query=new Dictionary<string,string>();
            if(parts.Length==2){
                foreach(string pair in parts[1].Split('&')){
                    var kv=pair.Split('=');
                    if(kv.Length!=2||query.ContainsKey(kv[0])||kv[0]!="id"&&kv[0]!="source")return Bad;
                    var value=Uri.UnescapeDataString(kv[1]);
                    if(!ValidKey(value))return Bad;
                    query.Add(kv[0],value);
                }
            }
            string pressed;
            string[] heartbeat=null;
            if(headers.TryGetValue("X-Relay-Held",out pressed)){
                heartbeat=pressed.Length==0?new string[0]:pressed.Split(',');
                if(heartbeat.Length>32||!heartbeat.All(ValidKey))return Bad;
            }
            long start=clock.ElapsedMilliseconds;
            if(closed||ui.HasShutdownStarted)return Unavailable;
            var job=ui.InvokeAsync(()=>clock.ElapsedMilliseconds-start>1000?Unavailable:Command(path,client,query,heartbeat),DispatcherPriority.Normal);
            if(!job.Task.Wait(1200)){job.Abort();return Unavailable;}
            return job.Result;
        }
        Response Read(NetworkStream stream){
            var buffer=new byte[8192];
            int len=0;
            long start=clock.ElapsedMilliseconds;
            while(len<buffer.Length&&clock.ElapsedMilliseconds-start<2000){
                int n=stream.Read(buffer,len,buffer.Length-len);
                if(n==0)return Bad;
                for(int i=len;i<len+n;i++){
                    byte b=buffer[i];
                    if((b<32&&b!=13&&b!=10)||b>126)return Bad;
                    if(i>=3&&b==10&&buffer[i-1]==13&&buffer[i-2]==10&&buffer[i-3]==13){
                        if(i+1!=len+n)return Bad;
                        return Parse(Encoding.ASCII.GetString(buffer,0,i-3));
                    }
                }
                len+=n;
            }
            return Bad;
        }
        void Serve(TcpClient client){
            try{
                using(client){
                    if(closed)return;
                    client.NoDelay=true;client.ReceiveTimeout=client.SendTimeout=2000;
                    var stream=client.GetStream();
                    Response response=Read(stream);
                    if(closed)return;
                    var body=Encoding.UTF8.GetBytes(response.Type==null?Wire.Json(response.Body):(string)response.Body);
                    string headers="HTTP/1.1 "+response.Status+(response.Status==200?" OK":" Error")+
                        "\r\nContent-Type: "+(response.Type??"application/json")+"; charset=utf-8\r\nContent-Length: "+body.Length+
                        "\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff"+
                        "\r\nX-Frame-Options: DENY\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'\r\n\r\n";
                    var bytes=Encoding.ASCII.GetBytes(headers);
                    stream.Write(bytes,0,bytes.Length);stream.Write(body,0,body.Length);
                }
            }catch(IOException){}catch(SocketException){}catch(InvalidOperationException){}
            catch(ArgumentException){}catch(AggregateException){}catch(FormatException){}
            finally{Interlocked.Decrement(ref busy);}
        }
    }

    public partial class Controller
    {
        internal bool RemoteReady {get{return !closing&&!connecting&&State.Attached&&State.Armed&&!State.Muted&&RouteKey()==connectedRoute;}}
        internal object RemoteState(){
            var playing=new HashSet<int>(entries.Values.Where(v=>!v.Preview).Select(v=>v.Pad.Id));
            return new{armed=RemoteReady,muted=State.Muted,stripMuted=State.StripMuted,padsOnly=State.PadsOnly,voice=State.Voice,
                pads=Pads.Select(p=>new{id=p.Id.ToString(CultureInfo.InvariantCulture),name=p.Name,playing=playing.Contains(p.Id)}).ToArray(),
                voices=Voices.Select((name,id)=>new{id,name}).ToArray()};
        }
        internal bool RemoteDown(Pad p,out int token){
            token=0;
            if(Hold(p)&&heldPads.ContainsKey(p.Id))return false;
            Play(p);
            if(!Hold(p))return true;
            return heldPads.TryGetValue(p.Id,out token);
        }
        internal bool RemoteOwns(Pad p,int token){
            int id;return heldPads.TryGetValue(p.Id,out id)&&id==token;
        }
        internal void RemoteRelease(Pad p,int token){
            if(token!=0)ReleasePress(p,token);
        }
    }
}
