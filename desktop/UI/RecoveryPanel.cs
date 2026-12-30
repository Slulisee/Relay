using System;
using System.Windows.Automation;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void RecoveryPanel(Func<string,bool> confirm){
            var panel=PanelView("Audio setup");
            Add(panel,Box(Col(T("B1 · App mute",16,Mint,true),
                Space(Note("Relay closed unexpectedly. Sounds and recording stopped. The previous audio engine is keeping B1 muted.",Ink),0,7)),Bg,12,12),2);
            Add(panel,Note("Keep the same microphone and headphones. Relay checks the route and leaves live output off.",Muted));
            var recover=Btn("Recover while muted",async()=>{await app.RecoverMutedAsync();},"link",Mint,MintInk);
            AutomationProperties.SetAutomationId(recover,"RecoverMuted");
            Footer(recover);
            Section(panel,"Disconnect");
            Add(panel,Note("Disconnecting can restore the original mic. Check hardware or mixer mute first.",Gold));
            var release=Btn("Disconnect",()=>{
                if(!confirm("Disconnecting can restore the original mic. Check hardware or mixer mute first."))return;
                app.Disconnect();
            });
            AutomationProperties.SetAutomationId(release,"ReleaseMuted");
            Add(panel,release);
            panelTick=()=>{
                if(!app.HasRetainedMute){RoutePanel(confirm);return;}
                recover.IsEnabled=release.IsEnabled=!app.RecoveryBusy;
            };
            panelTick();
        }
    }
}
