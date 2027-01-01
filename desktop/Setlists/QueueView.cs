using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    internal static partial class Loc
    {
        const string QueueTable=@"Up next|Als Nächstes|À suivre|A continuación
Next sound|Nächster Sound|Son suivant|Siguiente sonido
Saved tracks|Gespeicherte Titel|Pistes enregistrées|Pistas guardadas
Remove from queue|Aus Warteschlange entfernen|Retirer de la file|Quitar de la cola
The setlist is ending.|Die Setliste endet gerade.|La liste se termine.|La lista está terminando.
{0} more in this setlist|{0} weitere in dieser Setliste|Encore {0} dans cette liste|Quedan {0} más en esta lista";
    }

    // Display pending requests inline with the actual scheduled draws. Keep
    // controls attached to occurrences, never the pad ID or a shifting index.
    internal sealed class SetlistQueueView
    {
        sealed class LineItem
        {
            internal Grid View;
            internal TextBlock Number;
            internal Button Earlier,Later,Remove;
            internal string Name;
        }
        readonly Controller app;
        readonly Func<int,string> name;
        readonly StackPanel rows=Col();
        readonly TextBlock more=T("",12,Muted);
        readonly Button clear;
        readonly Dictionary<SetCue,LineItem> cache=new Dictionary<SetCue,LineItem>();
        int revision=-1;
        string language;
        internal readonly StackPanel View;
        internal SetlistQueueView(Controller controller,Func<int,string> padName)
        {
            app=controller;name=padName;
            clear=Btn("Clear queue",app.ClearNext,null,Clear,Muted);
            clear.Height=34;clear.Padding=new Thickness(7,0,7,0);
            var header=Split(T("Up next",15,Ink,true),clear);
            header.MinHeight=34;
            View=Col(header,rows,Space(more,28,5));
        }
        static void Identify(Button button,string title,string label)
        {
            string action=Loc.Text(title)+" · "+label;
            Loc.RawAction(button,action,action);
        }
        LineItem Make(SetCue cue)
        {
            var item=new LineItem{Name=name(cue.Id),Number=Loc.Raw("",12,Muted,true)};
            var title=Loc.Raw(item.Name,14,Ink,true);
            title.ToolTip=item.Name;
            item.View=Columns(28,-1,0);item.View.MinHeight=31;
            Put(item.View,item.Number);Put(item.View,title,1);
            if(cue.Role=="Queue")
            {
                item.Earlier=Btn("",()=>app.MoveQueued(cue,-1),"down",Clear,Ink);
                var up=(FrameworkElement)item.Earlier.Content;
                up.RenderTransformOrigin=new Point(.5,.5);up.RenderTransform=new RotateTransform(180);
                item.Later=Btn("",()=>app.MoveQueued(cue,1),"down",Clear,Ink);
                item.Remove=Btn("",()=>app.RemoveQueued(cue),"close",Clear,Muted);
                Put(item.View,Row(item.Earlier,item.Later,item.Remove),2);
            }
            else
            {
                string role=Loc.Text(cue.Role)+(cue.Loops>1?" ×"+cue.Loops:"");
                Put(item.View,Space(Loc.Raw(role,12,Muted),8),2);
            }
            return item;
        }
        internal void Update()
        {
            if(revision==app.SetlistOrderRevision&&language==Loc.Current)return;
            revision=app.SetlistOrderRevision;
            if(language!=Loc.Current){language=Loc.Current;rows.Children.Clear();cache.Clear();}
            // Four planned draws plus all requests (at most 32). Reuse rows as
            // the list advances so a pending button keeps its keyboard focus.
            var visible=app.UpcomingSetlist().Take(app.QueueSize+4).ToList();
            Ui.Show(View,visible.Count>0);
            Ui.Show(clear,app.QueueSize>0);
            int hidden=app.UpcomingCount-visible.Count;
            Ui.Show(more,hidden>0);more.Text=hidden+" more in this setlist";
            foreach(var old in cache.Keys.Where(c=>!visible.Contains(c)).ToList()){
                rows.Children.Remove(cache[old].View);cache.Remove(old);
            }
            int position=0,request=0;
            foreach(var cue in visible)
            {
                LineItem item;
                if(!cache.TryGetValue(cue,out item))cache[cue]=item=Make(cue);
                bool moved=rows.Children.IndexOf(item.View)!=position;
                bool earlier=item.Earlier?.IsKeyboardFocused==true,later=item.Later?.IsKeyboardFocused==true;
                if(moved){
                    rows.Children.Remove(item.View);rows.Children.Insert(position,item.View);
                }
                item.Number.Text=(++position).ToString("00");
                item.Number.Foreground=B(position==1?Mint:Muted);
                if(item.Remove==null)continue;
                item.Earlier.IsEnabled=request>0;
                item.Later.IsEnabled=++request<app.QueueSize;
                string label=item.Number.Text+" · "+item.Name;
                Identify(item.Earlier,"Move earlier",label);
                Identify(item.Later,"Move later",label);
                Identify(item.Remove,"Remove from queue",label);
                if(earlier||later){
                    var target=earlier?item.Earlier:item.Later;
                    if(!target.IsEnabled)target=earlier?item.Later:item.Earlier;
                    if(target.IsEnabled&&!target.IsKeyboardFocused)target.Focus();
                }
            }
        }
    }
}
