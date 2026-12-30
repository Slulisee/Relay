// A test-only copy of RelayNeural with wait counters. The normal control
// adapter still launches a separate process and feeds the actual live model.
#include <windows.h>
#include <avrt.h>
#include <algorithm>
#include <atomic>
#include <bit>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <memory>
#include <stdexcept>
#include <thread>
#include <vector>
#pragma comment(lib,"avrt.lib")
namespace {
struct Counts {
    std::atomic<unsigned> waits{},signals{},audio{},pid{};
    DWORD_PTR core{};
};
Counts* counts;
void check(bool good,const char* why){if(!good)throw std::runtime_error(why);}
BOOL armTimer(HANDLE h,const LARGE_INTEGER* due,LONG period,PTIMERAPCROUTINE fn,LPVOID ctx,BOOL resume){
    ++counts->waits;
    return SetWaitableTimer(h,due,period,fn,ctx,resume);
}
DWORD waitMany(DWORD n,const HANDLE* h,BOOL all,DWORD timeout){
    DWORD result=WaitForMultipleObjects(n,h,all,timeout);
    if(n==3&&result==WAIT_OBJECT_0+2)++counts->signals;
    return result;
}
HANDLE audioTask(LPCWSTR name,LPDWORD task){
    const auto h=AvSetMmThreadCharacteristicsW(name,task);
    if(h)++counts->audio;
    return h;
}
}
#define wmain productionWorker
#define SetWaitableTimer armTimer
#define WaitForMultipleObjects waitMany
#define AvSetMmThreadCharacteristicsW audioTask
#include "dsp/worker.cpp"
#undef AvSetMmThreadCharacteristicsW
#undef WaitForMultipleObjects
#undef SetWaitableTimer
#undef wmain
#include "dsp/Neural.h"

namespace {
using Clock=std::chrono::steady_clock;
double ms(){return std::chrono::duration<double,std::milli>(Clock::now().time_since_epoch()).count();}
struct Timer {
    HANDLE timer=CreateWaitableTimerExW(nullptr,nullptr,2,TIMER_ALL_ACCESS);
    Timer(){if(!timer)timer=CreateWaitableTimerW(nullptr,FALSE,nullptr);check(timer!=nullptr,"timer");}
    ~Timer(){CloseHandle(timer);}
    void wait(double duration){
        if(duration<=0)return;
        LARGE_INTEGER delay{};
        delay.QuadPart=-std::max<LONGLONG>(1,LONGLONG(duration*10000));
        check(SetWaitableTimer(timer,&delay,0,nullptr,nullptr,FALSE)&&
              WaitForSingleObject(timer,1000)==WAIT_OBJECT_0,"test timeout");
    }
};
struct Load {
    std::atomic<bool> stop=false;
    std::thread thread;
    explicit Load(bool enable){
        if(!enable)return;
        thread=std::thread([this]{
            if(!SetThreadAffinityMask(GetCurrentThread(),counts->core))return;
            while(!stop.load(std::memory_order_relaxed))YieldProcessor();
        });
    }
    ~Load(){stop=true;if(thread.joinable())thread.join();}
};
float tone(int i,int rate){return .2f*float(std::sin(i*(2*3.141592653589793*337/rate)));}
void latch(){
    auto sh=std::make_unique<n::Shared>();
    n::link=sh.get();sh->reserve=3;
    n::Client c;
    for(unsigned i=0;i<256*9;i++){
        check(c.tick(.2f,48000,0,1,.5f,.5f)==0.f,"locked dry leak");
        check(c.stalled()==(i>=256*5),"expected latch on exactly the third missed hop");
    }
    check(sh->misses==3&&n::paused==1,"miss count changed");
    c.reset();n::link=nullptr;n::paused=0;
}
void idle(HANDLE process,n::Shared& sh,bool paused){
    sh.generation=paused?777u:0u;
    Sleep(200);
    ULONG64 before=0,after=0;
    const unsigned waits=counts->waits;
    const double start=ms();
    check(QueryProcessCycleTime(process,&before),"cannot read worker cycles");
    Sleep(1200);
    check(QueryProcessCycleTime(process,&after),"cannot read worker cycles");
    const double sec=(ms()-start)/1000.;
    const double rate=(counts->waits-waits)/sec;
    std::printf("%s timer_arms/s=%.1f cycles/s=%.0f\n",paused?"paused":"idle",rate,(after-before)/sec);
    check(sh.warm&&GetTickCount()-sh.heartbeat<300,"worker heartbeat stopped");
#ifndef RELAY_WORKER_BASELINE
    check(rate>0&&rate<220,"idle polling did not back off");
#endif
    sh.generation=0;
}
void latency(n::Worker& worker,n::Shared& sh,bool load){
    Load other(load);
    check(worker.ensure(48000,256,21)&&sh.reserve==3,"warm selection");
    Timer timer;
    n::Packet p;
    p.epoch=load?222u:111u;p.rate=48000;p.amount=1;p.tone=p.room=.5f;
    // The preceding Client test intentionally keeps a full lookahead. As
    // Client::fetch does, retire any replies belonging to its old generation.
    while(sh.output.read())sh.output.pop();
    sh.generation=p.epoch;
    std::vector<double> times;
    times.reserve(240);
    double next=ms(),peak=0;
    const auto start=ms();
    unsigned waits=counts->waits;
    for(unsigned i=0;i<240;++i){
        for(int j=0;j<256;++j)p.pcm[j]=tone(int(i)*256+j,48000);
        timer.wait(next-ms());
        p.index=i;
        sh.latest=i;
        const auto sent=ms();
        check(sh.input.send(p),"input queue full");
        while(!sh.output.read()){
            check(ms()-sent<1000,"packet deadline");
            timer.wait(.05);
        }
        times.push_back(ms()-sent);
        const auto* out=sh.output.read();
        check(out->index==i&&out->epoch==p.epoch,"wrong generation");
        for(int j=0;j<256;++j){
            check(std::isfinite(out->pcm[j]),"nonfinite output");
            peak=std::max(peak,std::abs(double(out->pcm[j])));
        }
        sh.output.pop();
        next=std::max(next+256000./48000.,ms());
    }
    check(peak>.005,"silent generated tone");
    std::sort(times.begin(),times.end());
    std::printf("packet load=%d p50=%.3f p95=%.3f p99=%.3f max=%.3f ms late=%zu/240 timer_arms/s=%.1f\n",
        int(load),times[119],times[227],times[237],times.back(),
        size_t(std::count_if(times.begin(),times.end(),[](double t){return t>=512000./48000.;})),
        1000.*(counts->waits-waits)/(ms()-start));
    sh.generation=0;
}
void live(n::Worker& worker,n::Shared& sh,int rate,int frames,bool load){
    Load other(load);
    check(worker.ensure(rate,frames,22),"select second model");
    const int hop=n::hopFor(rate);
    check(sh.reserve==unsigned(2+(frames+hop-1)/hop),"reserve changed");
    Timer timer;
    n::Client c;
    const double period=frames*1000./rate;
    double due=ms(),previous=due,maxLag=0,shortest=1000;
    unsigned missing=sh.misses;
    float peak=0;
    const int limit=load?rate*2:rate/2;
    for(int i=0;i<limit;i+=frames){
        timer.wait(due-ms());
        const auto now=ms();
        maxLag=std::max(maxLag,now-due);
        if(i)shortest=std::min(shortest,now-previous);
        previous=now;
        // A delayed test producer has no backlog of real audio. Record that
        // delay and resume the source clock instead of inventing a burst.
        due=std::max(due+period,now+period*.5);
        for(int j=0;j<frames;++j){
            float sample=c.tick(tone(i+j,rate),rate,1,1,.5f,.5f);
            check(std::isfinite(sample)&&(!c.stalled()||sample==0),"failure latch leaked");
            peak=std::max(peak,std::abs(sample));
        }
    }
    std::printf("client rate=%d frames=%d load=%d reserve=%u misses=%u paused=%d peak=%.4f maxDriverLag=%.3f ms minInterval=%.3f ms\n",
        rate,frames,int(load),sh.reserve.load(),sh.misses-missing,int(c.stalled()),peak,maxLag,shortest);
    if(!load)check(!c.stalled()&&peak>.005f,"quiet live voice failed");
    c.reset();
    Sleep(30);
}
void run(bool compete){
    latch();
    if(compete){
        DWORD_PTR mask=0,system=0;
        check(GetProcessAffinityMask(GetCurrentProcess(),&mask,&system)&&std::popcount(mask)>1,"need two CPUs");
        counts->core=std::bit_floor(mask);
        check(SetThreadAffinityMask(GetCurrentThread(),mask&~counts->core)!=0,"separate test producer");
    }
    HANDLE process=nullptr;
    {
        n::Worker worker;
        check(worker.ensure(48000,512,21),"worker launch");
        process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|SYNCHRONIZE,FALSE,counts->pid);
        check(process!=nullptr,"open test worker");
        auto& sh=*n::link.load();
        idle(process,sh,false);idle(process,sh,true);
        latency(worker,sh,false);
        live(worker,sh,44100,128,false);
        live(worker,sh,48000,512,false);
        live(worker,sh,96000,2048,false);
        if(compete){latency(worker,sh,true);live(worker,sh,48000,256,true);}
        std::printf("worker mmcss=%u control_wakes=%u\n",counts->audio.load(),counts->signals.load());
#ifndef RELAY_WORKER_BASELINE
        check(counts->signals>0,"control wake not delivered");
#endif
    }
    check(WaitForSingleObject(process,500)==WAIT_OBJECT_0,"worker outlived control");
    CloseHandle(process);
    std::puts("PASS generated audio, bounded reserve, three-miss protection and shutdown");
}
}
int wmain(int argc,wchar_t** argv){
    try{
        const bool child=argc==4&&!wcscmp(argv[1],L"--relay-worker");
        const bool load=argc==2&&!wcscmp(argv[1],L"--load");
        check(child||load||argc==1,"WorkerWake [--load]");
        const DWORD pid=child?wcstoul(argv[3],nullptr,10):GetCurrentProcessId();
        wchar_t name[96]{};
        swprintf_s(name,L"Local\\Relay.Worker.Test.%lu",pid);
        HANDLE mapping=child?OpenFileMappingW(FILE_MAP_WRITE,FALSE,name):
            CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(Counts),name);
        check(mapping&&(child||GetLastError()!=ERROR_ALREADY_EXISTS),"test map");
        counts=static_cast<Counts*>(MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(Counts)));
        check(counts!=nullptr,"test view");
        int result=0;
        if(child){
            if(counts->core)check(SetThreadAffinityMask(GetCurrentThread(),counts->core)!=0,"test worker affinity");
            counts->pid=GetCurrentProcessId();
            result=productionWorker(argc,argv);
        }else{
            new(counts) Counts{};
            run(load);
        }
        UnmapViewOfFile(counts);CloseHandle(mapping);
        return result;
    }catch(const std::exception& e){std::fprintf(stderr,"FAIL %s\n",e.what());return 1;}
}
