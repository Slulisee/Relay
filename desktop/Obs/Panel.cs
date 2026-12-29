using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        ObsClient obs;
        ObsScene obsProgram;
        List<ObsItem> obsSources;
        ObsItem obsSelected;
        bool obsBusy,obsListening;
        Action obsRedraw;
        string obsNotice;
        int obsPort=4455;

        void EndObs(string notice=null)
        {
            var client=obs;
            obs=null;obsProgram=null;obsSources=null;obsSelected=null;obsBusy=false;
            obsNotice=notice;
            if(client!=null){client.Links.Clear();client.Dispose();}
            obsRedraw?.Invoke();
        }
        void ProgramEvent(ObsClient client,ObsScene scene)
        {
            if(client!=obs||client.Closed||obsProgram==null)return;
            obsProgram=scene;obsSources=null;obsSelected=null;obsNotice=null;
            string board;
            if(client.Links.TryGetValue(scene.Key,out board))
            {
                if(!app.Boards.Contains(board))client.Links.Remove(scene.Key);
                else if(app.Board!=board||find.Text.Length>0)SelectBoard(board);
            }
            obsRedraw?.Invoke();
        }
        async Task BeginObs(string password)
        {
            if(obs!=null||obsBusy)return;
            var client=obs=new ObsClient();
            obsNotice=null;obsBusy=true;
            client.Changed=scene=>Dispatcher.BeginInvoke((Action)(()=>ProgramEvent(client,scene)));
            client.Lost=()=>Dispatcher.BeginInvoke((Action)(()=>{
                if(obs==client)EndObs("OBS disconnected. Session links cleared.");
            }));
            obsRedraw?.Invoke();
            try
            {
                var connecting=client.Connect(obsPort,password);
                password=null;
                await connecting;
                var scene=await client.Program();
                if(obs!=client||client.Closed)return;
                obsProgram=client.Latest??scene;obsBusy=false;obsRedraw?.Invoke();
            }
            catch{if(obs==client)EndObs("Check the OBS port, password and authentication setting.");}
            finally{password=null;}
        }
        async Task ObsAction(ObsItem item)
        {
            var client=obs;
            var scene=obsProgram;
            if(client==null||scene==null||obsBusy)return;
            obsBusy=true;obsNotice=null;obsRedraw?.Invoke();
            try
            {
                if(item==null)
                {
                    var current=await client.Program();
                    if(client!=obs||obsProgram!=scene)return;
                    if(current.Name!=scene.Name||current.Key!=scene.Key){ProgramEvent(client,current);scene=current;}
                    var sources=await client.Items(scene);
                    if(obs==client&&obsProgram==scene){obsSources=sources;obsSelected=null;}
                }
                else
                {
                    bool visible=await client.Toggle(item);
                    if(client==obs&&obsProgram==scene){item.Visible=visible;obsNotice=visible?"Source shown":"Source hidden";}
                }
            }
            catch
            {
                if(client==obs)
                {
                    if(client.Closed)EndObs("OBS disconnected. Session links cleared.");
                    else{obsSources=null;obsSelected=null;obsNotice="Check the program scene and refresh sources.";}
                }
            }
            finally{if(obs==client){obsBusy=false;obsRedraw?.Invoke();}}
        }
        void OpenObs()
        {
            if(!obsListening){Closed+=(s,e)=>{obsRedraw=null;EndObs();};obsListening=true;}
            bool restore=obsRedraw!=null&&obsProgram!=null&&panelScroll!=null;
            double offset=restore?panelScroll.VerticalOffset:0;
            var panel=PanelView("OBS Studio");
            if(restore)
            {
                var scroll=panelScroll;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                    if(panelScroll!=scroll)return;
                    if(obsSources!=null)scroll.ScrollToEnd();
                    else scroll.ScrollToVerticalOffset(offset);
                }));
            }
            obsRedraw=OpenObs;
            var client=obs;
            var scene=obsProgram;
            PasswordBox password=null;
            panelCleanup=()=>{password?.Clear();obsRedraw=null;};
            Add(panel,Note("Local sessions only. Relay never starts a stream or changes the OBS scene."),0);
            if(!String.IsNullOrEmpty(obsNotice))Add(panel,Note(obsNotice,Ink));
            if(client==null)
            {
                Section(panel,"WebSocket 5");
                Add(panel,Note("In OBS, open Tools → WebSocket Server Settings. Enable the server and authentication. Use the same port and password here."));
                var port=Entry(obsPort.ToString(Inv),"Port");port.MaxLength=5;
                password=new PasswordBox{Background=B(Bg),Foreground=B(Ink),CaretBrush=B(Mint),MaxLength=512,
                    BorderThickness=new Thickness(0),FontSize=14,MinHeight=22,VerticalContentAlignment=VerticalAlignment.Center};
                Ui.Name(password,"OBS password");
                password.IsKeyboardFocusWithinChanged+=(s,e)=>{if(panelScroll!=null&&obsRedraw!=null)keyGrab=password.IsKeyboardFocusWithin;};
                password.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){ClosePanel();e.Handled=true;}};
                port.Width=78;
                Add(panel,Labeled("Port",Split(Space(T("127.0.0.1",14,Muted),0,0,14),Field(port))));
                Add(panel,Labeled("OBS password",Box(password,Bg,9,8,Line)));
                Add(panel,Note("The password is never saved. Closing this panel keeps an active session connected.",Muted,12));
                Footer(Btn("Connect",()=>{
                    int number;
                    bool missing;
                    using(var secret=password.SecurePassword)missing=secret.Length==0;
                    if(!Int32.TryParse(port.Text,out number)||number<1||number>65535||missing)
                    {Message("Enter a port from 1 to 65535 and the OBS password.");return;}
                    obsPort=number;
                    _=BeginObs(password.Password);
                    password.Clear();
                },null,Mint,MintInk));
                return;
            }
            Footer(Btn(scene==null?"Cancel":"Disconnect",()=>EndObs(),null,RedDim,Red));
            if(scene==null){Add(panel,Note("Connecting to OBS…",Mint));return;}
            Section(panel,"Program scene");
            Add(panel,Box(Loc.Raw(scene.Name,17,Mint,true),Bg,12,9));
            string linked;
            client.Links.TryGetValue(scene.Key,out linked);
            var choices=app.Boards.ToList();
            var board=choices.FirstOrDefault(x=>x==linked)??choices.FirstOrDefault(x=>x==app.Board)??choices.FirstOrDefault();
            if(linked==null)Add(panel,Note("When this scene goes live, open the linked board. Links last until disconnect."));
            if(board!=null)
            {
                var picker=Pick("Board",choices,board,x=>board=x);
                var link=Btn("Link board",()=>{
                    if(obs==client&&scene==obsProgram&&app.Boards.Contains(board)){client.Links[scene.Key]=board;SelectBoard(board);OpenObs();}
                },null,MintDim,Mint);
                Add(panel,Split(picker,Space(link,7)));
            }
            else Add(panel,Note("Create a board first."));
            if(linked!=null)Add(panel,Split(Loc.Raw(Loc.Text("Linked")+" · "+linked,14,Mint,true),Btn("Unlink",()=>{client.Links.Remove(scene.Key);OpenObs();})));
            if(client.Links.Count>1||linked==null&&client.Links.Count!=0)Add(panel,Btn("Clear all links",()=>{client.Links.Clear();OpenObs();}));
            Section(panel,"Source visibility");
            Add(panel,Note("Choose a top-level source in the program scene. Visibility changes only when you press Show or Hide."));
            var refresh=Btn("Refresh sources",()=>{_=ObsAction(null);});
            refresh.IsEnabled=!obsBusy;
            Add(panel,refresh);
            if(obsSources==null)return;
            if(obsSources.Count==0){Add(panel,Note("No sources in this scene."));return;}
            Func<ObsItem,string> caption=x=>"#"+x.Id+"  ·  "+x.Name;
            var sources=obsSources;
            var select=Pick("Source",sources.Select(caption).ToList(),obsSelected==null?"Choose source":caption(obsSelected),x=>{
                if(scene==obsProgram&&sources==obsSources){obsSelected=sources.First(y=>caption(y)==x);OpenObs();}
            });
            select.IsEnabled=!obsBusy;
            Add(panel,select);
            var chosen=obsSelected;
            if(chosen==null)return;
            var toggle=Btn(chosen.Visible?"Hide source":"Show source",()=>{if(scene==obsProgram&&chosen==obsSelected)_=ObsAction(chosen);},null,MintDim,Mint);
            toggle.IsEnabled=!obsBusy;
            Add(panel,toggle);
        }
    }
}
