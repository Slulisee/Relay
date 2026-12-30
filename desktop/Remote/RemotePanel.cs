using System;
using System.Diagnostics;
using System.Windows;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        RemoteBridge remote;
        bool remoteHooked;
        void OpenRemote()
        {
            HookRemoteShutdown();
            var panel=PanelView("Remote control");
            bool active=remote!=null&&!remote.Closed;
            var phone=Btn("",OpenPhone,"phone",Tile,Ink,"Phone remote");
            phone.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            phone.Padding=new Thickness(12,0,12,0);
            System.Windows.Automation.AutomationProperties.SetAutomationId(phone,"OpenPhone");
            string prior=null;
            void ShowPhone(){
                string state=PhoneState;
                if(prior==state)return;
                prior=state;
                phone.Content=Split(Row(Icon(phonePaired?"phone-ready":"phone",Mint),Space(T(state,14,Ink,true),9)),
                    Icon("arrow",Muted));
                Ui.Name(phone,"Phone remote · "+state);
            }
            ShowPhone();Add(panel,phone,0);
            Add(panel,Note("The local bridge and phone pairing run independently. Both start off.",Muted,12),6);
            Section(panel,"This PC and USB");
            Add(panel,T(active?"Bridge running":"Bridge off",20,active?Mint:Ink,true),6);
            panelTick=()=>{
                ShowPhone();
                if(active&&remote!=null&&remote.Closed)OpenRemote();
            };
            Add(panel,Note("Control pads and voices from a browser on this PC, Stream Deck or an Android phone over USB. Live output and unmute stay on this PC."));
            Action toggle=()=>{
                if(active){remote.Dispose();remote=null;OpenRemote();return;}
                try{remote=new RemoteBridge(app);OpenRemote();}
                catch(System.Net.Sockets.SocketException){Message("Port 47632 is unavailable. Close the other bridge and try again.");}
            };
            Add(panel,Btn(active?"Stop bridge":"Start bridge",toggle,active?"stop":"link",active?RedDim:Mint,active?Red:MintInk));
            if(active){
                Section(panel,"Pair this session");
                var session=remote;
                Add(panel,Note("Keep this token private. Anyone with local access and the token can read pad names and trigger live sounds when armed. Stopping the bridge invalidates it.",Gold,12),2);
                var token=Entry("•••• •••• •••• •••• •••• •••• •••• ••••","Session token");
                token.IsReadOnly=true;
                Add(panel,Field(token));
                Add(panel,Pair(Btn("Show / hide",()=>{
                    if(!session.Closed)token.Text=token.Text==session.Token?"•••• •••• •••• •••• •••• •••• •••• ••••":session.Token;
                }),Btn("Copy token",()=>{
                    if(session.Closed)return;
                    try{Clipboard.SetText(session.Token);Message("Token copied. Clear it from clipboard history after pairing.");}
                    catch(System.Runtime.InteropServices.ExternalException){Message("Clipboard busy. Try again or use Show / hide.");}
                })));
                Add(panel,Note(RemoteBridge.Address,Mint));
                Add(panel,Btn("Open controller",()=>{
                    if(session.Closed)return;
                    try{Process.Start(new ProcessStartInfo(RemoteBridge.Address+"/"){UseShellExecute=true});}
                    catch(Exception){Message("Open "+RemoteBridge.Address+" in your browser.");}
                },"link"));
                Add(panel,Note("Enter the token in the browser or paste it into your Stream Deck action. The bridge stops when you quit Relay. Closing this panel keeps it running.",Muted,12));
            }
            Section(panel,"Android over USB");
            Add(panel,Note("With an authorized Android debugging connection to this PC, run this command in a terminal.",Muted,12),2);
            var command=Entry("adb reverse tcp:47632 tcp:47632","USB forwarding command");
            command.IsReadOnly=true;
            Add(panel,Field(command));
            Add(panel,Note("Open "+RemoteBridge.Address+" on the phone and enter the token. To remove the forwarding, run adb reverse --remove tcp:47632.",Muted,12));
        }
    }
}
