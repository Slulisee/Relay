#pragma once
#include <windows.h>
#include <algorithm>
#include <atomic>
#include <memory>
#include <mutex>
#include <shared_mutex>
#include <stdexcept>
#include <string>

namespace relay {
// A pipe connection pins its actual client process once. Never trust a PID
// in the command stream, or reopen a PID after a disconnect or owner loss.
class OwnerWatch {
    struct Process {
        HANDLE handle=nullptr;
        DWORD id=0;
        FILETIME created{};
        std::wstring image;
        ~Process(){if(handle)CloseHandle(handle);}
        bool alive()const{return WaitForSingleObject(handle,0)==WAIT_TIMEOUT;}
        bool same(const Process& other)const{
            return id==other.id&&CompareFileTime(&created,&other.created)==0;
        }
    };
    using Ref=std::shared_ptr<Process>;
    static std::wstring image(HANDLE handle){
        std::wstring path(32768,L'\0');
        DWORD size=DWORD(path.size());
        if(!QueryFullProcessImageNameW(handle,0,path.data(),&size))return {};
        path.resize(size);return path;
    }
    static bool matches(const std::wstring& a,const std::wstring& b){
        return CompareStringOrdinal(a.c_str(),-1,b.c_str(),-1,TRUE)==CSTR_EQUAL;
    }
    static Ref pin(DWORD pid){
        auto p=std::make_shared<Process>();
        p->handle=OpenProcess(SYNCHRONIZE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
        FILETIME exit{},kernel{},user{};
        if(!p->handle||!GetProcessTimes(p->handle,&p->created,&exit,&kernel,&user))return {};
        p->image=image(p->handle);p->id=pid;
        if(p->image.empty()||!p->alive())return {};
        return p;
    }
    static bool recovery(const std::string& line){
        if(line=="RECOVER\tVM")return true;
        constexpr char prefix[]="RECOVER\tWASAPI\t";
        return line.starts_with(prefix)&&line.size()>sizeof(prefix)-1&&line.back()!='\t'&&
               line.find("\t\t")==std::string::npos&&std::count(line.begin(),line.end(),'\t')==4&&
               std::none_of(line.begin(),line.end(),[](unsigned char c){return (c<32&&c!='\t')||c==127;});
    }
    Ref owner;
    const bool test;
    HANDLE changed=nullptr;
    std::mutex state;
    std::shared_mutex work;
    bool held=false;
    unsigned long long generation=1;
    std::atomic<bool> closing=false;
public:
    struct Client {
        Ref process;
        unsigned long long session=0;
    };
    OwnerWatch(DWORD pid,bool tagged):test(tagged){
        if(!pid)return;
        owner=pin(pid);
        if(!owner)throw std::runtime_error("Relay desktop is unavailable");
        if(!test){
            auto path=image(GetCurrentProcess());
            const auto slash=path.find_last_of(L'\\');
            if(slash==std::wstring::npos||!matches(path.substr(0,slash+1)+L"Relay.exe",owner->image))
                throw std::runtime_error("Expected the matching Relay desktop");
        }
        changed=CreateEventW(nullptr,FALSE,FALSE,nullptr);
        if(!changed)throw std::runtime_error("Cannot start the desktop watcher");
    }
    ~OwnerWatch(){if(changed)CloseHandle(changed);}
    HANDLE update()const{return changed;}
    HANDLE target(){
        std::lock_guard lock(state);
        return held||!owner?nullptr:owner->handle;
    }
    bool connect(HANDLE pipe,Client& peer){
        DWORD pid=0,ours=0,theirs=0;
        if(!GetNamedPipeClientProcessId(pipe,&pid)||!ProcessIdToSessionId(pid,&theirs)||
           !ProcessIdToSessionId(GetCurrentProcessId(),&ours)||ours!=theirs)return false;
        if(!changed)return true; // Unowned CLI, same user and same Windows session.
        peer.process=pin(pid);
        if(!peer.process)return false;
        std::lock_guard lock(state);
        // A client opened for the held session can reuse all its links after
        // recovery. A pipe opened during the old session can never cross over.
        peer.session=generation+unsigned(held||!owner->alive());
        return true;
    }
    template<class Controller>
    bool lost(Controller& app){
        // The watcher must be able to latch mute during a slow LOAD or save.
        // Only a new claim has to wait for old work to finish.
        std::lock_guard lock(state);
        if(app.ownerExited())return true;
        held=true;
        return false;
    }
    template<class Controller>
    std::string execute(Controller& app,const Client& peer,std::string line){
        constexpr auto denied="ERR\tAnother desktop owns this session.";
        if(!changed||line=="STATUS"||line=="HEALTH"||line=="HEALTH\tPERIOD"||
           line=="HEALTH\tSIGNAL"||line=="HEALTH\tHOLD")return app.execute(std::move(line));
        if(recovery(line)){
            std::unique_lock exclusive(work,std::try_to_lock);
            if(!exclusive)return "ERR\tAudio control is busy. Try recovery again.";
            std::lock_guard lock(state);
            if(!held||closing||peer.session!=generation+1||!peer.process->alive()||
               !matches(peer.process->image,owner->image))return denied;
            auto answer=app.recoverMuted(line);
            if(answer=="OK"){
                owner=peer.process;held=false;++generation;
                SetEvent(changed);
            }
            return answer;
        }
        std::shared_lock shared(work);
        {
            std::lock_guard lock(state);
            if(closing||!peer.process->alive())return denied;
            // Only tagged, device-free command fixtures may use a separate
            // sentinel and driver, and only before the first handoff.
            const bool fixture=test&&generation==1;
            if(held){
                if(line!="QUIT"||(!fixture&&peer.session!=generation+1)||
                   !matches(peer.process->image,owner->image))return denied;
            }else if(peer.session!=generation||!owner->alive()||(!fixture&&!owner->same(*peer.process)))return denied;
        }
        const bool quit=line=="QUIT";
        auto answer=app.execute(std::move(line));
        if(quit&&answer=="OK")closing=true;
        return answer;
    }
};
}
