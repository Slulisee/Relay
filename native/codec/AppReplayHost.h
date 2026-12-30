#pragma once
#include "AppReplay.h"
#include <atomic>
#include <cwchar>
#include <thread>
#include <wtsapi32.h>
#pragma comment(lib,"user32.lib")
#pragma comment(lib,"wtsapi32.lib")

namespace app_replay {
inline bool number(const wchar_t* text,uint64_t& value)noexcept{
    value=0;
    for(;*text;++text){
        if(*text<L'0'||*text>L'9')return false;
        const auto digit=uint64_t(*text-L'0');
        if(value>(UINT64_MAX-digit)/10)return false;
        value=value*10+digit;
    }
    return value!=0;
}
inline bool allowed(const wchar_t* path)noexcept{
    auto name=std::wcsrchr(path,L'\\');
    name=name?name+1:path;
    return *name&&_wcsnicmp(name,L"relay",5)&&_wcsnicmp(name,L"voicemeeter",11)&&_wcsicmp(name,L"audiodg.exe");
}
inline bool stopSession(UINT msg,WPARAM event)noexcept{
    return (msg==WM_WTSSESSION_CHANGE&&(event==WTS_SESSION_LOCK||event==WTS_SESSION_LOGOFF||
            event==WTS_REMOTE_DISCONNECT||event==WTS_CONSOLE_DISCONNECT))||
           (msg==WM_POWERBROADCAST&&(event==PBT_APMSUSPEND||event==PBT_APMRESUMEAUTOMATIC))||
           msg==WM_ENDSESSION||msg==WM_CLOSE;
}

class Control {
    HANDLE source;
    HANDLE input=GetStdHandle(STD_INPUT_HANDLE),output=GetStdHandle(STD_OUTPUT_HANDLE);
    std::atomic<int> canceled{-1};
    std::atomic<bool> ready{false};
    std::atomic<uint64_t> request{0};
    static LRESULT CALLBACK events(HWND window,UINT msg,WPARAM event,LPARAM data){
        auto self=reinterpret_cast<Control*>(GetWindowLongPtrW(window,GWLP_USERDATA));
        if(self&&stopSession(msg,event))self->canceled=6;
        return DefWindowProcW(window,msg,event,data);
    }
    HWND window=nullptr;
    bool watchSession(){
        WNDCLASSW cls{};
        cls.lpfnWndProc=events;cls.hInstance=GetModuleHandleW(nullptr);cls.lpszClassName=L"RelayAppReplayEvents";
        if(!RegisterClassW(&cls))return false;
        // A hidden top-level window receives power broadcasts too.
        window=CreateWindowExW(0,cls.lpszClassName,L"",0,0,0,0,0,nullptr,nullptr,cls.hInstance,nullptr);
        if(!window)return false;
        SetWindowLongPtrW(window,GWLP_USERDATA,reinterpret_cast<LONG_PTR>(this));
        if(!WTSRegisterSessionNotification(window,NOTIFY_FOR_THIS_SESSION))return false;
        LPWSTR data=nullptr;DWORD size=0;
        if(!WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE,WTS_CURRENT_SESSION,WTSSessionInfoEx,&data,&size))return false;
        const auto info=reinterpret_cast<const WTSINFOEXW*>(data);
        const bool active=size>=sizeof(WTSINFOEXW)&&info->Level==1&&
            info->Data.WTSInfoExLevel1.SessionState==WTSActive&&
            info->Data.WTSInfoExLevel1.SessionFlags==WTS_SESSIONSTATE_UNLOCK;
        WTSFreeMemory(data);
        return active;
    }
    void command(){
        DWORD available=0;
        if(!PeekNamedPipe(input,nullptr,0,nullptr,&available,nullptr)){
            canceled=request.load()?8:0;return;
        }
        if(!available)return;
        char c=0;DWORD bytes=0;
        if(!ReadFile(input,&c,1,&bytes,nullptr)||bytes!=1){canceled=8;return;}
        if(c=='C')canceled=request.load()?8:0;
        else if(c=='S'&&ready.load()&&!request.load())request=now();
        else canceled=8;
    }
public:
    explicit Control(HANDLE proc):source(proc){}
    ~Control(){
        if(window){WTSUnRegisterSessionNotification(window);DestroyWindow(window);}
    }
    bool alive()const noexcept{return canceled.load()<0&&WaitForSingleObject(source,0)==WAIT_TIMEOUT;}
    uint64_t snapshot()const noexcept{return request.load();}
    bool write(const void* ptr,size_t size)const noexcept{
        const auto bytes=static_cast<const uint8_t*>(ptr);
        for(size_t offset=0;offset<size;){
            DWORD sent=0;
            if(!alive()||!WriteFile(output,bytes+offset,DWORD(std::min<size_t>(size-offset,32768)),&sent,nullptr)||!sent)return false;
            offset+=sent;
        }
        return true;
    }
    bool announce(){
        ready=true;
        return write("READY\n",6);
    }
    int deliver(const Ring& ring)const{
        return ring.snapshot([&](const void* ptr,size_t bytes){return write(ptr,bytes);});
    }
    template<class Capture> int run(DWORD pid,unsigned seconds,Capture capture){
        ULONG parent=0;
        if(GetFileType(input)!=FILE_TYPE_PIPE||GetFileType(output)!=FILE_TYPE_PIPE)return 8;
        if((GetNamedPipeServerProcessId(input,&parent)&&parent==pid)||
           (GetNamedPipeClientProcessId(input,&parent)&&parent==pid))return 3;
#ifndef RELAY_APP_REPLAY_TEST
        if(!watchSession())return 6;
#endif
        // The control thread consumes cancellation even during activation or
        // a blocked output write. Only a snapshot has a transfer deadline.
        command();
        if(canceled.load()>=0)return canceled.load();
        const auto start=GetTickCount64();
        int result=9;
        std::thread worker([&]{
            try{result=capture(*this,pid,seconds);}catch(...){result=9;}
        });
        HANDLE handles[]={worker.native_handle(),source};
        ULONGLONG transfer=0;
        while(canceled.load()<0){
            DWORD wake=MsgWaitForMultipleObjects(2,handles,FALSE,10,QS_ALLINPUT);
            if(wake==WAIT_OBJECT_0)break;
            if(wake==WAIT_OBJECT_0+1){canceled=3;break;}
            if(wake==WAIT_FAILED){canceled=8;break;}
            MSG msg{};
            while(PeekMessageW(&msg,nullptr,0,0,PM_REMOVE)){
                if(msg.message==WM_QUIT){canceled=6;break;}
                DispatchMessageW(&msg);
            }
            if(canceled.load()>=0)break;
            command();
            const auto time=GetTickCount64();
            if(!ready.load()&&time-start>=7000)canceled=5;
            if(snapshot()&&!transfer)transfer=time;
            if(transfer&&time-transfer>=8000)canceled=8;
        }
        if(WaitForSingleObject(source,0)!=WAIT_TIMEOUT)canceled=3;
        if(canceled.load()>=0){
            CancelSynchronousIo(worker.native_handle());
            // Only our own single-use helper can be terminated. A stuck
            // external COM call must not outlive the consent or parent.
            if(WaitForSingleObject(worker.native_handle(),1000)!=WAIT_OBJECT_0)
                TerminateProcess(GetCurrentProcess(),DWORD(canceled.load()));
        }
        worker.join();
        return canceled.load()>=0?canceled.load():result;
    }
};

template<class Capture> int serve(int argc,wchar_t** argv,Capture capture){
    uint64_t target=0,created=0,seconds=0;
    if(argc!=5||wcscmp(argv[1],L"--replay")||!number(argv[2],target)||target>UINT32_MAX||
       !number(argv[3],created)||!number(argv[4],seconds)||!window(seconds))return 1;
    DWORD pid=DWORD(target),mine=0,theirs=0;
    if(pid==GetCurrentProcessId())return 2;
    HANDLE proc=OpenProcess(SYNCHRONIZE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
    if(!proc)return 3;
    int result=3;
    FILETIME born{},exit{},cpu{},user{};
    wchar_t path[32768]{};DWORD size=32768;
    if(ProcessIdToSessionId(pid,&theirs)&&ProcessIdToSessionId(GetCurrentProcessId(),&mine)&&mine==theirs&&
       GetProcessTimes(proc,&born,&exit,&cpu,&user)&&
       (uint64_t(born.dwHighDateTime)<<32|born.dwLowDateTime)==created&&
       QueryFullProcessImageNameW(proc,0,path,&size)&&allowed(path)&&WaitForSingleObject(proc,0)==WAIT_TIMEOUT){
        try{Control control(proc);result=control.run(pid,unsigned(seconds),capture);}catch(...){result=9;}
    }
    CloseHandle(proc);
    return result;
}
}
