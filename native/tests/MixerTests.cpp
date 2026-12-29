#include "Mixer.h"
#include <iostream>
#include <random>
#include <chrono>
#include <stdexcept>
using namespace relay;
#define CHECK(test) do {if(!(test))throw std::runtime_error(std::string("line ")+std::to_string(__LINE__)+" " #test);}while(false)

struct Fixture {
    std::vector<float> in, out;
    Block b;
    explicit Fixture(int rate=48000,int frames=512):
        in(64*frames),out(64*frames),b{rate,frames,64,64}{
        for(int p=0;p<64;++p){
            b.read[p]=in.data()+p*frames;b.write[p]=out.data()+p*frames;
            for(int i=0;i<frames;++i)b.read[p][i]=0.002f*(p+1)+0.01f*std::sin(.1f*i);
        }
    }
    void preserved(bool micChange=false,bool local=false,bool mute=false){
        for(int p=0;p<64;p++){
            if(micChange&&p>=40&&p<=41)continue;
            if(local&&p<2)continue;
            if(mute&&p>=40&&p<48){for(int i=0;i<b.frames;i++)CHECK(b.write[p][i]==0);continue;}
            CHECK(std::memcmp(b.read[p],b.write[p],b.frames*sizeof(float))==0);
        }
    }
};
Command pad(Clip& clip,int token=1,bool preview=false){
    Command c;c.play.clip=&clip;c.play.preview=preview;c.play.id=1;c.play.token=token;
    c.play.loop=true;c.play.end=clip.frames();c.play.copies=32;return c;
}
void arm(Mixer& m){
    m.fault=0;m.enabled=true;m.changeFlags(Online|Route|Live|Headphones,Mute,true);
}
void tests(){
    Clip clip;clip.rate=48000;clip.pcm.resize(4096);
    for(int i=0;i<clip.frames();++i){clip.pcm[i*2]=.04f;clip.pcm[i*2+1]=-.05f;}
    auto holder=std::make_unique<Mixer>();
    auto& m=*holder;
    Fixture f;
    for(int rate:{44100,48000,96000}){
        m.cleanup();arm(m);
        for(int frames:{64,128,256,480,512,960,1024,2048}){
            Fixture x(rate,frames);m.process(x.b);x.preserved();
            auto orig=x.in;
            for(int p=0;p<64;p++)x.b.write[p]=x.b.read[p];
            m.process(x.b);CHECK(x.in==orig);
            for(int p=0;p<64;p++)x.b.write[p]=x.b.read[(p+3)%64];
            m.process(x.b);
            for(int p=0;p<64;p++)CHECK(!std::memcmp(orig.data()+p*frames,x.b.write[p],sizeof(float)*frames));
        }
    }
    std::cout<<"PASS 24 formats, 64 planes, in-place and cross-plane aliasing\n";
    m.cleanup();arm(m);
    m.changeFlags(0,Live,true);
    Command dry;dry.op=Op::SetOptions;dry.options.duckDb=0;CHECK(m.send(dry));
    CHECK(!m.send(pad(clip)));
    CHECK(m.send(pad(clip,11,true)));m.process(f.b);f.preserved(false,true);
    CHECK(f.b.write[0][0]>f.b.read[0][0]);
    m.changeFlags(Live,0,false);m.process(f.b);f.preserved(false,true);
    CHECK(m.send(pad(clip,12)));m.process(f.b);f.preserved(true,true);
    CHECK(std::abs(f.b.write[40][0]-(f.b.read[40][0]+.04f))<.001f);
    CHECK(f.b.write[41][0]<f.b.read[41][0]);
    CHECK(m.metrics.count==1&&m.metrics.preview);
    Command stop;stop.op=Op::StopId;stop.id=1;CHECK(m.send(stop));m.process(f.b);CHECK(!m.metrics.count&&m.metrics.preview);
    m.process(f.b);f.preserved(false,true);
    m.stopSounds();m.process(f.b);m.process(f.b);f.preserved();
    CHECK(clip.refs==0);
    std::cout<<"PASS disarmed, preview isolation across arm, clean pad path, Stop ID and Stop sounds\n";
    Command options;options.op=Op::SetOptions;options.options.channel=1;
    Command v;v.op=Op::SetVoice;v.voice.id=1;
    CHECK(m.send(options));CHECK(m.send(v));m.process(f.b);f.preserved(true);
    CHECK(m.metrics.voice==1);CHECK(!std::memcmp(f.b.write[40],f.b.write[41],f.b.frames*sizeof(float)));
    CHECK(m.send(pad(clip)));m.process(f.b);f.preserved(true,true);
    CHECK(std::abs(f.b.write[40][120]-f.b.write[41][120])>.025f);
    m.stopSounds();m.process(f.b);CHECK(m.metrics.voice==1);
    m.history.configure(5);m.process(f.b);
    auto rec=m.history.snapshot(5,48000);
    CHECK(rec.size()==1024&&rec[0]==f.b.read[40][0]&&rec[1]==rec[0]);
    m.changeFlags(Mute,Live,true);m.process(f.b);f.preserved(false,false,true);
    CHECK(m.history.snapshot(5,48000).empty());CHECK(m.metrics.voice==0);
    CHECK(m.send(pad(clip,8,true)));m.process(f.b);f.preserved(false,true,true);
    m.changeFlags(0,Mute,true);m.process(f.b);f.preserved();
    CHECK(clip.refs==0);CHECK(!m.send(v));
    std::cout<<"PASS voice before pad, capture before FX, 8-channel mute, flush, preview while muted\n";
    arm(m);
    for(int i=0;i<1024;i++)CHECK(m.send(pad(clip,i+1)));
    CHECK(!m.send(pad(clip,1025)));
    m.changeFlags(Mute,Live,true);m.process(f.b);f.preserved(false,false,true);
    m.changeFlags(0,Mute,true);
    for(int i=0;i<17;i++){m.process(f.b);f.preserved();}
    CHECK(clip.refs==0);arm(m);CHECK(m.send(pad(clip,2)));m.process(f.b);
    m.changeFlags(0,Live|Route|Headphones,true);m.process(f.b);f.preserved();CHECK(clip.refs==0);
    CHECK(!m.send(pad(clip,5,true)));
    std::cout<<"PASS saturated queue mute, stale triggers, route loss\n";
    arm(m);CHECK(m.send(pad(clip,1)));m.process(f.b);
    Command pause;pause.op=Op::Pause;pause.id=1;CHECK(m.send(pause));m.process(f.b);f.preserved();
    CHECK(m.send(pause));m.process(f.b);CHECK(m.metrics.count==1);
    auto replace=pad(clip,2);replace.play.group=3;replace.play.copies=1;
    CHECK(m.send(replace));m.process(f.b);CHECK(m.metrics.count==1&&m.metrics.tokens[0]==2);
    Command release;release.op=Op::Release;release.id=2;CHECK(m.send(release));m.process(f.b);CHECK(clip.refs==0);
    m.process(f.b);f.preserved();
    std::cout<<"PASS pause, resume, replacement, release and tails\n";
    Fixture shortBlock(48000,32);m.process(shortBlock.b);shortBlock.preserved();CHECK(m.fault==InvalidLayout);
    arm(m);f.b.inputs=63;m.process(f.b);CHECK(m.fault==InvalidLayout);
    for(int i=0;i<512;i++)CHECK(f.b.write[63][i]==0);
    f.b.inputs=64;arm(m);Fixture malformed;malformed.b.read[1]=nullptr;m.process(malformed.b);
    CHECK(m.fault==InvalidLayout);CHECK(malformed.b.write[1][10]==0);
    arm(m);Fixture changed(96000,512);m.process(changed.b);changed.preserved();CHECK(m.fault==FormatChanged);
    arm(m);Fixture bad(12345,128);m.process(bad.b);bad.preserved();CHECK(m.fault==InvalidLayout);
    arm(m);std::fill(f.in.begin(),f.in.end(),.9999f);
    CHECK(m.send(options));CHECK(m.send(v));
    for(int i=0;i<16;++i)CHECK(m.send(pad(clip,i+1)));
    m.process(f.b);CHECK(m.metrics.count==16);CHECK(m.metrics.a1<=1&&m.metrics.b1<.891f);
    m.stopSounds();m.process(f.b);CHECK(clip.refs==0);
    std::cout<<"PASS invalid layout, unsupported rate, format fault, 16-pad clipping guard\n";
    arm(m);m.send(dry);
    std::fill(f.in.begin(),f.in.end(),0.f);
    m.process(f.b);
    for(int i=0;i<clip.frames();++i)clip.pcm[2*i]=clip.pcm[2*i+1]=((i%4)<2?.79f:-.79f);
    CHECK(m.send(pad(clip)));m.process(f.b);
    CHECK(m.metrics.guardGain<.86f);
    // At 1/4 sample rate, +-45 degree sampling understates the peak by sqrt(2).
    CHECK(std::abs(f.b.write[40][240])*std::sqrt(2.f)<=.89125f);
    m.changeFlags(0,Online|Route|Live|Headphones,true);m.process(f.b);f.preserved();
    CHECK(clip.refs==0&&m.metrics.count==0);
    arm(m);
    for(int i=0;i<512;i++){f.b.read[40][i]=std::sin(i*.1f);f.b.read[41][i]=-f.b.read[40][i];}
    m.process(f.b);f.preserved();CHECK(m.metrics.correlation<-.9999f);
    m.silenceUntilReady=++m.voiceSerial;
    m.process(f.b);CHECK(m.metrics.b1==0&&m.metrics.left>.99f);
    v.voice.id=0;++m.voiceSerial;CHECK(m.send(v));m.process(f.b);f.preserved();
    CHECK(!m.silenceUntilReady.load());
    std::cout<<"PASS reconstructed peak, fault teardown, anti-phase warning, pending lock and Clean\n";
}
void benchmark(int seconds,int n){
    Clip clip;clip.rate=48000;clip.pcm.resize(2*48000);
    for(size_t i=0;i<clip.pcm.size();i++)clip.pcm[i]=.01f*std::sin(i*.1f);
    auto holder=std::make_unique<Mixer>(n);auto& m=*holder;
    Fixture f;
    arm(m);Command options;options.op=Op::SetOptions;options.options.channel=1;
    Command v;v.op=Op::SetVoice;v.voice.id=1;
    CHECK(m.send(options));CHECK(m.send(v));
    for(int i=1;i<=n;++i)CHECK(m.send(pad(clip,i)));
    std::vector<double> times;
    using clock=std::chrono::steady_clock;
    const auto start=clock::now();
    for(;;){
        auto t=clock::now();m.process(f.b);auto end=clock::now();
        times.push_back(std::chrono::duration<double,std::micro>(end-t).count());
        if(end-start>=std::chrono::seconds(seconds))break;
    }
    CHECK(m.metrics.voice==1&&m.metrics.count==n);
    std::sort(times.begin(),times.end());
    auto at=[&](double p){return times[size_t(p*(times.size()-1))];};
    std::cout<<"Synthetic OUT 48k/512 Dispatch + "<<n<<" looping pads + duck + A1. Blocks "<<times.size()
        <<", microseconds p50 "<<at(.5)<<", p99 "<<at(.99)<<", p99.9 "<<at(.999)<<", max "<<times.back()
        <<", deadline misses "<<(times.end()-std::lower_bound(times.begin(),times.end(),512.0/48000*1e6))<<"\n";
}
int main(int argc,char** argv){
    try{
        tests();
        if(argc>1)benchmark(std::clamp(std::atoi(argv[1]),1,60),argc>2?32:16);
        return 0;
    } catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<"\n";return 1;}
}
