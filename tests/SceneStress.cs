using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // Test assembly only. All starts and releases go through ControlInputs.
    public partial class Controller
    {
        internal async Task<Pad> StressPad(string name,float marker)
        {
            var pad=media.Store(Enumerable.Repeat(marker,96000).ToArray(),name,Boards[0],"");
            pad.Mode="Hold loop";pad.FadeInMs=pad.FadeOutMs=pad.GainDb=0;
            pad.Normalize=pad.DuckUnderSpeech=false;pad.LiveSend=1;pad.MonitorSend=0;
            Append(new List<Pad>{pad},Boards[0]);
            await Load(pad,pad.Id);
            return pad;
        }
        internal Task<string[]> StressStatus(){
            if(!Fake||!State.Simulated)throw new InvalidOperationException("Expected private simulated host");
            Poll();
            return engine.Send("STATUS");
        }
        internal Task<string[]> StressPeaks()=>engine.Send("HEALTH","SIGNAL");
        internal int StressToken(Pad p)=>heldPads.TryGetValue(p.Id,out var id)?id:0;
        internal string StressOwners(int mask,int voice,Scene[] plans,Pad[] pads,int[] tokens)
        {
            int n=(mask&1)+(mask>>1);
            if(activeScenes.Count!=n||heldPads.Count!=n||entries.Count!=n||voiceHolds.Count!=(voice==0?0:n))
                return $"owners scenes={activeScenes.Count} holds={heldPads.Count} entries={entries.Count} voices={voiceHolds.Count}";
            if(CurrentVoice()!=voice||Settings.Voice!=(voice==0?0:1))return "wrong selected or held voice";
            if(launching.Count+admissions.Count+pendingEndings.Count+talkWaits.Count+previewToken!=0)
                return "outstanding launch, admission, ending, talk delay or preview";
            for(int i=0;i<2;++i){
                if((mask&(1<<i))==0)continue;
                var run=activeScenes.SingleOrDefault(r=>r.Plan.Id==plans[i].Id);
                var pad=pads[i];int token=tokens[i];
                if(run==null||run.Private||run.Tokens.Count!=1||!run.Tokens.TryGetValue(token,out var p)||p!=pad||
                    StressToken(pad)!=token||!entries.TryGetValue(token,out var entry)||!entry.Started||
                    entry.Preview||!entry.Loop||entry.Pad!=pad)return "wrong scene or playback owner for "+pad.Name;
                if(voice!=0&&!voiceHolds.Any(v=>v.Key==run.Source&&v.Value==(i==0?3:7)))
                    return "wrong voice owner for "+pad.Name;
            }
            return null;
        }
    }

    internal static class SceneStress
    {
        static Controller app;
        static ControlInputs inputs;
        static readonly string[] keys={"MIDI 1 note 43","Gamepad A"};
        static readonly Scene[] plans=new Scene[2];
        static readonly Pad[] pads=new Pad[2];
        static readonly int[] tokens=new int[2];
        static readonly HashSet<int> seen=new HashSet<int>();
        static Dictionary<string,Action<bool>> releases;
        static HashSet<string> down;
        static Action<bool>[] stale=new Action<bool>[0];
        static int cycle,observations;
        static string phase="startup";
        static long callback;

        [STAThread] static int Main(string[] args)
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args.Contains("--smoke")?4:1000);result=0;}
                catch(Exception e){Console.Error.WriteLine($"FAIL cycle={cycle} {phase} {e}");}
                finally{inputs?.Dispose();app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Check(bool ok,string message){
            if(!ok)throw new InvalidOperationException(message);
        }
        static async Task Wait(Func<bool> ready){
            var clock=Stopwatch.StartNew();
            while(!ready()&&clock.ElapsedMilliseconds<6000)await Task.Delay(15);
            Check(ready(),"Timed out "+app.State.Phase+" "+app.State.Note);
        }
        static void CheckInputs(int mask){
            var wanted=keys.Where((k,i)=>(mask&(1<<i))!=0).ToArray();
            Check(down.SetEquals(wanted)&&down.SetEquals(releases.Keys),"wrong input owners");
        }
        static string[] Items(string field)=>field.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
        static async Task Expect(string step,int mask,int voice,bool armed=true,bool muted=false)
        {
            phase=step;
            var wanted=tokens.Where((t,i)=>(mask&(1<<i))!=0).OrderBy(t=>t).ToArray();
            var clock=Stopwatch.StartNew();
            string why;
            do{
                var s=await app.StressStatus();
                Check(s.Length>=29&&s[0]=="OK"&&s[1]=="attached","bad STATUS "+string.Join("|",s));
                Check(s[19]=="0"&&s[20]=="0"&&s[28]=="0","native drop, overflow or rejection");
                var transport=Items(s[27]).Select(v=>v.Split(':')).ToArray();
                var state=app.State;
                why=app.StressOwners(mask,voice,plans,pads,tokens);
                if(why==null&&(state.Armed!=armed||state.Muted!=muted||state.Playing!=wanted.Length||
                    state.Voice!=voice||state.Preview||!state.Attached))why="desktop poll";
                if(why==null&&(s[5]!=(armed?"1":"0")||s[6]!=(muted?"1":"0")||s[11]!=wanted.Length.ToString()||
                    s[12]!=voice.ToString()||s[13]!="0"||muted&&s[9]!="0"||
                    !Items(s[16]).Select(int.Parse).OrderBy(x=>x).SequenceEqual(wanted)||
                    !transport.Select(r=>int.Parse(r[0])).OrderBy(x=>x).SequenceEqual(wanted)||
                    transport.Any(r=>r[3]!="2")||long.Parse(s[21])<=callback))why="native snapshot";
                if(why==null){
                    // Loop A carries .125 and loop B carries .25, so the four sums
                    // identify the exact mix independently of the ownership tables.
                    var h=await app.StressPeaks();
                    if(h[22]=="1"&&Math.Abs(double.Parse(h[19],CultureInfo.InvariantCulture)-mask*.125)<.0002){
                        callback=long.Parse(s[21]);++observations;return;
                    }
                    why="pad peak "+h[19]+" valid "+h[22];
                }
                if(clock.ElapsedMilliseconds>3000)throw new InvalidOperationException(
                    $"{why}, expected mask={mask} voice={voice} tokens={string.Join(",",wanted)} STATUS {string.Join("|",s)}");
                await Task.Delay(3);
            }while(true);
        }
        static void Key(int i,bool press){
            if(i==0)inputs.Midi(press?0x7f2b90u:(cycle&2)==0?0x2b80u:0x2b90u);
            else inputs.GameBits(press?1<<12:0);
        }
        static void Unplug(int i){
            inputs.Release(i==0?"MIDI ":"Gamepad ");
            Check(!down.Contains(keys[i])&&!releases.ContainsKey(keys[i]),"unplug did not release input");
            Key(i,false); // late key-up, also reset the simulated button mask
        }
        static void Command(int note){
            inputs.Midi((uint)(0x7f0090|(note<<8)));inputs.Midi((uint)(0x80|(note<<8)));
        }
        static async Task Pair(int older){
            phase="overlap";
            Key(older,true);Key(1-older,true);
            CheckInputs(3);
            for(int i=0;i<2;i++){
                tokens[i]=app.StressToken(pads[i]);
                Check(tokens[i]>0&&seen.Add(tokens[i]),"missing or reused hold token");
                Key(i,true); // duplicate input cannot claim another token
            }
            foreach(var old in stale)old(true);
            stale=releases.Values.ToArray();
            await Expect("two live layers",3,older==0?7:3);
        }
        static async Task Interruptions(int older){
            int newer=1-older;
            await Pair(older);
            Unplug(newer);CheckInputs(1<<older);
            await Expect("top unplug restores older voice",1<<older,older==0?3:7);
            Key(older,false);CheckInputs(0);await Expect("older release",0,1);
            await Pair(older);
            Command(44);CheckInputs(3);await Expect("Clean preserves both pads",3,0);
            Key(older,false);await Expect("Clean survives older release",1<<newer,0);
            Unplug(newer);CheckInputs(0);await Expect("Clean survives unplug",0,0);
            app.Voice(1);await Expect("restore baseline",0,1);
            await Pair(older);
            Command(45);await Expect("Stop while held",0,1);
            Key(older,false);Unplug(newer);CheckInputs(0);await Expect("Stop survives release",0,1);
            await Pair(older);
            Command(46);await Expect("mute while held",0,0,false,true);
            Key(older,false);Unplug(newer);CheckInputs(0);await Expect("mute survives release",0,0,false,true);
            app.Mute(false);await Expect("unmute stays disarmed",0,0,false);
            await Arm();
        }
        static async Task Arm(){
            Check(await app.ArmAsync(true),"arm simulator");
            await Wait(()=>app.State.Armed);
            app.Voice(1);await Expect("baseline",0,1);
        }
        static async Task Run(int count)
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            app.Settings.Standalone=app.Settings.Monitor=app.Settings.GlobalKeys=false;
            app.Settings.LiveDb=0;
            app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated);
            Check(await app.ConnectAsync(),"connect simulator");
            app.ConfirmInputChannel(1,false,true);
            for(int i=0;i<2;i++){
                pads[i]=await app.StressPad("Marker "+i,.125f*(i+1));
                var s=plans[i]=new Scene{Name="Layer "+i,Hold=true,Duration=120000};
                s.Cues.Add(new SceneCue{Kind="Play",Id=pads[i].Id});
                s.Cues.Add(new SceneCue{Kind="Voice",Id=i==0?3:7});
                Check(app.SaveScene(s),"save scene");
                app.Settings.ControlMap[keys[i]]="scene/"+s.Id;
            }
            app.Settings.ControlMap["MIDI 1 note 44"]="clean";
            app.Settings.ControlMap["MIDI 1 note 45"]="stop";
            app.Settings.ControlMap["MIDI 1 note 46"]="mute";
            app.ApplySettings();
            // Never call Open or Configure. Both input streams are generated here.
            inputs=new ControlInputs(app);inputs.GameBits(0);
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            releases=(Dictionary<string,Action<bool>>)typeof(ControlInputs).GetField("releases",flags).GetValue(inputs);
            down=(HashSet<string>)typeof(ControlInputs).GetField("down",flags).GetValue(inputs);
            await Arm();
            var watch=Stopwatch.StartNew();
            int extra=0;
            for(cycle=1;cycle<=count;cycle++){
                int older=cycle&1,newer=1-older;
                await Pair(older);
                Key(older,false);CheckInputs(1<<newer);
                await Expect("out-of-order release",1<<newer,newer==0?3:7);
                Unplug(newer);CheckInputs(0);await Expect("unplug survivor",0,1);
                if(cycle%100==0||cycle==count){
                    await Interruptions(extra++&1);
                    Console.WriteLine($"PASS cycles={cycle} extra_interrupt_sets={extra} unique_tokens={seen.Count} verified_mixes={observations} callback={callback} elapsed_ms={watch.ElapsedMilliseconds}");
                }
            }
            Check(seen.Count==2*count+8*extra,"hold count");
            Console.WriteLine("PASS out-of-order release, disconnect, stale up, Clean, Stop, mute and explicit rearm");
        }
    }
}
