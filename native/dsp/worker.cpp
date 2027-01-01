// RelayNeural.exe. Owns only a spectral converter and a small shared audio ring.
// The mixer callback never launches this process, polls a handle or blocks on it.
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <avrt.h>
#pragma comment(lib,"avrt.lib")
#include "Channel.h"
#include "Model.h"
#include <cstdlib>
#include <cwchar>
#include <cstring>
#include <string>
#include "Train.h"
#include "Render.h"
#include "LabBenchmark.h"
#include "Package.h"

namespace n=relay::neural;
namespace {
// Register only the live converter, leaving training and offline rendering
// at normal priority. Continue normally if the audio service is unavailable.
struct AudioTask {
    DWORD task=0;
    HANDLE handle=AvSetMmThreadCharacteristicsW(L"Audio",&task);
    ~AudioTask(){if(handle)AvRevertMmThreadCharacteristics(handle);}
};
}
static int serve(n::Shared& sh,HANDLE parent,HANDLE wake,HANDLE ready) {
    if(sh.magic!=n::version)return 5;
    n::Spectral model;
    n::Packet p;
    n::Profile learned;
    unsigned revision=0;
    for(int sr: {44100,48000,96000}) {
        model.prepare(sr);
        model.run(p.pcm,p.pcm,0,1,.5f,.5f);
    }
    unsigned epoch=0,rate=0,last=0;
    HANDLE timer=CreateWaitableTimerExW(nullptr,nullptr,0x2u,TIMER_ALL_ACCESS);
    if(!timer)timer=CreateWaitableTimerW(nullptr,FALSE,nullptr);
    if(!timer)return 6;
    AudioTask priority;
    HANDLE waits[]={parent,timer,wake};
    DWORD recent=GetTickCount();
    bool processed=false;
    sh.heartbeat=recent;
    unsigned acknowledged=sh.request.load(std::memory_order_acquire);
    sh.acknowledged.store(acknowledged,std::memory_order_release);
    sh.warm.store(1,std::memory_order_release);
    SetEvent(ready);
    while(!sh.quit.load(std::memory_order_acquire)) {
        const auto now=GetTickCount();
        sh.heartbeat.store(now,std::memory_order_release);
        // Reply from the actual conversion loop, never a helper thread.
        const auto request=sh.request.load(std::memory_order_acquire);
        if(request!=acknowledged) {
            acknowledged=request;
            sh.acknowledged.store(request,std::memory_order_release);
            SetEvent(ready);
        }
        if(const auto* raw=sh.input.read()) {
            if(WaitForSingleObject(parent,0)!=WAIT_TIMEOUT)break;
            p=*raw;
            sh.input.pop();
            const auto generation=sh.generation.load(std::memory_order_acquire);
            const auto age=sh.latest.load(std::memory_order_acquire)-p.index;
            if(generation!=p.epoch || p.color>3 || !n::supported(int(p.rate)) ||
               age>=sh.reserve.load(std::memory_order_acquire)) {
                ++sh.dropped;continue;
            }
            if(p.rate!=rate) {rate=p.rate; model.prepare(int(rate));}
            if(p.color==3 && (!revision || p.revision!=revision)) {
                if(!sh.load(learned,p.revision)){++sh.dropped;continue;}
                revision=p.revision;
            }
            if(epoch!=generation || p.index!=last+1)model.reset();
            epoch=generation;
            last=p.index;
            model.run(p.pcm,p.pcm,int(p.color),p.amount,p.tone,p.room,&learned,p.studio!=0,p.formant);
            if(sh.generation.load(std::memory_order_acquire)==generation && sh.output.send(p)) ++sh.processed;
            else ++sh.dropped;
            recent=now;
            processed=true;
            continue;
        }
        // Drain a complete callback burst before waiting. The next hop takes
        // at least 5.33 ms of audio. Poll closely as it approaches, then back
        // off even when a paused voice still has a nonzero generation.
        // A control wake primes the fast path. Keep a short timer as backup
        // for delayed commands and graph resets with no new selection.
        LARGE_INTEGER delay{};
        if(now-recent>=125)delay.QuadPart=wake?-60000LL:-35000LL;
        else delay.QuadPart=processed?-24000LL:-7500LL;
        processed=false;
        if(!SetWaitableTimer(timer,&delay,0,nullptr,nullptr,FALSE))break;
        const DWORD result=WaitForMultipleObjects(wake?3:2,waits,FALSE,20);
        if(result==WAIT_OBJECT_0||result==WAIT_FAILED)break;
        if(result==WAIT_OBJECT_0+2)recent=GetTickCount();
    }
    sh.warm.store(0,std::memory_order_release);
    CloseHandle(timer);
    return 0;
}
int wmain(int argc,wchar_t** argv) {
    if(argc>1&&(!std::wcscmp(argv[1],L"--pack")||!std::wcscmp(argv[1],L"--profile-id")||
        !std::wcscmp(argv[1],L"--inspect-pack")||!std::wcscmp(argv[1],L"--activate-pack")))
        return n::package::command(argc,argv);
    if(argc>1&&std::wcscmp(argv[1],L"--benchmark")==0)return n::benchmark(argc,argv);
    if(argc>1&&std::wcscmp(argv[1],L"--render")==0)return n::render(argc,argv);
    if(argc>1&&std::wcscmp(argv[1],L"--studio-render")==0){
        try{return n::render(argc,argv,true);}
        catch(...){std::fputs("Offline pitch render failed.\n",stderr);return 9;}
    }
    if(argc>1&&std::wcscmp(argv[1],L"--relay-worker")!=0)return n::training::command(argc,argv);
    if(argc!=4||std::wcscmp(argv[1],L"--relay-worker")!=0||
        std::wcsncmp(argv[2],L"Local\\Relay.Neural.",19)!=0)return 2;
    HANDLE parent=OpenProcess(SYNCHRONIZE,FALSE,DWORD(std::wcstoul(argv[3],nullptr,10)));
    if(!parent)return 3;
    HANDLE mapping=OpenFileMappingW(FILE_MAP_WRITE|FILE_MAP_READ,FALSE,argv[2]);
    if(!mapping){CloseHandle(parent);return 4;}
    auto* sh=static_cast<n::Shared*>(MapViewOfFile(mapping,FILE_MAP_WRITE|FILE_MAP_READ,0,0,sizeof(n::Shared)));
    const auto name=std::wstring(argv[2])+L".wake";
    HANDLE wake=OpenEventW(SYNCHRONIZE,FALSE,name.c_str());
    const auto readyName=std::wstring(argv[2])+L".ready";
    HANDLE ready=OpenEventW(EVENT_MODIFY_STATE,FALSE,readyName.c_str());
    const int code=sh&&ready ? serve(*sh,parent,wake,ready):5;
    if(ready)CloseHandle(ready);
    if(wake)CloseHandle(wake);
    if(sh)UnmapViewOfFile(sh);
    CloseHandle(mapping);
    CloseHandle(parent);
    return code;
}
