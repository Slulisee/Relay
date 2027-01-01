using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // One writer on the dispatcher. No timers or thread-pool wakeups while parked.
    // Playback, loading the next pad and the audio callback never enter this gate.
    internal sealed class OfflineWork
    {
        volatile TaskCompletionSource<bool> resume;
        volatile bool closed;
        internal bool Paused=>resume!=null;
        internal void SetPaused(bool value){
            if(closed||value==Paused)return;
            if(value)resume=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            else Release();
        }
        void Release(){
            var waiting=resume;
            resume=null;
            waiting?.TrySetResult(true);
        }
        internal void Close(){closed=true;Release();}

        // File publication is serialized by Controller.Job. The last worker
        // owns its staging cleanup even after the dispatcher has stopped.
        Task writer;
        internal T Track<T>(T task) where T:Task{writer=task;return task;}
        internal void Drain(){
            if(writer==null||writer.IsCompleted)return;
            try{writer.Wait(2500);}catch(AggregateException){}
        }

        // Workers only. Recheck after a rapid switch between two applications.
        internal void Checkpoint(CancellationToken cancel=default(CancellationToken)){
            for(;;){
                var pending=resume;
                cancel.ThrowIfCancellationRequested();
                if(closed)throw new OperationCanceledException();
                if(pending==null)return;
                pending.Task.Wait(cancel);
            }
        }
        internal async Task Ready(CancellationToken cancel=default){
            for(;;){
                var pending=resume;
                cancel.ThrowIfCancellationRequested();
                if(closed)throw new OperationCanceledException();
                if(pending==null)return;
                if(!cancel.CanBeCanceled){await pending.Task;continue;}
                var cancelled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using(cancel.Register(()=>cancelled.TrySetResult(true)))
                    await Task.WhenAny(pending.Task,cancelled.Task);
            }
        }

        // Windows recognizers do not expose a resumable partial transcript.
        // On interruption discard just this attempt. Never publish partial words
        // or duplicate samples. A stop request wins over any pending restart.
        sealed class Interrupted : Exception {}
        internal T Speech<T>(CancellationToken cancel,Func<T> run){
            for(;;){
                Checkpoint(cancel);
                try{return run();}
                catch(Interrupted){}
            }
        }
        internal void AwaitSpeech(Task completion,int milliseconds,CancellationToken cancel,string timeout){
            var timer=Stopwatch.StartNew();
            while(!completion.Wait(75,cancel)){
                if(closed)throw new OperationCanceledException();
                if(Paused)throw new Interrupted();
                if(timer.ElapsedMilliseconds>=milliseconds)throw new TimeoutException(timeout);
            }
            Checkpoint(cancel);
        }
    }

    public partial class Controller
    {
        internal readonly OfflineWork Offline=new OfflineWork();
        bool profileActive;
        internal bool ProfileActive{
            get{return profileActive;}
            set{profileActive=value;ApplyWorkPolicy();}
        }
        internal string MatchProfile(string exe){
            string board=null;
            if(exe!=null)foreach(var pair in Settings.AppBoards)
                if(String.Equals(pair.Key,exe,StringComparison.OrdinalIgnoreCase)){board=pair.Value;break;}
            ProfileActive=board!=null;
            return board;
        }
        internal void FollowProfile(string exe,Action cancelHeld){
            var board=MatchProfile(exe);
            if(board!=null&&board!=Board){cancelHeld();SetBoard(board);}
        }
        internal void ApplyWorkPolicy(){
            bool pause=Settings.PauseDuringGames&&ProfileActive;
            if(closing||Offline.Paused==pause)return;
            Offline.SetPaused(pause);
            db?.PausePadView(pause);
            Preload();
            Meters?.Invoke();
        }
        internal bool SetProfilePause(bool pause){
            bool previous=Settings.PauseDuringGames;
            Settings.PauseDuringGames=pause;
            try{SaveSettings(true);}
            catch(Exception e){Settings.PauseDuringGames=previous;Message(e.Message);return false;}
            ApplyWorkPolicy();return true;
        }
    }
}
