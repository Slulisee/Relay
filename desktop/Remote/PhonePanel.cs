using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        RemoteBridge phoneBridge;
        Button phoneButton;
        DispatcherTimer phoneTimer;
        bool phonePanelOpen,phonePaired,phoneEnded;
        Action phoneUpdate;
        string PhoneState=>phoneBridge==null?"Pair a phone":phonePaired?"Phone connected":"Waiting for phone";

        void HookRemoteShutdown(){
            if(remoteHooked)return;
            Closed+=(s,e)=>{EndPhone();remote?.Dispose();};
            remoteHooked=true;
        }
        void LayoutPhone(double width){
            // Short windows need the whole symbol visible above the fixed revoke action.
            bool shortPanel=phonePanelOpen&&(chrome.ActualHeight>0?chrome.ActualHeight:Height)<660;
            // Make room for a full pad row and the fixed panel actions.
            // Voice studio is still available from the board menu.
            Ui.Show(voiceArea,!compact&&S.QuickVoices&&!shortPanel&&(chrome.ActualHeight<=0||chrome.ActualHeight>=420));
            Ui.Show(tools,!compact&&!shortPanel);
            bool indicator=phoneBridge!=null&&(!compact||!app.HasRetainedMute||width>=480);
            Ui.Show(phoneButton,indicator||!compact&&width>815);
        }
        void UpdatePhoneButton(){
            bool active=phoneBridge!=null;
            Look(phoneButton,"",phonePaired?"phone-ready":"phone",phonePaired?MintDim:active?GoldDim:Clear,
                phonePaired?Mint:active?Gold:Muted);
            string label=active?PhoneState:"Phone remote";
            Ui.Name(phoneButton,label);Loc.Tip(phoneButton,label);
            Layout();
        }
        void EndPhone(){
            if(phoneBridge==null)return;
            phoneTimer.Stop();
            phoneBridge.Dispose();phoneBridge=null;phonePaired=false;phoneEnded=true;
            UpdatePhoneButton();
        }
        void PhoneTick(){
            var session=phoneBridge;
            if(session==null)return;
            if(session.Closed||session.Phone.Expired){
                EndPhone();
                if(phonePanelOpen)OpenPhone();
                return;
            }
            if(phonePaired!=session.Phone.Paired){
                phonePaired=session.Phone.Paired;
                UpdatePhoneButton();
                if(phonePanelOpen)OpenPhone();
                return;
            }
            phoneUpdate?.Invoke();
        }
        void OpenPhone(){
            HookRemoteShutdown();
            if(phoneBridge!=null&&(phoneBridge.Closed||phoneBridge.Phone.Expired))EndPhone();
            var panel=PanelView("Phone remote");
            phonePanelOpen=true;
            Action erase=null;
            panelCleanup=()=>{
                erase?.Invoke();phoneUpdate=null;phonePanelOpen=false;
                Layout();
            };
            Layout();
            if(phoneBridge==null){ChoosePhoneAddress(panel);return;}
            var session=phoneBridge;
            var pairing=session.Phone;
            if(phonePaired!=pairing.Paired){phonePaired=pairing.Paired;UpdatePhoneButton();}
            var revoke=Btn(phonePaired?"Revoke access":"Cancel pairing",()=>{
                if(session!=phoneBridge)return;
                EndPhone();OpenPhone();
            },"stop",RedDim,Red);
            AutomationProperties.SetAutomationId(revoke,"RevokePhone");
            Footer(revoke);
            if(phonePaired){
                Add(panel,Row(Icon("phone-ready",Mint,24),Space(T("Phone connected",20,Ink,true),10)),5);
                Add(panel,Note("One phone has access. Closing this panel keeps it connected.",Ink,14),14);
                Add(panel,Note("Access ends after two minutes without contact, after eight hours, or when Relay quits."));
                return;
            }
            var address=Loc.Raw(pairing.Address+"/",17,Ink,true);
            AutomationProperties.SetAutomationId(address,"PhoneAddress");
            var origin=Col(T("Scan or enter this address",13,Muted),Space(address,0,3));
            var pair=Columns(168,14,-1);
            pair.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            pair.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            Put(pair,origin);
            var symbol=PhoneQr.Draw(address.Text);
            AutomationProperties.SetAutomationId(symbol,"PhoneQr");
            AutomationProperties.SetName(symbol,address.Text);
            Put(pair,symbol);
            var countdown=Loc.Raw("",24,Ink,true);
            AutomationProperties.SetAutomationId(countdown,"PhoneCountdown");
            var help=Note("Before entering the code, compare the certificate’s SHA-256 fingerprint in your phone browser. Stop if you can’t verify every digit.",Muted,12);
            var right=Col(Note("Pairing time left",Muted,12),countdown,Space(help,0,6));
            right.VerticalAlignment=VerticalAlignment.Center;
            Put(pair,right,2);
            // A narrow window gives this panel the whole board width. Use
            // that space to keep all four edges of the code above the fold.
            var scroll=panelScroll;
            void ArrangePair(){
                bool beside=pair.ActualWidth>=490;
                bool below=!beside&&scroll.ActualHeight>0&&scroll.ActualHeight<248;
                Grid.SetColumn(origin,beside?2:0);Grid.SetColumnSpan(origin,beside?1:3);
                Grid.SetRow(origin,below?1:0);
                Grid.SetRow(symbol,beside||below?0:1);Grid.SetRowSpan(symbol,beside?2:1);
                Grid.SetRow(right,below?0:1);
                origin.Margin=below?new Thickness(0,10,0,0):new Thickness(0,0,0,beside?6:12);
            }
            pair.SizeChanged+=(s,e)=>ArrangePair();
            scroll.SizeChanged+=(s,e)=>ArrangePair();
            Add(panel,pair,0);
            ArrangePair();
            string Half(int row)=>String.Join(" ",Enumerable.Range(0,8).Select(i=>pairing.Fingerprint.Substring(row*32+i*4,4)));
            var fingerprint=Loc.Raw(Half(0)+"\n"+Half(1),14,Ink);
            fingerprint.FontFamily=new FontFamily("Consolas");fingerprint.LineHeight=19;
            AutomationProperties.SetAutomationId(fingerprint,"PhoneFingerprint");
            Add(panel,Box(Col(T("SHA-256",12,Muted,true),Space(fingerprint,0,4)),Bg,10,7),12);
            var digits=Loc.Raw("",22,Ink,true);
            digits.FontFamily=new FontFamily("Consolas");
            AutomationProperties.SetAutomationId(digits,"PhoneCode");
            var show=Btn("Show code",null,null,Tile,Ink);
            AutomationProperties.SetAutomationId(show,"RevealPhone");
            bool visible=false;
            void Reveal(bool yes){
                string code=yes&&session==phoneBridge&&!session.Closed?pairing.Code:"";
                visible=code.Length==8;
                digits.Text=visible?code.Substring(0,4)+" "+code.Substring(4):"•••• ••••";
                // Only expose the digits to assistive technology while the
                // user explicitly displays them. Do not retain them in Loc.
                AutomationProperties.SetName(digits,Loc.Text("Pairing code")+(visible?" · "+digits.Text:""));
                Look(show,visible?"Hide code":"Show code",null,Tile,Ink);
            }
            show.Click+=(s,e)=>Reveal(!visible);
            void Hidden(object sender,DependencyPropertyChangedEventArgs e){if(!IsVisible)Reveal(false);}
            IsVisibleChanged+=Hidden;
            erase=()=>{IsVisibleChanged-=Hidden;digits.Text="";AutomationProperties.SetName(digits,"");};
            Reveal(false);
            Add(panel,Split(digits,show),12);
            int seconds=-1;
            phoneUpdate=()=>{
                if(seconds==pairing.Seconds)return;
                seconds=pairing.Seconds;
                countdown.Text=(seconds/60)+":"+(seconds%60).ToString("00",Inv);
                countdown.Foreground=B(seconds<=15?Gold:Ink);
            };
            phoneUpdate();
        }

        Task PreparePhone(IPAddress selected,Func<IPAddress,bool,PhoneSession> create){
            var panel=PanelView("Phone remote");
            bool simulation=app.Fake;
            int attempt=panelGeneration;
            phonePanelOpen=true;
            Add(panel,T("Preparing certificate…",19,Ink,true),0);
            Add(panel,Loc.Raw(selected.ToString(),16,Muted),6);
            var cancel=Btn("Cancel pairing",OpenPhone,"stop",RedDim,Red);
            AutomationProperties.SetAutomationId(cancel,"CancelPhoneStart");
            Footer(cancel);
            void Hidden(object sender,DependencyPropertyChangedEventArgs e){if(!IsVisible)ClosePanel();}
            IsVisibleChanged+=Hidden;
            panelCleanup=()=>{
                IsVisibleChanged-=Hidden;phonePanelOpen=false;
                Layout();
            };
            Layout();
            // Only the dispatcher can open a listener. The worker owns the
            // temporary certificate until that exact panel accepts it.
            var ui=Dispatcher;
            return Task.Run(async()=>{
                PhoneSession identity=null;
                try{
                    try{identity=create(selected,simulation);}
                    catch(Exception){/* Report the failure only if this panel is still open. */}
                    if(ui.HasShutdownStarted||ui.HasShutdownFinished)return;
                    await ui.InvokeAsync(()=>{
                        if(ui.HasShutdownStarted||!phonePanelOpen||attempt!=panelGeneration||phoneBridge!=null)return;
                        if(identity!=null){
                            try{
                                phoneBridge=new RemoteBridge(app,selected,identity);
                                identity=null;
                            }catch(Exception){/* Address unavailable or port already in use. */}
                        }
                        if(phoneBridge==null){
                            OpenPhone();
                            Message("Pairing could not start. Refresh the address list and check that port 47633 is available.");
                            return;
                        }
                        phoneEnded=false;
                        if(phoneTimer==null){
                            phoneTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
                            phoneTimer.Tick+=(s,e)=>PhoneTick();
                        }
                        phoneTimer.Start();UpdatePhoneButton();OpenPhone();
                    },DispatcherPriority.Background).Task.ConfigureAwait(false);
                }catch(OperationCanceledException){/* Dispatcher shutdown. */}
                finally{identity?.Dispose();}
            });
        }

        void ChoosePhoneAddress(StackPanel panel){
            if(phoneEnded){
                Add(panel,T("Phone access ended",19,Ink,true),0);
                Add(panel,Note("This session ended. Choose an address to start again."),5);
            }else{
                Add(panel,T("Pair a phone",21,Ink,true),0);
                Add(panel,Note("Control pads and voices from one phone on the same trusted private network. Only this PC can arm or unmute."),6);
            }
            if(app.Fake)Add(panel,Note("Simulation uses this PC only. A phone cannot connect.",Gold),8);
            IPAddress[] options;
            try{
                options=app.Fake?new[]{IPAddress.Loopback}:
                    PhoneSession.Addresses().Select(a=>a.Address).Distinct().ToArray();
            }catch(NetworkInformationException){options=new IPAddress[0];}
            IPAddress selected=null;
            int generation=panelGeneration;
            var start=Btn("Start pairing",()=>{
                if(selected==null||phoneBridge!=null||!phonePanelOpen||generation!=panelGeneration)return;
                _=PreparePhone(selected,(ip,simulation)=>new PhoneSession(ip,simulation));
            },"phone",Mint,MintInk);
            start.IsEnabled=false;
            AutomationProperties.SetAutomationId(start,"StartPhone");
            Section(panel,"Choose this PC’s address");
            if(options.Length==0)Add(panel,Note("No private Wi-Fi or Ethernet address found. Connect to your private network and refresh.",Gold));
            var choices=options.Select(ip=>Btn(ip.ToString(),null,"link",Tile,Ink)).ToArray();
            for(int i=0;i<options.Length;i++){
                int index=i;
                AutomationProperties.SetAutomationId(choices[i],"PhoneAddress"+i);
                choices[i].Click+=(s,e)=>{
                    selected=options[index];start.IsEnabled=true;
                    for(int k=0;k<options.Length;k++){
                        bool on=index==k;
                        Look(choices[k],options[k].ToString(),on?"check":"link",on?MintDim:Tile,on?Mint:Ink);
                        Ui.Name(choices[k],options[k]+(on?" · On":""));
                    }
                };
                Add(panel,choices[i],7);
            }
            Add(panel,Btn("Refresh addresses",OpenPhone,null,Clear,Muted),4);
            Add(panel,Note("Use a trusted private network only. The phone can read pad names, play sounds when armed, stop sounds and mute Relay.",Ink,13));
            Add(panel,Note("Pairing opens HTTPS port 47633 for this session. Relay leaves firewall settings unchanged.",Muted,12));
            Footer(start);
        }
    }
}
