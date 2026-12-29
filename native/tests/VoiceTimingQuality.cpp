// DSP-only regression fixtures. No endpoint, host or neural runtime.
#include "dsp/Voice.h"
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
int main(){
    try{
        for(int rate:{44100,48000,96000}){
            controls(rate);
            for(int id:{7,8,9,11,12})transients(rate,id,0);
            transients(rate,7,-12);
            transients(rate,8,12);
            for(int id:{7,11})transients(rate,id,0,true);
        }
        return 0;
    } catch(const std::exception& e){std::fprintf(stderr,"FAIL %s\n",e.what());return 1;}
}
