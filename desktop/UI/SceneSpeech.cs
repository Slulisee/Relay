using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    // A spoken line becomes ordinary, reviewable pad audio before a scene can
    // use it. A cue never evaluates a template or starts a speech engine live.
    public sealed partial class MainWindow
    {
        sealed class SceneSpeech : IDisposable
        {
            readonly MainWindow window;
            readonly StackPanel inputs=Col();
            readonly TextBlock status=Note("",Muted,12);
            readonly Button preview;
            readonly Dictionary<string,TextBox> fields=new Dictionary<string,TextBox>(StringComparer.OrdinalIgnoreCase);
            readonly Button chooser;
            readonly TextBlock script=Loc.Raw("",14,Ink);
            SpeechTemplate selected;
            CancellationTokenSource job;
            bool closed;
            long previewEpoch=-1;
            Controller App=>window.app;
            internal bool Busy=>job!=null;
            internal void Cancel(){job?.Cancel();}
            internal SceneSpeech(MainWindow owner,StackPanel box,Action back)
            {
                window=owner;
                chooser=Btn("",Choose,"down",Bg,Ink,"Choose template");
                chooser.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                chooser.Padding=new Thickness(10,0,10,0);
                preview=Btn("Preview",async()=>await Render(false),"phones",LilacDim,Lilac);
                script.TextWrapping=TextWrapping.Wrap;
                script.MaxHeight=90;
                window.Add(box,window.Labeled("Choose template",chooser),0);
                window.Add(box,script,7);
                window.Add(box,inputs,0);
                window.Add(box,Pair(preview,Btn("Use a pad",back)),8);
                window.Add(box,status,4);
                LiveRegion(status);
                window.Add(box,Note("Adding the cue also saves a pad with the filled text. It stays in your library if you discard the scene.",Muted,12),4);
                var first=Templates().First();
                Select(first.Key,first.Value);
            }
            IEnumerable<KeyValuePair<string,SpeechTemplate>> Templates(){
                if(window.S.SpeechTemplates!=null){
                    foreach(var item in window.S.SpeechTemplates.OrderBy(t=>t.Key)){
                        if(!String.IsNullOrWhiteSpace(item.Value?.Text))
                            yield return new KeyValuePair<string,SpeechTemplate>("★  "+item.Key,item.Value);
                    }
                }
                yield return new KeyValuePair<string,SpeechTemplate>(Loc.Text("Welcome"),new SpeechTemplate{Text=Loc.Text("Welcome, {name}!")});
                yield return new KeyValuePair<string,SpeechTemplate>(Loc.Text("Be right back"),new SpeechTemplate{Text=Loc.Text("Back in {minutes} minutes.")});
            }
            void Choose(){
                Pop(chooser,Templates().Select(pair=>Item(pair.Key,()=>Select(pair.Key,pair.Value))).ToList());
            }
            void Select(string name,SpeechTemplate template){
                if(closed||Busy)return;
                StopOwnPreview();
                selected=template;
                chooser.Content=Split(Loc.Raw(name,13,Ink,true),Space(Icon("down",Muted,15),6));
                Loc.RawAction(chooser,Loc.Text("Choose template")+" · "+name,name);
                script.Text=template.Text;script.ToolTip=template.Text;
                inputs.Children.Clear();fields.Clear();status.Text="";
                foreach(var field in SpeechText.Fields(template.Text).Take(8)){
                    var entry=Entry("",field);entry.MaxLength=240;
                    Loc.RawAction(entry,field,"{"+field+"}");
                    fields.Add(field,entry);
                    window.Add(inputs,Split(Field(entry),Space(Loc.Raw("{"+field+"}",13,Lilac,true),8)),6);
                }
                Tick();
            }
            void StopOwnPreview(){
                if(previewEpoch==App.SpeechEpoch)App.StopPreview();
                previewEpoch=-1;
            }
            bool showingStop;
            internal void Tick(){
                if(closed)return;
                bool stop=Busy||previewEpoch==App.SpeechEpoch&&App.State.Preview;
                if(stop==showingStop)return;
                showingStop=stop;
                Look(preview,stop?"Stop":"Preview",stop?"stop":"phones",LilacDim,Lilac);
            }
            void Report(string message,string color){
                if(closed)return;
                status.Foreground=B(color);status.Text=message;Announce(status);
            }
            internal async Task<Pad> Render(bool save,Action writing=null){
                if(closed)return null;
                if(Busy){if(!save)job.Cancel();return null;}
                if(!save&&previewEpoch==App.SpeechEpoch&&App.State.Preview){
                    StopOwnPreview();Tick();return null;
                }
                if(!save&&!App.State.Attached){Report("Connect a monitor to hear the private preview.",Gold);return null;}
                StopOwnPreview();
                var epoch=App.SpeechEpoch;
                using(var token=new CancellationTokenSource()){
                    try{
                        var values=fields.ToDictionary(pair=>pair.Key,pair=>pair.Value.Text,StringComparer.OrdinalIgnoreCase);
                        var line=SpeechText.Fill(selected.Text,values);
                        job=token;
                        chooser.IsEnabled=inputs.IsEnabled=false;Tick();
                        Report("Rendering speech",Lilac);
                        var result=await App.RenderSpeech(line,selected.Voice,selected.Rate,token.Token);
                        token.Token.ThrowIfCancellationRequested();
                        if(closed)return null;
                        if(save){
                            writing?.Invoke();
                            var pad=await App.SaveCaller(result);
                            if(pad==null)Report("Could not save this spoken line.",Red);
                            return closed?null:pad;
                        }
                        if(epoch!=App.SpeechEpoch){Report("Cancelled.",Muted);return null;}
                        var playing=App.PreviewCaller(result);
                        previewEpoch=App.SpeechEpoch==epoch?-1:App.SpeechEpoch;
                        await playing;
                        if(closed||token.IsCancellationRequested)StopOwnPreview();
                        else Report("Ready",Mint);
                    }catch(OperationCanceledException){Report("Cancelled.",Muted);}
                    catch(Exception error){Report(error.GetBaseException().Message,Red);}
                    finally{
                        job=null;
                        if(!closed){chooser.IsEnabled=inputs.IsEnabled=true;Tick();}
                    }
                }
                return null;
            }
            public void Dispose(){
                closed=true;job?.Cancel();StopOwnPreview();
            }
        }
    }

    internal static partial class Loc
    {
        static IEnumerable<string> SpokenCueTables(){
            yield return @"Use speech template|Sprachvorlage nutzen|Utiliser un modèle vocal|Usar plantilla de voz
Cancel speech|Ansage abbrechen|Annuler la réplique|Cancelar la frase
Use a pad|Zum Pad|Choisir un son|Usar un sonido
Add spoken cue|Ansage einfügen|Ajouter la réplique|Añadir frase
Replace with speech|Ansage einsetzen|Remplacer par la voix|Usar esta frase
Adding the cue also saves a pad with the filled text. It stays in your library if you discard the scene.|Die Ansage wird mit dem ausgefüllten Text als Pad gespeichert. Das Pad bleibt auch ohne die Szene erhalten.|Cette réplique crée un son avec le texte complété. Le son reste dans la bibliothèque si vous abandonnez la scène.|La frase y el texto completo se guardan como sonido. El sonido sigue en la biblioteca si descartas la escena.
Could not save this spoken line.|Die Ansage konnte nicht gespeichert werden.|Impossible d’enregistrer la réplique.|No se pudo guardar la frase.
Add the spoken cue or choose a pad first.|Füge die Ansage ein oder wähle ein Pad.|Ajoutez la réplique ou choisissez un son.|Añade la frase o elige un sonido.";
        }
    }
}
