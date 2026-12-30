using System;
using System.Globalization;

namespace Relay
{
    internal enum InputVerdict { Insufficient, Ambiguous, Left, Right, Mirrored, Opposite }

    // Only meter snapshots from STATUS. No captured audio or persistent calibration.
    internal sealed class InputCalibration
    {
        public const int Quiet=2000,Duration=6000;
        const int Slice=250;
        const double MinPeak=.0005;
        static readonly double Lead=Math.Pow(10,12.0/20),Match=Math.Pow(10,1.0/20);
        struct Bucket { public int Readings,Active,Left,Right,Mirror,Inverted; }
        readonly Bucket[] samples=new Bucket[Duration/Slice];
        int previous=-100,background;
        double l2,r2;
        bool invalid;
        public void Add(long ms,double left,double right,double corr){
            if(ms<0||ms>=Duration||ms<previous+15)return;
            previous=(int)ms;
            if(!(left>=0&&right>=0&&left<1&&right<1&&corr>=-1&&corr<=1)){invalid=true;return;}
            ref Bucket b=ref samples[ms/Slice];
            b.Readings++;
            if(ms<Quiet){l2+=left*left;r2+=right*right;background++;return;}
            if(background<1)return;
            bool l=left>=Lead*Math.Max(MinPeak,Math.Sqrt(l2/background));
            bool r=right>=Lead*Math.Max(MinPeak,Math.Sqrt(r2/background));
            if(!l&&!r)return;
            b.Active++;
            if(l&&r&&corr<=-.90)b.Inverted++;
            else if(l&&r&&corr>=.995&&Math.Max(left,right)<=Match*Math.Min(left,right))b.Mirror++;
            else if(l&&left>=Lead*right&&(!r||corr>=.90))b.Left++;
            else if(r&&right>=Lead*left&&(!l||corr>=.90))b.Right++;
        }
        public InputVerdict Finish(){
            int quiet=0,coverage=0,voiced=0,left=0,right=0,mirror=0,phase=0;
            for(int i=0;i<samples.Length;i++){
                var b=samples[i];
                if(b.Readings<2)continue;
                if(i*Slice<Quiet){quiet++;continue;}
                coverage++;
                if(b.Active<2)continue;
                voiced++;
                if(b.Left*5>=b.Active*4)left++;
                if(b.Right*5>=b.Active*4)right++;
                if(b.Mirror*5>=b.Active*4)mirror++;
                if(b.Inverted*5>=b.Active*4)phase++;
            }
            // Require at least 75% coverage in both phases. Each quarter
            // second gets one vote, regardless of UI polling density.
            if(quiet<6||coverage<12||voiced<6)return InputVerdict.Insufficient;
            if(phase*5>=voiced*4)return InputVerdict.Opposite;
            if(invalid)return InputVerdict.Insufficient;
            if(phase!=0)return InputVerdict.Ambiguous;
            if(mirror*5>=voiced*4)return InputVerdict.Mirrored;
            if(left*5>=voiced*4&&right==0)return InputVerdict.Left;
            if(right*5>=voiced*4&&left==0)return InputVerdict.Right;
            return InputVerdict.Ambiguous;
        }

        public const string Intro="Stay quiet for two seconds, then speak for four. Relay checks levels and channel correlation without recording.";
        public const string PhaseWarning="Opposite polarity. A mono sum could cancel your voice and is blocked. Choose one mic channel or fix the routing and check again.";
        public const string Retry="Insufficient clean speech. Check the input, avoid clipping and repeat the quiet and speech steps.";
        public const string Unclear="No reliable single source. Isolate your mic and check again before combining channels.";
        public const string Pair="Both channels carry the same signal. If this is your mic, choose Left mic above and apply the route.";
        public const string Left="Left mic dominates. Choose Left mic above and apply the route to confirm.";
        public const string Right="Right mic dominates. Choose Right mic above and apply the route to confirm.";
        public const string Disable="Disarm output before checking the microphone.";
        public const string Waiting="Finish or cancel the microphone check before enabling output.";
        public const string Busy="Finish the microphone check before applying the route.";
        public const string Unmute="Unmute the microphone before checking the channel.";
        public const string Changed="Input changed. Check the microphone again.";
        public static string Describe(InputVerdict decision){
            switch(decision){
                case InputVerdict.Left:return Left;
                case InputVerdict.Right:return Right;
                case InputVerdict.Mirrored:return Pair;
                case InputVerdict.Opposite:return PhaseWarning;
                case InputVerdict.Ambiguous:return Unclear;
                default:return Retry;
            }
        }
    }

    public partial class Controller
    {
        long? nativeInputFrame;
        internal long InputSample {get;private set;}
        void ReadInputMeters(string[] fields){
            double value;
            State.InputCorrelation=fields.Length>18&&double.TryParse(fields[18],NumberStyles.Float,CultureInfo.InvariantCulture,out value)
                &&Math.Abs(value)<=1.00001?Math.Max(-1,Math.Min(1,value)):double.NaN;
            long frame;
            if(fields.Length>21&&long.TryParse(fields[21],NumberStyles.Integer,CultureInfo.InvariantCulture,out frame)){
                if(nativeInputFrame==frame)return;
                nativeInputFrame=frame;
            }else nativeInputFrame=null;
            InputSample++;
        }
        // A successful ARM response can arrive while a previous STATUS is in
        // flight. Only an observation requested after that ARM can settle it.
        int armGeneration,observedArmGeneration;
        internal bool CheckingChannel {get;private set;}
        internal bool CanCheckChannel=>CanUseMic&&!connecting&&!closing&&State.Attached&&!State.Muted&&
            !State.Armed&&armRequests==0&&observedArmGeneration==armGeneration;
        internal bool BeginChannelCheck(){
            if(!CanCheckChannel||CheckingChannel)return false;
            micAttempt++;CheckingChannel=true;
            return true;
        }
        internal void EndChannelCheck(){CheckingChannel=false;}
        long? vetoRevision;
        internal bool MonoUnsafe=>vetoRevision.HasValue&&vetoRevision.Value==InputRevision;
        internal void RecordMicAssessment(InputVerdict result){
            if(result==InputVerdict.Opposite)vetoRevision=InputRevision;
            else if(result==InputVerdict.Mirrored||result==InputVerdict.Left||result==InputVerdict.Right)vetoRevision=null;
        }
    }
}
