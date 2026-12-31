using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        // Jobs run serially but edits and new requests remain available
        // during decoding. Only the most recent request for a pad may commit.
        readonly Dictionary<int,object> relinks=new Dictionary<int,object>();
        public void Relink(Pad p,string path){
            var request=new object();
            int id=p.Id;
            relinks[id]=request;
            bool Latest()=>relinks.TryGetValue(id,out var pending)&&pending==request;
            bool Current(){
                if(closing||!Latest())return false;
                if(Pads.Contains(p))return true;
                Message(Loc.Text("This sound changed. Select it again to relink."));
                return false;
            }
            ImportJob(Loc.Text("Checking replacement"),async created=>{
                string target=media.Temp(".f32");
                try{
                    if(!Current())return;
                    var replacement=await Task.Run(()=>media.StageImport(path,p.Board,target));
                    if(!Current())return;
                    // End=0 follows the source. Never reset a cut to the full
                    // recording just because its original points no longer fit.
                    long frames=(long)Math.Round(replacement.Duration*Media.Hz);
                    if(Math.Round(p.Start*Media.Hz)>=frames||Math.Round(p.End*Media.Hz)>frames){
                        Message(Loc.Text("The saved cut is longer than this file. Choose a longer file or adjust the trim first."));
                        return;
                    }
                    var copy=p.Clone();
                    copy.Hash=replacement.Hash;copy.Peaks=replacement.Peaks;copy.File=replacement.File;
                    copy.Missing=false;copy.Source=replacement.Source;copy.Duration=replacement.Duration;
                    copy.PeakDb=replacement.PeakDb;copy.Loudness=replacement.Loudness;
                    if(copy.Hash!=p.Hash)copy.Transcript="";
                    Sanitize(copy);
                    bool repaired=await Task.Run(()=>media.PublishImport(replacement,target,created,p.Hash));
                    if(closing)return;
                    // Exact repairs benefit linked pads and undo even if the
                    // selected pad changed or its subsequent SQL update fails.
                    if(copy.Hash==p.Hash)RefreshRelinkedAudio(p.Hash,repaired);
                    if(!Current()||!TrySavePad(copy))return;
                    Message(Loc.Text(repaired?"Audio repaired. The previous file is in the Damaged folder.":
                        "Sound relinked. Preview it before playing live."));
                }finally{
                    if(Latest())relinks.Remove(id);
                    if(File.Exists(target))File.Delete(target);
                }
            });
        }
        void RefreshRelinkedAudio(string hash,bool repaired){
            foreach(var row in Pads){
                if((repaired||row.Missing)&&row.Hash==hash){
                    row.Missing=false;
                    if(repaired){loaded.Remove(row.Id);ForgetPin(row.Id);}
                }
            }
            foreach(var entry in history)foreach(var row in entry.Pads)
                if(row.Missing&&row.Hash==hash)row.Missing=false;
        }
    }
}
