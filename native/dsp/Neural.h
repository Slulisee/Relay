// Optional Windows control adapter. Never call ensureNeuralWorker on an audio thread.
#pragma once
#include "Channel.h"
#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <cwchar>
#include <new>
#include "ProfileFiles.h"
#include <cstring>
namespace relay::neural {
class Worker {
    HANDLE mapping{},process{},wake{},ready{};
    Shared* sh{};
    Profile current{};
    wchar_t name[128]{};
    bool allocate() noexcept {
        if(sh)return true;
        LARGE_INTEGER stamp{}; QueryPerformanceCounter(&stamp);
        swprintf_s(name,L"Local\\Relay.Neural.%lu.%llu",GetCurrentProcessId(),
                   static_cast<unsigned long long>(stamp.QuadPart));
        HANDLE h=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(Shared),name);
        if(!h)return false;
        if(GetLastError()==ERROR_ALREADY_EXISTS) {CloseHandle(h);return false;}
        void* base=MapViewOfFile(h,FILE_MAP_READ|FILE_MAP_WRITE,0,0,sizeof(Shared));
        if(!base) {CloseHandle(h);return false;}
        // Only this control thread signals the worker. The render callback
        // continues to publish packets using the lock-free ring alone.
        wchar_t eventName[144]{};
        swprintf_s(eventName,L"%ls.wake",name);
        wake=CreateEventW(nullptr,FALSE,FALSE,eventName);
        if(wake&&GetLastError()==ERROR_ALREADY_EXISTS){
            CloseHandle(wake);wake=nullptr;
            UnmapViewOfFile(base);CloseHandle(h);return false;
        }
        swprintf_s(eventName,L"%ls.ready",name);
        ready=CreateEventW(nullptr,FALSE,FALSE,eventName);
        if(!ready||GetLastError()==ERROR_ALREADY_EXISTS){
            if(ready)CloseHandle(ready);
            if(wake)CloseHandle(wake);
            ready=wake=nullptr;
            UnmapViewOfFile(base);CloseHandle(h);return false;
        }
        mapping=h;
        sh=new(base) Shared{};
        link.store(sh,std::memory_order_release);
        return true;
    }
    bool waitReady(unsigned ticket,DWORD timeout) const noexcept {
        HANDLE signals[]={process,ready};
        const auto start=GetTickCount64();
        for(;;){
            const auto spent=GetTickCount64()-start;
            if(spent>=timeout)return false;
            if(WaitForMultipleObjects(2,signals,FALSE,timeout-DWORD(spent))!=WAIT_OBJECT_0+1)return false;
            // A reply from a timed-out attempt may have raced the next request.
            if(sh->acknowledged.load(std::memory_order_acquire)!=ticket)continue;
            return sh->warm.load(std::memory_order_acquire)&&!sh->quit.load(std::memory_order_acquire)&&
                   WaitForSingleObject(process,0)==WAIT_TIMEOUT;
        }
    }
    bool start() noexcept {
        wchar_t path[32768],cmd[32768];
        DWORD n=GetModuleFileNameW(nullptr,path,32768u);
        if(!n||n>32600)return false;
        wchar_t* slash=wcsrchr(path,L'\\');
        if(!slash)return false;
        wcscpy_s(slash+1,32768u-size_t(slash+1-path),L"RelayNeural.exe");
        if(swprintf_s(cmd,L"\"%ls\" --relay-worker %ls %lu",path,name,GetCurrentProcessId())<0)return false;
        STARTUPINFOW info{}; info.cb=sizeof(info);
        PROCESS_INFORMATION pi{};
        sh->warm=0;sh->quit=0;
        // The live worker communicates only over the mapping and events. Unlike
        // the command-line tools it never reads or writes a console stream.
        if(!ResetEvent(ready))return false;
        const unsigned ticket=++sh->request;
        if(!CreateProcessW(path,cmd,nullptr,nullptr,FALSE,DETACHED_PROCESS,nullptr,nullptr,&info,&pi))return false;
        CloseHandle(pi.hThread);
        process=pi.hProcess;
        if(waitReady(ticket,2000))return true;
        sh->quit=1;
        if(wake)SetEvent(wake);
        return false;
    }
public:
    bool ensure(int sr,int frames,int id) noexcept {
        if((sr!=44100&&sr!=48000&&sr!=96000)||frames<1||frames>2048||!allocate())return false;
        if(id==24) {
            Profile candidate;
            try {
                if(!read(activeLocation(),candidate))return false;
            } catch(...) {return false;}
            if(std::memcmp(&candidate,&current,sizeof(Profile))!=0) {
                sh->offer(candidate);current=candidate;
            }
        }
        if(process) {
            const DWORD status=WaitForSingleObject(process,0);
            if(status==WAIT_OBJECT_0){
                CloseHandle(process);process=nullptr;
                // The old consumer is gone. Retire its packets before another
                // worker can see them, including a retry before three misses.
                sh->generation.store(0,std::memory_order_release);
            }else if(status!=WAIT_TIMEOUT)return false;
        }
        const unsigned hop=sr>48000?512u:256u;
        sh->reserve.store(2+(unsigned(frames)+hop-1)/hop,std::memory_order_release);
        if(!process){
            if(!start())return false;
        }else{
            if(!sh->warm.load(std::memory_order_acquire)||sh->quit.load())return false;
            if(paused.load(std::memory_order_acquire)||GetTickCount()-sh->heartbeat>1500u){
                // A suspended process can still own the audio rings. A deliberate
                // retry must get a fresh reply before it can clear the pause.
                paused=1;
                const unsigned ticket=++sh->request;
                if(wake)SetEvent(wake);
                if(!waitReady(ticket,75))return false;
            }
        }
        paused=0;
        if(wake)SetEvent(wake);
        return true;
    }
    ~Worker() noexcept {
        link.store(nullptr,std::memory_order_release);
        if(sh)sh->quit.store(1,std::memory_order_release);
        if(wake)SetEvent(wake);
        if(process){WaitForSingleObject(process,300);CloseHandle(process);}
        if(wake)CloseHandle(wake);
        if(ready)CloseHandle(ready);
        if(sh)UnmapViewOfFile(sh);
        if(mapping)CloseHandle(mapping);
    }
};
}
#endif
namespace relay {
inline bool ensureNeuralWorker(int sr,int frames=512,int id=21) noexcept {
#ifdef _WIN32
    static neural::Worker worker;
    return worker.ensure(sr,frames,id);
#else
    (void)sr;(void)frames;(void)id;return false;
#endif
}
inline int neuralStatus() noexcept {
#ifdef _WIN32
    const auto* sh=neural::link.load(std::memory_order_acquire);
    if(!sh)return 0;
    if(sh->quit.load()||!sh->warm.load(std::memory_order_acquire)||GetTickCount()-sh->heartbeat>1500u||
       neural::paused.load(std::memory_order_acquire))return 2;
    return 1;
#else
    return 0;
#endif
}
}
