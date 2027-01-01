using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Relay
{
    // One theme and one set of keyboard-aware primitives shared by the live board and editors.
    static partial class Ui
    {
        public const string Bg="#121519", Sheet="#1B1F25", Tile="#242931", Mid="#2D343E",
            Line="#383F4A", Ink="#F4F7FA", Muted="#B1BBC9", Soft="#97A5B6", Mint="#76EABC",
            MintDim="#1E4137", MintInk="#102D25", Lilac="#CAB5FF", LilacDim="#352E48",
            Red="#FFA7AD", RedDim="#43272F", Gold="#FFC481", GoldDim="#443525", Clear="#00FFFFFF";
        public static readonly string[] Palette = Media.Palette;
        public static readonly FontFamily DefaultFont = new FontFamily("Segoe UI");
        static readonly Dictionary<string,SolidColorBrush> Brushes = new Dictionary<string,SolidColorBrush>();
        public static SolidColorBrush B(string color)
        {
            if(semantic.Count==0)ApplyTheme(new Settings(),null);
            if(String.IsNullOrEmpty(color)) color=Ink;
            if (SystemParameters.HighContrast)
            {
                if(color==Clear) return System.Windows.Media.Brushes.Transparent;
                if(color==Rail || color==RailMid || color==Bg || color==Sheet || color==Tile || color==Mid || color==MintDim || color==RedDim || color==LilacDim || color==GoldDim || color==MintInk)
                    return SystemColors.WindowBrush;
                return SystemColors.WindowTextBrush;
            }
            SolidColorBrush b;
            if (semantic.ContainsKey(color)) return semantic[color];
            if (!Brushes.TryGetValue(color,out b))
            {
                try { b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); }
                catch { return B(Mint); }
                b.Freeze();
                if(Brushes.Count<512) Brushes[color]=b;
            }
            return b;
        }
        public static string Blend(string a, string b, double mix)
        {
            var c=B(a).Color; var d=B(b).Color;
            return Color.FromRgb((byte)(c.R+(d.R-c.R)*mix),(byte)(c.G+(d.G-c.G)*mix),(byte)(c.B+(d.B-c.B)*mix)).ToString();
        }
        public static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static string Time(double seconds)
        {
            if(Double.IsNaN(seconds)||Double.IsInfinity(seconds))return "—";
            seconds=Math.Max(0,seconds);
            if(seconds<60) return seconds.ToString("0.0",Inv)+" s";
            return ((int)seconds/60).ToString()+":"+((int)seconds%60).ToString("00");
        }
        public static void Name(DependencyObject el, string label)
        {
            // Scroll viewers keep extra rows realized outside the visible area.
            // Report the clipped geometry to external accessibility clients too.
            if(AutomationProperties.GetIsOffscreenBehavior(el)==IsOffscreenBehavior.Default)
                AutomationProperties.SetIsOffscreenBehavior(el,IsOffscreenBehavior.FromClip);
            if(!String.IsNullOrEmpty(label)) Loc.Set(el,AutomationProperties.NameProperty,label);
        }
        public static void LiveRegion(UIElement target)
        {
            AutomationProperties.SetLiveSetting(target,AutomationLiveSetting.Polite);
        }
        // Raise semantic changes only. Do not speak every timer or meter tick.
        public static void Announce(UIElement target)
        {
            if(target.IsVisible&&AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
                UIElementAutomationPeer.CreatePeerForElement(target)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        public static TextBlock T(string s="", double size=14, string color=Ink, bool bold=false)
        {
            return new Loc.Caption { Text=s??"",FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
        }
        public static TextBlock Note(string s, string color=Muted, double size=13)
        {
            var t=T(s,size,color); t.TextWrapping=TextWrapping.Wrap; t.LineHeight=size*1.45;return t;
        }
        public static TextBlock Label(string s)
        {
            var t=T(s,12,Muted,true);t.Margin=new Thickness(0,6,0,6);return t;
        }
        public static StackPanel Row(params UIElement[] es)
        {
            var p=new StackPanel{ Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            foreach(var e in es)if(e!=null)p.Children.Add(e);return p;
        }
        public static StackPanel Col(params UIElement[] es)
        {
            var p=new StackPanel();
            foreach(var e in es)if(e!=null)p.Children.Add(e);return p;
        }
        public static TElement Space<TElement>(TElement e, double left=0, double top=0, double right=0, double bottom=0) where TElement:FrameworkElement
        {
            e.Margin=new Thickness(left,top,right,bottom);return e;
        }
        public static Border Box(UIElement child, string bg=Sheet, double pad=14, double radius=12, string line=null)
        {
            return new Border { Child=child,Background=B(bg),Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),
                BorderBrush=B(line??Clear), BorderThickness=new Thickness(line==null?0:1) };
        }
        public static Grid Columns(params double[] sizes)
        {
            var grid=new Grid();
            foreach(double n in sizes)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=n==0?GridLength.Auto:n<0?new GridLength(-n,GridUnitType.Star):new GridLength(n)});
            return grid;
        }
        public static TElement Put<TElement>(Grid g,TElement e,int n=0,int row=0) where TElement:UIElement
        {
            Grid.SetColumn(e,n);Grid.SetRow(e,row);g.Children.Add(e);return e;
        }
        public static Grid Split(UIElement first, UIElement last)
        {
            var g=Columns(-1,0);Put(g,first);Put(g,last,1);return g;
        }
        public static Grid Pair(UIElement first, UIElement last, double gap=14)
        {
            var g=Columns(-1,gap,-1);Put(g,first);Put(g,last,2);return g;
        }
        public static UIElement Dock(DockPanel p, UIElement e,Dock dock=System.Windows.Controls.Dock.Top)
        {
            DockPanel.SetDock(e,dock);p.Children.Add(e);return e;
        }
        public static void Show(UIElement e,bool on) {e.Visibility=on?Visibility.Visible:Visibility.Collapsed;}
        public static bool Visible(UIElement e){return e.Visibility==Visibility.Visible;}
        static readonly Dictionary<string,string> Paths=new Dictionary<string,string> {
            {"wave","M2,10 L2,14 M6,6 L6,18 M10,2 L10,22 M14,7 L14,17 M18,4 L18,20 M22,10 L22,14"},
            {"phones","M3,16 L3,12 A9,9 0 0 1 21,12 L21,16 M3,14 L7,14 7,21 5,21 Q3,21 3,19 Z M21,14 L17,14 17,21 19,21 Q21,21 21,19 Z"},
            {"mic","M9,5 A3,3 0 0 1 15,5 L15,11 A3,3 0 0 1 9,11 Z M5,10 L5,11 A7,7 0 0 0 19,11 L19,10 M12,18 L12,22 M9,22 L15,22"},
            {"mute","M3,3 L21,21 M9,4 A3,3 0 0 1 15,5 L15,10 M9,9 L9,11 A3,3 0 0 0 12,14 M5,10 L5,11 A7,7 0 0 0 16,17 M19,10 L19,11 18,14 M12,18 L12,22 M9,22 L15,22"},
            {"stop","M6,5 L18,5 Q19,5 19,6 L19,18 Q19,19 18,19 L6,19 Q5,19 5,18 L5,6 Q5,5 6,5 Z"},
            {"plus","M12,4 L12,20 M4,12 L20,12"},
            {"close","M5,5 L19,19 M19,5 L5,19"},
            {"search","M18,10 A8,8 0 1 1 2,10 A8,8 0 1 1 18,10 M16,16 L22,22"},
            {"down","M5,9 L12,16 19,9"},
            {"tune","M4,6 L12,6 M18,6 L21,6 M4,18 L6,18 M12,18 L21,18 M12,6 A3,3 0 1 1 18,6 A3,3 0 1 1 12,6 M6,18 A3,3 0 1 1 12,18 A3,3 0 1 1 6,18"},
            {"pin","M9,3 L19,3 16,7 16,12 20,16 4,16 8,12 8,7 5,3 Z M12,16 L12,22"},
            {"phone","M7,2 H17 Q19,2 19,4 V20 Q19,22 17,22 H7 Q5,22 5,20 V4 Q5,2 7,2 Z M10,18.5 H14"},
            {"phone-ready","M7,2 H17 Q19,2 19,4 V20 Q19,22 17,22 H7 Q5,22 5,20 V4 Q5,2 7,2 Z M8.5,11 L11,13.5 15.5,8.5 M10,18.5 H14"},
            {"star","M12,2 L15,8.5 22,9.5 17,14.4 18.3,21.5 12,18 5.7,21.5 7,14.4 2,9.5 9,8.5 Z"},
            {"board","M3,3 L10,3 10,10 3,10 Z M14,3 L21,3 21,10 14,10 Z M3,14 L10,14 10,21 3,21 Z M14,14 L21,14 21,21 14,21 Z"},
            {"edit","M3,21 L8,20 21,7 17,3 4,16 Z M14,6 L18,10"},
            {"shuffle","M3,6 L6,6 Q9,6 12,12 T18,18 L21,18 M3,18 L6,18 Q8,18 10,15 M14,9 Q16,6 18,6 L21,6 M18,3 L21,6 18,9 M18,15 L21,18 18,21"},
            {"retry","M20,9 A8,8 0 1 0 20,15 M20,4 L20,9 15,9"},
            {"undo","M3,10 L9,4 M3,10 L9,16 M3,10 L15,10 A5,5 0 0 1 15,20 L12,20"},
            {"record","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12"},
            {"speech","M6,3 L18,3 Q21,3 21,6 L21,15 Q21,18 18,18 L11,18 5,22 5,18 Q3,18 3,15 L3,6 Q3,3 6,3 Z M8,8 L16,8 M8,13 L14,13"},
            {"compact","M3,4 L21,4 21,20 3,20 Z M11,11 L18,11 18,17 11,17 Z"},
            {"more","M4,12 L4,12.25 M12,12 L12,12.25 M20,12 L20,12.25"},
            {"arrow","M5,12 L19,12 M13,6 L19,12 13,18"},
            {"check","M4,12 L10,18 20,6"},
            {"link","M9,15 L15,9 M10,7 L13,4 A5,5 0 0 1 20,11 L17,14 M14,17 L11,20 A5,5 0 0 1 4,13 L7,10"},
            {"loop","M5,13 L5,10 Q5,6 9,6 L20,6 16,2 M19,11 L19,14 Q19,18 15,18 L4,18 8,22"}
        };
        static readonly Dictionary<string,Geometry> Shapes=new Dictionary<string,Geometry>();
        // Board glyphs have no input or individual automation actions. Draw
        // their 24-unit paths directly inside the existing named buttons.
        internal sealed class PadGlyph : FrameworkElement
        {
            readonly ScaleTransform scale;
            Geometry shape;
            Pen stroke;
            internal PadGlyph(double size)
            {
                IsHitTestVisible=false;SnapsToDevicePixels=false;
                Width=Height=size;
                VerticalAlignment=VerticalAlignment.Center;
                scale=new ScaleTransform(size/24,size/24);
                scale.Freeze();
            }
            internal void Bind(string key,string color)
            {
                var outline=IconPath(key);
                var ink=B(color);
                if(shape==outline&&stroke!=null&&stroke.Brush==ink)return;
                shape=outline;
                stroke=new Pen(ink,key=="more"?4:1.9){
                    LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                if(ink.IsFrozen)stroke.Freeze();
                InvalidateVisual();
            }
            protected override void OnRender(DrawingContext dc)
            {
                if(shape==null)return;
                dc.PushTransform(scale);
                dc.DrawGeometry(null,stroke,shape);
                dc.Pop();
            }
        }
        static Geometry IconPath(string key)
        {
            Geometry shape;
            if(!Shapes.TryGetValue(key,out shape))
            {
                shape=Geometry.Parse(Paths[key]);shape.Freeze();Shapes.Add(key,shape);
            }
            return shape;
        }
        public static Grid Icon(string key, string color=Ink, double size=18)
        {
            var path=new Path{Data=IconPath(key),Stroke=B(color),StrokeThickness=key=="more"?4:1.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(path);
            var view=new Viewbox {Child=canvas,Width=size,Height=size};
            var g=new Grid{Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};g.Children.Add(view);return g;
        }
        static readonly Dictionary<int,ControlTemplate> Templates=new Dictionary<int,ControlTemplate>();
        static ControlTemplate ButtonTemplate(int radius)
        {
            ControlTemplate t;
            if(Templates.TryGetValue(radius,out t))return t;
            t=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
             <Grid><Border x:Name='Frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='"+radius+@"' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' /></Border>
             <Border IsHitTestVisible='False' x:Name='Overlay' CornerRadius='"+radius+@"'/></Grid>
             <ControlTemplate.Triggers>
             <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Overlay' Property='Background' Value='#14898989'/></Trigger>
             <Trigger Property='IsPressed' Value='True'><Setter TargetName='Overlay' Property='Background' Value='#35808080'/></Trigger>
             <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Overlay' Property='BorderBrush' Value='{DynamicResource {x:Static SystemColors.HighlightBrushKey}}'/><Setter TargetName='Overlay' Property='BorderThickness' Value='2'/></Trigger>
             <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Opacity' Value='0.5'/></Trigger>
             </ControlTemplate.Triggers></ControlTemplate>");
            Templates[radius]=t;return t;
        }
        public static Button Btn(string label,Action on,string icon=null,string bg=Tile,string fg=Ink,string tip=null,int radius=6)
        {
            var b=new Button{Background=B(bg),Foreground=B(fg),BorderThickness=new Thickness(1),BorderBrush=B(SystemParameters.HighContrast?Ink:Clear),
                Padding=new Thickness(String.IsNullOrEmpty(label)?0:13,0,String.IsNullOrEmpty(label)?0:13,0),Height=40,MinWidth=40,
                FontSize=14,FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand,Template=ButtonTemplate(radius),
                HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            Look(b,label,icon,bg,fg);
            if(!String.IsNullOrWhiteSpace(tip))Loc.Tip(b,tip);
            Name(b,String.IsNullOrEmpty(label)?tip:label);
            if(on!=null)b.Click+=(s,e)=>{e.Handled=true;on();};
            return b;
        }
        public static void Look(Button button,string label,string icon,string bg,string fg=Ink)
        {
            button.Background=B(bg);button.Foreground=B(fg);
            if(icon==null) Loc.Set(button,ContentControl.ContentProperty,label);
            else if(String.IsNullOrEmpty(label))button.Content=Icon(icon,fg);
            else button.Content=Row(Icon(icon,fg),Space(T(label,14,fg,true),8));
            Name(button,String.IsNullOrEmpty(label)?button.ToolTip as string:label);
        }
        public static TextBox Entry(string value,string label)
        {
            var e=new TextBox{Text=value??"",Background=B(Clear),Foreground=B(Ink),CaretBrush=B(Mint),
                BorderThickness=new Thickness(0),Padding=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,FontSize=14,
                SelectionBrush=B(Mint),SelectionOpacity=0.4,MinWidth=34};
            Name(e,label);return e;
        }
        public static Border Field(TextBox e)
        {
            var b=Box(e,Bg,0,8,Line);b.Padding=new Thickness(10,5,10,5);b.MinHeight=40;
            e.IsKeyboardFocusWithinChanged+=(s,ev)=>b.BorderBrush=B(e.IsKeyboardFocusWithin?Mint:Line);
            return b;
        }
        static readonly ControlTemplate SliderTemplate=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
         <Grid Background='Transparent' Height='30'>
          <Border Height='5' CornerRadius='2.5' Background='{TemplateBinding Background}'/>
          <Track Name='PART_Track' Height='26'>
           <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Background='{TemplateBinding Foreground}'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='{TemplateBinding Background}' Height='5' CornerRadius='2.5,0,0,2.5' Margin='0,0,-8,0'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
           <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
           <Track.Thumb><Thumb Width='16' Height='16' Background='{TemplateBinding Foreground}'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='{TemplateBinding Background}'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
          </Track>
          <Border x:Name='focus' CornerRadius='6' IsHitTestVisible='False' BorderThickness='2'/>
         </Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focus' Property='BorderBrush' Value='{DynamicResource {x:Static SystemColors.HighlightBrushKey}}'/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>");
        public static Slider Range(string label,double min,double max,double value,double step,Action<double> change=null,string color=Mint)
        {
            var s=new Slider {Minimum=min, Maximum=max,Value=Math.Max(min,Math.Min(max,value)), SmallChange=step,
                LargeChange=step*5,TickFrequency=step,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
                Foreground=B(color),Background=B(Line),Template=SliderTemplate,Height=30,Cursor=Cursors.Hand};
            Name(s,label);if(change!=null)s.ValueChanged+=(a,b)=>change(s.Value);return s;
        }
        public static StackPanel RangeLabel(Slider slider,string title,Func<double,string> format)
        {
            var t=T(format(slider.Value),13,Mint,true);slider.ValueChanged+=(s,e)=>t.Text=format(slider.Value);
            return Col(Split(T(title,13,Muted,true),t),slider);
        }
        public static void Pop(FrameworkElement anchor, IList<Tuple<string,Action>> actions,bool pointer=false)
        {
            var m=new ContextMenu{Background=B(Sheet),Foreground=B(Ink),PlacementTarget=anchor,Placement=pointer?PlacementMode.MousePoint:PlacementMode.Bottom, StaysOpen=false,Padding=new Thickness(6),BorderBrush=B(Line)};
            var style=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
             <Border x:Name='frame' CornerRadius='6' Background='{TemplateBinding Background}' Padding='11,8'>
              <ContentPresenter ContentSource='Header' RecognizesAccessKey='False'/>
             </Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='frame' Property='Background' Value='{DynamicResource {x:Static SystemColors.HighlightBrushKey}}'/><Setter Property='Foreground' Value='{DynamicResource {x:Static SystemColors.HighlightTextBrushKey}}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            foreach(var a in actions)
            {
                if(a==null){m.Items.Add(new Separator {Opacity=.55});continue;}
                var item=new MenuItem{Header=Loc.Text(a.Item1),MinWidth=175,FontSize=14,Foreground=B(Ink),Background=B(Sheet),Template=style};
                var callback=a.Item2;
                item.Click+=(s,e)=>{m.IsOpen=false;callback();};m.Items.Add(item);
            }
            m.IsOpen=true;
        }
        public static Tuple<string,Action> Item(string title,Action go){return Tuple.Create(title,go);}
        public static void Scrollbars(FrameworkElement root)
        {
            if(SystemParameters.HighContrast)return;
            var style=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
              <Setter Property='Width' Value='10'/>
              <Setter Property='Template'><Setter.Value>
              <ControlTemplate TargetType='ScrollBar'>
              <Grid Background='Transparent'>
               <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical' Focusable='False'>
                <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
                <Track.Thumb><Thumb MinHeight='26'><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Background='Transparent'><Border Width='5' x:Name='bar' Background='#98505864' CornerRadius='2.5'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Width' Value='8'/><Setter TargetName='bar' Property='Background' Value='#718196'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
               </Track>
              </Grid></ControlTemplate>
              </Setter.Value></Setter></Style>");
            root.Resources[typeof(ScrollBar)]=style;
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        public static void Chrome(Window w)
        {
            w.FontFamily=DefaultFont;w.Foreground=B(Ink);w.Background=B(Bg);w.FontSize=14;
            w.UseLayoutRounding=true;w.SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
            w.SourceInitialized+=(s,e)=>{
                if (SystemParameters.HighContrast)return;
                try {
                    var h=new WindowInteropHelper(w).Handle;
                    int one=Light?0:1, title=Caption();
                    DwmSetWindowAttribute(h,20,ref one,4);
                    DwmSetWindowAttribute(h,35,ref title,4);
                }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            };
        }
    }
}
