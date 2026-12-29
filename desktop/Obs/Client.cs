using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Json=System.Collections.Generic.Dictionary<string,object>;

namespace Relay
{
    internal sealed class ObsScene
    {
        internal readonly string Name,Uuid;
        internal string Key=>String.IsNullOrEmpty(Uuid)?"name/"+Name:"uuid/"+Uuid;
        internal ObsScene(string name,string uuid){Name=name;Uuid=uuid;}
    }
    internal sealed class ObsItem
    {
        internal ObsScene Scene;
        internal string Name,Uuid;
        internal int Id;
        internal bool Visible;
    }

    // One session per explicit connection. No account data, automatic retries or general command interface.
    internal sealed class ObsClient:IDisposable
    {
        readonly TcpClient tcp=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly SemaphoreSlim sending=new SemaphoreSlim(1,1);
        readonly byte[] chunk=new byte[16384];
        readonly object sync=new object();
        WebSocket ws;
        TaskCompletionSource<Json> pending;
        string expectedType,expectedId;
        int closed,revision;
        internal volatile ObsScene Latest;
        internal Action<ObsScene> Changed;
        internal Action Lost;
        internal bool Closed=>Volatile.Read(ref closed)!=0;
        internal readonly Dictionary<string,string> Links=new Dictionary<string,string>(StringComparer.Ordinal);

        static Json Map(Json d,string key)
        {
            object v;
            if(d==null||!d.TryGetValue(key,out v)||!(v is Json))throw new InvalidDataException();
            return (Json)v;
        }
        static string Str(Json d,string key,bool optional=false)
        {
            object v;
            if(d.TryGetValue(key,out v)&&v is string&&!String.IsNullOrEmpty((string)v))return (string)v;
            if(optional)return "";
            throw new InvalidDataException();
        }
        static string Proof(string password,Json auth)
        {
            using(var sha=SHA256.Create())
            {
                Func<string,string> hash=s=>Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
                return hash(hash(password+Str(auth,"salt"))+Str(auth,"challenge"));
            }
        }

        // Pin the TCP transport to IPv4 loopback. Never follow an HTTP redirect or use a system proxy.
        WebSocket Upgrade(int port)
        {
            tcp.Connect(IPAddress.Loopback,port);
            var stream=tcp.GetStream();
            var nonce=new byte[16];
            using(var random=RandomNumberGenerator.Create())random.GetBytes(nonce);
            string key=Convert.ToBase64String(nonce);
            var request=Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: 127.0.0.1:"+port+
                "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: "+key+"\r\nSec-WebSocket-Version: 13\r\n\r\n");
            stream.Write(request,0,request.Length);
            var header=new StringBuilder();
            while(true)
            {
                int b=stream.ReadByte();
                if(b<0||header.Length>=16384)throw new IOException();
                header.Append((char)b);
                int n=header.Length;
                if(n>=4&&header[n-4]=='\r'&&header[n-3]=='\n'&&header[n-2]=='\r'&&header[n-1]=='\n')break;
            }
            var lines=header.ToString().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
            string accept;
            using(var sha=SHA1.Create())
                accept=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            Func<string,string> field=name=>lines.Skip(1).Where(l=>l.StartsWith(name+":",StringComparison.OrdinalIgnoreCase))
                .Select(l=>l.Substring(name.Length+1).Trim()).SingleOrDefault()??"";
            if(!lines[0].StartsWith("HTTP/1.1 101 ",StringComparison.Ordinal)||field("Sec-WebSocket-Accept")!=accept||
               !field("Upgrade").Equals("websocket",StringComparison.OrdinalIgnoreCase)||
               !field("Connection").Split(',').Any(x=>x.Trim().Equals("upgrade",StringComparison.OrdinalIgnoreCase))||
               field("Sec-WebSocket-Extensions")!=""||field("Sec-WebSocket-Protocol")!="")throw new InvalidDataException();
            return WebSocket.CreateClientWebSocket(stream,null,16384,4096,TimeSpan.FromSeconds(25),false,WebSocket.CreateClientBuffer(16384,4096));
        }
        async Task<Json> Read()
        {
            using(var buffer=new MemoryStream())
            {
                WebSocketReceiveResult part;
                do
                {
                    part=await ws.ReceiveAsync(new ArraySegment<byte>(chunk),stop.Token).ConfigureAwait(false);
                    if(part.MessageType!=WebSocketMessageType.Text||buffer.Length+part.Count>1024*1024)throw new InvalidDataException();
                    buffer.Write(chunk,0,part.Count);
                }while(!part.EndOfMessage);
                string json=new UTF8Encoding(false,true).GetString(buffer.GetBuffer(),0,(int)buffer.Length);
                return (Json)new JavaScriptSerializer{RecursionLimit=32}.DeserializeObject(json);
            }
        }
        async Task Write(object envelope)
        {
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(envelope));
            await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,stop.Token).ConfigureAwait(false);
        }
        internal async Task Connect(int port,string password)
        {
            try
            {
                if(port<1||port>65535||String.IsNullOrEmpty(password)||ws!=null||Closed)throw new ArgumentException();
                using(var limit=new CancellationTokenSource(6000))
                using(limit.Token.Register(Dispose))
                {
                    ws=await Task.Run(()=>Upgrade(port)).ConfigureAwait(false);
                    if(Closed){ws.Dispose();throw new OperationCanceledException();}
                    var hello=await Read().ConfigureAwait(false);
                    var d=Map(hello,"d");
                    if((int)hello["op"]!=0||(int)d["rpcVersion"]<1)throw new InvalidDataException();
                    var proof=Proof(password,Map(d,"authentication"));
                    password=null;
                    await Write(new{op=1,d=new{rpcVersion=1,eventSubscriptions=4,authentication=proof}}).ConfigureAwait(false);
                    var identified=await Read().ConfigureAwait(false);
                    if((int)identified["op"]!=2||(int)Map(identified,"d")["negotiatedRpcVersion"]!=1)throw new InvalidDataException();
                }
                stop.Token.ThrowIfCancellationRequested();
                _=Receive();
            }
            catch{Dispose();throw;}
            finally{password=null;}
        }
        async Task Receive()
        {
            try
            {
                while(!Closed)
                {
                    var envelope=await Read().ConfigureAwait(false);
                    var data=Map(envelope,"d");
                    int op=(int)envelope["op"];
                    if(op==5&&Str(data,"eventType")=="CurrentProgramSceneChanged")
                    {
                        Latest=ReadScene(Map(data,"eventData"));
                        Interlocked.Increment(ref revision);
                        Changed?.Invoke(Latest);
                    }
                    else if(op==7)
                    {
                        lock(sync)
                            if(pending!=null&&!pending.Task.IsCompleted&&Str(data,"requestId")==expectedId&&Str(data,"requestType")==expectedType)
                            {
                                // Keep snapshots and events in wire order, even while the WPF dispatcher is busy.
                                if(expectedType=="GetCurrentProgramScene"&&(bool)Map(data,"requestStatus")["result"])
                                    Latest=ReadScene(Map(data,"responseData"));
                                pending.TrySetResult(data);
                            }
                    }
                }
            }
            catch{if(!Closed){Dispose();Lost?.Invoke();}}
        }
        async Task<Json> Request(string type,object payload)
        {
            await sending.WaitAsync(stop.Token).ConfigureAwait(false);
            try
            {
                var response=new TaskCompletionSource<Json>(TaskCreationOptions.RunContinuationsAsynchronously);
                string id=Guid.NewGuid().ToString("N");
                lock(sync){pending=response;expectedId=id;expectedType=type;}
                using(var limit=new CancellationTokenSource(5000))
                using(limit.Token.Register(Dispose))
                {
                    stop.Token.ThrowIfCancellationRequested();
                    await Write(new{op=6,d=new{requestType=type,requestId=id,requestData=payload}}).ConfigureAwait(false);
                    var data=await response.Task.ConfigureAwait(false);
                    if(!(bool)Map(data,"requestStatus")["result"])throw new InvalidOperationException();
                    return data.ContainsKey("responseData")?Map(data,"responseData"):new Json();
                }
            }
            catch(InvalidOperationException){throw;}
            catch{Dispose();throw;}
            finally{lock(sync){pending=null;}sending.Release();}
        }
        internal async Task<ObsScene> Program()
        {
            await Request("GetCurrentProgramScene",new{}).ConfigureAwait(false);
            return Latest??throw new InvalidDataException();
        }
        static ObsScene ReadScene(Json d)
        {
            string name=Str(d,"sceneName",true),uuid=Str(d,"sceneUuid",true);
            return new ObsScene(name==""?Str(d,"currentProgramSceneName"):name,uuid==""?Str(d,"currentProgramSceneUuid",true):uuid);
        }
        internal async Task<List<ObsItem>> Items(ObsScene scene)
        {
            var d=await Request("GetSceneItemList",new{sceneName=scene.Name}).ConfigureAwait(false);
            return ((object[])d["sceneItems"]).Cast<Json>().Select(x=>new ObsItem{Scene=scene,Name=Str(x,"sourceName"),
                Uuid=Str(x,"sourceUuid",true),Id=(int)x["sceneItemId"],Visible=(bool)x["sceneItemEnabled"]}).ToList();
        }
        internal async Task<bool> Toggle(ObsItem item)
        {
            int before=Volatile.Read(ref revision);
            var scene=await Program().ConfigureAwait(false);
            if(scene.Key!=item.Scene.Key||scene.Name!=item.Scene.Name)throw new InvalidOperationException();
            var current=(await Items(scene).ConfigureAwait(false)).SingleOrDefault(x=>x.Id==item.Id&&x.Name==item.Name&&x.Uuid==item.Uuid);
            if(current==null||current.Visible!=item.Visible||before!=Volatile.Read(ref revision))throw new InvalidOperationException();
            bool visible=!current.Visible;
            await Request("SetSceneItemEnabled",new{sceneName=scene.Name,sceneItemId=item.Id,sceneItemEnabled=visible}).ConfigureAwait(false);
            var check=await Request("GetSceneItemEnabled",new{sceneName=scene.Name,sceneItemId=item.Id}).ConfigureAwait(false);
            if((bool)check["sceneItemEnabled"]!=visible)throw new InvalidOperationException();
            return visible;
        }
        public void Dispose()
        {
            if(Interlocked.Exchange(ref closed,1)!=0)return;
            lock(sync){pending?.TrySetCanceled();}
            try{tcp.Close();}catch{}
            try{stop.Cancel();}catch{}
            try{ws?.Dispose();}catch{}
        }
    }
}
