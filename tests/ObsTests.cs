using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Json=System.Collections.Generic.Dictionary<string,object>;

namespace Relay
{
    // Private loopback test peer, listening on an OS-assigned ephemeral port.
    internal sealed class ObsPeer:IDisposable
    {
        readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
        internal readonly string Secret="fixture-"+Guid.NewGuid().ToString("N");
        internal readonly int Port;
        readonly string mode;
        internal volatile string Source="Caméra ☀",Scene="Desk",SceneUuid="desk-1";
        internal volatile bool Visible=true,Proof,Identified;
        internal int Mutations,Requests;
        internal Exception Failure;
        volatile bool stopping;
        TcpClient peer;
        NetworkStream stream;
        readonly Task server;
        internal ObsPeer(string scenario="")
        {
            mode=scenario;listener.Start();
            Port=((IPEndPoint)listener.LocalEndpoint).Port;
            server=Task.Run((Action)Serve);
        }
        byte One(){int n=stream.ReadByte();if(n<0)throw new EndOfStreamException();return (byte)n;}
        Json Read()
        {
            int op=One(),len=One();
            if(op!=129||len<128)throw new InvalidDataException("Expected masked text.");
            len&=127;
            if(len==126)len=One()*256+One();
            var mask=new byte[]{One(),One(),One(),One()};
            var data=new byte[len];
            for(int i=0;i<len;i++)data[i]=(byte)(One()^mask[i%4]);
            var value=Encoding.UTF8.GetString(data);
            if(value.Contains(Secret))throw new InvalidDataException("Credential in frame.");
            return (Json)new JavaScriptSerializer().DeserializeObject(value);
        }
        void Send(object message,int op=129)
        {
            byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(message));
            using(var buf=new MemoryStream())
            {
                buf.WriteByte((byte)op);
                if(data.Length<126)buf.WriteByte((byte)data.Length);
                else{buf.WriteByte(126);buf.WriteByte((byte)(data.Length>>8));buf.WriteByte((byte)data.Length);}
                buf.Write(data,0,data.Length);
                lock(this)stream.Write(buf.GetBuffer(),0,(int)buf.Length);
            }
        }
        internal void Event(string scene,string uuid,bool preview=false)
        {
            if(!preview){Scene=scene;SceneUuid=uuid;}
            string type=preview?"CurrentPreviewSceneChanged":"CurrentProgramSceneChanged";
            Send(new{op=5,d=new{eventType=type,eventIntent=4,eventData=new{sceneName=scene,sceneUuid=uuid}}});
        }
        void Serve()
        {
            try
            {
                peer=listener.AcceptTcpClient();peer.NoDelay=true;
                stream=peer.GetStream();
                string header="";
                while(!header.EndsWith("\r\n\r\n"))header+=(char)One();
                string key=header.Split('\n').First(x=>x.StartsWith("Sec-WebSocket-Key:")).Split(':')[1].Trim();
                string value;
                using(var sha=SHA1.Create())value=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                if(mode=="bad-upgrade")value="bad";
                var upgrade=Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Accept: "+value+"\r\n\r\n");
                stream.Write(upgrade,0,upgrade.Length);
                if(mode=="bad-upgrade")return;
                if(mode=="silent"){while(!stopping)Thread.Sleep(10);return;}
                if(mode=="no-auth")Send(new{op=0,d=new{rpcVersion=1}});
                else if(mode=="rpc-zero")Send(new{op=0,d=new{rpcVersion=0,authentication=new{salt="salt",challenge="challenge"}}});
                else Send(new{op=0,d=new{rpcVersion=1,authentication=new{salt="salt",challenge="challenge"}}},mode=="binary"?130:129);
                var identify=Read();Identified=true;
                var d=(Json)identify["d"];
                if((int)identify["op"]!=1||(int)d["rpcVersion"]!=1||(int)d["eventSubscriptions"]!=4)
                    throw new InvalidOperationException("Bad Identify or event intent.");
                using(var sha=SHA256.Create())
                {
                    string first=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Secret+"salt")));
                    string second=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(first+"challenge")));
                    Proof=(string)d["authentication"]==second;
                }
                if(!Proof)return;
                if(mode=="fragment")
                {
                    byte[] a=Encoding.UTF8.GetBytes("{\"op\":2,\"d\":");
                    byte[] b=Encoding.UTF8.GetBytes("{\"negotiatedRpcVersion\":1}}");
                    stream.WriteByte(1);stream.WriteByte((byte)a.Length);stream.Write(a,0,a.Length);
                    stream.WriteByte(128);stream.WriteByte((byte)b.Length);stream.Write(b,0,b.Length);
                }
                else Send(new{op=2,d=new{negotiatedRpcVersion=1}});
                while(true)
                {
                    var envelope=Read();
                    if((int)envelope["op"]!=6)throw new InvalidOperationException("Unexpected operation.");
                    Interlocked.Increment(ref Requests);
                    var req=(Json)envelope["d"];
                    string kind=(string)req["requestType"];
                    var args=(Json)req["requestData"];
                    object response;
                    if(kind=="GetCurrentProgramScene")
                    {
                        if(mode=="legacy")response=new{currentProgramSceneName=Scene};
                        else response=new{sceneName=Scene,sceneUuid=SceneUuid};
                    }
                    else
                    {
                        if((string)args["sceneName"]!=Scene)throw new InvalidOperationException("Wrong scene.");
                        if(kind=="GetSceneItemList")response=new{sceneItems=new[]{new{sceneItemId=7,sourceName=Source,sourceUuid="id-7",sceneItemEnabled=Visible}}};
                        else
                        {
                            if((int)args["sceneItemId"]!=7)throw new InvalidOperationException("Wrong item.");
                            if(kind=="SetSceneItemEnabled")
                            {
                                Interlocked.Increment(ref Mutations);
                                Visible=(bool)args["sceneItemEnabled"];response=new{};
                            }
                            else if(kind=="GetSceneItemEnabled")response=new{sceneItemEnabled=mode=="bad-confirmation"?!Visible:Visible};
                            else throw new InvalidOperationException("Unexpected OBS command "+kind);
                        }
                    }
                    if(mode=="silent-request"){while(!stopping)Thread.Sleep(10);return;}
                    if(mode=="stale-during-read"&&kind=="GetSceneItemList"&&Requests==4)Event("Stage","stage-2");
                    Send(new{op=7,d=new{requestType=kind,requestId="wrong-id",requestStatus=new{result=false,code=600}}});
                    Send(new{op=7,d=new{requestType=kind,requestId=req["requestId"],requestStatus=new{result=true,code=100},responseData=response}});
                    if(mode=="start-event"&&Requests==1)Event("Final","final-3");
                }
            }
            catch(IOException){}
            catch(ObjectDisposedException){}
            catch(Exception e){if(!stopping)Failure=e;}
            finally{peer?.Close();}
        }
        internal void Drop(){peer.Close();}
        public void Dispose()
        {
            stopping=true;
            listener.Stop();peer?.Close();
            if(!server.Wait(1500))throw new TimeoutException("Simulator did not stop.");
            if(Failure!=null)throw Failure;
        }
    }

    internal static class ObsTests
    {
        static int checks;
        internal static void Check(bool success,string context)
        {
            if(!success)throw new InvalidOperationException(context);
            checks++;
        }
        static async Task Rejection(string mode,bool identify=false)
        {
            using(var server=new ObsPeer(mode))
            using(var client=new ObsClient())
            {
                bool rejected=false;
                try{await client.Connect(server.Port,identify?"incorrect":server.Secret);}
                catch{rejected=true;}
                Check(rejected&&client.Closed,"Reject "+mode);
                Check(server.Identified==identify&&!server.Proof&&server.Requests==0,"No unauthorized requests "+mode);
            }
        }
        static async Task Run()
        {
            await Rejection("no-auth");
            await Rejection("rpc-zero");
            await Rejection("bad-upgrade");
            await Rejection("binary");
            await Rejection("bad-password",true);
            using(var server=new ObsPeer("fragment"))
            using(var client=new ObsClient())
            {
                await client.Connect(server.Port,server.Secret);
                Check(server.Proof,"Challenge and subscription");
                var scene=await client.Program();
                Check(scene.Name==server.Scene&&scene.Uuid==server.SceneUuid,"Current scene");
                var items=await client.Items(scene);
                Check(items.Count==1&&items[0].Name==server.Source&&items[0].Visible,"UTF-8 item read");
                var item=items[0];
                server.SceneUuid="changed";
                try{await client.Toggle(item);throw new IOException("Stale scene accepted.");}catch(InvalidOperationException){}
                server.SceneUuid=scene.Uuid;server.Source="Replaced";
                try{await client.Toggle(item);throw new IOException("Stale source accepted.");}catch(InvalidOperationException){}
                server.Source=item.Name;server.Visible=false;
                try{await client.Toggle(item);throw new IOException("Stale state accepted.");}catch(InvalidOperationException){}
                Check(server.Mutations==0,"Stale scene, source and visibility refused");
                server.Visible=true;
                Check(!await client.Toggle(item)&&!server.Visible&&server.Mutations==1,"Explicit hide verified");
                var lost=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                client.Lost=()=>lost.TrySetResult(true);
                server.Drop();
                Check(await Task.WhenAny(lost.Task,Task.Delay(2000))==lost.Task&&client.Closed,"Unexpected close");
            }
            using(var server=new ObsPeer("legacy"))
            using(var client=new ObsClient())
            {
                await client.Connect(server.Port,server.Secret);
                var scene=await client.Program();
                Check(scene.Name==server.Scene&&scene.Key=="name/"+server.Scene,"Older OBS 5 scene fields");
            }
            foreach(string mode in new[]{"stale-during-read","bad-confirmation"})
            using(var server=new ObsPeer(mode))
            using(var client=new ObsClient())
            {
                await client.Connect(server.Port,server.Secret);
                var item=(await client.Items(await client.Program())).Single();
                bool rejected=false;
                try{await client.Toggle(item);}catch(InvalidOperationException){rejected=true;}
                Check(rejected&&server.Mutations==(mode=="bad-confirmation"?1:0),"No retry on "+mode);
            }
            using(var server=new ObsPeer("silent"))
            using(var client=new ObsClient())
            {
                var job=client.Connect(server.Port,server.Secret);
                await Task.Delay(60);
                client.Dispose();
                Check(await Task.WhenAny(job,Task.Delay(1500))==job&&!server.Identified,"Cancel in-flight handshake");
                try{await job;}catch{}
            }
            string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            var app=new Controller();
            app.Initialize(folder,true);
            app.Settings.Language="en";
            try{await new MainWindow(app).ObsFixture();}
            finally{app.Shutdown();}
            Check(!new JavaScriptSerializer().Serialize(app.Settings).Contains("fixture-"),"Password absent in settings");
            using(var server=new ObsPeer("silent-request"))
            using(var client=new ObsClient())
            {
                await client.Connect(server.Port,server.Secret);
                bool timedOut=false;
                try{await client.Program();}catch{timedOut=true;}
                Check(timedOut&&client.Closed,"Request deadline closes session");
            }
        }
        [STAThread] static int Main()
        {
            var runtime=new Application();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var job=Run();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            var until=DateTime.UtcNow.AddSeconds(24);
            timer.Tick+=(s,e)=>{if(job.IsCompleted||DateTime.UtcNow>until)frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
            try
            {
                if(!job.IsCompleted)throw new TimeoutException("OBS test limit.");
                job.GetAwaiter().GetResult();
                Console.WriteLine("OBS checks passed: "+checks+" (isolated localhost simulator, no OBS or audio devices)");
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> ObsControls<T>(DependencyObject root) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            {
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var c in ObsControls<T>(child))yield return c;
            }
        }
        void ObsFrame(string name)
        {
            int width=1130,height=800;
            Width=width;Height=height;
            for(int i=0;i<3;i++){chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();Layout();}
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))encoder.Save(file);
        }
        void ObsClick(string name)
        {
            var button=ObsControls<Button>(openPanel).First(b=>AutomationProperties.GetName(b)==name);
            ObsTests.Check(button.IsEnabled,name+" is enabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static async Task Until(Func<bool> condition,string name)
        {
            for(int i=0;i<120&&!condition();i++)await Task.Delay(15);
            ObsTests.Check(condition(),name);
        }
        internal async Task ObsFixture()
        {
            using(var server=new ObsPeer())
            {
                Layout();RefreshBoard(true);OpenSettings();ObsFrame("obs-preferences");ObsClick("OBS Studio");
                ObsFrame("obs-offline");
                ObsTests.Check(obs==null&&!server.Identified,"No automatic connection");
                ObsControls<TextBox>(openPanel).Single().Text=server.Port.ToString();
                var pw=ObsControls<PasswordBox>(openPanel).Single();
                pw.Password=server.Secret;
                ObsClick("Connect");
                ObsTests.Check(pw.Password=="","Password field cleared");
                await Until(()=>obsProgram!=null,"Connected panel");
                var session=obs;
                ObsFrame("obs-online");ObsClick("Link board");
                string board=app.Board;
                ObsTests.Check(session.Links.Count==1,"Linked board");
                SelectBoard("All sounds");
                ClosePanel();
                server.Event("Desk","desk-1",true);
                server.Event("Stage","stage-2");
                await Until(()=>obsProgram.Name=="Stage","Program event while panel closed");
                ObsTests.Check(app.Board=="All sounds","Preview scene ignored");
                server.Event("Desk","desk-1");
                await Until(()=>app.Board==board&&obsProgram.Name=="Desk","Follow board");
                ObsTests.Check(server.Mutations==0,"No writes on scene change");
                OpenObs();ObsFrame("obs-linked");ObsClick("Refresh sources");
                await Until(()=>!obsBusy&&obsSources!=null,"Refresh scene items");
                obsSelected=obsSources.Single();OpenObs();
                ObsFrame("obs-selection");
                await Dispatcher.Yield(DispatcherPriority.Background);
                ObsFrame("obs-source");
                ObsTests.Check(panelScroll.ScrollableHeight<=panelScroll.VerticalOffset+1,"Selected source in view");
                ObsClick("Hide source");
                await Until(()=>!obsBusy&&server.Mutations==1&&!server.Visible,"Hide verified in panel");
                ObsFrame("obs-hidden");ObsClick("Show source");
                await Until(()=>!obsBusy&&server.Mutations==2&&server.Visible,"Show verified in panel");
                server.Event("Stage","stage-2");
                await Until(()=>obsSelected==null&&obsSources==null,"Source selection cleared after scene change");
                ObsFrame("obs-switch");
                foreach(var language in new[]{"de","es","fr","en"})
                {
                    Loc.Select(this,language);
                    OpenObs();ObsFrame("obs-"+language);
                    ObsTests.Check(ObsControls<Button>(openPanel).Any(x=>AutomationProperties.GetName(x)==Loc.Text("Refresh sources")),"Translated source refresh "+language);
                }
                ObsClick("Disconnect");
                ObsTests.Check(obs==null&&session.Closed&&session.Links.Count==0&&obsProgram==null,"No session state kept");
                ClosePanel();
            }
            using(var server=new ObsPeer())
            {
                obsPort=server.Port;OpenObs();
                await BeginObs(server.Secret);
                var session=obs;
                session.Links["uuid/desk-1"]="Favorites";
                server.Drop();
                await Until(()=>obs==null,"Disconnect on peer drop");
                ObsTests.Check(session.Links.Count==0&&obsProgram==null&&obsSources==null,"Unexpected close clears links");
                ClosePanel();
            }
            using(var server=new ObsPeer("start-event"))
            {
                obsPort=server.Port;OpenObs();
                await BeginObs(server.Secret);
                await Until(()=>obsProgram!=null&&obsProgram.Name=="Final","Event racing the first scene snapshot");
                EndObs();ClosePanel();
            }
        }
    }
}
