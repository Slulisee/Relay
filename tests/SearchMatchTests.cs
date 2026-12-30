using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Relay
{
    // Compare all matching pads in rank order, including ties. No controller
    // startup, UI dispatcher loop, devices, stored library or media are used.
    internal static class SearchMatchTests
    {
        [STAThread] static int Main(){
            try{
                string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                using(var storage=new Storage(Path.Combine(path,"Relay.db")))new Controller().CheckMatching(storage);
                using(var storage=new Storage(Path.Combine(path,"Order.db")))new Controller().CheckScoreMoves(storage);
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }

    public partial class Controller
    {
        internal void CheckScoreMoves(Storage storage){
            db=storage;
            for(int i=0;i<257;i++)Pads.Add(new Pad{
                Id=i+1,Duration=1,Name=i%17==0?"Clip":"Clip "+i,
                Favorite=i%19==0,Uses=i%5,LastUsed=i%11
            });
            nextId=Pads.Count+1;
            storage.Tx(()=>{foreach(var p in Pads)storage.Put(p);WriteOrder();});
            int checks=0;
            void Match(string query,IEnumerable<Pad> expected){
                if(!Search(query).SequenceEqual(expected))throw new Exception("Stale order at "+checks+" for "+query);
                checks++;
            }
            void CheckOrder(){
                Match("missing:false",Pads.OrderByDescending(p=>p.Favorite)
                    .ThenByDescending(p=>p.LastUsed).ThenByDescending(p=>p.Uses));
                Match("clip",Pads.OrderByDescending(p=>p.Favorite).ThenByDescending(p=>p.Name=="Clip")
                    .ThenByDescending(p=>p.LastUsed).ThenByDescending(p=>p.Uses));
                Board="Recent";Match("",Pads.Where(p=>p.LastUsed>0).OrderByDescending(p=>p.LastUsed).Take(100));
                Board="Starred";Match("",Pads.Where(p=>p.Favorite));
                Board="Favorites";Match("",Pads);
            }
            CheckOrder();
            var before=rank;
            Pads[1].LastUsed=1000;Pads[1].Uses++;
            CheckOrder();
            if(rank!=before)throw new Exception("A single use rebuilt the entire rank array");
            // Move both ways, including first and last, equal timestamps and a
            // score change that leaves the pad in the same position.
            foreach(int n in new[]{1,2,16,64,65,257}){
                for(int direction=0;direction<2;direction++){
                    for(int i=0;i<n;i++){
                        var p=Pads[(i*73+256)%Pads.Count];
                        p.LastUsed=direction==0?2000:0;p.Uses=direction==0?30:0;
                    }
                    CheckOrder();
                }
            }
            Pads[256].Favorite=true;CheckOrder();
            Pads[256].Favorite=false;CheckOrder();
            // Exercise the real edit and undo paths, including a score
            // change earlier in the list than a replaced pad.
            var original=Pads[91];var draft=original.Clone();
            draft.Favorite=!draft.Favorite;draft.Name="Clip";
            if(!TrySavePad(draft))throw new Exception("Edit failed");
            Pads[0].Uses++;CheckOrder();
            Undo();CheckOrder();
            if(Pads[91]!=original)throw new Exception("Undo failed");
            Pads.Reverse();CheckOrder();
            Pads.Reverse();CheckOrder();
            Console.WriteLine("Passed {0} score changes, ties, stable order, recent and starred views, edit and undo comparisons",checks);
        }
        internal void CheckMatching(Storage storage){
            var tokens=new[]{"","Radio","VOICE","東京","Σς","Key","ſong","İı","Écho","𝄞","Ü","e\u0301",
                "bright blue","/folder","A-B","[test]","file.wav","a  b","$@","Straße",new string('a',257)};
            for(int i=0;i<1050;i++){
                var s=tokens[i%tokens.Length];
                Pads.Add(new Pad{
                    Id=i%3==0?70000+i:i+1,Board="Stage "+s,Tags="bank"+(i%83).ToString("00")+" "+s,
                    Name="Library "+i+" "+s,Group="zone "+i%19,Key=i<5?"F"+i:"",
                    Source=@"S:\parent-only\source-"+i.ToString("00000")+".wav",
                    Transcript="sound phrase "+i%113,LastUsed=i%7,Uses=i%3,Favorite=i%23==0
                });
            }
            Pads[1].Name="Library";Pads[2].Name="library";Pads[2].Favorite=true;
            Pads[3].Name="Extra   type";Pads[3].Tags="across fields";Pads[3].Transcript="next field";
            Pads[4].Name="Long example";Pads[4].Tags="";Pads[4].Transcript="with gaps";
            Pads[5].Name="Longer";Pads[5].Tags="";Pads[5].Transcript="extra phrase 3";
            Pads[6].Source=@"S:\parent-only\音楽.wav";
            Pads[21].Transcript="changed phrase 3";
            storage.Tx(()=>{foreach(var p in Pads)storage.Put(p);});

            int checks=0;
            Action<string,Func<Pad,bool>> check=(query,predicate)=>{
                var expected=Pads.Where(predicate).OrderByDescending(p=>p.Favorite)
                    .ThenByDescending(p=>String.Equals(p.Name,query,StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(p=>p.LastUsed).ThenByDescending(p=>p.Uses).ToList();
                if(!Search(query).SequenceEqual(expected))throw new Exception("Search mismatch for "+query);
                checks++;
            };
            Action<string> plain=text=>{
                var query=text.Contains(" ")||text.Length==0?"\""+text+"\"":text;
                var term=text.ToLowerInvariant();
                var ids=db?.Find(term);
                check(query,p=>ids!=null?ids.Contains(p.Id):Storage.Words(p).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
            };
            var fields=new Dictionary<string,Func<Pad,string>>{
                {"tag",p=>p.Tags},{"board",p=>p.Board},{"group",p=>p.Group},{"file",p=>Storage.FileLabel(p.Source)}
            };
            foreach(var backend in new Storage[]{storage,null}){
                db=backend;
                foreach(string text in tokens.Concat(new[]{"bank02","bank17","zone 14","912","00053","Stage","GUI",
                    "SOURCE-","音楽","parent-only","lib","library","KEY","SONG","llo","sound","s","ra",
                    "extra phrase 3","type across fields","fields next field","example  with gaps","Stage   source",
                    "longer missing phrase 3","sound phrase 1","sound phrase 11","fake phrase 1","phrase 88",
                    "sound phrase ","rare words","strasse",new string('a',64),new string('a',65)})){
                    plain(text);
                    foreach(var field in fields){
                        string value=text.ToLowerInvariant();
                        check(field.Key+":\""+text+"\"",p=>field.Value(p).IndexOf(value,StringComparison.OrdinalIgnoreCase)>=0);
                    }
                }
                check("tag:bank01 board:stage",p=>p.Tags.Contains("bank01")&&p.Board.StartsWith("Stage"));
                plain("changed phrase 3");plain("changed phrase 3");
                var original=Pads[17];
                var revised=original.Clone();
                revised.Name="東京";revised.Tags="Newly tagged";revised.Source=@"S:\parent-only\relocated.mp3";
                revised.Group="new group";revised.Board="Revised";revised.Transcript="changed phrase 3";
                // Edit and restore by replacement, exactly as the undo history does.
                foreach(var replacement in new[]{revised,original}){
                    storage.Tx(()=>storage.Put(replacement));
                    Pads[17]=replacement;
                    plain("changed phrase 3");plain("library");plain("東京");
                    check("tag:newly",p=>p.Tags=="Newly tagged");
                    check("group:new",p=>p.Group=="new group");
                    check("board:revised",p=>p.Board=="Revised");
                    check("file:relocated",p=>p.Source.EndsWith("relocated.mp3"));
                }
                Pads[7].LastUsed+=1000;Pads[7].Uses+=17;plain("library");plain("st");
                var first=Pads[0];Pads.RemoveAt(0);storage.Tx(()=>storage.Delete(first.Id));
                plain("library");plain("st");plain("sound phrase 1");
                Pads.Insert(0,first);storage.Tx(()=>storage.Put(first));plain("library");plain("st");
            }
            Console.WriteLine("Passed {0} complete ordered comparisons, FTS={1}, fallback=true",checks,storage.Fts);
        }
    }
}
