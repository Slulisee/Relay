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
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }

    public partial class Controller
    {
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
