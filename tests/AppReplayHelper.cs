using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Test double for the process replay protocol. Never opens a device or file.
    // The target mode is a disposable process whose lifetime the test controls.
    internal static class AppReplayHelper
    {
        static readonly string mode=Environment.GetEnvironmentVariable("RELAY_APP_TEST_MODE");
        static readonly string gate=Environment.GetEnvironmentVariable("RELAY_APP_TEST_GATE");
        static void Signal(string suffix){
            if(String.IsNullOrEmpty(gate))return;
            using(var ready=EventWaitHandle.OpenExisting(gate+suffix))ready.Set();
        }
        static void Write(Stream output,string status){
            var bytes=Encoding.ASCII.GetBytes(status);
            output.Write(bytes,0,bytes.Length);output.Flush();
        }
        static int SendWave(Stream output,int seconds){
            if(mode=="silent")return 7;
            int rate=mode=="rate"?44100:48000;
            // Unsolicited output must fit even in an unread pipe. Its success
            // exit exercises the "no S, no draft" rule without a blocked writer.
            int frames=mode=="full"?seconds*48000:mode=="long"?seconds*48000+1:mode=="unsolicited"?256:48000;
            int bytes=frames*4;
            using(var writer=new BinaryWriter(output,Encoding.ASCII,true)){
                foreach(int value in new[]{0x46464952,36+bytes,0x45564157,0x20746d66,16,mode=="mono"?0x00010001:0x00020001,
                    rate,4*rate,0x00100004,0x61746164,bytes}){
                    writer.Write(value);
                    if(mode=="split"){writer.Flush();Thread.Sleep(2);}
                }
                if(mode=="cut")return 0;
                if(mode=="pause"){
                    writer.Write(0);writer.Flush();Signal("Started");
                    using(var resume=EventWaitHandle.OpenExisting(gate+"Resume"))
                        if(!resume.WaitOne(5000))return 8;
                }
                var block=new short[4096];
                byte[] raw=new byte[block.Length*2];
                for(int at=mode=="pause"?1:0;at<frames;){
                    int n=Math.Min(block.Length/2,frames-at);
                    for(int i=0;mode!="zero"&&i<n;i++){
                        if(mode=="dither"){block[2*i]=1;block[2*i+1]=-1;continue;}
                        block[2*i]=(short)((at+i)%48001-24000);
                        block[2*i+1]=(short)(16000-(at+i)%32000);
                    }
                    Buffer.BlockCopy(block,0,raw,0,n*4);writer.Write(raw,0,n*4);at+=n;
                    if(mode=="partial")return 0;
                }
                if(mode=="tail")writer.Write((byte)1);
            }
            return mode=="error"?5:0;
        }
        public static int Main(string[] args){
            try{
                if(args.Length==1&&args[0]=="--target"){Console.Read();return 0;}
                if(args.Length!=4||args[0]!="--replay"||!int.TryParse(args[1],out int pid)||pid<=0||
                   !long.TryParse(args[2],out long created)||!int.TryParse(args[3],out int seconds)||
                   (seconds!=5&&seconds!=15&&seconds!=30))return 9;
                using(var target=Process.GetProcessById(pid))
                using(var input=Console.OpenStandardInput())
                using(var output=Console.OpenStandardOutput()){
                    if(target.StartTime.ToUniversalTime().ToFileTimeUtc()!=created)return 6;
                    Signal("Opened");
                    if(mode=="bad-ready"){Write(output,"BAD\n");return 4;}
                    if(mode=="split"){Write(output,"REA");Thread.Sleep(15);Write(output,"DY\n");}
                    else if(mode!="pending")Write(output,"READY\n");
                    if(mode=="unsolicited")return SendWave(output,seconds);
                    var command=Task.Run(()=>input.ReadByte());
                    while(!command.Wait(20))if(target.HasExited)return 6;
                    if(command.Result=='C'){Signal("Cancelled");return 0;}
                    if(command.Result!='S'||mode=="pending"||target.HasExited)return 6;
                    Signal("Requested");
                    return SendWave(output,seconds);
                }
            }catch(IOException){return 5;}
            catch(ArgumentException){return 6;}
            catch(InvalidOperationException){return 6;}
            catch(WaitHandleCannotBeOpenedException){return 8;}
        }
    }
}
