using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Globalization;
using System.Diagnostics;

namespace Relay
{
    // One writer per connection. Files load independently of the control and mute path.
    internal sealed class Link : IDisposable
    {
        sealed class Item
        {
            public string Command;
            public TaskCompletionSource<string[]> Result=new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        readonly BlockingCollection<Item> pending=new BlockingCollection<Item>(512);
        readonly Thread worker;
        volatile bool closed;
        readonly string suffix;
        public Link(string suffix=""){
            this.suffix=suffix;
            worker=new Thread(Run){IsBackground=true,Name="Relay IPC"};
            worker.Start();
        }
        public Task<string[]> Send(params object[] command){
            string[] parts=Array.ConvertAll(command,x=>Convert.ToString(x,CultureInfo.InvariantCulture));
            foreach(string k in parts)if(k==null||k.IndexOfAny(new[]{'\0','\t','\n','\r'})>=0)throw new InvalidDataException("Invalid control data");
            var item=new Item{Command=String.Join("\t",parts)};
            if(closed||!pending.TryAdd(item))throw new IOException("Audio controls are unavailable.");
            return item.Result.Task;
        }
        public void Dispose(){closed=true;pending.CompleteAdding();}
        void Run(){
            string name="RelayB1-"+WindowsIdentity.GetCurrent().User.Value+suffix;
            NamedPipeClientStream pipe=null;
            StreamReader reader=null;
            StreamWriter writer=null;
            try{
                foreach(var req in pending.GetConsumingEnumerable()){
                    try{
                        if(pipe==null){
                            pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification);
                            pipe.Connect(3200);
                            var utf=new UTF8Encoding(false);
                            reader=new StreamReader(pipe,utf,false,8192,true);
                            writer=new StreamWriter(pipe,utf,8192,true){NewLine="\n",AutoFlush=true};
                        }
                        writer.WriteLine(req.Command);
                        var line=reader.ReadLine();
                        if(line==null)throw new EndOfStreamException("The audio engine stopped.");
                        var result=line.Split('\t');
                        if(result[0]!="OK")req.Result.TrySetException(new InvalidOperationException(result.Length>1?result[1]:"The audio engine rejected the request."));
                        else req.Result.TrySetResult(result);
                    }catch(Exception e){
                        pipe?.Dispose();pipe=null;
                        req.Result.TrySetException(e);
                        Item next;
                        while(pending.TryTake(out next))next.Result.TrySetException(new IOException("Audio connection interrupted."));
                    }
                }
            }finally{pipe?.Dispose();}
        }
    }
}
