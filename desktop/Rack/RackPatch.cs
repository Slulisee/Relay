using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public sealed partial class Settings
    {
        public string RackData="";
        public bool RackEnabled;
        public Dictionary<string,string> RackSets=new Dictionary<string,string>();
    }

    internal sealed class RackDial
    {
        internal readonly string Name,Unit;
        internal readonly int Min,Max;
        internal RackDial(string name,string unit,int min,int max){Name=name;Unit=unit;Min=min;Max=max;}
        internal string Format(double value){
            if(Unit=="Q"||Unit=="Hz/10")return (value/10).ToString("0.0",CultureInfo.InvariantCulture)+(Unit=="Q"?"":" Hz");
            return value.ToString("0",CultureInfo.InvariantCulture)+(Unit.Length==0?"":Unit==":1"?Unit:" "+Loc.Text(Unit));
        }
    }
    internal sealed class RackBlock
    {
        internal readonly string Name;
        internal readonly int[] Normal,Alt;
        internal readonly RackDial[] Controls;
        internal RackBlock(string name,int[] normal,int[] alt,params RackDial[] controls){
            Name=name;Normal=normal;Alt=alt;Controls=controls;
        }
    }
    // Payload is a single versioned numeric permutation, never an executable graph.
    internal sealed class RackPatch
    {
        internal const int RackOnly=25;
        static RackDial D(string name,string unit,int low,int high){return new RackDial(name,unit,low,high);}
        static int[] V(int a=0,int b=0,int c=0){return new[]{a,b,c};}
        internal static readonly RackBlock[] Blocks={
            new RackBlock("Voice source",V(),V()),
            new RackBlock("Low cut",V(85),V(185),D("Cutoff","Hz",30,420)),
            new RackBlock("Expander",V(-52,-12,160),V(-43,-22,275),D("Threshold","dBFS",-70,-20),D("Floor","dB",-36,-3),D("Release","ms",50,500)),
            new RackBlock("Compressor",V(-18,3,2),V(-24,5,4),D("Threshold","dBFS",-45,-3),D("Ratio",":1",2,12),D("Makeup","dB",-6,9)),
            new RackBlock("De-esser",V(5100,-35,7),V(3900,-42,12),D("Split","Hz",3500,9000),D("Threshold","dBFS",-52,-9),D("Reduction","dB",1,16)),
            new RackBlock("Bell EQ",V(2750,2,9),V(290,-4,13),D("Frequency","Hz",90,10000),D("Gain","dB",-12,12),D("Q","Q",4,70)),
            new RackBlock("Drive",V(8,38,5),V(19,60,30),D("Drive","dB",0,28),D("Blend","%",1,100),D("Bias","%",-50,50)),
            new RackBlock("Tremolo / ring",V(5,35,0),V(42,72,100),D("Rate","Hz",1,150),D("Depth","%",1,100),D("Ring","%",0,100)),
            new RackBlock("Chorus",V(16,54,9),V(2,80,3),D("Delay","ms",1,28),D("Depth","%",1,100),D("Rate","Hz/10",1,100)),
            new RackBlock("Echo",V(137,24,19),V(320,48,31),D("Delay","ms",20,450),D("Feedback","%",0,75),D("Return","%",1,75)),
            new RackBlock("Room reflections",V(52,3600,17),V(84,2300,34),D("Decay","%",5,93),D("Damping","Hz",800,7500),D("Return","%",1,75)),
            new RackBlock("Output trim",V(-2),V(-6),D("Gain","dB",-18,9)),
            new RackBlock("Hum notch",V(50,90),V(60,90),D("Frequency","Hz",40,3800),D("Q","Q",5,250)),
            new RackBlock("Bit crusher",V(8,3,40),V(5,7,67),D("Bits","",3,16),D("Sample hold","samples",1,16),D("Blend","%",1,100)),
            new RackBlock("Exciter",V(3300,7,28),V(2000,14,43),D("Split","Hz",1000,8500),D("Drive","dB",0,24),D("Blend","%",1,100)),
            new RackBlock("High cut",V(9400),V(3400),D("Cutoff","Hz",1200,16000))
        };
        internal static readonly string[] Recipes={"Close mic","Soft speech","AM booth","Steel mask","Long hall","Blank rack"};
        internal static readonly string[,] PresetNames={
            {"",""},{"85 Hz","185 Hz"},{"−12 dB","−22 dB"},{"3:1","5:1"},{"5.1 kHz","3.9 kHz"},
            {"Presence","Less mud"},{"8 dB","19 dB"},{"Tremolo","Ring"},{"Chorus","Flange"},
            {"137 ms","320 ms"},{"Small room","Long hall"},{"−2 dB","−6 dB"},{"50 Hz","60 Hz"},
            {"8 bit","5 bit"},{"Light air","Bright air"},{"9.4 kHz","3.4 kHz"}
        };
        internal readonly List<int[]> Rows=new List<int[]>();
        internal int[] Node(int id){return Rows.First(x=>x[0]==id);}
        internal string Encode(){
            return "1,"+String.Join(",",Rows.SelectMany(x=>x).Select(v=>v.ToString(CultureInfo.InvariantCulture)));
        }
        internal static RackPatch Decode(string text){
            const string error="Invalid voice rack";
            if(String.IsNullOrEmpty(text)||text.Length>768)throw new InvalidDataException(error);
            var parts=text.Split(',');
            if(parts.Length!=Blocks.Length*5+1||parts[0]!="1")throw new InvalidDataException(error);
            var rack=new RackPatch();var used=new HashSet<int>();
            for(int i=1;i<parts.Length;i+=5){
                var row=new int[5];
                for(int j=0;j<5;j++)if(!int.TryParse(parts[i+j],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out row[j]))throw new InvalidDataException(error);
                int id=row[0];
                if(id<0||id>=Blocks.Length||!used.Add(id)||row[1]<0||row[1]>2||(id==0&&row[1]!=1))throw new InvalidDataException(error);
                var dials=Blocks[id].Controls;
                for(int j=0;j<3;j++){
                    int v=row[j+2];
                    if(j>=dials.Length?v!=0:v<dials[j].Min||v>dials[j].Max)throw new InvalidDataException(error);
                }
                rack.Rows.Add(row);
            }
            if(rack.Encode()!=text)throw new InvalidDataException(error);
            return rack;
        }
        internal static RackPatch Recipe(int index){
            var rack=new RackPatch();
            int[][] active={new[]{1,3,4,5,11},new[]{1,3,4,14,11},new[]{1,3,5,6,15,11},new[]{1,6,7,8,13,11},new[]{1,4,8,9,10,11},new int[0]};
            foreach(int id in new[]{1,12,2,3,4,0,5,15,14,6,13,7,8,9,10,11}){
                var row=new[]{id,(id==0||active[index].Contains(id))?1:0,0,0,0};
                Blocks[id].Normal.CopyTo(row,2);rack.Rows.Add(row);
            }
            if(index==1){rack.Node(3)[2]=-24;rack.Node(3)[4]=4;}
            if(index==2){rack.Node(1)[2]=310;V(1600,5,11).CopyTo(rack.Node(5),2);rack.Node(15)[2]=3400;}
            if(index==3){rack.Node(7)[2]=47;rack.Node(7)[4]=90;rack.Node(8)[2]=3;}
            if(index==4){Blocks[10].Alt.CopyTo(rack.Node(10),2);rack.Node(9)[2]=237;rack.Node(11)[2]=-4;}
            return rack;
        }
        internal void Vary(Random random){
            foreach(var r in Rows.Where(x=>x[1]==1&&x[0]!=0&&x[0]!=11)){
                var dials=Blocks[r[0]].Controls;
                for(int i=0;i<dials.Length;i++){
                    var d=dials[i];int delta=Math.Max(1,Math.Min((d.Max-d.Min)/12,Math.Abs(r[i+2])/5+1));
                    r[i+2]=Math.Max(d.Min,Math.Min(d.Max,r[i+2]+random.Next(-delta,delta+1)));
                }
            }
        }
        internal void Move(int id,int direction){
            var row=Node(id);int index=Rows.IndexOf(row);int to=index+direction;
            if(to<0||to>=Rows.Count)return;
            Rows.RemoveAt(index);Rows.Insert(to,row);
        }
        internal static string ForVoice(Settings settings,int id){
            if(id==0||(id!=RackOnly&&!settings.RackEnabled))return "-";
            if(String.IsNullOrEmpty(settings.RackData))return Recipe(0).Encode();
            try{return Decode(settings.RackData).Encode();}
            catch(InvalidDataException){return id==RackOnly?Recipe(0).Encode():"-";}
        }
        internal static RackPatch Read(string path){
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(file.Length>768)throw new InvalidDataException("Invalid voice rack");
                using(var reader=new BinaryReader(file))return Decode(Encoding.ASCII.GetString(reader.ReadBytes((int)file.Length)));
            }
        }
        internal void Write(string path){
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,Encode(),Encoding.ASCII);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    public partial class Controller
    {
        string RackWire(){return RackPatch.ForVoice(Settings,CurrentVoice());}
        internal Task<CallerResult> RenderRack(Pad source,string patch,CancellationToken cancel){
            var config=new Settings{RackData=RackPatch.Decode(patch).Encode()};
            var draft=source.Clone();
            return Task.Run(()=>CallerRenderer.Render(media,draft,0,-45,RackPatch.RackOnly,config,cancel),cancel);
        }
        internal void RememberRack(string name,string data){
            if(Settings.RackSets==null)Settings.RackSets=new Dictionary<string,string>();
            if(data==null)Settings.RackSets.Remove(name);
            else{
                if(String.IsNullOrWhiteSpace(name)||name.Length>48||(!Settings.RackSets.ContainsKey(name)&&Settings.RackSets.Count>=128))
                    throw new InvalidDataException("Use a short name. Up to 128 racks can be saved.");
                Settings.RackSets[name]=RackPatch.Decode(data).Encode();
            }
            SaveSettings(true);
        }
    }
}
