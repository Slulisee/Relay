using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class Settings
    {
        public bool HoldVoiceButtons;
    }

    public partial class Controller
    {
        internal void SaveVoiceButtonMode(bool hold){
            Settings.HoldVoiceButtons=hold;
            SaveSettings();
        }
        internal bool CanHoldVoiceButton=>!closing&&!connecting&&State.Attached&&
            CanUseMic&&State.Armed&&!State.Muted&&Settings.Channel!=0&&connectedRoute==RouteKey();
        internal bool OwnsVoiceButton(string source){
            return voiceHolds.Any(x=>x.Key==source);
        }
        internal void ReleaseVoiceButton(string source){
            // A disconnect is already restoring the route. Forget the source
            // locally without asking the old host to select another voice.
            if(!CanHoldVoiceButton)voiceHolds.RemoveAll(x=>x.Key==source);
            else HoldVoice(source,0,false);
        }
    }

    public sealed partial class MainWindow
    {
        const string HoldVoiceTip="Hold with the mouse, Space or Enter. Release to return.";
        const string HoldVoiceHelp="For temporary voices, turn on Hold voice buttons in Voice studio.";
        Button heldVoiceButton;
        Key heldVoiceKey;
        string heldVoiceSource;
        int heldVoiceInput,heldVoiceChannel;

        void SetVoiceButtonMode(bool hold){
            EndVoiceButton();
            app.SaveVoiceButtonMode(hold);
            UpdateStatus(true);
        }
        void VoiceButtonHint(Button button,string tip){
            var hint=Loc.Text(S.HoldVoiceButtons?HoldVoiceTip:HoldVoiceHelp);
            var full=String.IsNullOrEmpty(tip)?hint:tip+"\n"+hint;
            button.ToolTip=full;
            AutomationProperties.SetHelpText(button,full);
        }
        void CheckVoiceButton(){
            if(heldVoiceButton!=null&&(!S.HoldVoiceButtons||!app.CanHoldVoiceButton||
                heldVoiceInput!=app.InputRevision||heldVoiceChannel!=S.Channel||
                !app.OwnsVoiceButton(heldVoiceSource)))EndVoiceButton();
        }
        void EndVoiceButton(Button owner=null){
            var button=heldVoiceButton;
            if(button==null||owner!=null&&button!=owner)return;
            var source=heldVoiceSource;
            // Clear ownership before releasing capture, which can synchronously
            // raise LostMouseCapture. A stale release cannot clear another hold.
            heldVoiceSource=null;heldVoiceButton=null;heldVoiceKey=Key.None;
            try{if(button.IsMouseCaptured)button.ReleaseMouseCapture();}
            finally{app.ReleaseVoiceButton(source);}
        }
        void BeginVoiceButton(Button button,int id,Key key){
            if(!S.HoldVoiceButtons||id<=0||id>=Controller.Voices.Length||heldVoiceButton!=null)return;
            if(!app.CanHoldVoiceButton){
                Message("Confirm the mic channel and enable live output before changing voices.");
                return;
            }
            heldVoiceButton=button;
            heldVoiceKey=key;
            heldVoiceInput=app.InputRevision;heldVoiceChannel=S.Channel;
            heldVoiceSource="screen/"+Guid.NewGuid().ToString("N");
            app.HoldVoice(heldVoiceSource,id,true);
        }
        void WireVoiceButton(Button button,Func<int> id){
            button.PreviewMouseLeftButtonDown+=(s,e)=>{
                if(!S.HoldVoiceButtons||id()==0)return;
                e.Handled=true;
                if(heldVoiceButton!=null)return;
                if(!app.CanHoldVoiceButton){Message("Confirm the mic channel and enable live output before changing voices.");return;}
                button.Focus();
                if(!button.CaptureMouse())return;
                BeginVoiceButton(button,id(),Key.None);
                if(heldVoiceButton!=button&&button.IsMouseCaptured)button.ReleaseMouseCapture();
            };
            button.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(heldVoiceButton!=button||heldVoiceKey!=Key.None)return;
                e.Handled=true;EndVoiceButton(button);
            };
            button.LostMouseCapture+=(s,e)=>{if(heldVoiceKey==Key.None)EndVoiceButton(button);};
            button.PreviewKeyDown+=(s,e)=>{
                if(!S.HoldVoiceButtons||id()==0||e.Key!=Key.Space&&e.Key!=Key.Enter)return;
                e.Handled=true;
                if(!e.IsRepeat&&Keyboard.Modifiers==ModifierKeys.None)BeginVoiceButton(button,id(),e.Key);
            };
            button.AddHandler(Keyboard.PreviewKeyUpEvent,new KeyEventHandler((s,e)=>{
                if(heldVoiceButton!=button||e.Key!=heldVoiceKey||heldVoiceKey==Key.None)return;
                e.Handled=true;EndVoiceButton(button);
            }),true);
            button.LostKeyboardFocus+=(s,e)=>{if(heldVoiceKey!=Key.None)EndVoiceButton(button);};
            button.IsVisibleChanged+=(s,e)=>{if(!button.IsVisible)EndVoiceButton(button);};
            button.Unloaded+=(s,e)=>EndVoiceButton(button);
        }
    }
}
