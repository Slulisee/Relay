using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        CancellationTokenSource shareRender;
        void CancelShareRender()=>shareRender?.Cancel();
        internal int PreviewShare(PackPlan plan,int index){
            if(!State.Attached||connecting||RouteKey()!=connectedRoute){
                Message("Connect a monitor to hear the private preview.");return 0;
            }
            StopPreview();
            int me=NewPlayToken();
            previewToken=me;
            RenderPreview(plan,index,me);
            return me;
        }
        async void RenderPreview(PackPlan plan,int index,int me){
            // Caller and share previews use the same private slot. LOAD and
            // PLAY are serialized, and the previous owner cannot start a send.
            const int key=999999998;
            int generation=revision,seq=++previewSeq;
            using(var owner=new CancellationTokenSource()){
                shareRender=owner;
                var cancel=owner.Token;
                bool Current()=>!closing&&!connecting&&!cancel.IsCancellationRequested&&
                    State.Attached&&RouteKey()==connectedRoute&&generation==revision&&seq==previewSeq&&previewToken==me;
                // Recover interrupted previews at startup if the dispatcher exits before finally.
                string file=CheckFile(".f32");
                try{
                    var item=plan.SharedPad(index,false);
                    item.Id=key;
                    var source=plan.Pads[index].Clone();
                    // Don't block loading a live sound while decoding the preview.
                    await Task.Run(()=>{
                        using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            if(media.WriteSelection(source,output,false,null,cancel)!=plan.FramesAt(index))
                                throw new InvalidDataException("Check the trim and length of this sound.");
                    },cancel);
                    if(!Current())return;
                    await loading.WaitAsync(cancel);
                    try{
                        if(!Current())return;
                        await loader.Send("LOAD",key,file);
                        if(!Current())return;
                        await engine.Send("PLAY",key,me,1,0,1,0,0,0,0,0,0,1);
                        if(!Current()){await Send("RELEASE",me);return;}
                        entries[me]=new Instance{Pad=item,Token=me,Preview=true,Time=time.ElapsedMilliseconds};
                    }finally{loading.Release();}
                }catch(OperationCanceledException)when(cancel.IsCancellationRequested){}
                catch(Exception e){if(Current())Message(e.GetBaseException().Message);}
                finally{
                    if(shareRender==owner)shareRender=null;
                    if(previewToken==me&&!entries.ContainsKey(me))previewToken=0;
                    try{File.Delete(file);}
                    catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){if(!closing)Message(e.Message);}
                    if(!closing)Meters?.Invoke();
                }
            }
        }
    }
}
