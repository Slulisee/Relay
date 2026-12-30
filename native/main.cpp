#include "Commands.h"
#include "OwnerWatch.h"
#include <sddl.h>
#include <wtsapi32.h>
#include <cstdio>
#include <iostream>
#include <string>
#include <memory>
#include <array>
#include <stdexcept>
#include "SceneAudition.inl"
using namespace relay;
namespace {
struct Owned {
    HANDLE value=nullptr;
    ~Owned(){if(value&&value!=INVALID_HANDLE_VALUE)CloseHandle(value);}
};
struct Local {
    void* ptr=nullptr;
    ~Local(){if(ptr)LocalFree(ptr);}
};
std::wstring currentSid(){
    Owned token;
    if(!OpenProcessToken(GetCurrentProcess(),TOKEN_QUERY,&token.value))throw std::runtime_error("Cannot query local user");
    DWORD size=0;
    GetTokenInformation(token.value,TokenUser,nullptr,0,&size);
    std::vector<unsigned char> data(size);
    if(!size||!GetTokenInformation(token.value,TokenUser,data.data(),size,&size))throw std::runtime_error("Cannot read user token");
    LPWSTR text=nullptr;
    if(!ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER*>(data.data())->User.Sid,&text))throw std::runtime_error("Cannot read user SID");
    Local local{text};
    return text;
}
void serve(HANDLE pipe,HANDLE done,Controller& controller,OwnerWatch& watch){
    std::array<char,4096> bytes{};
    auto stopping=[&]{return WaitForSingleObject(done,0)==WAIT_OBJECT_0;};
    while(!stopping()){
        if(!ConnectNamedPipe(pipe,nullptr)&&GetLastError()!=ERROR_PIPE_CONNECTED){
            if(!stopping())Sleep(20);
            continue;
        }
        OwnerWatch::Client peer;
        if(!watch.connect(pipe,peer)){
            DisconnectNamedPipe(pipe);continue;
        }
        std::string request;
        bool connected=true;
        while(connected&&!stopping()){
            DWORD n=0;
            if(!ReadFile(pipe,bytes.data(),DWORD(bytes.size()),&n,nullptr)||!n)break;
            for(DWORD i=0;i<n;++i){
                char c=bytes[i];
                if(c!='\n'){
                    if(request.size()>=65535){connected=false;break;}
                    request+=c;
                    continue;
                }
                if(request.ends_with('\r'))request.pop_back();
                if(request=="\xEF\xBB\xBFQUIT")request="QUIT";
                bool quitting=request=="QUIT";
                std::string answer=request.ends_with('\r')?"ERR\tInvalid control character":
                    watch.execute(controller,peer,std::move(request));
                request.clear();
                bool exit=quitting&&answer=="OK";
                answer+='\n';
                DWORD sent=0;
                bool success=WriteFile(pipe,answer.data(),DWORD(answer.size()),&sent,nullptr)&&sent==answer.size();
                if(exit){SetEvent(done);return;}
                if(!success){connected=false;break;}
            }
        }
        DisconnectNamedPipe(pipe);
    }
}
LRESULT CALLBACK events(HWND window,UINT msg,WPARAM wp,LPARAM lp){
    auto* app=reinterpret_cast<Controller*>(GetWindowLongPtrW(window,GWLP_USERDATA));
    if(msg==WM_WTSSESSION_CHANGE&&app){
        if(wp==WTS_SESSION_LOCK||wp==WTS_SESSION_LOGOFF||wp==WTS_REMOTE_DISCONNECT||wp==WTS_CONSOLE_DISCONNECT)app->execute("LOCK");
        if(wp==WTS_SESSION_UNLOCK||wp==WTS_REMOTE_CONNECT||wp==WTS_CONSOLE_CONNECT)app->execute("UNLOCK");
    }
    if(msg==WM_POWERBROADCAST&&wp==PBT_APMSUSPEND&&app)app->execute("SUSPEND");
    if(msg==WM_ENDSESSION&&wp&&app)app->execute("DETACH");
    return DefWindowProcW(window,msg,wp,lp);
}
int service(bool fake,const std::wstring& sid,const std::wstring& suffix,DWORD owner){
    OwnerWatch watch(owner,!suffix.empty());
    auto app=std::make_unique<Controller>(fake);
    auto name=L"\\\\.\\pipe\\RelayB1-"+sid+suffix;
    auto dacl=L"D:P(A;;GA;;;"+sid+L")";
    Local descriptor;
    if(!ConvertStringSecurityDescriptorToSecurityDescriptorW(dacl.c_str(),SDDL_REVISION_1,&descriptor.ptr,nullptr))
        throw std::runtime_error("Cannot create local pipe ACL");
    SECURITY_ATTRIBUTES security{sizeof(SECURITY_ATTRIBUTES),descriptor.ptr,FALSE};
    Owned done{CreateEventW(nullptr,TRUE,FALSE,nullptr)};
    if(!done.value)throw std::runtime_error("Cannot start shutdown event");
    std::array<Owned,4> pipes{};
    std::vector<std::thread> sessions;
    for(size_t i=0;i<pipes.size();i++){
        pipes[i].value=CreateNamedPipeW(name.c_str(),PIPE_ACCESS_DUPLEX|(i==0?FILE_FLAG_FIRST_PIPE_INSTANCE:0),
            PIPE_TYPE_BYTE|PIPE_READMODE_BYTE|PIPE_WAIT|PIPE_REJECT_REMOTE_CLIENTS,
            DWORD(pipes.size()),65536,65536,200,&security);
        if(pipes[i].value==INVALID_HANDLE_VALUE)throw std::runtime_error("Cannot open local control pipe ("+std::to_string(GetLastError())+")");
    }
    WNDCLASSW cls{};cls.lpfnWndProc=events;cls.hInstance=GetModuleHandleW(nullptr);cls.lpszClassName=L"RelayEngineEvents";
    RegisterClassW(&cls);
    HWND window=CreateWindowExW(0,cls.lpszClassName,L"Relay events",0,0,0,0,0,nullptr,nullptr,cls.hInstance,nullptr);
    if(window){
        SetWindowLongPtrW(window,GWLP_USERDATA,reinterpret_cast<LONG_PTR>(app.get()));
        WTSRegisterSessionNotification(window,NOTIFY_FOR_THIS_SESSION);
    }
    for(auto& pipe:pipes)sessions.emplace_back(serve,pipe.value,done.value,std::ref(*app),std::ref(watch));
    for(;;){
        // A live process handle can only be replaced after this thread has
        // seen its exit. A successful claim wakes even an idle held insert.
        HANDLE handles[]={done.value,watch.update(),watch.target()};
        DWORD count=handles[2]?3:owner?2:1;
        const auto wake=MsgWaitForMultipleObjects(count,handles,FALSE,INFINITE,QS_ALLINPUT);
        if(owner&&wake==WAIT_OBJECT_0+1)continue;
        if(count==3&&wake==WAIT_OBJECT_0+2){
            if(watch.lost(*app))break;
            continue;
        }
        if(wake!=WAIT_OBJECT_0+count)break;
        MSG message{};
        while(PeekMessageW(&message,nullptr,0,0,PM_REMOVE)){
            TranslateMessage(&message);DispatchMessageW(&message);
        }
    }
    SetEvent(done.value);
    for(auto& s:sessions){
        auto handle=s.native_handle();
        while(WaitForSingleObject(handle,10)==WAIT_TIMEOUT)CancelSynchronousIo(handle);
        s.join();
    }
    if(window){WTSUnRegisterSessionNotification(window);DestroyWindow(window);}
    return 0;
}
int diagnostics(int seconds){
    auto app=std::make_unique<Controller>(false);
    auto run=[&](const std::string& command){
        auto result=app->execute(command);
        std::cout<<command<<'\t'<<result<<'\n'<<std::flush;
        return result=="OK"||result.starts_with("OK\t");
    };
    bool ok=run("INSPECT");run("STATUS");
    if(seconds>0&&ok){
        ok=run("ATTACH");
        run("STATUS");
        if(ok){
            Sleep(DWORD(seconds)*1000);
            auto count=app->count();
            auto report=app->execute("STATUS");
            std::cout<<"STATUS\t"<<report<<"\nPass-through callbacks "<<count<<" meanUs "<<app->average()
                <<" peakUs "<<app->maximum()<<" misses "<<app->failures()<<"\n";
            ok=report.starts_with("OK\tattached\t")&&count>=3&&!app->failures();
        }
    }
    ok=run("DETACH")&&ok;
    run("STATUS");
    return ok?0:1;
}
}
int wmain(int argc,wchar_t** argv){
    try{
        if(argc==2&&!wcscmp(argv[1],L"--scene-audition"))return scene_audition::render();
        // CLI hosts keep their original independent lifetime. The desktop
        // opts in with an OS process handle, immune to subsequent PID reuse.
        DWORD owner=0;
        if(argc>=3&&!wcscmp(argv[argc-2],L"--owner")){
            wchar_t* end=nullptr;
            const DWORD pid=wcstoul(argv[argc-1],&end,10);
            DWORD mine=0,theirs=0;
            if(!pid||*end||pid==GetCurrentProcessId()||
               !ProcessIdToSessionId(pid,&theirs)||!ProcessIdToSessionId(GetCurrentProcessId(),&mine)||mine!=theirs)return 2;
            owner=pid;
            argc-=2;
        }
        const bool test=argc==3&&std::wstring(argv[1])==L"--fake-test";
        const bool fake=test||(argc==2&&std::wstring(argv[1])==L"--fake");
        bool probe=argc==2&&std::wstring(argv[1])==L"--probe";
        bool pass=argc==3&&std::wstring(argv[1])==L"--pass-test";
        if((argc>1&&!fake&&!probe&&!pass)||(owner&&(probe||pass))){
            std::cerr<<"RelayEngine.exe [--fake | --probe | --pass-test <1..600>]\n";
            return 2;
        }
        auto sid=currentSid();
        std::wstring suffix;
        if(test){
            std::wstring tag=argv[2];
            if(tag.empty()||tag.size()>32||tag.find_first_not_of(L"0123456789abcdefABCDEF")!=std::wstring::npos)return 2;
            suffix=L"-test-"+tag;
        }
        std::wstring key=L"Local\\RelayB1-"+sid+suffix;
        Owned singleton{CreateMutexW(nullptr,FALSE,key.c_str())};
        if(!singleton.value||GetLastError()==ERROR_ALREADY_EXISTS){
            std::cerr<<"Relay Engine is already active or the session is unavailable\n";return 3;
        }
        if(probe||pass){
            int sec=pass?_wtoi(argv[2]):0;
            if(pass&&(sec<1||sec>600))return 2;
            return diagnostics(sec);
        }
        return service(fake,sid,suffix,owner);
    }catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 1;}
}
