using System;
using System.Globalization;

namespace Relay
{
    public partial class Controller
    {
        internal string RemoteOutput
        {
            get
            {
                if(State.Phase=="fault")return "fault";
                if(!State.Attached||closing||connecting||RouteKey()!=connectedRoute)return "disconnected";
                return OutputKind(State.Simulated,Settings.Standalone,Settings.OutputDevice);
            }
        }

        internal static string OutputKind(bool simulated,bool standalone,string device)
        {
            if(simulated)return "simulation";
            if(!standalone)return "b1";
            return String.IsNullOrEmpty(device)?"headphones":"output";
        }

        // All accesses are on the dispatcher. Cache indices, never library objects or paths.
        int remoteCurrent=-1,remoteNext=-1;
        string CueName(int id,ref int index)
        {
            if(id<=0)return "";
            if(index<0||index>=Pads.Count||Pads[index].Id!=id)
            {
                index=0;
                while(index<Pads.Count&&Pads[index].Id!=id)index++;
            }
            return index<Pads.Count?Pads[index].Name:"";
        }

        // A Skip may take effect on a future grid line. A second tap must not reschedule
        // it, affect a replacement run, or skip a new occurrence of the very same pad.
        bool OfferSet => RemoteReady&&CanUseMic&&performance!=null&&!PrivateSetlist;
        string TransportId()=>String.Format(CultureInfo.InvariantCulture,"{0}.{1}.{2}.{3}",
            ActiveSetlistToken,performance.CurrentToken,SetlistOrderRevision,performance.Advancing?1:0);
        object RemoteTransport()
        {
            if(!OfferSet)return null;
            var run=performance;
            return new{
                id=TransportId(),current=run.Reserved?"":CueName(CurrentTrack,ref remoteCurrent),
                next=CueName(NextTrack,ref remoteNext),queued=QueueSize,
                stage=run.First||run.Reserved?"waiting":run.Waiting?"starting":"playing",
                skip=CanSkipSetlist,finish=CanFinishSetlist
            };
        }
        internal bool RemoteSetCommand(string path,string id)
        {
            if(!OfferSet||TransportId()!=id)return false;
            switch(path)
            {
                case "/v1/set/skip":
                    if(!CanSkipSetlist)return false;
                    AdvanceSetlist(false);break;
                case "/v1/set/finish":
                    if(!CanFinishSetlist)return false;
                    AdvanceSetlist(true);break;
                case "/v1/set/stop":
                    CancelSetlist();break;
                default:return false;
            }
            return true;
        }
    }
}
