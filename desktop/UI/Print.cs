using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    // Geometry is drawn only when the tile is realized. No artwork files or animation timers.
    sealed class Print : FrameworkElement
    {
        // One vector drawing per shape and board ink. Keep transforms on the
        // element so zoom, DPI and tile size never change the cached drawing.
        [ThreadStatic] static DrawingGroup[] dark,light;
        int shape;
        SolidColorBrush ink;
        DrawingGroup drawing;
        public Print(int id, string color)
        {
            IsHitTestVisible=false;Bind(id,color);
        }
        internal void Bind(int id,string color)
        {
            shape=Math.Abs(id%8);ink=B(color);drawing=null;
            // Editor theme colors and system contrast brushes remain dynamic.
            if(ink.IsFrozen&&!SystemParameters.HighContrast){
                var bank=color=="#FF191A17"?dark??(dark=new DrawingGroup[8]):
                    color=="#FFFEFFFA"?light??(light=new DrawingGroup[8]):null;
                if(bank!=null){
                    drawing=bank[shape];
                    if(drawing==null){
                        drawing=new DrawingGroup();
                        using(var dc=drawing.Open())DrawShape(dc);
                        drawing.Freeze();
                        bank[shape]=drawing;
                    }
                }
            }
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double scale=Math.Min(ActualWidth/88,ActualHeight/52);
            if(scale<=0)return;
            dc.PushTransform(new TranslateTransform(0,(ActualHeight-52*scale)/2));
            dc.PushTransform(new ScaleTransform(scale,scale));
            if(drawing==null)DrawShape(dc);
            else dc.DrawDrawing(drawing);
            dc.Pop();dc.Pop();
        }
        void DrawShape(DrawingContext dc)
        {
            var pen=new Pen(ink,2.4);
            switch(shape)
            {
                case 0:
                    for(int i=0;i<6;i++)dc.DrawEllipse(null,pen,new Point(24+i*7,26),22,22);
                    break;
                case 1:
                    for(int i=0;i<11;i++){
                        double a=6+17*Math.Pow(Math.Sin(i*.51+.1),2);
                        dc.DrawRoundedRectangle(ink,null,new Rect(3+7.5*i,26-a,5.4,2*a),2.7,2.7);
                    }
                    break;
                case 2:
                    for(int i=0;i<14;i++){
                        dc.PushTransform(new RotateTransform(i*180/14.0,28,26));
                        dc.DrawRectangle(ink,null,new Rect(26.65,1,2.7,50));dc.Pop();
                    }
                    break;
                case 3:
                    for(int i=0;i<22;i++){
                        double a=1+i*3.65,b=26+13*Math.Cos(i*.4);
                        dc.DrawLine(new Pen(ink,2.1),new Point(a+5,b-10),new Point(a,b+10));
                    }
                    break;
                case 4:
                    for(int i=0;i<6;i++)dc.DrawEllipse(null,pen,new Point(26,26),23-i*4,23-i*4);
                    dc.DrawEllipse(ink,null,new Point(62,11),8,8);
                    break;
                case 5:
                    for(int i=0;i<5;i++){
                        double x=i*13+2;
                        dc.DrawGeometry(ink,null,Geometry.Parse(string.Format(Inv,"M{0},31 l16,-30 -2,20 7,0 -17,30 3,-20 Z",x)));
                    }
                    break;
                case 6:
                    for(int i=0;i<4;i++)for(int j=0;j<6;j++){
                        double a=2.2+3.6*((j+i)%3)/2.0;
                        dc.DrawEllipse(ink,null,new Point(7+j*13,7+i*12.7),a,a);
                    }
                    break;
                default:
                    for(int i=0;i<9;i++){
                        double a=2+i*4.4;
                        var path=new StreamGeometry();
                        using(var g=path.Open()){
                            g.BeginFigure(new Point(1,a+6),false,false);
                            g.BezierTo(new Point(30,a-13),new Point(46,a+23),new Point(78,a+5),true,false);
                        }
                        dc.DrawGeometry(null,pen,path);
                    }
                    break;
            }
        }
    }

    public sealed partial class MainWindow
    {
        Border sidebar;
        StackPanel boardLinks;
        string navRevision;
        static FrameworkElement Logo()
        {
            var logo=new System.Windows.Shapes.Path{
                Fill=B(Brand),Width=35,Height=32,Stretch=Stretch.Uniform,
                Data=Geometry.Parse("M0,24 L6,8 H12 L6,24 Z M9,32 L20,0 H26 L15,32 Z M23,24 L29,8 H35 L29,24 Z")
            };
            return logo;
        }
        // The entire caption is the button's name. A second, non-interactive
        // text peer repeats each destination during screen-reader navigation.
        sealed class NavigationCaption:TextBlock
        {
            protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>null;
        }
        Button Nav(string text,string glyph,Action action,bool on=false,bool userBoard=false)
        {
            var b=Btn("",action,null,on?RailMid:Clear,on?Bright:RailSoft,userBoard?null:text,5);
            var caption=new NavigationCaption{FontSize=14,Foreground=B(on?Bright:RailSoft),
                FontWeight=on?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            if(userBoard){
                caption.Text=text;
                Loc.RawAction(b,text,text);
            }else Loc.Set(caption,TextBlock.TextProperty,text);
            b.Content=Split(Space(caption,32),new Border());
            ((Grid)b.Content).Children.Add(new Border{Child=Icon(glyph,on?Brand:RailSoft,17),HorizontalAlignment=HorizontalAlignment.Left});
            b.Padding=new Thickness(10,0,9,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Height=38;return b;
        }
        TextBlock Overline(string text)
        {
            var t=T(text,12,RailSoft);t.FontFamily=new FontFamily("Consolas");return Space(t,12,16,0,6);
        }
        void BuildRail()
        {
            var dock=new DockPanel();
            var name=T("Relay",28,Bright,true);name.FontWeight=FontWeights.Bold;
            Ui.Dock(dock,Space(Row(Logo(),Space(name,11)),10,14,0,22));
            var baseNav=Col(Nav("Audio setup","link",OpenRoutes),Nav("Preferences","tune",OpenSettings));
            Ui.Dock(dock,Space(baseNav,0,8,0,15),System.Windows.Controls.Dock.Bottom);
            boardLinks=Col();
            var tracks=Col(Nav("Voice studio","mic",OpenStudio),Nav("Scenes","loop",OpenScenes),Nav("Setlists","board",OpenSetlists),
                Nav("Capture","record",OpenCapture),Nav("Create effect","wave",OpenEffects),Nav("Text to speech","speech",OpenSpeech),
                Nav("Hotkeys","compact",OpenHotkeys));
            var upper=Col(boardLinks,Nav("New board","plus",()=>BoardName(false)),Overline("STUDIO"),tracks);
            dock.Children.Add(new ScrollViewer{Content=upper,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});
            sidebar=Box(dock,Rail,0,0);sidebar.Width=191;sidebar.Padding=new Thickness(13,0,12,0);
            Ui.Dock(chrome,sidebar,System.Windows.Controls.Dock.Left);SyncRail();
        }
        void SyncRail()
        {
            string rev=S.Language+"\n"+app.Board+"\n"+String.Join("\n",app.BoardViews().Select(b=>app.FolderFor(b)+"\t"+b));
            if(navRevision==rev)return;
            navRevision=rev;boardLinks.Children.Clear();
            boardLinks.Children.Add(Overline("LIBRARY"));
            boardLinks.Children.Add(Nav("All sounds","board",()=>SelectBoard("All sounds"),app.Board=="All sounds"));
            boardLinks.Children.Add(Nav("Starred","star",()=>SelectBoard("Starred"),app.Board=="Starred"));
            boardLinks.Children.Add(Nav("Recent","undo",()=>SelectBoard("Recent"),app.Board=="Recent"));
            boardLinks.Children.Add(Overline("BOARDS"));
            int i=0;
            foreach(var folder in app.Boards.GroupBy(app.FolderFor).OrderBy(g=>g.Key))
            {
                if(folder.Key!=""&&(i<30||folder.Contains(app.Board)))
                    boardLinks.Children.Add(Space(Loc.Raw(folder.Key,12,RailSoft,true),12,8,2,4));
                foreach(var page in folder){
                    if(++i>30&&page!=app.Board)continue;
                    boardLinks.Children.Add(Nav(page,"board",()=>SelectBoard(page),page==app.Board,true));
                }
            }
            if(S.SmartBoards.Count!=0)boardLinks.Children.Add(Overline("SAVED SEARCHES"));
            foreach(string page in S.SmartBoards.Keys){
                if(++i>30&&page!=app.Board)continue;
                boardLinks.Children.Add(Nav(page,"search",()=>SelectBoard(page),page==app.Board,true));
            }
            if(i>30)boardLinks.Children.Add(Nav("More boards","more",ChooseBoard));
        }
    }
}
