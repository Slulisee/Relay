using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        readonly Canvas grid=new Canvas();
        ScrollViewer viewport;
        List<Pad> hits=new List<Pad>();
        readonly Dictionary<int,Card> cells=new Dictionary<int,Card>();
        readonly Dictionary<int,Card> spare=new Dictionary<int,Card>();
        string previousQuery="",previousDesign="";
        readonly Dictionary<Key,Action> held=new Dictionary<Key,Action>();
        int selected=-1,columns=4;
        double cellHeight=128,cellWidth=180;
        bool rebuilding;
        readonly string[] special={"All sounds","Starred","Recent"};
        Button boardMenu;
        int searchRevision,lastTextCollection=GC.CollectionCount(0);
        bool cleaningText,composingText,searchClosed;
        void SearchEdited(Action releaseUnused)
        {
            if(searchClosed||Dispatcher.HasShutdownStarted)return;
            int revision=++searchRevision;
            filtering.Stop();
            int collection=GC.CollectionCount(0);
            if(!cleaningText&&!composingText&&collection!=lastTextCollection){
                // In a burst, WPF's next TextStore.OnSelectionChanged can wait
                // for COM wrappers that were queued by the previous collection.
                // Let the CLR release only unused wrappers on this STA before
                // that selection notification. Releasing COM may reenter us.
                lastTextCollection=collection;
                cleaningText=true;
                try{releaseUnused();}
                catch(COMException){/* Optional cleanup must never prevent search. */}
                finally{cleaningText=false;}
            }
            // A nested edit owns the pending timer. A closed window owns none.
            if(searchClosed||Dispatcher.HasShutdownStarted||revision!=searchRevision)return;
            Ui.Show(placeholder,find.Text.Length==0);Ui.Show(clear,find.Text.Length>0);
            filtering.Start();
        }
        void BuildBoard()
        {
            var toolbar=Columns(0,-1,0);
            boardBtn=Btn("",ChooseBoard,"board",Clear,Ink,"Choose board");
            boardBtn.Height=44;boardBtn.Padding=new Thickness(0);
            soundCount=T("",12,Soft,true);
            boardMenu=Btn("",BoardActions,"more",Clear,Muted,"Boards, library and tools");
            Put(toolbar,Row(boardBtn,Space(soundCount,6),boardMenu));
            var search=Columns(0,-1,0);
            Put(search,Space(Icon("search",Soft,17),12,0,9));
            placeholder=Put(search,T("Find sounds  ·  Ctrl+K",14,Soft),1);
            placeholder.IsHitTestVisible=false;
            find=Entry("","Search all sounds");
            Loc.Tip(find,"Search all boards by sound, tag:radio, key:F8, board:FX, loop:true or <3s");
            Put(search,find,1);
            clear=Put(search,Btn("",()=>{find.Clear();find.Focus();},"close",Clear,Muted,"Clear search"),2);
            Ui.Show(clear,false);
            var border=Box(search,Sheet,0,6,Line);border.Height=42;
            border.MaxWidth=520;
            find.IsKeyboardFocusWithinChanged+=(s,e)=>border.BorderBrush=B(find.IsKeyboardFocusWithin?Mint:Line);
            TextCompositionManager.AddPreviewTextInputStartHandler(find,(s,e)=>composingText=true);
            TextCompositionManager.AddPreviewTextInputHandler(find,(s,e)=>composingText=false);
            find.LostKeyboardFocus+=(s,e)=>composingText=false;
            Action releaseUnused=Marshal.CleanupUnusedObjectsInCurrentContext;
            find.TextChanged+=(s,e)=>SearchEdited(releaseUnused);
            Closed+=(s,e)=>searchClosed=true;
            Put(toolbar,Space(border,6,0,10),1);
            star=Btn("",()=>SelectBoard(app.Board=="Starred"?"All sounds":"Starred"),"star",Tile,Muted,"Starred sounds");
            undo=Btn("",app.Undo,"undo",Tile,Muted,"Undo last library change  ·  Ctrl+Z");
            shuffle=Btn("",()=>{if(CanSend())app.RandomPad();},"shuffle",Tile,Muted,"Random pad from current board");
            speech=Btn("",OpenSpeech,"speech",Tile,Muted,"Text to speech");
            record=Btn("",()=>{
                if(app.AppReplayActive)OpenCapture();
                else if(Live.Loopback)app.StopLoopback(true);
                else if(Live.Recording)app.Capture();
                else OpenCapture();
            },"record",Tile,Muted,"Capture, replay or record a mic clip");
            hotkeys=Btn("",OpenHotkeys,"tune",Tile,Muted,"Global hotkeys and app profiles");
            selectPads=Btn("",()=>SelectionMode(!selecting),"check",Tile,Muted,"Select multiple pads  ·  Ctrl+click");
            add=Btn("Import",ImportFiles,"plus",Ink,Bg,"Import files or drop a folder");
            Put(toolbar,Row(star,Space(selectPads,5),Space(undo,5),Space(shuffle,5),Space(speech,5),Space(record,5),Space(hotkeys,5),Space(add,8)),2);
            tools=Box(toolbar,Bg,0,0);tools.Padding=new Thickness(25,16,25,14);
            Ui.Dock(chrome,tools);
            BuildSelectionBar();
            viewport=new ScrollViewer{ Content=grid, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false };
            viewport.ScrollChanged+=(s,e)=>{if(e.ViewportHeightChange!=0||e.ViewportWidthChange!=0) LayoutBoard();else Realize();};
            viewport.SizeChanged+=(s,e)=>LayoutBoard();
            Put(body,viewport);
            Ui.Dock(chrome,body);
        }
        void SelectBoard(string name)
        {
            find.Clear();filtering.Stop();app.SetBoard(name);RefreshBoard(true);
        }
        void ChooseBoard()
        {
            var options=new List<Tuple<string,Action>>();
            foreach(string page in special.Concat(app.BoardViews()).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string name=page; options.Add(Item((page==app.Board?"✓  ":"     ")+name,()=>SelectBoard(name)));
            }
            options.Add(null);options.Add(Item("+   New board",()=>BoardName(false)));
            Pop(boardBtn,options);
        }
        void BoardActions()
        {
            var actions=new List<Tuple<string,Action>> {
                Item("New board",()=>BoardName(false)), Item("All sounds",()=>SelectBoard("All sounds")),
                Item("Starred",()=>SelectBoard("Starred")),Item("Recent",()=>SelectBoard("Recent")),
                Item("Library tools",OpenLibrary),Item("Now playing",OpenPlaying),Item("Select multiple",()=>SelectionMode(true)),Item("Undo last edit",app.Undo),null,
                Item("Import folder…",ImportFolder),Item("Import pack…",ImportPack),Item("Export pack…",ExportPack),
                Item("Paste copied files",PasteFiles),null,
                Item("Setlists",OpenSetlists),Item("Scenes",OpenScenes),Item("Capture and replay",OpenCapture),
                Item("Voice studio",OpenStudio),Item("Preferences",OpenSettings),Item("Quick guide",OpenGuide)
            };
            if(!String.IsNullOrWhiteSpace(find.Text))actions.Insert(0,Item("Save search",()=>SaveQuery(find.Text)));
            if(app.Boards.Contains(app.Board))
            {
                string current=app.Board;
                actions.Add(null);
                actions.Add(Item("Rename board…",()=>BoardName(true)));
                actions.Add(Item("Remove board…",()=>{if(Confirm("Remove "+current+" and its pads from the library?"))app.DeleteBoard(current);}));
            }
            Pop(boardMenu,actions);
        }
        void BoardName(bool rename)
        {
            string from=app.Board;
            Prompt(rename?"Rename board":"New board","Board name",rename?from:"",n=>{
                if(special.Concat(app.BoardViews()).Any(b=>String.Equals(b,n,StringComparison.OrdinalIgnoreCase)&&(!rename||b!=from))){Message("That board name is already in use.");return;}
                if(rename)app.RenameBoard(from,n);else app.SaveBoard(n);
                find.Clear();RefreshBoard(true);
            });
        }
        void RefreshBoard(bool reset)
        {
            if(viewport==null)return;
            SyncRail();
            int id=selected>=0&&selected<hits.Count?hits[selected].Id:-1;
            string query=find.Text??"";
            string design=string.Join("|",compact,S.PadDesign,S.PadDensity,S.Theme,S.Accent,S.Language,SystemParameters.HighContrast);
            bool typing=previousQuery!=query&&previousDesign==design&&previousBoard==app.Board;
            previousQuery=query;previousDesign=design;
            var matches=app.Search(query);
            // Filtered search returns a fresh ranked list. Keep the unfiltered
            // board snapshot independent of the mutable library.
            var results=query.Length>0&&matches is List<Pad>&&matches!=app.Pads?(List<Pad>)matches:matches.ToList();
            if(compact)results=results.OrderByDescending(x=>x.Favorite).Take(4).ToList();
            if(previousBoard!=app.Board||reset)
            {
                reset=true;previousBoard=app.Board;viewport.ScrollToTop();
                if(!typing){
                    var label=Columns(-1,0);
                    var title=special.Contains(app.Board)?T(app.Board,23,Ink,true):Loc.Raw(app.Board,23,Ink,true);
                    title.FontWeight=FontWeights.Bold;
                    Put(label,title);Put(label,Space(Icon("down",Muted,16),8),1);
                    boardBtn.Content=label;Ui.Name(boardBtn,"Board "+app.Board);
                    Look(star,"","star",app.Board=="Starred"?GoldDim:Tile,app.Board=="Starred"?Gold:Muted);
                }
            }
            soundCount.Text=results.Count.ToString("N0",Inv);
            bool same=!reset&&results.Count==hits.Count&&results.Count>0;
            if(same)for(int i=0;i<results.Count;i++)if(hits[i].Id!=results[i].Id){same=false;break;}
            hits=results;
            if(selecting)
            {
                if(reset){marked.Clear();anchor=-1;}
                else marked.IntersectWith(hits.Select(h=>h.Id));
                SelectionStatus();
            }
            selected=reset?-1:hits.FindIndex(x=>x.Id==id);
            if(typing&&!compact){
                foreach(var k in cells.Keys.ToArray()){
                    var c=cells[k];
                    if(c.Pad==null||k>=64||c.Root.IsKeyboardFocusWithin||c.Root.IsMouseCaptureWithin){
                        grid.Children.Remove(c.Root);cells.Remove(k);continue;
                    }
                    if(k<hits.Count){
                        if(c.Pad!=hits[k]||!c.Signature.Matches(hits[k]))BindCard(c,hits[k],k);
                    }
                    else{grid.Children.Remove(c.Root);cells.Remove(k);spare[k]=c;}
                }
            }
            else if(!same){grid.Children.Clear();cells.Clear();spare.Clear();}
            else
            {
                foreach(var k in cells.Keys.ToArray())
                {
                    Card c=cells[k];if(k>=hits.Count||c.Pad==null)continue;
                    if(!c.Signature.Matches(hits[k])){grid.Children.Remove(c.Root);cells.Remove(k);}
                    else c.Pad=hits[k];
                }
            }
            LayoutBoard();
        }
        // Compare the same display metadata without formatting every duration,
        // speed and id into a temporary string each time a search card is reused.
        readonly struct CardSignature
        {
            readonly string name,key,mode,color,hash,tags,board;
            readonly int id,voice,artwork;
            readonly double duration,start,end,speed;
            readonly bool favorite,missing;
            internal CardSignature(Pad p){
                name=p.Name;key=p.Key;mode=p.Mode;color=p.Color;hash=p.Hash;tags=p.Tags;board=p.Board;
                id=p.Id;voice=p.SceneVoice;artwork=p.Artwork;
                duration=p.Duration;start=p.Start;end=p.End;speed=p.Speed;
                favorite=p.Favorite;missing=p.Missing;
            }
            internal bool Matches(Pad p)=>id==p.Id&&name==p.Name&&key==p.Key&&mode==p.Mode&&color==p.Color&&
                favorite==p.Favorite&&duration==p.Duration&&start==p.Start&&end==p.End&&speed==p.Speed&&
                missing==p.Missing&&voice==p.SceneVoice&&tags==p.Tags&&board==p.Board&&artwork==p.Artwork&&hash==p.Hash;
        }
        void LayoutBoard()
        {
            if(viewport==null||rebuilding)return;
            viewport.Margin=compact?new Thickness(7,0,7,4):new Thickness(19,0,17,5);
            double width=viewport.ViewportWidth>1?viewport.ViewportWidth:viewport.ActualWidth;
            if(width<32)return;
            double density=S.PadDensity==0?168:S.PadDensity==2?285:226;
            columns=compact?2:Math.Max(2,Math.Min(8,(int)(width/density)));
            cellWidth=width/columns;
            cellHeight=compact?Math.Max(68,Math.Floor(viewport.ViewportHeight/2)):S.PadDensity==0?124:S.PadDensity==2?216:Math.Max(155,Math.Min(220,Math.Floor(viewport.ViewportHeight/Math.Max(2,Math.Min(Math.Ceiling(hits.Count/(double)columns),Math.Floor(viewport.ViewportHeight/155))))));
            // The large pad style can exceed a short usable area. Keep the
            // label and top actions in view by reducing artwork first.
            if(!compact&&viewport.ViewportHeight>0)
                cellHeight=Math.Min(cellHeight,Math.Max(104,Math.Floor(viewport.ViewportHeight)));
            int count=CardCount();
            int rows=Math.Max(1,(count+columns-1)/columns);
            grid.Height=rows*cellHeight;
            Realize();
        }
        void Realize()
        {
            if(viewport==null||rebuilding||viewport.ViewportWidth<16)return;
            rebuilding=true;
            try
            {
                int first=Math.Max(0,(int)(viewport.VerticalOffset/cellHeight)-1)*columns;
                int count=CardCount();
                // Include one overscan row at each edge, and every partial row.
                int max=Math.Min(count,((int)Math.Ceiling((viewport.VerticalOffset+viewport.ViewportHeight)/cellHeight)+1)*columns);
                foreach(var k in cells.Keys.ToArray())if(k<first||k>=max)
                {
                    grid.Children.Remove(cells[k].Root);cells.Remove(k);
                }
                if(count==0)
                {
                    if(grid.Children.Count==0)
                    {
                        var msg=T("No matches. Try a shorter search or clear the filter.",15,Muted);
                        grid.Children.Add(msg);Canvas.SetTop(msg,25);Canvas.SetLeft(msg,12);
                    }
                    return;
                }
                if(cells.Count==0&&grid.Children.Count>0)grid.Children.Clear();
                for(int i=first;i<max;i++)
                {
                    Card c;
                    if(!cells.TryGetValue(i,out c))
                    {
                        if(i<hits.Count&&spare.TryGetValue(i,out c)){
                            spare.Remove(i);BindCard(c,hits[i],i);
                        }
                        else c=i<hits.Count?BuildCard(hits[i],i):EmptyCard(compact?0:i-hits.Count);
                        cells.Add(i,c);grid.Children.Add(c.Root);
                    }
                    double gap=compact?4:6;
                    c.Root.Width=Math.Max(10,Math.Floor(cellWidth)-2*gap);
                    c.Root.Height=Math.Max(10,cellHeight-2*gap);
                    Canvas.SetLeft(c.Root,(i%columns)*cellWidth+gap);
                    Canvas.SetTop(c.Root,(i/columns)*cellHeight+gap);
                    if(c.Surface!=null){
                        // Keep both rows of labels in view at the compact window minimum.
                        double h=compact?Math.Min(14,cellHeight-59):Math.Min(S.PadDensity==0?36:S.PadDensity==2?92:103,cellHeight-93);
                        c.Surface.Height=h;
                        if(c.Surface.Children[0] is Print) ((Print)c.Surface.Children[0]).Width=Math.Max(0,Math.Min(c.Root.Width-36,h*1.65));
                        if(c.Surface.Children[0] is Waveform) ((Waveform)c.Surface.Children[0]).Height=compact?h:h*.75;
                    }
                    if(c.Duration!=null)ShowCardDetail(c);
                }
                UpdateTiles();
            }
            finally{rebuilding=false;}
        }
        void ShowCardDetail(Card c)
        {
            // An action can replace the duration even when timing is hidden.
            // Keep selection mode devoted to choosing pads.
            Ui.Show(c.Duration,c.HasAction||(!compact&&S.ShowTiming&&cellWidth>158));
        }
        sealed class Card
        {
            public Pad Pad;
            public FrameworkElement Root;
            public Button Body,Cue,Edit;
            public Border Outline,Position;
            public Grid Surface;
            public TextBlock Duration,Name,Key;
            public readonly PadGlyph Star=new PadGlyph(14),Voice=new PadGlyph(14),Loop=new PadGlyph(14);
            public readonly PadGlyph Menu=new PadGlyph(18),Phones=new PadGlyph(18);
            public CardSignature Signature;
            public string Paper,TypeColor,CueIcon,CueInk,TimeText;
            public bool HasAction;
            public int State=-1,Badges=-1,Shape=-1;
            public double Percent=-1;
        }
        int CardCount()
        {
            if(compact)return 4;
            if(!String.IsNullOrEmpty(find.Text))return hits.Count;
            return hits.Count==0?4:hits.Count;
        }
        Card EmptyCard(int action)
        {
            string[] labels={compact?"Add":"Drop files or import","Create effect","Text to speech","Capture & replay"};
            string[] icons={"plus","wave","speech","record"};
            Action[] actions={ImportFiles,OpenEffects,OpenSpeech,OpenCapture};
            var b=Btn("",actions[action],null,Sheet,Soft,labels[action],12);
            var glyph=Icon(icons[action],Muted,21);
            glyph.HorizontalAlignment=HorizontalAlignment.Center;
            b.Content=Col(Space(glyph,0,0,0,8),T(labels[action],14,Muted,true));
            b.Height=Double.NaN;b.BorderBrush=B(Line);
            return new Card{Root=b,Body=b};
        }
        // Search results change much more often than the visual design. Keep the
        // controls and handlers for each viewport position, rebinding every pad
        // label, color, action and accessibility name as one operation.
        void BindCard(Card c,Pad p,int index)
        {
            c.Pad=p;c.Signature=new CardSignature(p);c.State=-1;c.Percent=-1;
            string tint=p.Missing?Red:p.Color;
            bool print=!compact&&S.PadDesign=="Print"&&!SystemParameters.HighContrast;
            string paper=print?Blend(tint,"#FFFFFF",.06):Sheet;
            var rgb=B(paper).Color;
            string black=print?((.299*rgb.R+.587*rgb.G+.114*rgb.B)>145?"#FF191A17":"#FFFEFFFA"):Ink;
            string subtle=print?black:Muted;
            bool recolor=c.TypeColor!=subtle;
            c.Paper=paper;c.TypeColor=subtle;c.Outline.Background=B(paper);
            c.Key.Text=p.Missing?"Missing":!String.IsNullOrEmpty(p.Key)?p.Key:(index+1).ToString("00",Inv);
            c.Name.Foreground=c.Key.Foreground=B(black);
            c.Duration.Foreground=B(subtle);
            int badges=(p.Favorite?1:0)|(p.SceneVoice>=0?2:0)|(p.Mode=="Loop"||p.Mode=="Hold loop"?4:0);
            if(recolor||c.Badges!=badges){
                c.Badges=badges;
                Ui.Show(c.Star,(badges&1)!=0);Ui.Show(c.Voice,(badges&2)!=0);Ui.Show(c.Loop,(badges&4)!=0);
                if((badges&1)!=0)c.Star.Bind("star",subtle);
                if((badges&2)!=0)c.Voice.Bind("wave",subtle);
                if((badges&4)!=0)c.Loop.Bind("loop",subtle);
            }
            double actual=((p.End>p.Start?p.End:p.Duration)-p.Start)/Math.Max(.1,p.Speed);
            c.TimeText=Time(actual);
            int shape=print?Math.Abs((p.Artwork<0?p.Id-1:p.Artwork)%8):-1;
            if(!print||recolor||c.Shape!=shape){
                c.Shape=shape;
                if(print&&c.Surface.Children.Count==1&&c.Surface.Children[0] is Print art)art.Bind(shape,black);
                else {
                    c.Surface.Children.Clear();
                    if(print)c.Surface.Children.Add(new Print(shape,black){HorizontalAlignment=HorizontalAlignment.Left});
                    else if(S.PadDesign!="Plain")c.Surface.Children.Add(new Waveform(p));
                    else c.Surface.Children.Add(new Border{Background=B(p.Color),Height=5,VerticalAlignment=VerticalAlignment.Center});
                }
            }
            if(recolor){c.Edit.Foreground=B(subtle);c.Menu.Bind("more",subtle);}
            string menuLabel=Loc.ActionLabel("Pad menu for {0}",p.Name);
            Loc.RawAction(c.Edit,menuLabel,menuLabel);
        }
        Card BuildCard(Pad p,int index)
        {
            var c=new Card();
            var outer=new Grid();
            c.Outline=Box(outer,Sheet,0,9,Line);c.Root=c.Outline;
            var b=Btn("",null,null,Clear,Ink,null,8);c.Body=b;
            b.Height=Double.NaN;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.VerticalContentAlignment=VerticalAlignment.Stretch;b.Padding=new Thickness(compact?9:14,0,compact?9:14,0);
            var rows=new Grid();
            rows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            rows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            rows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            c.Key=T("",12,Ink,true);c.Key.FontFamily=new FontFamily("Consolas");c.Key.MaxWidth=compact?68:95;
            var tags=Row(c.Key,Space(c.Star,7),Space(c.Voice,6),Space(c.Loop,6));tags.Height=compact?20:25;
            c.Duration=Space(Loc.Raw("",12,Muted,true),7);c.Duration.FontFamily=c.Key.FontFamily;
            c.Name=Loc.Raw("",compact?15:S.PadDensity==0?16:18,Ink,true);
            if(!compact&&S.PadDensity!=0)c.Name.FontWeight=FontWeights.Bold;
            Put(rows,tags);
            c.Surface=new Grid();
            Put(rows,Space(c.Surface,0,compact?2:5,0,compact?2:8),0,1);
            Put(rows,Split(c.Name,c.Duration),0,2);
            b.Content=rows;
            outer.Children.Add(b);
            var cue=Btn("",()=>{selected=index;Preview(c.Pad);},null,Clear,Muted,null,5);
            // Raise only the compact glyph clear of the waveform. The preview
            // button retains its entire 40 DIP hit target.
            c.Cue=cue;cue.Content=Space(c.Phones,0,0,0,compact?9:0);
            cue.HorizontalAlignment=HorizontalAlignment.Right;cue.VerticalAlignment=VerticalAlignment.Top;
            outer.Children.Add(Space(cue,0,compact?0:3,compact?0:4));
            var edit=c.Edit=Btn("",()=>{selected=index;PadMenu(c,c.Edit,false);},null,Clear,Muted,null,5);
            edit.Content=c.Menu;
            edit.HorizontalAlignment=HorizontalAlignment.Right;edit.VerticalAlignment=VerticalAlignment.Top;
            outer.Children.Add(Space(edit,0,3,44));
            Ui.Show(edit,!compact);
            c.Position=new Border{Height=3,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left,Background=B(Mint),CornerRadius=new CornerRadius(1.5),IsHitTestVisible=false,Width=0};
            outer.Children.Add(c.Position);
            BindCard(c,p,index);
            b.GotKeyboardFocus+=(s,e)=>{selected=index;};
            b.PreviewMouseRightButtonUp+=(s,e)=>{selected=index;PadMenu(c,b,true);e.Handled=true;};
            bool moved=false,down=false;
            Action releaseMouse=null;
            DispatcherTimer delay=null;
            void FinishPress(){
                down=false;
                delay?.Stop();delay=null;
                var owned=releaseMouse;releaseMouse=null;
                if(owned!=null){moved=true;owned();}
            }
            Point point=new Point();
            b.PreviewMouseLeftButtonDown+=(s,e)=>{
                FinishPress();
                selected=index;down=true;moved=false;point=e.GetPosition(b);
                if(HoldMode(c.Pad)&&!selecting&&!ModifiedSelection())
                {
                    // Hold actions start after a short drag threshold window. A tap never double-fires.
                    var pressed=c.Pad;
                    delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(85)};
                    delay.Tick+=(o,args)=>{
                        if(delay!=o)return;
                        delay.Stop();delay=null;
                        if(down&&!moved&&c.Pad==pressed&&HoldMode(pressed)&&b.IsMouseCaptured&&
                           Mouse.LeftButton==MouseButtonState.Pressed&&CanSend())
                            releaseMouse=app.PressPad(pressed);
                    };
                    delay.Start();
                }
            };
            b.PreviewMouseMove+=(s,e)=>{
                if(!down||releaseMouse!=null||moved||e.LeftButton!=MouseButtonState.Pressed)return;
                var d=e.GetPosition(b)-point;
                if(Math.Abs(d.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(d.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                moved=true;down=false;
                if(!compact&&!selecting&&!ModifiedSelection()&&String.IsNullOrWhiteSpace(find.Text)&&app.Boards.Contains(app.Board))
                {
                    var drag=new DataObject("Relay.PadId",c.Pad.Id);
                    DragDrop.DoDragDrop(b,drag,DragDropEffects.Move);
                }
            };
            b.PreviewMouseLeftButtonUp+=(s,e)=>FinishPress();
            b.LostMouseCapture+=(s,e)=>FinishPress();
            b.Click+=(s,e)=>{
                if(moved){moved=false;return;}
                if(!compact&&(selecting||ModifiedSelection())){Mark(index,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));return;}
                if(HoldMode(c.Pad))return;
                if(CanSend())app.Play(c.Pad);
            };
            b.AllowDrop=true;
            b.DragOver+=(s,e)=>{if(e.Data.GetDataPresent("Relay.PadId")){e.Effects=DragDropEffects.Move;e.Handled=true;}};
            b.Drop+=(s,e)=>{
                if(!e.Data.GetDataPresent("Relay.PadId"))return;
                int id=(int)e.Data.GetData("Relay.PadId");
                int source=hits.FindIndex(x=>x.Id==id);
                if(source>=0&&source!=index)app.Move(hits[source],index-source);
                e.Handled=true;
            };
            return c;
        }
        void UpdateTiles()
        {
            foreach(var pair in cells)
            {
                var c=pair.Value;if(c.Pad==null)continue;
                var live=app.BoardState(c.Pad.Id);
                bool playing=live.Playing, preview=live.Preview;
                bool picked=selecting&&marked.Contains(c.Pad.Id);
                int pin=S.ReadyPads.Count==0||!app.WantsReady(c.Pad.Id)?0:!c.Pad.Missing&&app.ReadyBytes(c.Pad.Id)>0?2:1;
                int state=(playing?1:0)+(preview?2:0)+(picked?4:0)+(selecting?8:0)+pin*16+(live.Paused?64:live.Mixed?128:0);
                if(c.State!=state)
                {
                    var p=c.Pad;
                    if(pin!=0||(c.State>=0&&(c.State&48)!=0)){
                        string key=p.Missing?Loc.Text("Missing"):!String.IsNullOrEmpty(p.Key)?p.Key:(pair.Key+1).ToString("00",Inv);
                        c.Key.Text=(pin==2?"● ":pin==1?"○ ":"")+key;
                    }
                    c.State=state;
                    string next=PadAction.Key(p.Mode,live);
                    string label=PadAction.Label(next,Loc.Current);
                    c.HasAction=playing&&!selecting;
                    c.Duration.Text=c.HasAction?label:c.TimeText;
                    ShowCardDetail(c);
                    string action=selecting?Loc.ActionLabel(picked?"Deselect {0}":"Select {0}",p.Name):
                        next=="play"?Loc.ActionLabel("Play {0}",p.Name):label+" · "+p.Name;
                    string mode=Loc.Text(p.Mode);
                    string status=selecting?Loc.Text(picked?"Selected":"Not selected"):PadAction.Status(live,Loc.Current);
                    string name=action+" · "+(selecting?status:mode);
                    if(pin!=0)name+=" · "+Loc.Text(pin==2?"Ready":"On ready list");
                    string tip=(selecting?name:p.Name+"  ·  "+mode)+"  ·  "+p.Board+(p.Missing?"  ·  "+Loc.Text("Missing source"):"");
                    if(!selecting&&pin!=0)tip+="  ·  "+Loc.Text(pin==2?"Ready":"On ready list");
                    if(!selecting&&next!="play")
                        tip+="\n"+(status==""?"":status+"  ·  ")+PadAction.Hint(next,Loc.Current);
                    Loc.RawAction(c.Body,name,tip);
                    if(AutomationProperties.GetItemStatus(c.Body)!=status)AutomationProperties.SetItemStatus(c.Body,status);
                    // A colored pad needs one solid rounded fill. Drawing a
                    // matching one-pixel stroke as well leaves a pale seam.
                    bool frame=picked||playing||preview||c.Paper==Sheet;
                    c.Outline.Padding=new Thickness(frame?0:1);
                    c.Outline.BorderThickness=new Thickness(frame?1:0);
                    c.Outline.BorderBrush=frame?B(picked?Gold:playing?Mint:preview?Lilac:Line):null;
                    c.Body.Background=B(SystemParameters.HighContrast?Clear:picked?"#33909090":playing?"#33757575":preview?"#33868686":Clear);
                    c.Position.Background=B(playing?Mint:Lilac);
                    string icon=preview?"stop":"phones",color=preview?Lilac:c.TypeColor;
                    if(c.CueIcon!=icon||c.CueInk!=color){
                        c.CueIcon=icon;c.CueInk=color;
                        c.Cue.Background=B(preview?LilacDim:Clear);c.Cue.Foreground=B(color);
                        c.Phones.Bind(icon,color);
                    }
                    c.Name.Text=(picked?"✓  ":"")+(live.Paused?"Ⅱ  ":playing?"▶  ":preview?"◉  ":"")+p.Name;
                    string cueLabel=Loc.Text(preview?"Stop preview":"Private preview")+" · "+p.Name+" · "+Loc.Text(Monitor);
                    Loc.RawAction(c.Cue,cueLabel,cueLabel);
                }
                double t=S.QuietMotion||(!playing&&!preview)?0:Math.Max(0,Math.Min(1,app.Progress(c.Pad)));
                if(c.Percent!=t){c.Percent=t;c.Position.Width=Math.Max(0,(c.Root.Width-3)*t);}
            }
        }
        void PadMenu(Card c,FrameworkElement button,bool pointer)
        {
            Pad p=c.Pad;
            var actions=new List<Tuple<string,Action>>{
                Item("Edit pad   ·   F2",()=>OpenPad(p)), Item("Preview on "+Monitor,()=>Preview(p)),
                Item("Clip Studio",()=>OpenClipStudio(p)),Item("Stem separation",()=>OpenStems(p)),Item("Listen as caller",()=>OpenCaller(p)),Item("Find similar or transcribe",()=>OpenDiscover(p)),Item("VST3 effects",()=>OpenVst(p)),
                Item(app.WantsReady(p.Id)?"Remove from ready list":"Keep ready",()=>ChangeReady(new[]{p},!app.WantsReady(p.Id))),
                Item("Stop this sound",()=>app.StopPad(p)), Item(p.Favorite?"Remove star":"Star for compact view",()=>Star(p)),
                Item("Assign MIDI or gamepad",()=>OpenControls(p)),Item("Duplicate",()=>app.Duplicate(p)),Item("Move earlier",()=>app.Move(p,-1)),Item("Move later",()=>app.Move(p,1)),
                Item("Export clip…",()=>ExportClip(p)),Item("Export pack…",()=>OpenPackReview(new[]{p})),
                Item("Prepare WAV drag",()=>PrepareDrag(p)),Item("Relink file…",()=>Relink(p)),null,Item("Remove pad…",()=>Remove(p))
            };
            if(!String.IsNullOrEmpty(p.Group))actions.Insert(6,Item("Stop group",()=>app.StopGroup(p)));
            Pop(button,actions,pointer);
        }
        void Star(Pad p){var x=p.Clone();x.Favorite=!x.Favorite;app.Save(x);}
        void Remove(Pad p){if(Confirm("Remove “"+p.Name+"” from this board?")){ClosePanel();app.Delete(p);}}
        static bool HoldMode(Pad p){return p.Mode=="Hold"||p.Mode=="Hold loop";}
        bool CanSend()
        {
            if(StripMuted&&!Live.Muted){
                if(Live.Armed&&Live.PadsOnly)return true;
                Message(StripHint);return false;
            }
            if(Live.Armed&&!Live.Muted&&!RouteFault)return true;
            Message(Live.Muted?"Output muted. Unmute and enable "+Send+" to perform.":Live.Attached?"Enable "+Send+" first. Nothing has been queued.":"Open Audio setup to connect first. Nothing has been queued.");
            return false;
        }
        void Preview(Pad p)
        {
            if(app.IsPreview(p))app.StopPreview();
            else if(p.Missing)Relink(p);
            else app.Play(p,true);
        }
        enum PadPart { Body, Cue, Edit }
        static PadPart FocusedPart(Card c)=>c.Cue.IsKeyboardFocused?PadPart.Cue:
            c.Edit.IsKeyboardFocused?PadPart.Edit:PadPart.Body;
        void ClearBoardSearch()
        {
            // Search spans every board. Retain the focused sound and its exact
            // action if that sound also belongs to the underlying board.
            var card=cells.Values.FirstOrDefault(c=>c.Pad!=null&&c.Root.IsKeyboardFocusWithin);
            bool onClear=clear.IsKeyboardFocusWithin;
            if(card==null){find.Clear();if(onClear)find.Focus();return;}
            int id=card.Pad.Id;
            var part=FocusedPart(card);
            find.Focus();
            find.Clear();filtering.Stop();RefreshBoard(true);
            // Returning from a single result can add a scrollbar and change
            // the column count. Compute the target row after that layout.
            int version=panelGeneration,revision=searchRevision;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                if(version!=panelGeneration||revision!=searchRevision||searchClosed||!find.IsKeyboardFocused)return;
                int next=hits.FindIndex(p=>p.Id==id);
                if(next>=0)FocusIndex(next,part);
            }));
        }
        bool RevealHiddenAction(Key key)
        {
            // A wheel scroll can leave keyboard focus in an overscan row.
            // Reveal that button on the first press without performing it.
            if(key!=Key.Enter&&key!=Key.Space)return false;
            foreach(var pair in cells){
                var c=pair.Value;
                if(c.Pad==null||!c.Root.IsKeyboardFocusWithin)continue;
                var action=Keyboard.FocusedElement as Button;
                if(action==null||!viewport.IsAncestorOf(action))return false;
                double y=action.TranslatePoint(new Point(),viewport).Y;
                if(y<viewport.ViewportHeight&&y+action.ActualHeight>0)return false;
                FocusIndex(pair.Key,FocusedPart(c));
                return true;
            }
            return false;
        }
        bool JumpOnBoard(Key key)
        {
            if(key!=Key.Home&&key!=Key.End&&key!=Key.PageUp&&key!=Key.PageDown)return false;
            // Tab can reach a cue or menu without the body receiving focus.
            foreach(var pair in cells){
                var c=pair.Value;
                if(c.Pad==null||!c.Root.IsKeyboardFocusWithin)continue;
                int page=Math.Max(1,(int)Math.Floor(viewport.ViewportHeight/cellHeight))*columns;
                int target=key==Key.Home?0:key==Key.End?hits.Count-1:pair.Key+(key==Key.PageUp?-page:page);
                FocusIndex(target,FocusedPart(c),pair.Key);
                return true;
            }
            return false;
        }
        void FocusIndex(int i,PadPart part=PadPart.Body,int from=-1)
        {
            if(hits.Count==0)return;
            i=Math.Max(0,Math.Min(hits.Count-1,i));selected=i;
            double start=i/columns*cellHeight;
            double top=viewport.VerticalOffset;
            if(from>=0)top+=(i/columns-from/columns)*cellHeight;
            // Keep the new row at the same screen position for page jumps.
            // A very small viewport should at least expose the top controls.
            top=Math.Min(start,Math.Max(top,start+cellHeight-viewport.ViewportHeight));
            if(top!=viewport.VerticalOffset||from>=0)viewport.ScrollToVerticalOffset(top);
            int version=panelGeneration,revision=searchRevision,id=hits[i].Id;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                if(version!=panelGeneration||revision!=searchRevision||searchClosed||selected!=i)return;
                if(!cells.TryGetValue(i,out var c)||c.Pad?.Id!=id)return;
                var control=part==PadPart.Cue?c.Cue:part==PadPart.Edit?c.Edit:c.Body;
                if(control.IsVisible)control.Focus();
            }));
        }
        void KeyPressed(object sender,KeyEventArgs e)
        {
            if(e.Handled||keyGrab)return;
            if(e.Key==Key.Escape)
            {
                if(openPanel!=null)ClosePanel();else if(selecting)SelectionMode(false);else if(Live.Preview)app.StopPreview();else if(find.Text.Length>0)ClearBoardSearch();
                e.Handled=true;return;
            }
            if(Keyboard.FocusedElement is PasswordBox)return;
            // Text editors own local shortcuts while typing. The search box
            // alone has documented Down/Enter navigation into the board.
            if(Keyboard.FocusedElement is TextBoxBase&&!find.IsKeyboardFocusWithin)return;
            if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.None){OpenGuide();e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.K)
            {
                if(compact)ToggleCompact();find.Focus();find.SelectAll();e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.J&&!(Keyboard.FocusedElement is TextBoxBase))
            {if(!e.IsRepeat)OpenPlaying();e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.M)
            {if(!e.IsRepeat)ToggleCompact();e.Handled=true;return;}
            if(find.IsKeyboardFocusWithin&&(e.Key==Key.Down||e.Key==Key.Enter))
            {
                filtering.Stop();RefreshBoard(true);
                if(hits.Count>0){
                    // A narrow window replaces the board with the drawer.
                    // Complete panel cleanup before scheduling a result focus.
                    if(openPanel!=null&&!viewport.IsVisible)ClosePanel();
                    FocusIndex(0);
                }
                e.Handled=true;return;
            }
            if(Keyboard.FocusedElement is TextBoxBase||Keyboard.FocusedElement is Slider)return;
            if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(e.Key==Key.A&&!compact){MarkAll();e.Handled=true;return;}
                if(e.Key==Key.V){PasteFiles();e.Handled=true;return;}
                if(e.Key==Key.Z){app.Undo();e.Handled=true;return;}
                if(e.Key==Key.O){ImportFiles();e.Handled=true;return;}
            }
            if(!viewport.IsKeyboardFocusWithin)return;
            if(JumpOnBoard(e.Key)||RevealHiddenAction(e.Key)){e.Handled=true;return;}
            Card c;
            if(!cells.TryGetValue(selected,out c)||c.Pad==null||!c.Body.IsKeyboardFocusWithin)return;
            if((e.Key==Key.F10||e.Key==Key.System&&e.SystemKey==Key.F10)&&Keyboard.Modifiers==ModifierKeys.Shift){
                if(!e.IsRepeat)PadMenu(c,c.Body,false);
                e.Handled=true;return;
            }
            int delta=0;
            switch(e.Key)
            {
                case Key.Left:delta=-1;break;
                case Key.Right:delta=1;break;
                case Key.Down:delta=columns;break;
                case Key.Up:delta=-columns;break;
                case Key.Space:if(!e.IsRepeat)Preview(c.Pad);break;
                case Key.Enter:
                    if(selecting){if(!e.IsRepeat)Mark(selected,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));break;}
                    if(!e.IsRepeat&&!held.ContainsKey(e.Key)&&CanSend()){
                        var owned=app.PressPad(c.Pad);
                        if(owned!=null)held[e.Key]=owned;
                    }
                    break;
                case Key.Delete:if(!e.IsRepeat)Remove(c.Pad);break;
                case Key.F2:if(!e.IsRepeat)OpenPad(c.Pad);break;
                case Key.Apps:PadMenu(c,c.Body,false);break;
                default:return;
            }
            if(delta!=0)FocusIndex(selected+delta);
            e.Handled=true;
        }
        void KeyReleased(object sender,KeyEventArgs e)
        {
            if(held.TryGetValue(e.Key,out var owned)){held.Remove(e.Key);owned();e.Handled=true;}
        }
        void ReleaseHeld(){
            var releases=held.Values.ToArray();held.Clear();
            foreach(var release in releases)release();
        }
    }
}
