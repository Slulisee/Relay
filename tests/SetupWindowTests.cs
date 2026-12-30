// Compile against installer/Setup.cs with /main:SetupWindowTests.
// No setup payload, installer entry point, global input or desktop switch.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class SetupWindowTests
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr handle,int index,out int value,int bytes,out int used);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Startup {
        public int Size;
        public string Reserved,Desktop,Title;
        public int X,Y,Width,Height,CharsX,CharsY,Fill,Flags;
        public short Show,Unused;
        public IntPtr Buffer,Input,Output,Error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Child { public IntPtr Process,Thread;public int Id,Tid; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr p,IntPtr t,bool inherit,int flags,IntPtr env,string dir,ref Startup si,out Child child);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr process,uint timeout);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint result);

    static IntPtr desktop;
    static int passed,failed;
    static readonly string[] Languages={"en","de","fr","es"};
    static readonly string[] Cancel={"Cancel","Abbrechen","Annuler","Cancelar"};
    static readonly string[] Modes={"install","update","remove"};
    static readonly string[] Actions={"button","accessible","escape","window-close"};
    static readonly Type Window=typeof(RelaySetup.Install).GetNestedType("SetupWindow",BindingFlags.NonPublic);

    static void Check(bool success,string detail){
        if(!success)throw new InvalidOperationException(detail);
    }
    static void Private(){
        int input,used;
        Check(desktop!=IntPtr.Zero&&GetUserObjectInformation(desktop,6,out input,4,out used)&&input==0,
              "Private desktop is required.");
    }
    static T Field<T>(Form form,string name){
        return (T)Window.GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
    }
    static void Trial(int mode,int lang,string action){
        Private();
        bool remove=mode==2,invoked=false,closed=false,timedOut=false;
        using(var form=(Form)Activator.CreateInstance(Window,new object[]{mode!=0,remove}))
        using(var timer=new System.Windows.Forms.Timer{Interval=500}){
            Field<ComboBox>(form,"picker").SelectedIndex=lang;
            var cancel=Field<Button>(form,"cancel");
            var go=Field<Button>(form,"go");
            Check(form.CancelButton==cancel && cancel.Text==Cancel[lang] && cancel.DialogResult==DialogResult.Cancel,
                  "Wrong Cancel binding.");
            Check(form.AcceptButton==(remove?cancel:go),"Wrong default action.");
            Check(Field<CheckBox>(form,"launch").Checked && !Field<CheckBox>(form,"shortcut").Checked,
                  "Unexpected checkbox defaults.");
            // Exercise the real Cancel button and dispatcher. Make the separate
            // install/remove action unreachable even on an accidental key binding.
            go.Enabled=false;
            Field<CheckBox>(form,"launch").Checked=false;
            form.FormClosed+=(s,e)=>closed=true;
            timer.Tick+=(s,e)=>{
                timer.Stop();
                timedOut=true;
                form.Close(); // always counts as a failure
            };
            form.Shown+=(s,e)=>form.BeginInvoke((Action)(()=>{
                Private();
                Check(form.Visible && form.Modal==remove && cancel.Enabled && cancel.Visible && !go.Enabled,
                      "Wrong form state.");
                invoked=true;
                timer.Start();
                switch(action){
                    case "button": cancel.PerformClick();break;
                    case "accessible": cancel.AccessibilityObject.DoDefaultAction();break;
                    case "escape":
                        // Dispatch VK_ESCAPE through WinForms' normal message loop.
                        Check(PostMessage(form.Handle,0x0100,(IntPtr)27,(IntPtr)0x00010001),"Post Escape");
                        break;
                    case "window-close":
                        Check(PostMessage(form.Handle,0x0010,IntPtr.Zero,IntPtr.Zero),"Post close");
                        break;
                }
            }));
            DialogResult result=DialogResult.None;
            if(remove)result=form.ShowDialog();
            else Application.Run(form);
            timer.Stop();
            bool ok=invoked&&closed&&!timedOut&&!form.Visible&&(!remove||result==DialogResult.Cancel);
            if(ok)++passed;else ++failed;
            Console.WriteLine("{0} mode={1} language={2} action={3} timeout={4} dialog={5}",
                              ok?"PASS":"FAIL",Modes[mode],Languages[lang],action,timedOut,result);
        }
    }

    static int Run(){
        desktop=GetThreadDesktop(GetCurrentThreadId());
        Private();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        for(int mode=0;mode<Modes.Length;mode++)
            for(int lang=0;lang<Languages.Length;lang++)
                foreach(var action in Actions) Trial(mode,lang,action);
        Private();
        Console.WriteLine("SUMMARY passed={0} failed={1} total={2}",passed,failed,passed+failed);
        return failed==0&&passed==48 ? 0 : 1;
    }
    [STAThread] public static int Main(string[] args){
        var exe=Assembly.GetExecutingAssembly().Location;
        var log=exe+".txt";
        if(args.Length==1&&args[0]=="--ui"){
            using(var output=new StreamWriter(new FileStream(log,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){
                output.AutoFlush=true;
                Console.SetOut(output);
                try{return Run();}catch(Exception e){Console.WriteLine(e);return 2;}
            }
        }
        string name="Relay_SetupTest_"+Guid.NewGuid().ToString("N");
        desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x87,IntPtr.Zero);
        Child child=new Child();
        try{
            Private();
            var si=new Startup{Size=Marshal.SizeOf(typeof(Startup)),Desktop=name};
            Check(CreateProcess(exe,new StringBuilder("\""+exe+"\" --ui"),IntPtr.Zero,IntPtr.Zero,false,0x08000000,
                  IntPtr.Zero,Path.GetDirectoryName(exe),ref si,out child),"Could not start the private test.");
            Check(WaitForSingleObject(child.Process,180000)==0,"Setup tests timed out.");
            uint result;
            Check(GetExitCodeProcess(child.Process,out result),"Missing child result.");
            Console.Write(File.ReadAllText(log));
            return (int)result;
        }catch(Exception e){Console.Error.WriteLine(e);return 2;}
        finally{
            if(child.Process!=IntPtr.Zero){
                if(WaitForSingleObject(child.Process,0)==258){
                    TerminateProcess(child.Process,2);
                    WaitForSingleObject(child.Process,5000);
                }
                CloseHandle(child.Process);
                CloseHandle(child.Thread);
            }
            if(desktop!=IntPtr.Zero)CloseDesktop(desktop);
        }
    }
}
