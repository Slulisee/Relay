using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // One session belongs to exactly one chosen process lifetime. Its audio
    // never passes through mic history, the WAV importer or a temporary file.
    internal sealed class AppReplaySession
    {
        internal readonly int Pid,Seconds;
        internal readonly string Name;
        readonly string helper,board;
        readonly long creation;
        readonly TaskCompletionSource<bool> ready=Signal(),review=Signal(),stop=Signal();
        static TaskCompletionSource<bool> Signal()=>new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Task Ready=>ready.Task;
        internal bool Cancelled=>stop.Task.IsCompleted;
        internal bool Finishing=>review.Task.IsCompleted||Cancelled;
        internal void Forget()=>stop.TrySetResult(true);
        internal void Snapshot()=>review.TrySetResult(true);
        volatile bool sent;
        const string Incomplete="This app replay is empty or incomplete.";
        internal const string Gone="Select the app again. It closed or restarted.";
        internal const string Unavailable="App replay needs an accessible app on a supported Windows audio service.";
        internal const string Stopped="App replay stopped. Select a source to try again.";

        internal AppReplaySession(int pid,long created,int seconds,string exe,string destination,bool simulation){
            Pid=pid;creation=created;Seconds=seconds;helper=exe;board=destination;
            using(var target=Process.GetProcessById(pid))
            using(var me=Process.GetCurrentProcess()){
                if(target.HasExited||target.StartTime.ToUniversalTime().ToFileTimeUtc()!=created)
                    throw new InvalidOperationException(Gone);
                Name=target.ProcessName;
                if(target.SessionId!=me.SessionId||(!simulation&&pid==me.Id)||
                   Name.StartsWith("relay",StringComparison.OrdinalIgnoreCase)||
                   Name.StartsWith("voicemeeter",StringComparison.OrdinalIgnoreCase)||
                   Name.Equals("audiodg",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Choose a running app in this Windows session.");
            }
        }

        static void ReadExactly(Stream stream,byte[] buffer,int offset){
            while(offset<buffer.Length){
                int n=stream.Read(buffer,offset,buffer.Length-offset);
                if(n==0)throw new EndOfStreamException(Incomplete);
                offset+=n;
            }
        }
        // Keep one binary reader across the handshake. A StreamReader could
        // consume the first bytes of a WAV and wait forever for another line.
        CaptureTake ReadReply(Stream pipe){
            var hello=new byte[6];
            ReadExactly(pipe,hello,0);
            if(System.Text.Encoding.ASCII.GetString(hello)!="READY\n")throw new InvalidDataException(Unavailable);
            ready.TrySetResult(true);
            var head=new byte[44];
            int first=pipe.ReadByte();
            if(first<0||!sent)throw new InvalidDataException(Incomplete);
            head[0]=(byte)first;
            ReadExactly(pipe,head,1);
            int bytes=BitConverter.ToInt32(head,40);
            if(bytes<4||bytes>Seconds*192000||bytes%4!=0||BitConverter.ToInt32(head,24)!=48000)
                throw new InvalidDataException(Incomplete);
            var payload=new byte[44+bytes];
            try{
                Buffer.BlockCopy(head,0,payload,0,44);
                ReadExactly(pipe,payload,44);
                if(pipe.ReadByte()!=-1)throw new InvalidDataException(Incomplete);
                if(Cancelled)throw new OperationCanceledException();
                bool audible=false;
                for(int i=44;i<payload.Length;i+=2){
                    int sample=BitConverter.ToInt16(payload,i);
                    if(sample>1||sample< -1){audible=true;break;}
                }
                if(!audible)throw new InvalidDataException(Incomplete);
                return CaptureTake.Read(new MemoryStream(payload,false),
                    "App replay "+DateTime.Now.ToString("HH.mm.ss",CultureInfo.InvariantCulture),board);
            }finally{Array.Clear(payload,0,payload.Length);}
        }
        static void Send(Process process,byte command){
            var output=process.StandardInput.BaseStream;
            output.WriteByte(command);output.Flush();
        }
        static void CloseWorker(Process process){
            try{
                if(process.HasExited)return;
                try{Send(process,(byte)'C');}catch(IOException){}catch(InvalidOperationException){}
                if(!process.WaitForExit(350)){process.Kill();process.WaitForExit(1000);}
            }catch(InvalidOperationException){}catch(Win32Exception){}
        }
        static Exception Failure(int code){
            if(code==3)return new InvalidOperationException(Gone);
            if(code==4||code==5)return new InvalidOperationException(Unavailable);
            if(code==7)return new InvalidDataException(Incomplete);
            return new InvalidOperationException(Stopped);
        }
        // Runs off the dispatcher. Drain stdout before waiting for a worker
        // exit, even with a 30 second (5.76 MB) snapshot. The user can revoke
        // consent during startup, while waiting, or while receiving a reply.
        internal async Task<CaptureTake> Run(){
            using(var target=Process.GetProcessById(Pid)){
                if(Cancelled)throw new OperationCanceledException();
                if(target.HasExited||target.StartTime.ToUniversalTime().ToFileTimeUtc()!=creation)
                    throw new InvalidOperationException(Gone);
                string args=String.Format(CultureInfo.InvariantCulture,"--replay {0} {1} {2}",Pid,creation,Seconds);
                using(var p=Process.Start(new ProcessStartInfo(helper,args){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                })){
                    Task<CaptureTake> read=null;
                    CaptureTake take=null;
                    try{
                        var pipe=p.StandardOutput.BaseStream;
                        read=Task.Run(()=>ReadReply(pipe));
                        var elapsed=Stopwatch.StartNew();
                        while(!read.IsCompleted){
                            if(Cancelled)throw new OperationCanceledException();
                            if(target.HasExited)throw new InvalidOperationException(Gone);
                            if(!sent&&review.Task.IsCompleted){
                                sent=true;elapsed.Restart();Send(p,(byte)'S');
                            }
                            if((!Ready.IsCompleted||sent)&&elapsed.ElapsedMilliseconds>8000)
                                throw new TimeoutException("The app replay timed out. Its audio was discarded.");
                            Task delay=Task.Delay(200);
                            if(sent)await Task.WhenAny(read,stop.Task,delay).ConfigureAwait(false);
                            else await Task.WhenAny(read,review.Task,stop.Task,delay).ConfigureAwait(false);
                        }
                        if(!p.WaitForExit(700))throw new InvalidOperationException(Stopped);
                        if(p.ExitCode!=0)throw Failure(p.ExitCode);
                        take=await read.ConfigureAwait(false);
                        if(!sent||Cancelled||target.HasExited)throw new InvalidOperationException(Stopped);
                        var result=take;take=null;read=null;
                        return result;
                    }finally{
                        CloseWorker(p);
                        if(take!=null)take.Clear();
                        else if(read!=null){
                            // Always observe a pending read. If a late reply won
                            // the race with cancellation, erase its sample array.
                            try{(await read.ConfigureAwait(false))?.Clear();}catch(Exception){}
                        }
                    }
                }
            }
        }
    }
}
