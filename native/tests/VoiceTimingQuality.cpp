// In-memory regressions. No endpoint, host, worker process or GPU.
#include "dsp/Voice.h"
#include "dsp/Model.h"
#include <algorithm>
#include <array>
#include <cstdio>
#include <stdexcept>
#include <vector>

using relay::Voice;
constexpr double tau=6.283185307179586;
static float marker(int n,int rate) {
    const double t=double(n)*tau/rate;
    return float(.08*std::cos(t*187)+.032*std::cos(t*1530)+.022*std::cos(t*3110)+.015*std::cos(t*6310));
}
static void check(bool valid,const char* why){if(!valid)throw std::runtime_error(why);}
static void guidanceOctaves(int rate){
    using namespace relay::neural;
    Spectral model;
    model.prepare(rate);
    std::array<float,maxHop> in{},out{};
    const int hop=hopFor(rate);
    int total=0,misses=0;
    // Both odd and even harmonics identify a weak fundamental. At 413 Hz
    // its period sits between reduced-rate samples at every supported rate.
    for(int hz:{80,159,230,303,339,413,435,450})for(double offset:{.13,.77}){
        model.reset();
        for(int block=0;block<32;++block){
            for(int j=0;j<hop;++j){
                const double t=offset+tau*hz*(block*hop+j)/rate;
                in[j]=float(.004*std::sin(t)+.035*std::sin(2*t)+.04*std::sin(3*t)+
                    .14*std::sin(5*t+.3)+.08*std::sin(6*t)+.065*std::sin(7*t-.4));
            }
            check(model.run(in.data(),out.data(),1,1,.5f,.3f,nullptr,true,3.f),"guidance render failed");
            if(block>=10){
                ++total;
                if(!(model.voicing()>=.5f&&std::abs(1200.*std::log2(double(model.pitchHz())/hz))<=50.))++misses;
            }
        }
    }
    std::printf("Studio F0 rate=%d misses=%d/%d within 50 cents\n",rate,misses,total);
    check(!misses,"studio tracker missed a weak fundamental");
}
static void controls(int rate){
    Voice a,b;
    a.prepare(rate);b.prepare(rate);
    double least=1e6;
    int leastId=0;
    for(int id=1;id<Voice::dspCount;++id){
        a.reset();b.reset();
        a.set(id,1,0,0,.5f);b.set(id,1,0,1,.5f);
        double error=0;
        for(int i=0;i<rate/3;i++){
            const float m=marker(i,rate);
            const float lo=a.process(m),hi=b.process(m);
            if(id==9&&i<rate/200)check(lo==0&&hi==0,"Choir Tone leaked the undelayed input");
            const double d=lo-hi;
            error+=d*d;
        }
        const double rms=std::sqrt(error/(rate/3));
        if(rms<least){least=rms;leastId=id;}
        if(rms<.0001)std::printf("Tone inactive: rate=%d id=%d RMS=%g\n",rate,id,rms);
    }
    std::printf("Tone contrast rate=%d, lowest RMS delta=%.8f (id %d)\n",rate,least,leastId);
    check(least>.0001,"a DSP voice ignored Tone");
}
static void transients(int rate,int id,float pitch,bool secondPhrase=false){
    Voice voice;
    voice.prepare(rate);
    constexpr int trials=128;
    int missed=0,late=0,firstMax=0;
    float weakest=1000;
    std::array<float,512> probe{};
    int span=rate/250;
    for(int i=0;i<span;i++)probe[i]=marker(i,rate);
    for(int trial=0;trial<trials;trial++){
        voice.reset();voice.set(id,1,pitch,.5f,secondPhrase?0.f:.5f);
        if(secondPhrase)for(int n=0;n<rate/20;n++)voice.process(marker(n,rate));
        const int silence=(rate/16)+(trial*1979)%(rate/7);
        for(int n=0;n<silence;n++)voice.process(secondPhrase?(n&1?.00004f:-.00004f):0.f);
        float peak=0;int first=-1;
        for(int n=0;n<rate/15;n++){
            const float v=std::abs(voice.process(n<span?probe[n]:0));
            check(std::isfinite(v),"nonfinite shifted attack");
            if(first<0&&v>.001f)first=n;
            peak=std::max(peak,v);
        }
        if(peak<.001f)missed++;
        else if(first>.035*rate)late++;
        firstMax=std::max(firstMax,first);
        weakest=std::min(weakest,peak);
    }
    std::printf("4 ms attack %s rate=%d id=%d pitch=%+.0f, missed=%d/%d, late=%d, last onset=%.3f ms, weakest=%.6f\n",
        secondPhrase?"after a phrase":"at startup",rate,id,pitch,missed,trials,late,1000.*firstMax/rate,weakest);
    check(!missed&&!late&&weakest>.01f,"a quiet-start attack was skipped, weak or late");
}
// Run the actual live pitch reader, packet client and CPU model. A synchronous
// worker isolates dropped consonants from OS scheduling and worker startup.
static void liveAttacks(int rate,int id,int pitch){
    namespace n=relay::neural;
    struct TestLink {
        std::unique_ptr<n::Shared> data=std::make_unique<n::Shared>();
        TestLink(){n::link=data.get();n::paused=0;}
        ~TestLink(){n::link=nullptr;n::paused=0;}
    } link;
    auto& sh=*link.data;
    const int hop=n::hopFor(rate);
    sh.reserve=2+(512+hop-1)/hop;
    Voice live,preview;
    live.prepare(rate);preview.prepare(rate);
    n::Spectral model;
    model.prepare(rate);
    n::Profile synthetic{};
    for(int k=0;k<30;k++)synthetic.projection[k][48]=float(k-15)/5;
    constexpr int trials=128;
    std::array<int,trials> onsets{};
    int lost=0,weak=0;
    for(int trial=0;trial<trials;trial++){
        model.reset();live.reset();preview.reset();
        while(sh.output.read())sh.output.pop();
        live.setStudio(true,0.f);live.set(id,1,float(pitch),.5f,.5f);
        preview.set(0,1,float(pitch),.5f,.5f);
        const int silence=rate/16+(trial*1979)%(rate/7);
        float peak=0;
        int first=-1;
        std::array<float,512> expected{};
        for(int i=-silence;i<rate/8;i++){
            float x=i>=0&&i<rate/250?marker(i,rate):0;
            float response=live.process(x);
            check(std::isfinite(response),"invalid neural response");
            peak=std::max(peak,std::abs(response));
            if(first<0&&std::abs(response)>.001f)first=i;
            expected[(i+silence)%hop]=preview.process(x);
            if((i+silence+1)%hop)continue;
            auto raw=sh.input.read();
            check(raw&&!n::paused.load(),"missing client packet");
            auto p=*raw;sh.input.pop();
            check(std::equal(p.pcm,p.pcm+hop,expected.begin()),"live pitch differs from preview");
            check(model.run(p.pcm,p.pcm,int(p.color),p.amount,p.tone,p.room,&synthetic,p.studio!=0,p.formant),"model failed");
            check(sh.output.send(p),"synthetic reply queue full");
        }
        if(first<0)lost++;
        if(peak<.01f)weak++;
        onsets[trial]=first;
    }
    std::sort(onsets.begin(),onsets.end());
    int p95=onsets[(95*trials+99)/100-1];
    std::printf("Live 4 ms attacks %d/512 id=%d pitch=%+d lost=%d/%d weak=%d p95=%.3f ms misses=%u\n",
        rate,id,pitch,lost,trials,weak,1000.*p95/rate,sh.misses.load());
    check(!lost&&!weak&&!sh.misses.load()&&p95<=rate*.080,"dropped, weak or late neural attack");
}
int main(){
    try{
        for(int rate:{44100,48000,96000}){
            guidanceOctaves(rate);
            controls(rate);
            for(int id:{7,8,9,11,12})transients(rate,id,0);
            transients(rate,7,-12);
            transients(rate,8,12);
            for(int id:{7,11})transients(rate,id,0,true);
            liveAttacks(rate,21,-12);
        }
        for(int id:{22,23,24})liveAttacks(48000,id,-12);
        for(int shift:{-6,-3,0,3,12})liveAttacks(48000,21,shift);
        return 0;
    } catch(const std::exception& e){std::fprintf(stderr,"FAIL %s\n",e.what());return 1;}
}
