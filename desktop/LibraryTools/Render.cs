using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Collections.Generic;
using static Relay.Ui;

namespace Relay
{
    public partial class Controller
    {
        static string ExportName(int index,Pad p){
            var invalid=Path.GetInvalidFileNameChars();
            var clean=new string(p.Name.Select(ch=>invalid.Contains(ch)?'_':ch).Take(65).ToArray()).TrimEnd(' ','.');
            return index.ToString("D3")+" - "+clean+".wav";
        }
        internal string[] RenderBatch(IList<Pad> pads,string target){
            if(pads.Count==0||pads.Count>5000)throw new IOException("Select between 1 and 5,000 sounds.");
            if(Below(target,Root)||Settings.WatchedFolders.Any(f=>Below(target,f.Folder)))
                throw new IOException("Choose a folder outside the library and watched folders.");
            string parent=CanonicalFolder(target),id=Guid.NewGuid().ToString("N").Substring(0,8);
            string staging=Path.Combine(parent,".relay-temp-"+id);
            string ready=Path.Combine(parent,"Relay "+DateTime.Now.ToString("yyyy-MM-dd HHmmss")+" "+id);
            var paths=new List<string>();
            Directory.CreateDirectory(staging);
            try{
                foreach(var p in pads){
                    Offline.Checkpoint();
                    var path=Path.Combine(staging,ExportName(paths.Count+1,p));
                    media.Export(p,path,Offline);paths.Add(path);
                }
                Offline.Checkpoint();
                Directory.Move(staging,ready);
                return paths.Select(x=>Path.Combine(ready,Path.GetFileName(x))).ToArray();
            }finally{
                if(Directory.Exists(staging)){
                    foreach(string x in paths)if(File.Exists(x))File.Delete(x);
                    Directory.Delete(staging,false);
                }
            }
        }
        public void ExportBatch(List<Pad> pads,string target){
            var copies=pads.Select(x=>x.Clone()).ToList();
            Job("Export WAV files",async ()=>{
                var clips=await Offline.Track(Task.Run(()=>RenderBatch(copies,target)));
                Message(clips.Length+" WAV · "+Path.GetDirectoryName(clips[0]));
            });
        }
        internal void RenderDrag(Pad p,Action<string> prepared){
            var clip=p.Clone();
            Job("Prepare WAV drag",async ()=>{
                string path=Path.Combine(media.Work,"Drag-"+Guid.NewGuid().ToString("N").Substring(0,8)+"-"+ExportName(1,clip));
                await Task.Run(()=>media.Export(clip,path));
                if(closing){File.Delete(path);return;}
                prepared(path);
            });
        }
    }

    public sealed partial class MainWindow
    {
        void ExportMany(List<Pad> pads){
            using(var f=new System.Windows.Forms.FolderBrowserDialog{Description=Loc.Text("Export WAV files"),ShowNewFolderButton=true})
                if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK)app.ExportBatch(pads,f.SelectedPath);
        }
        void PrepareDrag(Pad p){
            var panel=PanelView("Prepare WAV drag");
            Add(panel,Loc.Raw(p.Name,16,Ink,true),0);
            var cue=Note("Prepare WAV drag");Add(panel,cue);
            bool closed=false,dragging=false;string path=null;
            Action cleanup=()=>{
                if(path!=null&&!dragging){
                    try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            };
            panelCleanup=()=>{closed=true;cleanup();};
            app.RenderDrag(p,file=>{
                path=file;
                if(closed){cleanup();return;}
                cue.Text="Drag WAV to another app";
                var target=Btn(p.Name,null,"wave",Ink,Bg,"Drag WAV to another app");
                target.Height=86;
                target.PreviewMouseLeftButtonDown+=(s,e)=>{
                    if(dragging)return;
                    var item=new DataObject(DataFormats.FileDrop,new[]{file});
                    item.SetData("Relay.FromLibrary",true);
                    dragging=true;e.Handled=true;
                    try{DragDrop.DoDragDrop(target,item,DragDropEffects.Copy);}
                    catch(Exception ex){Message(ex.Message);}
                    finally{dragging=false;if(closed)cleanup();}
                };
                Add(panel,target);Add(panel,Btn("Export clip…",()=>ExportClip(p)));
            });
        }
    }
}
