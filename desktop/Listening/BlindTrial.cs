using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace Relay
{
    // A phrase is an ordinal within one run. No library ID, name or content hash
    // is kept. The same saved item can be used again in a separate run.
    internal sealed class BlindTrial
    {
        internal int Phrase,A,B,Answer,Heard;
        internal int Index(int label){
            if(label<0||label>2)throw new ArgumentOutOfRangeException();
            return (label==2?Answer:label)==0?A:B;
        }
        internal static List<BlindTrial> Plan(int phrases,int mode,int repeats,Random rng){
            if(phrases<1||phrases>10||mode<0||mode>3||repeats<1||repeats>10)throw new ArgumentOutOfRangeException();
            var result=new List<BlindTrial>();
            int[][] pairs={new[]{0,1},new[]{0,2},new[]{1,2}};
            var order=Enumerable.Range(0,phrases).ToArray();
            Shuffle(order,rng);
            foreach(var phrase in order){
                for(int rep=0;rep<repeats;rep++){
                    var options=mode==0?new[]{0,1,2}:new[]{mode-1};
                    Shuffle(options,rng);
                    foreach(var option in options){
                        var pair=pairs[option];int a=rng.Next(2);
                        result.Add(new BlindTrial{Phrase=phrase,A=pair[a],B=pair[1-a],Answer=rng.Next(2)});
                    }
                }
            }
            return result;
        }
        static void Shuffle(int[] items,Random random){
            for(int i=items.Length-1;i>0;i--){
                int j=random.Next(i+1);int tmp=items[i];items[i]=items[j];items[j]=tmp;
            }
        }
        internal BlindPick Pick(int listener,int run,int guess,int favorite,LabControls lab,int[] ratings,int[] tags,double span){
            if(Heard!=7)throw new InvalidOperationException("Play A, B and X before voting.");
            var pick=new BlindPick{Listener=listener,Run=run,Phrase=Phrase+1,A=A,B=B,Answer=Answer,Guess=guess,
                Favorite=favorite,Model=lab.Id,Pitch=lab.Pitch,Amount=lab.Amount,Tone=lab.Tone,Room=lab.Room,
                Formant=lab.Formant,Studio=lab.Studio,Span=Math.Round(span,3),
                Scores=(int[])ratings.Clone(),Tags=(int[])tags.Clone()};
            if(!pick.Valid())throw new InvalidDataException("Check the answers.");
            return pick;
        }
    }

    internal sealed class BlindPick
    {
        public int Listener,Run,Phrase,A,B,Answer,Guess,Favorite,Model;
        public double Pitch,Amount,Tone,Room,Formant,Span;
        public bool Studio;
        public int[] Scores,Tags;
        internal int Preferred(){return Favorite==2?-1:Favorite==0?A:B;}
        internal bool Valid(){
            return Listener>0&&Run>0&&Phrase>=1&&Phrase<=10&&A>=0&&A<=2&&B>=0&&B<=2&&A!=B&&
                Answer>=0&&Answer<=1&&Guess>=0&&Guess<=1&&Favorite>=0&&Favorite<=2&&Model>=21&&Model<=24&&
                Math.Abs(Pitch)<=12&&Math.Abs(Formant)<=6&&Amount>=0&&Amount<=1&&Tone>=0&&Tone<=1&&Room>=0&&Room<=1&&
                Span>=0&&Span<=.30&&Scores!=null&&Scores.Length==8&&Scores.All(v=>v>=0&&v<=5)&&
                Tags!=null&&Tags.Length==2&&Tags.All(v=>v>=0&&v<BlindBook.Comments.Length);
        }
    }
    internal sealed class SpeakerReference
    {
        public double Low,Median,High,Level;
        internal static SpeakerReference From(SpeechProbe probe){
            if(!(probe.Median>0))throw new InvalidDataException("No stable pitch. Choose normal voiced speech.");
            return new SpeakerReference{Low=Math.Round(probe.Low,1),Median=Math.Round(probe.Median,1),
                High=Math.Round(probe.High,1),Level=Math.Round(probe.Level,1)};
        }
        internal bool Valid(){return Low>=65&&Median>=Low&&Median<=High&&High<=500&&Level>=-80&&Level<=40;}
    }
    internal sealed class BlindBook
    {
        internal const int Limit=2000;
        internal static readonly string[] Comments={"No comment","Clear consonants","Muffled","Metallic","Weak attack","Hissy","Pitch wobbles","Easy to follow"};
        internal static readonly string[] Questions={"Clarity","Naturalness","Character fit","Fatigue"};
        internal static readonly string[] Labels={"Clean","Pitch","Timbre"};
        public List<BlindPick> Picks=new List<BlindPick>();
        public SpeakerReference Reference;
        public int Listener=1,LastRun;
        internal bool Valid(){
            return Listener>=1&&Listener<100000000&&LastRun>=0&&LastRun<100000000&&
                (Reference==null||Reference.Valid())&&Picks!=null&&Picks.Count<=Limit&&
                Picks.All(x=>x!=null&&x.Valid()&&x.Listener<=Listener&&x.Run<=LastRun);
        }
        internal static double? Mean(IEnumerable<BlindPick> picks,int variant,int question){
            var scores=picks.Where(r=>r.A==variant||r.B==variant)
                .Select(r=>r.Scores[(r.A==variant?0:4)+question]).Where(x=>x!=0).ToArray();
            return scores.Length==0?(double?)null:scores.Average();
        }
    }

    public partial class Controller
    {
        const string ListeningKey="listening-v1";
        internal BlindBook ListeningBook(){
            var raw=db?.Read(ListeningKey);
            if(String.IsNullOrEmpty(raw))return new BlindBook();
            var book=Wire.Read<BlindBook>(raw);
            if(book==null||!book.Valid())throw new InvalidDataException("Invalid listening results.");
            return book;
        }
        internal void SaveListening(BlindBook book){
            if(closing||db==null||book==null||!book.Valid())throw new InvalidDataException("Invalid listening results.");
            db.Set(ListeningKey,Wire.Json(book));
        }
        internal void RecordListening(BlindBook book,BlindPick pick){
            if(book.Picks.Count>=BlindBook.Limit)throw new InvalidOperationException("Results full. Clear results to continue.");
            int previous=book.LastRun;
            book.LastRun=Math.Max(book.LastRun,pick.Run);book.Picks.Add(pick);
            try{SaveListening(book);}
            catch{book.LastRun=previous;book.Picks.RemoveAt(book.Picks.Count-1);throw;}
        }
    }
}
