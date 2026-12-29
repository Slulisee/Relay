// Production block processor only. No route, system audio or worker initialization.
#include "Mixer.h"
#include <algorithm>
#include <array>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <stdexcept>
#include <vector>

using namespace relay;
namespace {
constexpr int rate=48000,frames=512,count=16,trials=128,phases=4;
constexpr double tau=6.283185307179586,period=1.e6*frames/rate;
constexpr const char* names[]={"Clean","Dispatch","Intercom","Broadcast","Automaton","Broken link","Underwater",
    "Giant","Tiny","Choir","Phantom","Velvet","Arcade","Clone","Helix","Cathedral","Submarine","Tremolo","Tunnel","Pixel","Echo"};
static_assert(std::size(names)==Voice::dspCount);
void check(bool good,const char* why){if(!good)throw std::runtime_error(why);}
template<typename T> T rank(const std::vector<T>& sorted,int permille){
    return sorted[(sorted.size()*permille+999)/1000-1];
}
using Pads=std::array<Clip,count>;
void initPads(Pads& pads){
    for(int k=0;k<count;k++){
        auto& p=pads[k];
        p.rate=rate;p.pcm.resize((32811+1319*k)*2);
        for(int i=0;i<p.frames();i++){
            const double a=tau*i/rate;
            float v=float(.002*std::cos(a*(310+21*k))+.0005*std::sin(a*(711+53*k)));
            p.pcm[2*i]=v;p.pcm[2*i+1]=-v;
        }
    }
}
float probe(int i){
    double t=tau*i/rate;
    return float(.064*std::cos(181*t)+.042*std::cos(801*t)+.033*std::cos(1633*t)+.015*std::cos(3331*t));
}
struct Rig {
    std::unique_ptr<Mixer> owner=std::make_unique<Mixer>();
    Mixer& mixer=*owner;
    Block io{rate,frames,outputs,outputs};
    std::vector<float> in=std::vector<float>(frames*outputs,0.f),out=in;
    Rig(){
        for(int i=0;i<outputs;i++){
            io.read[i]=in.data()+i*frames;io.write[i]=out.data()+i*frames;
        }
        for(int i=0;i<frames;i++)io.read[17][i]=float(i)*.00001f;
    }
    void select(int id,bool lock=true){
        Command voice;voice.op=Op::SetVoice;voice.voice.id=id;voice.voice.lock=lock;
        check(mixer.send(voice),"voice rejected");
    }
    void configure(int id,bool lock=true){
        mixer.cleanup();
        mixer.fault=NoFault;mixer.enabled=true;
        mixer.changeFlags(Online|Route|Live|Headphones,Mute,true);
        Command o;o.op=Op::SetOptions;o.options.channel=1;o.options.local=1;
        check(mixer.send(o),"options rejected");
        select(id,lock);
    }
    void trigger(Pads& pads,bool duck,int phase=0){
        for(int i=0;i<count;i++){
            Command c;
            auto& p=c.play;
            p.clip=&pads[i];p.id=i+1;p.token=i+1;
            p.start=(phase*(137+i*19))%4096;
            p.end=p.clip->frames();p.loop=true;p.duck=duck;
            if(duck){p.monitorSend=.5f+.03f*i;p.pan=(i%5-2)*.12f;}
            check(mixer.send(c),"pad rejected");
        }
    }
    void signal(const float* samples){
        std::copy_n(samples,frames,io.read[40]);
        std::copy_n(samples,frames,io.read[41]);
    }
    void process(){mixer.process(io);}
    void verify(int id){
        check(mixer.metrics.voice==id&&mixer.metrics.count==count&&!mixer.metrics.drops,"wrong preset or playback count");
        check(mixer.metrics.a1>0&&std::isfinite(mixer.metrics.b1.load()),"invalid monitor or live meter");
        check(!std::memcmp(io.read[17],io.write[17],frames*sizeof(float)),"unrelated plane altered");
    }
};
struct Fixtures {
    std::array<float,frames*48> background{},marker{},zero{};
    std::array<float,frames*64> speech{};
    Fixtures(){
        for(size_t i=0;i<background.size();i++){
            double t=tau*i/rate;
            background[i]=float(.0025*std::cos(217*t)+.0016*std::sin(1131*t));
            marker[i]=probe(int(i));
        }
        for(size_t i=0;i<speech.size();i++){
            double t=tau*i/rate;
            speech[i]=float((.65+.35*std::sin(7*t))*probe(int(i))+.006*std::sin(4998*t));
        }
    }
};
// Each marker has a phase-matched control run through the same preset. The
// opposing pad channels cancel in the pair average, even with active ducking.
int onset(Rig& marked,Rig& control,Pads& pads,const Fixtures& fixtures,int id,int trial,bool bed){
    int pre=1+(trial*13)%37,offset=(trial*197+19)%frames;
    marked.configure(id);control.configure(id);
    marked.trigger(pads,true,trial%phases);control.trigger(pads,true,trial%phases);
    const auto& base=bed?fixtures.background:fixtures.zero;
    for(int b=0;b<pre;b++){
        marked.signal(base.data()+b*frames);marked.process();
    }
    if(bed)for(int b=0;b<pre;b++){
        control.signal(base.data()+b*frames);control.process();
    }
    std::array<float,frames*7> delta{};
    for(int b=0;b<7;b++){
        const auto* signal=base.data()+(pre+b)*frames;
        marked.signal(signal);
        if(bed){control.signal(signal);control.process();}
        for(int i=b?0:offset;i<frames;i++){
            float v=fixtures.marker[b*frames+i-offset];
            marked.io.read[40][i]+=v;marked.io.read[41][i]+=v;
        }
        marked.process();marked.verify(id);
        const auto& x=marked.io;
        const auto& y=control.io;
        for(int i=0;i<frames;i++){
            const float m=.5f*(x.write[40][i]+x.write[41][i]);
            const float ref=bed?.5f*(y.write[40][i]+y.write[41][i]):0.f;
            const float diff=std::abs(m-ref);
            check(std::isfinite(diff),"invalid onset sample");
            if(b==0&&i<offset)check(diff<.000001f,"pre-response before the marker");
            delta[b*frames+i]=diff;
        }
    }
    for(int i=offset;i<int(delta.size())-24;i++){
        if(delta[i]<.001f)continue;
        int above=0;
        for(int j=0;j<24;j++)above+=delta[i+j]>=.001f;
        if(above>=6)return i-offset;
    }
    throw std::runtime_error("marker never produced a sustained response");
}
void padTiming(Rig& rig,Pads& pads,const Fixtures& f,int id,bool stalled=false,bool lock=true){
    rig.configure(id,lock);
    double substitute=0;
    for(int i=0;i<2;i++){rig.signal(f.speech.data()+i*frames);rig.process();}
    rig.trigger(pads,false);
    for(int block=0;block<16;block++){
        if(stalled&&block==1){
            // Sequence zero has already missed its deadline in the current
            // generation. A late reply must not be used for a later block.
            if(auto* sh=neural::link.load()){
                check(sh->misses.load()>=2,"test did not reach a missed deadline");
                neural::Packet late;late.epoch=sh->generation.load();late.index=0;
                for(float& x:late.pcm)x=-.75f;
                check(sh->output.send(late),"late reply not queued");
            }
        }
        if(!stalled&&block==4)rig.select(id==3?7:3);
        if(!stalled&&block==8)rig.select(id);
        rig.signal(f.speech.data()+(block+2)*frames);
        rig.process();
        auto& io=rig.io;
        check(rig.mixer.metrics.count==count&&rig.mixer.metrics.guardGain==1.f,"unexpected pad limiting");
        for(int i=0;i<frames;i++){
            float expected=0;
            int pos=block*frames+i;
            for(const auto& p:pads)expected+=p.pcm[2*pos];
            if(!pos)check(expected>.025f,"weak marker");
            check(io.write[0][i]==expected&&io.write[1][i]==-expected,"A1 pad timing or stereo changed");
            float side=(io.write[40][i]-io.write[41][i])*.5f;
            check(std::abs(side-expected)<1.e-6f,"live pad timing or stereo changed");
            if(stalled){
                if(lock||pos+2*frames<7*256)
                    check(io.write[40][i]==expected&&io.write[41][i]==-expected,"worker leaked mic or stale signal");
                else substitute+=std::abs(io.write[40][i]-expected);
            }
        }
    }
    if(stalled&&!lock)check(substitute>1,"opted-in radio substitute never arrived");
}
void workerLoss(Rig& rig,Pads& pads,const Fixtures& f){
    auto link=std::make_unique<neural::Shared>();
    neural::paused=0;
    neural::link.store(link.get());
    try{
        rig.configure(21);rig.signal(f.speech.data());rig.process();
        const auto* request=link->input.read();
        check(request&&request->epoch&&request->index==0,"missing prior-generation request");
        neural::Packet late=*request;link->input.pop();
        // A valid reply must be audible. Otherwise permanent silence could
        // make the stale and missing reply checks pass accidentally.
        for(float& x:late.pcm)x=.125f;
        check(link->output.send(late),"valid packet not queued");
        rig.process();rig.process();
        check(rig.io.write[40][255]==.125f&&rig.io.write[40][256]==0.f,"valid reply or mute on loss failed");
        link->misses=0;
        for(float& x:late.pcm)x=.75f;
        check(link->output.send(late),"stale packet not queued");
        padTiming(rig,pads,f,21,true);
        check(link->generation.load()!=late.epoch,"voice did not change generation");
        check(link->misses>=3&&neural::paused==1&&link->output.read()==nullptr,"worker did not stall or reject old generation");
        neural::link.store(nullptr);
        padTiming(rig,pads,f,21,true);
        neural::paused=0;
        link->misses=0;
        neural::link.store(link.get());
        padTiming(rig,pads,f,21,true,false);
        check(neural::paused==1,"opted-in substitute did not pause the stalled worker");
        neural::link.store(nullptr);
    }catch(...){neural::link.store(nullptr);throw;}
    std::puts("PASS valid and late replies, old generation, stall, missing link, voice lock, aligned substitute, zero pad delay");
}
struct Timing {
    double p50,p99,p999,worst;
    size_t missed;
};
Timing benchmark(Rig& rig,Pads& pads,const Fixtures& f,int id,int blocks){
    std::vector<double> elapsed;
    elapsed.reserve(blocks);
    using Clock=std::chrono::steady_clock;
    for(int phase=0;phase<phases;phase++){
        rig.configure(id);rig.trigger(pads,true,phase);
        for(int b=-64;b<blocks/phases;b++){
            rig.signal(f.speech.data()+((b+64+phase*13)%64)*frames);
            if(b<0){rig.process();continue;}
            const auto start=Clock::now();
            rig.process();
            const auto finish=Clock::now();
            elapsed.push_back(std::chrono::duration<double,std::micro>(finish-start).count());
            rig.verify(id);
        }
    }
    std::sort(elapsed.begin(),elapsed.end());
    return {rank(elapsed,500),rank(elapsed,990),rank(elapsed,999),elapsed.back(),
        size_t(elapsed.end()-std::lower_bound(elapsed.begin(),elapsed.end(),period))};
}
} // namespace
int main(int argc,char** argv){
    try{
        std::setvbuf(stdout,nullptr,_IONBF,0);
        const int blocks=argc>1?std::stoi(argv[1]):8192;
        check(blocks>=1024&&blocks<=65536&&blocks%phases==0,"blocks must be 1024..65536 in multiples of four");
        auto fixture=std::make_unique<Fixtures>();
        Pads pads;initPads(pads);
        Rig marked,control;
        std::ofstream csv("profiles.csv",std::ios::trunc);
        csv.exceptions(std::ios::failbit|std::ios::badbit);
        csv<<"id,name,rate,frames,pads,trialsPerCondition,quietP95Frames,backgroundP95Frames,onsetP95Frames,onsetP95Ms,worstOnsetFrames,blocks,p50Us,p99Us,p999Us,maxUs,misses,padDelayFrames,withinBudget\n";
        csv<<std::fixed<<std::setprecision(4);
        std::array<std::array<int,trials>,2> baseline{};
        int failures=0;
        for(int id=0;id<Voice::dspCount;id++){
            int p95[2]{},worst=0;
            for(int bed=0;bed<2;bed++){
                std::vector<int> values;
                for(int trial=0;trial<trials;trial++){
                    int start=onset(marked,control,pads,*fixture,id,trial,bed!=0);
                    if(!id){baseline[bed][trial]=start;check(!start,"Clean shifted the onset");}
                    values.push_back(start-baseline[bed][trial]);
                }
                std::sort(values.begin(),values.end());
                p95[bed]=rank(values,950);
                worst=std::max(worst,values.back());
            }
            int onset95=std::max(p95[0],p95[1]);
            padTiming(marked,pads,*fixture,id);
            auto t=benchmark(marked,pads,*fixture,id,blocks);
            bool pitch=(id>=7&&id<=9)||id==11||id==12;
            bool ok=(pitch?onset95<=1680:worst<=240)&&t.p99<=period*.2&&t.p999<=period*.35&&!t.missed;
            failures+=!ok;
            csv<<id<<','<<names[id]<<','<<rate<<','<<frames<<','<<count<<','<<trials<<','<<p95[0]<<','<<p95[1]<<','
               <<onset95<<','<<onset95/48.<<','<<worst<<','<<blocks<<','<<t.p50<<','<<t.p99<<','<<t.p999<<','
               <<t.worst<<','<<t.missed<<",0,"<<int(ok)<<'\n';
            csv.flush();
            std::printf("%2d %-12s onset p95 %4d / %4d frames (%6.3f ms), worst %4d, p50/99/99.9/max us %.1f/%.1f/%.1f/%.1f, misses %zu, pad 0 frames %s\n",
                id,names[id],p95[0],p95[1],onset95/48.,worst,t.p50,t.p99,t.p999,t.worst,t.missed,ok?"PASS":"FAIL");
        }
        workerLoss(marked,pads,*fixture);
        std::printf("PASS 21 profiles, 128 quiet + 128 background markers each, four processing phases, %d timed blocks per voice\n",blocks);
        std::printf("%s wall time and onset limits (%d profiles outside targets)\n",failures?"FAIL":"PASS",failures);
        return failures?2:0;
    } catch(const std::exception& e){std::fprintf(stderr,"FAIL %s\n",e.what());return 1;}
}
