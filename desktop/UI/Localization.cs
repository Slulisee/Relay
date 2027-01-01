using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Relay
{
    // Translation affects presentation properties only. It never writes to the
    // audio protocol, user input, saved names, device IDs or command keys.
    internal static partial class Loc
    {
        static readonly string[] codes={"en","de","fr","es"};
        static int language;
        internal static event Action Changed;
        internal static string Current {get{return codes[language];}}
        internal static void Init(Window owner,string code)
        {
            if(String.IsNullOrEmpty(code)||code=="auto")code=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            language=Math.Max(0,Array.IndexOf(codes,code.ToLowerInvariant()));
        }
        internal static void Select(Window owner,string code)
        {
            Init(owner,code);
            if(owner!=null){Refresh(owner);owner.Title=Text("Relay  ·  Soundboard & voice changer");}
            Changed?.Invoke();
        }

        // TextBlock uses the regular dependency property value as the invariant
        // source, including text assigned later by status and progress callbacks.
        internal sealed class Caption:TextBlock
        {
            internal Caption(){AutomationProperties.SetIsOffscreenBehavior(this,IsOffscreenBehavior.FromClip);}
            static Caption(){TextProperty.OverrideMetadata(typeof(Caption),new FrameworkPropertyMetadata("",null,(o,v)=>Text(v as string)));}
        }
        internal static TextBlock Raw(string s,double size=14,string color=Ui.Ink,bool bold=false)
        {
            var label=new TextBlock{Text=s??"",FontSize=size,Foreground=Ui.B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            AutomationProperties.SetIsOffscreenBehavior(label,IsOffscreenBehavior.FromClip);
            return label;
        }
        // Only retain sources for properties whose owners remain reachable.
        // An externally replaced Content (e.g. a pad grid) is never overwritten.
        sealed class Record
        {
            public string Source,Display;
        }
        static readonly ConditionalWeakTable<DependencyObject,Dictionary<DependencyProperty,Record>> properties=
            new ConditionalWeakTable<DependencyObject,Dictionary<DependencyProperty,Record>>();
        internal static void Set(DependencyObject target,DependencyProperty property,string source)
        {
            string display=Text(source);
            var records=properties.GetOrCreateValue(target);
            records[property]=new Record{Source=source,Display=display};
            target.SetValue(property,display);
        }
        internal static void Tip(FrameworkElement element,string value)
        {
            Set(element,FrameworkElement.ToolTipProperty,value);
            Set(element,AutomationProperties.HelpTextProperty,value);
        }
        // Card actions combine translated commands with arbitrary user text.
        // Translate only the template so even names like "Save · Preview" survive.
        // Cards rebind on a language change. Do not translate the result again.
        internal static string ActionLabel(string template,string value)
        {
            return Text(template).Replace("{0}",value);
        }
        internal static void RawAction(FrameworkElement element,string name,string tip)
        {
            AutomationProperties.SetName(element,name);
            AutomationProperties.SetHelpText(element,tip);
            element.ToolTip=tip;
        }
        static void Refresh(DependencyObject target)
        {
            if(target is Caption)target.CoerceValue(TextBlock.TextProperty);
            Dictionary<DependencyProperty,Record> records;
            if(properties.TryGetValue(target,out records))
            {
                foreach(var pair in records.ToArray())
                {
                    if(target.GetValue(pair.Key) as string!=pair.Value.Display)continue;
                    pair.Value.Display=Text(pair.Value.Source);
                    target.SetValue(pair.Key,pair.Value.Display);
                }
            }
            if(target is TextBlock||target is TextBox)return;
            foreach(object node in LogicalTreeHelper.GetChildren(target))
                if(node is DependencyObject)Refresh((DependencyObject)node);
        }

        sealed class Pattern
        {
            internal string Left,Right;
            internal string[] Words;
        }
        static readonly Dictionary<string,string[]> words=new Dictionary<string,string[]>(StringComparer.Ordinal);
        static readonly List<Pattern> phrases=new List<Pattern>();
        static Loc()
        {
            foreach(var table in Tables().Concat(CalibrationTables()).Concat(SoundcheckTables()).Concat(PadTables()).Concat(VoiceLabTables()).Concat(SetlistTables()).Concat(LibraryTables()).Concat(RelinkTables()).Concat(ImportTables()).Concat(RouteCheckTables()).Concat(ObsTables()).Concat(SpeechLevelTables()).Concat(GestureTables()).Concat(RackTables()).Concat(ClipTables()).Concat(TransportTables()).Concat(PriorityTables()).Concat(SignalTables()).Concat(ListeningTables()).Concat(StemTables()).Concat(MixReviewTables()).Concat(LevelTables()).Concat(CaptureTables()).Concat(QuickCompareTables()).Concat(SceneTables()).Concat(SpokenCueTables()).Concat(VoiceHoldTables()).Concat(StripTables()).Concat(ShareTables()).Concat(AppReplayUiTables()).Concat(AppReplayMessages()).Concat(RecoveryTables()).Concat(TimbreTables()).Concat(TimbreErrorTables()).Concat(PhoneTables()))
            {
                foreach(var line in table.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries))
                {
                    var fields=line.Trim().Split('|');
                    if(fields.Length!=4||fields.Any(String.IsNullOrWhiteSpace))
                        throw new FormatException("Invalid translation row: "+line);
                    int token=fields[0].IndexOf("{0}",StringComparison.Ordinal);
                    if(token<0)words[fields[0]]=fields;
                    else phrases.Add(new Pattern{Left=fields[0].Substring(0,token),Right=fields[0].Substring(token+3),Words=fields});
                }
            }
            phrases.Sort((a,b)=>(b.Left.Length+b.Right.Length).CompareTo(a.Left.Length+a.Right.Length));
        }
        internal static string Text(string value)
        {
            if(language==0||String.IsNullOrEmpty(value))return value??"";
            string[] exact;
            if(words.TryGetValue(value,out exact))return exact[language];
            if(value.Length>2000)return value;
            string trimmed=value.Trim();
            if(trimmed.Length==0)return value;
            if(trimmed!=value)return value.Replace(trimmed,Text(trimmed));
            if(value.StartsWith("✓  ",StringComparison.Ordinal))return "✓  "+Text(value.Substring(3));
            if(value.Contains("·"))return String.Join("·",value.Split('·').Select(Text));
            if(value.IndexOf('\n')>=0)return String.Join("\n",value.Split('\n').Select(Text));
            foreach(var p in phrases)
            {
                if(value.Length<=p.Left.Length+p.Right.Length||
                   !value.StartsWith(p.Left,StringComparison.Ordinal)||!value.EndsWith(p.Right,StringComparison.Ordinal))continue;
                string item=value.Substring(p.Left.Length,value.Length-p.Left.Length-p.Right.Length);
                if(item=="monitor"||item=="local playback"||item=="output")item=Text(item);
                return p.Words[language].Replace("{0}",item);
            }
            return value;
        }
    }
}
