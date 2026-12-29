// Offline model and isolated Windows worker tests. All input is synthetic.
#include "Voice.h"
#include "Model.h"
#include "Neural.h"
#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <vector>

using Clock=std::chrono::steady_clock;
namespace n=relay::neural;
static void check(bool valid,const char* why) {
    if(!valid) {
        std::fprintf(stderr,"FAIL %s\n",why);
        std::exit(1);
    }
}
static float signal(int i,int rate) {
    if(i<0)return 0;
    const double t=6.283185307179586*double(i)/rate;
    return float(.12*std::sin(190*t)+.06*std::sin(570*t)+.07*std::sin(1520*t)+.08*std::sin(2850*t)
            +.03*std::sin(3610*t)+.018*std::sin(5510*t)+.012*std::sin(7280*t));
}
static void inference(){
    for(int rate: {44100,48000,96000}){
        n::Spectral spectral;
        spectral.prepare(rate);
        const int h=n::hopFor(rate);
        float input[512]{},output[512]{};
        std::vector<double> times;
        for(int p=-1;p<3;++p) {
            spectral.reset();
            double mse=0,rms=0;
            constexpr int blocks=500;
            for(int block=0;block<blocks;++block) {
                for(int i=0;i<h;++i)input[i]=signal(block*h+i,rate);
                const auto before=Clock::now();
                spectral.run(input,output,p<0?0:p,p<0?0.f:1.f,.5f,.5f);
                const auto after=Clock::now();
                times.push_back(std::chrono::duration<double,std::micro>(after-before).count());
                for(int i=0;i<h;++i) {
                    const auto reference=signal((block-3)*h+i,rate);
                    const auto diff=reference-output[i];
                    mse+=diff*diff; rms+=output[i]*output[i];
                }
            }
            mse/=blocks*h;
            rms/=blocks*h;
            std::printf("rate=%d color=%d RMS=%f difference=%f\n",rate,p,std::sqrt(rms),std::sqrt(mse));
            check(p<0 ? mse<1.e-10: mse>1.e-5,"expected spectral color and unity reconstruction at zero amount");
            check(std::isfinite(rms)&&rms>.002&&rms<.08,"invalid energy");
        }
        std::sort(times.begin(),times.end());
        std::printf("model rate=%d hop=%d us p50=%.1f p99=%.1f worst=%.1f\n",
               rate,h,times[times.size()/2],times[times.size()*99/100],times.back());
    }
}

#ifdef _WIN32
static void runTimed(relay::Voice& voice,int rate,int block,int count,int id, bool silent=false) {
    check(relay::ensureNeuralWorker(rate,block,id),"worker preflight");
    check(relay::neuralStatus()==1,"worker not warmed");
    auto* sh=n::link.load();
    const auto misses=sh->misses.load();
    const int delay=n::hopFor(rate)*(int(sh->reserve.load())+3);
    const auto before=Clock::now();
    const HANDLE timer=CreateWaitableTimerExW(nullptr,nullptr,0x2u,TIMER_ALL_ACCESS);
    check(timer!=nullptr,"timer creation");
    voice.prepare(rate);
    voice.set(id,1,0,.5f,.5f);
    double sum=0,delta=0;
    int first=-1;
    for(int b=0;b<count;++b) {
        for(int i=0;i<block;++i) {
            const auto v=voice.process(silent?0.f:signal(b*block+i,rate));
            check(std::isfinite(v),"nonfinite returned");
            sum+=v*v;
            const auto diff=v-signal(b*block+i-delay,rate);
            delta+=diff*diff;
            if(first<0 && std::abs(v)>.001f)first=b*block+i;
        }
        const auto due=double((b+1)*block)/rate;
        const double left=due-std::chrono::duration<double>(Clock::now()-before).count();
        if(left>0) {
            LARGE_INTEGER interval{}; interval.QuadPart=-static_cast<LONGLONG>(left*1e7)-1;
            check(SetWaitableTimer(timer,&interval,0,nullptr,nullptr,FALSE)!=FALSE,"timer setup");
            WaitForSingleObject(timer,100);
        }
    }
    CloseHandle(timer);
    std::printf("worker rate=%d block=%d id=%d timeline=%.2f ms onset=%d misses=%u rms=%.4f\n",
        rate,block,id,1000.*delay/rate,first,sh->misses.load()-misses,std::sqrt(sum/(count*block)));
    check(silent?sum==0:sum/(count*block)>.002,"stale or absent output");
    if(id==24&&!silent)check(delta/(count*block)>1.e-5,"custom profile ignored");
    check(relay::neuralStatus()==1,"worker unexpectedly paused");
    check(sh->misses.load()==misses,"worker output arrived after deadline");
    voice.reset();
}
static void ipc(){
    relay::Voice v;
    check(relay::neuralStatus()==0,"unexpected worker started");
    check(!relay::ensureNeuralWorker(85000,512),"unsupported rate");
    check(!relay::ensureNeuralWorker(48000,0),"invalid frame count");
    runTimed(v,48000,512,100,21);
    runTimed(v,48000,512,80,22);
    runTimed(v,48000,512,80,23);
    runTimed(v,44100,256,80,22);
    runTimed(v,96000,1024,65,21);
    runTimed(v,48000,2048,12,23);
    runTimed(v,48000,512,14,21,true);
    auto* sh=n::link.load();
    sh->quit=1; // controlled worker exit with data in flight
    for(int i=0;i<100 && sh->warm.load();++i)Sleep(2);
    check(relay::neuralStatus()==2,"worker exit detection");
    v.set(21,1,0,.5f,.5f);
    for(int i=0;i<48000;++i) check(v.process(.2f)==0.f,"raw speech after worker loss");
    check(n::paused.load()==1,"three deadlines do not latch");
    v.setNeuralLock(false);
    double substitute=0;
    for(int i=0;i<24000;++i) {
        const auto output=v.process(signal(i,48000));
        if(i<1792)check(output==0,"unaligned fallback");
        substitute+=output*output;
    }
    check(substitute>10,"radio fallback not audible");
    v.setNeuralLock(true);
    for(int i=0;i<256;++i)check(v.process(.15f)==0.f,"fallback leaked into voice lock");
    Sleep(50);
    runTimed(v,48000,512,32,21);
    std::puts("PASS worker exit, no dry leak, aligned radio fallback, latch, generation reset and re-warm");
}
#endif
int main(int argc,char** argv){
    std::setvbuf(stdout,nullptr,_IONBF,0);
#ifdef _WIN32
    if(argc==2 && std::strcmp(argv[1],"--profile")==0){
        relay::Voice v;
        runTimed(v,48000,512,80,24);
        std::puts("PASS trained profile in isolated worker");
        return 0;
    }
#else
    (void)argc;(void)argv;
#endif
    inference();
#ifdef _WIN32
    ipc();
#endif
    std::puts("PASS learned voice colors");
}
