using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Relay
{
    // Capture only the rack selected for timbre voices. A stored rack used
    // exclusively by Rack only must never affect Clean or a lab comparison.
    internal sealed class LabRack
    {
        readonly bool enabled;
        readonly string data;
        internal readonly string Patch;
        internal bool Invalid=>enabled&&Patch=="-";
        internal const string Error="The active rack is invalid. Repair it or turn it off in Voice rack.";
        internal LabRack(Settings settings){
            enabled=settings.RackEnabled;
            data=settings.RackData;
            Patch=RackPatch.ForVoice(settings,21); // Same routing for IDs 21–24.
        }
        internal bool Matches(Settings settings){
            return enabled==settings.RackEnabled&&(!enabled||data==settings.RackData);
        }
    }

    internal sealed class LabControls
    {
        public int Id=21;
        public bool Studio=true,Lock=true;
        public double Amount=1,Pitch,Tone=.5,Room=.5,Formant;
        public LabControls Clone(){return (LabControls)MemberwiseClone();}
        internal static LabControls Current(Settings s){
            return new LabControls{Id=s.Voice>=21&&s.Voice<=24?s.Voice:21,Lock=s.VoiceLock,Studio=s.VoiceStudio,
                Amount=s.Amount,Pitch=s.Pitch,Tone=s.Tone,Room=s.Room,Formant=s.VoiceFormant};
        }
        internal Settings Options(){
            if(!Valid())throw new InvalidDataException("Check the voice controls.");
            return new Settings{Voice=Id,Amount=Amount,Pitch=Pitch,Tone=Tone,Room=Room,
                VoiceLock=Lock,VoiceStudio=Studio,VoiceFormant=Formant};
        }
        internal bool Valid(){
            return Id>=21&&Id<=24&&Amount>=0&&Amount<=1&&Math.Abs(Pitch)<=12&&Tone>=0&&Tone<=1&&
                Room>=0&&Room<=1&&Math.Abs(Formant)<=6;
        }
        internal string PackageParameters(){
            if(!Valid())throw new InvalidDataException("Check the voice controls.");
            return (Studio?"1 ":"0 ")+String.Join(" ",new[]{Amount,Pitch,Tone,Room,Formant}.Select(Wire.F));
        }
    }

    // Only the worker opens .relayvoice files. The desktop receives generated
    // canonical data over stdout after structural checks and a test inference.
    internal sealed class VoicePackage
    {
        public string digest{get;set;}
        public string profileSha{get;set;}
        public string origin{get;set;}
        public string usage{get;set;}
        public string family{get;set;}
        public int version{get;set;}
        public double p99Ns{get;set;}
        public bool studio{get;set;}
        public double amount{get;set;}
        public double pitch{get;set;}
        public double formant{get;set;}
        public double tone{get;set;}
        public double room{get;set;}
        public LabControls Controls(){
            var options=new LabControls{Id=24,Amount=amount,Pitch=pitch,Formant=formant,Studio=studio,Tone=tone,Room=room,Lock=true};
            if(!ValidDigest(digest)||!ValidDigest(profileSha)||!options.Valid()||family!="relay-color"||version!=1||
                usage!="personal"||(origin!="own recordings"&&origin!="licensed reference"))
                throw new InvalidDataException("Unsupported voice package.");
            return options;
        }
        internal static bool ValidDigest(string hash){
            return hash!=null&&hash.Length==64&&hash.All(c=>c>='0'&&c<='9'||c>='a'&&c<='f');
        }
    }

    internal sealed class LabTiming
    {
        public string device{get;set;}
        public double warmMs{get;set;}
        public double p50Us{get;set;}
        public double p99Us{get;set;}
        public double maxErrorDb{get;set;}
    }

    internal static class VoiceCompare
    {
        internal const double LiveBudgetMs=80;
        // The pitch target is a planning allowance. Only the listening test
        // measures a particular voice's response to a set of markers.
        internal static bool PitchMayExceedBudget(int rate,int frames,bool pitched){
            return pitched&&Delay(rate,frames)+35>LiveBudgetMs;
        }
        internal static double Delay(int rate,int frames){
            if(rate!=44100&&rate!=48000&&rate!=96000||frames<1||frames>2048)return 0;
            int hop=rate>48000?512:256;
            return 1000d*hop*(5+(frames+hop-1)/hop)/rate;
        }
        static float[] Source(Media media,Pad pad,CancellationToken cancel){
            double sec=Media.Seconds(pad);
            if(pad.Missing||sec<.4||sec>60||sec*pad.Speed>90)
                throw new InvalidDataException("Choose a recording between 0.4 and 60 seconds.");
            var samples=media.Render(pad);
            double aa=0,bb=0,ab=0;
            var mono=new float[samples.Length/2];
            for(int i=0;i<mono.Length;i++){
                double l=samples[2*i],r=samples[2*i+1];
                if(!(Math.Abs(l)<64&&Math.Abs(r)<64))throw new InvalidDataException("Invalid audio.");
                aa+=l*l;bb+=r*r;ab+=l*r;
            }
            if(Math.Max(aa,bb)<1e-10*mono.Length)throw new InvalidDataException("This recording is silent.");
            bool canceling=aa+bb+2*ab<.04*(aa+bb);
            for(int i=0;i<mono.Length;i++){
                var l=samples[2*i];var r=samples[2*i+1];
                mono[i]=(float)Wire.Clamp(canceling?(aa>=bb?l:r):(l+r)*.5,-1,1);
            }
            cancel.ThrowIfCancellationRequested();
            return mono;
        }
        internal static CallerResult[] Render(Media media,Pad pad,LabControls controls,bool cuda,CancellationToken cancel,OfflineWork work,string profileRoot=null,bool detailedPitch=false,LabRack rack=null){
            work.Checkpoint(cancel);
            var options=controls.Options();
            if(rack!=null&&rack.Invalid)throw new InvalidDataException(LabRack.Error);
            bool useDetail=detailedPitch&&Math.Abs(controls.Pitch*controls.Amount)>.015;
            var source=Source(media,pad,cancel);
            var results=new CallerResult[3];
            double target=-23;
            for(int k=0;k<3;k++){
                work.Checkpoint(cancel);
                var mono=k==0?source:(float[])source.Clone();
                // Only Timbre includes the applied rack. The dedicated offline
                // pitch renderer has no pre/post rack stage.
                if(k==2&&!useDetail&&rack!=null&&rack.Patch!="-"){
                    options.RackEnabled=true;
                    options.RackData=rack.Patch;
                }
                if(k>0)CallerRenderer.Voice(mono,k==1?0:controls.Id,options,cancel,k==2&&cuda,profileRoot,useDetail);
                string suffix=" · "+(k==0?"Clean":k==1?"Pitch":Controller.Voices[controls.Id]);
                var p=new Pad{Name=Media.SafeName(pad.Name.Substring(0,Math.Min(128-suffix.Length,pad.Name.Length))+suffix),
                    Duration=mono.Length/48000d,Color=pad.Color,Transcript=pad.Transcript,Board=pad.Board,
                    FadeInMs=0,FadeOutMs=0,Tags=k==2&&useDetail?"voice detail":"voice"};
                var stereo=new float[mono.Length*2];
                for(int i=0;i<mono.Length;i++)stereo[2*i]=stereo[2*i+1]=mono[i];
                Media.Analyse(p,stereo);
                if(p.Loudness< -65)throw new InvalidDataException("This recording is too quiet to compare.");
                target=Math.Min(target,p.Loudness+Math.Min(12,-2-p.PeakDb));
                results[k]=new CallerResult{Variant=p,Samples=stereo};
            }
            foreach(var r in results){
                work.Checkpoint(cancel);
                float scale=(float)Media.Ratio(target-r.Variant.Loudness);
                for(int i=0;i<r.Samples.Length;i++)r.Samples[i]*=scale;
                Media.Analyse(r.Variant,r.Samples);
            }
            return results;
        }
    }

    public partial class Controller
    {
        internal Task<CallerResult[]> CompareVoices(Pad source,LabControls lab,bool cuda,CancellationToken cancel,bool detailedPitch=false){
            var copy=source.Clone();var options=lab.Clone();
            var rack=new LabRack(Settings);
            return Task.Run(()=>VoiceCompare.Render(media,copy,options,cuda,cancel,Offline,Root,detailedPitch,rack),cancel);
        }
        static string LabKey(int id,string sha){
            if(id<21||id>24||id==24&&!VoicePackage.ValidDigest(sha))
                throw new InvalidDataException("Train or import My timbre first.");
            return id==24?"profile-"+sha:"builtin-"+id;
        }
        internal void RememberLab(LabControls lab,string sha){
            if(!lab.Valid())throw new InvalidDataException("Check the voice controls.");
            PersistPreset(ref Settings.LabPresets,LabKey(lab.Id,sha),
                new[]{lab.Amount,lab.Pitch,lab.Tone,lab.Room,lab.Formant,lab.Studio?1d:0,lab.Lock?1d:0});
        }
        internal LabControls RecallLab(int id,string sha){
            double[] v;
            if(Settings.LabPresets==null||!Settings.LabPresets.TryGetValue(LabKey(id,sha),out v)||v==null||v.Length!=7)return null;
            var c=new LabControls{Id=id,Amount=v[0],Pitch=v[1],Tone=v[2],Room=v[3],Formant=v[4],Studio=v[5]==1,Lock=v[6]!=0};
            return c.Valid()?c:null;
        }
        internal bool ApplyLab(LabControls lab){
            if(!lab.Valid()||!CanUseMic||closing||connecting||!State.Attached||State.Muted||!State.Armed||Settings.Channel==0||RouteKey()!=connectedRoute)return false;
            if(new LabRack(Settings).Invalid)return false;
            Settings.Pitch=lab.Pitch;Settings.Tone=lab.Tone;Settings.Amount=lab.Amount;Settings.Room=lab.Room;
            Settings.VoiceLock=lab.Lock;Settings.VoiceFormant=lab.Formant;Settings.VoiceStudio=lab.Studio;
            Voice(lab.Id);
            SaveSettings();return true;
        }
    }
}
