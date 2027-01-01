using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed class SpeechTemplate
    {
        public string Text="",Voice="";
        public int Rate;
    }

    internal static class SpeechText
    {
        static readonly Regex fields=new Regex(@"\{([\p{L}][\p{L}\d_]{0,31})\}",RegexOptions.CultureInvariant);
        static readonly Regex breaks=new Regex(@"\{pause:(\d{1,4})\}",RegexOptions.CultureInvariant);
        internal static string[] Fields(string text)
        {
            return fields.Matches(text).Cast<Match>().Select(m=>m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal static string Fill(string text,IDictionary<string,string> values)
        {
            if(Fields(text).Length>8)throw new ArgumentException("Use at most eight different fields.");
            string filled=fields.Replace(text,m=>{
                string key=m.Groups[1].Value,value;
                if(!values.TryGetValue(key,out value)||String.IsNullOrWhiteSpace(value))throw new ArgumentException("Fill in "+key+".");
                return value.Trim();
            }).Trim();
            if(filled.Length>3000||String.IsNullOrWhiteSpace(breaks.Replace(filled,"")))throw new ArgumentException("Use 1 to 3,000 characters for speech.");
            return filled;
        }
        internal static string Pronounce(string text,IDictionary<string,string> pronunciations)
        {
            if(pronunciations.Count==0)return text;
            var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in pronunciations.Take(128))
                if(!String.IsNullOrWhiteSpace(pair.Key)&&pair.Key.Length<=64&&!String.IsNullOrWhiteSpace(pair.Value)&&pair.Value.Length<=120)
                    map[pair.Key]=pair.Value;
            if(map.Count==0)return text;
            string choices=String.Join("|",map.Keys.OrderByDescending(x=>x.Length).Select(Regex.Escape));
            // Literal, single-pass substitutions. Preserve pause directives and
            // never parse the input, variable values or replacements as SSML.
            string spoken=Regex.Replace(text,@"\{pause:\d{1,4}\}|(?<!\w)(?:"+choices+@")(?!\w)",m=>{
                string value;
                return map.TryGetValue(m.Value,out value)?value:m.Value;
            },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
            if(spoken.Length>3000)throw new ArgumentException("Use 1 to 3,000 characters for speech.");
            return spoken;
        }
        internal static CallerResult Synthesize(string text,string voice,int rate,IDictionary<string,string> words,string board,CancellationToken cancel,OfflineWork work)
        {
            var spoken=Pronounce(text,words);
            if(spoken.Length>3000||spoken.Length==0)throw new ArgumentException("Use 1 to 3,000 characters for speech.");
            cancel.ThrowIfCancellationRequested();
            using(var output=new MemoryStream())
            using(var speaker=new SpeechSynthesizer())
            {
                if(!String.IsNullOrWhiteSpace(voice))speaker.SelectVoice(voice);
                speaker.Rate=Math.Max(-10,Math.Min(10,rate));
                speaker.SetOutputToAudioStream(output,new SpeechAudioFormatInfo(Media.Hz,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
                var prompt=new PromptBuilder(speaker.Voice.Culture);
                int pos=0,totalPause=0;
                foreach(Match pause in breaks.Matches(spoken))
                {
                    if(pause.Index>pos)prompt.AppendText(spoken.Substring(pos,pause.Index-pos));
                    int ms=Int32.Parse(pause.Groups[1].Value);
                    totalPause+=ms;
                    if(ms>5000||totalPause>30000)throw new ArgumentException("Use pauses up to 5 seconds and 30 seconds in total.");
                    if(ms>0)prompt.AppendBreak(TimeSpan.FromMilliseconds(ms));
                    pos=pause.Index+pause.Length;
                }
                if(pos<spoken.Length)prompt.AppendText(spoken.Substring(pos));
                work.Checkpoint(cancel);
                var completion=new TaskCompletionSource<SpeakCompletedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
                speaker.SpeakCompleted+=(s,e)=>completion.TrySetResult(e);
                speaker.SpeakAsync(prompt);
                try
                {
                    work.AwaitSpeech(completion.Task,90000,cancel,"Choose a shorter phrase or a faster speaking rate.");
                    var result=completion.Task.Result;
                    if(result.Cancelled)throw new OperationCanceledException();
                    if(result.Error!=null)throw result.Error;
                }
                finally{if(!completion.Task.IsCompleted)speaker.SpeakAsyncCancelAll();}
                speaker.SetOutputToNull();
                cancel.ThrowIfCancellationRequested();
                if(output.Length<8||output.Length%2!=0||output.Length*4>Media.MaxBytes)
                    throw new InvalidDataException("Choose a shorter phrase or a faster speaking rate.");
                byte[] raw=output.GetBuffer();
                var samples=new float[output.Length];
                for(int i=0;i<samples.Length;i+=2)samples[i]=samples[i+1]=(short)(raw[i]|raw[i+1]<<8)/32768f;
                string sentence=breaks.Replace(text," ").Trim();
                return new CallerResult{Samples=samples,Variant=new Pad{
                    Name=Media.SafeName(sentence.Substring(0,Math.Min(40,sentence.Length))),Board=board,Tags="speech",
                    Duration=samples.Length/(2d*Media.Hz),Transcript=sentence,Color=Media.Palette[3]}};
            }
        }
    }

    public partial class Controller
    {
        internal long SpeechEpoch {get{return ((long)revision<<32)|(uint)previewSeq;}}
        internal Task<CallerResult> RenderSpeech(string text,string voice,int rate,CancellationToken cancel)
        {
            var words=new Dictionary<string,string>(Settings.Pronunciations);
            string board=Destination();
            return Task.Run(()=>Offline.Speech(cancel,()=>SpeechText.Synthesize(text,voice,rate,words,board,cancel,Offline)),cancel);
        }
        internal bool SaveSpeechTemplate(string name,SpeechTemplate template){
            try{PersistPreset(ref Settings.SpeechTemplates,name,template);return true;}
            catch(Exception e){Message(e.Message);return false;}
        }
        internal bool SavePronunciation(string word,string replacement){
            var rules=Settings.Pronunciations;
            string previous=null;
            if(replacement!=null){
                previous=rules?.Keys.FirstOrDefault(x=>String.Equals(x,word,StringComparison.OrdinalIgnoreCase));
                if(previous==null&&rules!=null&&rules.Count>=128){Message("Remove a rule before adding another.");return false;}
            }
            try{PersistPreset(ref Settings.Pronunciations,word,replacement,previous);return true;}
            catch(Exception e){Message(e.Message);return false;}
        }
    }

    public sealed partial class MainWindow
    {
        void OpenSpeech()
        {
            var panel=PanelView("Text to speech");
            var text=Entry("","Text to synthesize");text.AcceptsReturn=true;text.TextWrapping=TextWrapping.Wrap;
            text.VerticalContentAlignment=VerticalAlignment.Top;text.Height=88;text.MaxLength=3000;text.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            if(S.SpeechTemplates==null)S.SpeechTemplates=new Dictionary<string,SpeechTemplate>();
            if(S.Pronunciations==null)S.Pronunciations=new Dictionary<string,string>();
            string voice="",current=null;
            int rate=0;
            var templateBar=Col();Add(panel,templateBar,0);
            Add(panel,Labeled("Text",Field(text)));
            var inputs=Col();Add(panel,inputs,0);
            var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var keys=new string[0];
            text.TextChanged+=(s,e)=>{
                var next=SpeechText.Fields(text.Text);
                if(next.SequenceEqual(keys))return;
                keys=next;inputs.Children.Clear();
                if(keys.Length>8){Add(inputs,Note("Use at most eight different fields.",Red));return;}
                foreach(string field in keys)
                {
                    string value;
                    var item=Entry(values.TryGetValue(field,out value)?value:"",field);item.MaxLength=240;
                    item.TextChanged+=(a,b)=>values[field]=item.Text;
                    Add(inputs,Split(Field(item),Space(Loc.Raw("{"+field+"}",13,Lilac,true),10)),6);
                }
            };
            Action<string> insert=part=>{
                int caret=text.SelectionStart;
                text.SelectedText=part;text.CaretIndex=Math.Min(caret+part.Length,text.Text.Length);text.Focus();
            };
            Add(panel,Pair(Btn("Insert field",()=>insert("{name}"),"plus"),Btn("Pause 0.5 s",()=>insert("{pause:500}"),"plus")),6);
            var knobs=Col();Add(panel,knobs,6);
            Action redrawVoice=()=>{
                knobs.Children.Clear();
                var voices=new[]{"System default"}.Concat(app.SpeechVoices).ToList();
                Add(knobs,Labeled("Windows voice",Pick("Speech voice",voices,String.IsNullOrEmpty(voice)?"System default":voice,v=>voice=v=="System default"?"":v)),0);
                Add(knobs,Tune("Speaking rate",-10,10,rate,1,x=>x.ToString("+0;-0;0"),x=>rate=(int)x));
            };
            redrawVoice();
            var state=Note("Preview goes to your monitor only. Create pad saves the sound and its filled text.",Muted,12);
            Add(panel,state);
            Section(panel,"Templates");
            Add(panel,Note("Type {name} or another field in braces. A saved template keeps the voice and rate. Filled values stay out of the template.",Muted,12),6);
            Action redrawTemplates=null;
            var remove=Btn("Delete template",()=>{
                if(current==null||!Confirm("Remove "+current+"?"))return;
                if(app.SaveSpeechTemplate(current,null)){current=null;redrawTemplates();}
            },null,RedDim,Red);
            redrawTemplates=()=>{
                templateBar.Children.Clear();remove.IsEnabled=current!=null;
                var button=Btn("",null,null,Tile,Ink,"Choose template");
                button.Content=Split(Space(current==null?T("Choose template",13,Ink,true):Loc.Raw(current,13,Ink,true),12),Space(Icon("down",Muted,15),6,0,10));
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Click+=(s,e)=>{
                    Action<string,SpeechTemplate> apply=(name,t)=>{
                        values.Clear();keys=new string[0];inputs.Children.Clear();
                        text.Clear();text.Text=t.Text??"";voice=t.Voice??"";rate=Math.Max(-10,Math.Min(10,t.Rate));
                        current=name;redrawVoice();redrawTemplates();
                    };
                    var menu=new List<Tuple<string,Action>>{
                        Item("Blank",()=>apply(null,new SpeechTemplate())),
                        Item("Welcome",()=>apply(null,new SpeechTemplate{Text=Loc.Text("Welcome, {name}!")})),
                        Item("Be right back",()=>apply(null,new SpeechTemplate{Text=Loc.Text("Back in {minutes} minutes.")}))
                    };
                    if(S.SpeechTemplates.Count!=0)menu.Add(null);
                    foreach(var name in S.SpeechTemplates.Keys.OrderBy(x=>x))
                    {
                        string item=name;
                        menu.Add(Item("★  "+item,()=>apply(item,S.SpeechTemplates[item])));
                    }
                    Pop(button,menu);
                };
                templateBar.Children.Add(button);
            };
            redrawTemplates();
            Add(panel,Pair(Btn("Save template",()=>{
                if(String.IsNullOrWhiteSpace(text.Text)){Message("Enter text to synthesize.");return;}
                Prompt("Save template","Template name",current??"",name=>{
                    if(S.SpeechTemplates.ContainsKey(name)&&!Confirm("Replace template “"+name+"”?"))return;
                    if(!app.SaveSpeechTemplate(name,new SpeechTemplate{Text=text.Text,Voice=voice,Rate=rate}))return;
                    current=name;redrawTemplates();
                });
            }),remove));
            Section(panel,"Pronunciation");
            Add(panel,Note("Replace whole words or phrases in speech. Your saved transcript keeps the original spelling. These rules apply to all speech templates.",Muted,12),6);
            var word=Entry("","Written word");word.MaxLength=64;
            var read=Entry("","Say instead");read.MaxLength=120;
            Add(panel,Pair(Labeled("Written word",Field(word)),Labeled("Say instead",Field(read))));
            var rules=Col();Action drawRules=null;
            drawRules=()=>{
                rules.Children.Clear();
                foreach(var k in S.Pronunciations.Keys.OrderBy(x=>x))
                {
                    string key=k;
                    var wipe=Btn("",()=>{if(app.SavePronunciation(key,null))drawRules();},"close",Clear,Muted,"Remove "+key);
                    Add(rules,Split(Loc.Raw(key+"   →   "+S.Pronunciations[key],13),wipe),3);
                }
            };
            Add(panel,Btn("Save pronunciation",()=>{
                string from=word.Text.Trim(),to=read.Text.Trim();
                if(from==""||to==""||from.IndexOfAny(new[]{'{','}'})>=0||to.IndexOfAny(new[]{'{','}'})>=0)
                {Message("Enter both spellings without braces.");return;}
                if(!app.SavePronunciation(from,to))return;
                word.Clear();read.Clear();drawRules();
            },"plus"));Add(panel,rules);drawRules();
            bool busy=false,closed=false,ownsPreview=false;
            long playback=-1;
            CancellationTokenSource cancellation=null;
            var preview=Btn("Preview",null,"phones",LilacDim,Lilac);
            var save=Btn("Create pad",null,"plus",Mint,MintInk);
            Action update=()=>{
                panel.IsEnabled=!busy;save.IsEnabled=!busy;
                bool stop=busy||ownsPreview&&Live.Preview;
                Look(preview,stop?"Stop":"Preview",stop?"stop":"phones",LilacDim,Lilac);
            };
            Func<bool,Task> run=async local=>{
                if(busy){cancellation?.Cancel();return;}
                if(local&&ownsPreview&&playback==app.SpeechEpoch&&Live.Preview){app.StopPreview();ownsPreview=false;update();return;}
                if(local&&!Live.Attached){Message("Connect a monitor to hear the private preview.");return;}
                string message;
                try{message=SpeechText.Fill(text.Text,values);}
                catch(ArgumentException error){Message(error.Message);return;}
                busy=true;update();state.Text="Rendering speech";state.Foreground=B(Lilac);
                long epoch=app.SpeechEpoch;
                using(var cancel=new CancellationTokenSource())
                {
                    cancellation=cancel;
                    try{
                        var draft=await app.RenderSpeech(message,voice,rate,cancel.Token);
                        if(closed||cancel.IsCancellationRequested)return;
                        if(local){
                            if(epoch!=app.SpeechEpoch){state.Text="Cancelled.";return;}
                            var start=app.PreviewCaller(draft);
                            playback=app.SpeechEpoch;ownsPreview=playback!=epoch;
                            await start;
                            if((cancel.IsCancellationRequested||closed)&&playback==app.SpeechEpoch)app.StopPreview();
                            state.Text="Ready";state.Foreground=B(Mint);
                        }else{
                            preview.IsEnabled=false;
                            if(await app.SaveCaller(draft)!=null&&!closed)ClosePanel();
                        }
                    }catch(OperationCanceledException){}
                    catch(Exception ex){if(!closed){state.Text=ex.GetBaseException().Message;state.Foreground=B(Red);Message(state.Text);}}
                    finally{
                        busy=false;cancellation=null;
                        if(!closed){preview.IsEnabled=true;if(cancel.IsCancellationRequested)state.Text="Cancelled.";update();}
                    }
                }
            };
            preview.Click+=async(s,e)=>await run(true);
            save.Click+=async(s,e)=>await run(false);
            Footer(Pair(preview,save));
            int lastVoiceCount=app.SpeechVoices.Count;bool lastPlaying=false;
            panelTick=()=>{
                if(lastVoiceCount!=app.SpeechVoices.Count){lastVoiceCount=app.SpeechVoices.Count;redrawVoice();}
                if(ownsPreview&&playback!=app.SpeechEpoch)ownsPreview=false;
                bool playing=Live.Preview&&ownsPreview;
                if(playing!=lastPlaying){lastPlaying=playing;if(!playing)ownsPreview=false;update();}
            };
            panelCleanup=()=>{closed=true;cancellation?.Cancel();if(ownsPreview&&playback==app.SpeechEpoch)app.StopPreview();};
            text.Focus();
        }
    }
}
