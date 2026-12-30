using System;
using System.Threading.Tasks;

namespace Relay
{
    // One quiet diagnostic burst per position. The sin² ramps start and
    // finish at zero. Never read or duplicate any library or microphone audio.
    internal static class HeadphonePattern
    {
        internal const int Step=48000,Frames=Step*3;
        internal static CallerResult Render(){
            var pcm=new float[Frames*2];
            const int length=28800,ramp=960;
            for(int i=0;i<length;i++){
                double edge=Math.Min(1,Math.Min(i,length-1-i)/(double)ramp);
                double t=i/(double)Step,a=Math.Sin(Math.PI*.5*edge);
                float y=(float)(.055*a*a*Math.Sin(2*Math.PI*635*t));
                int pos=(i+4800)*2;
                pcm[pos]=pcm[pos+4*Step+1]=y;
                pcm[pos+2*Step]=pcm[pos+2*Step+1]=y*.70710678f;
            }
            return new CallerResult{Samples=pcm,Variant=new Pad{Name=Loc.Text("Headphone test"),
                Duration=3,LiveSend=0,MonitorSend=1,SceneVoice=-1,VolumeLocked=true}};
        }
    }

    public partial class Controller
    {
        // A suggestion belongs to one quiet/speech run on one specific input.
        internal sealed class MicChoice
        {
            internal int Channel,Session,Generation,Revision,Attempt,Current;
            internal string Route,Binding;
        }
        int micAttempt,headphoneToken;
        internal int SoundcheckSession=>session;
        internal bool AnyPreview=>previewToken!=0;
        internal MicChoice RecommendMic(InputVerdict decision){
            int channel=decision==InputVerdict.Right?2:decision==InputVerdict.Left||decision==InputVerdict.Mirrored?1:0;
            if(channel==0||!CanCheckChannel||MonoUnsafe||Settings.Standalone&&Settings.MicDevice=="none"||
               String.IsNullOrEmpty(Settings.InputBinding)||connectedRoute!=RouteKey())return null;
            return new MicChoice{Channel=channel,Session=session,Generation=armGeneration,Revision=InputRevision,Current=Settings.Channel,
                Attempt=micAttempt,Route=connectedRoute,Binding=Settings.InputBinding};
        }
        internal bool CanConfirmMic(MicChoice choice){
            return choice!=null&&CanCheckChannel&&!CheckingChannel&&!MonoUnsafe&&!InPhrase&&!CheckingMix&&
                !State.Recording&&!State.Loopback&&!PreparingCapture&&choice.Current==Settings.Channel&&
                choice.Revision==InputRevision&&choice.Session==session&&choice.Generation==armGeneration&&
                choice.Attempt==micAttempt&&choice.Binding==Settings.InputBinding&&
                choice.Route==connectedRoute&&choice.Route==RouteKey()&&!(Settings.Standalone&&Settings.MicDevice=="none");
        }
        internal bool UseMicChoice(MicChoice choice,bool center){
            if(!CanConfirmMic(choice))return false;
            micAttempt++;ConfirmInputChannel(choice.Channel,center,true);
            ApplySettings();return Settings.Channel==choice.Channel;
        }
        internal bool TestingHeadphones=>headphoneToken>0&&headphoneToken==previewToken;
        internal bool HeadphoneReady=>QuickReady&&!CheckingChannel&&!InPhrase&&!AppReplayActive&&!HasRetainedMute&&
            !State.Muted&&!State.Armed&&armRequests==0&&observedArmGeneration==armGeneration&&
            !reviewPlayback&&!PrivateScene&&!PrivateSetlist;
        internal Task PlayHeadphones(out int token){
            token=0;
            if(!HeadphoneReady||previewToken!=0||State.Preview)
                throw new InvalidOperationException("Finish playback and disarm the output first.");
            var work=PreviewCaller(HeadphonePattern.Render(),headphones:true);
            token=headphoneToken=previewToken;
            return work;
        }
        internal int HeadphonePosition(int token){
            if(token<=0||token!=previewToken||!TestingHeadphones)return -1;
            Instance item;
            if(!entries.TryGetValue(token,out item)||item.Transport==null)return -2;
            var row=item.Transport;
            return row.Frames>0?Math.Min(2,(int)(3L*row.Position/row.Frames)):-2;
        }
    }
}
