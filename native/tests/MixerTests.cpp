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
void padMixTests(){
    auto near=[](float a,float b){return std::abs(a-b)<.00001f;};
    Clip clip;clip.rate=48000;clip.pcm.resize(4096);
    for(int i=0;i<clip.frames();++i){clip.pcm[i*2]=.04f;clip.pcm[i*2+1]=-.05f;}
    auto holder=std::make_unique<Mixer>();
    auto& m=*holder;
    Fixture f;
    Command options;options.op=Op::SetOptions;options.options.local=1;options.options.duckDb=0;
    auto start=[&](){
        m.cleanup();arm(m);std::fill(f.in.begin(),f.in.end(),0.f);
        CHECK(m.send(options));m.process(f.b);
    };
    auto stop=[&](Op op,int value){Command c;c.op=op;c.id=value;CHECK(m.send(c));m.process(f.b);};
    start();
    auto p=pad(clip);p.play.liveSend=.5f;p.play.monitorSend=1.5f;p.play.pan=1;
    CHECK(m.send(p));m.process(f.b);
    CHECK(near(f.b.write[40][300],.02f)&&near(f.b.write[41][300],-.025f));
    CHECK(f.b.write[0][300]==0&&near(f.b.write[1][300],-.075f));
    start();p.play.liveSend=0;p.play.pan=0;
    std::fill_n(f.b.read[40],512,.999f);std::fill_n(f.b.read[41],512,-.999f);
    CHECK(m.send(p));m.process(f.b);f.preserved(false,true);
    CHECK(near(f.b.write[0][250],.06f)&&near(f.b.write[1][250],-.075f));
    start();p.play.monitorSend=0;p.play.liveSend=1;
    CHECK(m.send(p));m.process(f.b);f.preserved(true,false);
    p.play.preview=true;p.play.liveSend=0;p.play.others=StopOthers;
    CHECK(m.send(p));m.process(f.b);
    CHECK(m.metrics.count==1&&m.metrics.preview);
    CHECK(near(f.b.write[0][300],.04f)&&near(f.b.write[40][300],.04f));
    std::cout<<"PASS independent sends, headphone-only pan, zero-send identity and isolated cue\n";
    options.options.duckDb=20;start();
    std::fill_n(f.b.read[40],512,.11f);
    p=pad(clip);CHECK(m.send(p));
    auto fixed=p;fixed.play.id=2;fixed.play.token=2;fixed.play.duck=false;
    CHECK(m.send(fixed));
    for(int i=0;i<30;i++)m.process(f.b);
    CHECK(near(f.b.write[40][237],.154f)&&near(f.b.write[0][237],.044f));
    CHECK(near(f.b.write[41][237],-.055f)&&near(f.b.write[1][237],-.055f));
    std::cout<<"PASS simultaneous ducked and protected levels on both destinations\n";
    options.options.duckDb=0;start();
    auto bed=pad(clip,11);bed.play.group=5;bed.play.gain=.5f;
    auto solo=pad(clip,12);solo.play.id=2;solo.play.others=MuteOthers;
    auto cue=pad(clip,13,true);cue.play.group=5;cue.play.others=StopOthers;
    CHECK(m.send(bed));m.process(f.b);CHECK(m.send(solo));CHECK(m.send(cue));m.process(f.b);
    CHECK(near(f.b.write[40][300],.04f)&&near(f.b.write[0][300],.08f)&&m.metrics.count==2);
    auto later=pad(clip,14);later.play.id=3;later.play.gain=1.5f;
    CHECK(m.send(later));m.process(f.b);CHECK(near(f.b.write[40][0],.04f));
    stop(Op::Pause,2);CHECK(near(f.b.write[40][300],.08f));
    stop(Op::Pause,2);CHECK(near(f.b.write[40][300],.04f));
    later.play.token=15;later.play.others=MuteOthers;later.play.copies=1;
    CHECK(m.send(later));m.process(f.b);CHECK(near(f.b.write[40][300],.06f));
    stop(Op::Release,15);CHECK(near(f.b.write[40][300],.04f));
    stop(Op::Release,12);CHECK(near(f.b.write[40][300],.02f));
    stop(Op::StopGroup,5);CHECK(m.metrics.count==0&&m.metrics.preview);
    CHECK(near(f.b.write[0][300],.04f)&&f.b.write[40][300]==0);
    CHECK(m.send(bed));CHECK(m.send(solo));m.process(f.b);
    later.play.others=StopOthers;later.play.token=16;
    CHECK(m.send(later));m.process(f.b);
    CHECK(m.metrics.count==1&&m.metrics.tokens[0]==16&&m.metrics.preview);
    CHECK(near(f.b.write[40][300],.06f));
    stop(Op::Release,16);CHECK(m.metrics.count==0&&m.metrics.preview);
    std::cout<<"PASS nested muters, pause and restore, headroom, group stop and stop others preserve previews\n";
    start();
    for(int i=0;i<clip.frames();++i)clip.pcm[2*i]=clip.pcm[2*i+1]=float(i)*.0001f;
    auto loop=pad(clip);loop.play.start=20;loop.play.end=160;loop.play.crossfade=40;
    loop.play.fadeIn=10;loop.play.fadeOut=48;
    CHECK(m.send(loop));
    for(int j=0;j<4;j++){
        m.process(f.b);
        for(int i=0;i<512;i++){
            int absolute=i+512*j;
            int frame=absolute<140?absolute+20:60+(absolute-140)%100;
            float expected=frame*.0001f;
            if(absolute<10)expected*=absolute/10.f;
            if(frame>=120)expected-=.01f*((frame-120)/39.f);
            CHECK(near(f.b.write[40][i],expected)&&near(f.b.write[0][i],expected));
        }
    }
    m.stopSounds();m.process(f.b);CHECK(!clip.refs);
    auto bad=loop;bad.play.crossfade=71;
    auto before=m.metrics.drops.load();CHECK(m.send(bad));m.process(f.b);
    CHECK(!clip.refs&&m.metrics.drops==before+1);
    std::cout<<"PASS sample-exact loop crossfade across blocks, trim, intro-only fade, bounded overlap\n";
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
    CHECK(m.history.start(5,48000));m.process(f.b);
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
    arm(m);
    auto active=pad(clip,6);active.play.duck=false;
    auto select=[&](int id){
        Command change;change.op=Op::SetVoice;change.voice.id=id;
        change.voiceSerial=++m.voiceSerial;
        return m.send(change);
    };
    CHECK(m.send(options));CHECK(m.send(active));CHECK(m.send(pad(clip,7,true)));CHECK(select(3));
    m.process(f.b);CHECK(m.metrics.voice==3&&m.metrics.count==1&&m.metrics.preview);
    for(int i=0;i<1024;++i)CHECK(select(i%2+1));
    auto overflows=m.metrics.overflows.load();
    CHECK(!m.send(options));CHECK(m.metrics.overflows==overflows+1);
    m.silenceUntilReady=m.voiceSerial.load();
    CHECK(select(0));CHECK(m.metrics.overflows==overflows+1);
    for(int block=0;block<17;++block){
        m.process(f.b);
        CHECK(!m.silenceUntilReady.load()&&m.metrics.voice==0);
        CHECK(m.metrics.count==1&&m.metrics.tokens[0]==6&&m.metrics.preview);
        for(int i=0;i<f.b.frames;++i){
            CHECK(std::abs(f.b.write[40][i]-f.b.read[40][i]-.04f)<.00001f);
            CHECK(std::abs(f.b.write[41][i]-f.b.read[41][i]+.05f)<.00001f);
        }
    }
    CHECK(select(0));CHECK(select(4));m.process(f.b);m.process(f.b);
    CHECK(m.metrics.voice==4&&m.metrics.count==1&&m.metrics.preview);
    // A newer pending lock must survive a Clean that the callback has yet to see.
    CHECK(select(0));auto pending=++m.voiceSerial;m.silenceUntilReady=pending;
    m.process(f.b);CHECK(m.silenceUntilReady==pending&&m.metrics.voice==0&&m.metrics.count==1);
    CHECK(select(0));m.stopSounds();m.process(f.b);CHECK(!m.silenceUntilReady&&clip.refs==0);
    std::cout<<"PASS immediate Clean over 1024 queued voice changes, dry stereo plus live pad and preview, newer choice and newer lock preserved\n";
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
#include "PerformanceTests.inl"
#include "PreparationTests.inl"
#include "MixTakeTests.inl"
#include "VoicePrivacyTests.inl"
void benchmark(int seconds,int n,bool endurance=false,bool optimized=true,bool diagnose=false){
    Clip clip;clip.rate=48000;clip.pcm.resize(2*48000);
    for(size_t i=0;i<clip.pcm.size();i++)clip.pcm[i]=.01f*std::sin(i*.1f);
    auto holder=std::make_unique<Mixer>(n,optimized);auto& m=*holder;
    Fixture f;
    arm(m);Command options;options.op=Op::SetOptions;options.options.channel=1;
    Command v;v.op=Op::SetVoice;v.voice.id=1;
    CHECK(m.send(options));if(n)CHECK(m.send(v));
    for(int i=1;i<=n;++i)CHECK(m.send(pad(clip,i)));
    std::vector<double> times;
    constexpr size_t eightHours=48000ull*3600*8/512;
    // Commit the test harness's time log before monitoring memory growth.
    if(endurance){times.resize(eightHours);times.clear();}
    uint64_t warm=0,maximum=0;
    constexpr double period=512.0/48000*1e6;
    struct Sample {size_t index;double wall;uint64_t cycles;};
    std::array<Sample,32> overdue{};
    Sample longest{},mostCycles{};
    uint64_t totalCycles=0;
    size_t kept=0;
    auto cycles=[]() -> uint64_t {
#ifdef _WIN32
        ULONG64 value=0;
        CHECK(QueryThreadCycleTime(GetCurrentThread(),&value));
        return value;
#else
        throw std::runtime_error("Thread cycle diagnostics require Windows");
#endif
    };
    using clock=std::chrono::steady_clock;
    const auto start=clock::now();
    for(;;){
        uint64_t before=diagnose?cycles():0;
        auto t=clock::now();m.process(f.b);auto end=clock::now();
        uint64_t cost=diagnose?cycles()-before:0;
        const double us=std::chrono::duration<double,std::micro>(end-t).count();
        if(diagnose){
            Sample sample{times.size(),us,cost};
            totalCycles+=cost;
            if(us>=period&&kept<overdue.size())overdue[kept++]=sample;
            if(us>longest.wall)longest=sample;
            if(cost>mostCycles.cycles)mostCycles=sample;
        }
        times.push_back(us);
        if(endurance){
            if(times.size()%1000==0){
                if(times.size()==10000)warm=maximum=privateBytes();
                if(times.size()%10000==0)maximum=std::max(maximum,privateBytes());
                CHECK(m.metrics.voice==1&&m.metrics.count==n);
                f.preserved(true,true);
                for(int p : {0,1,40,41})for(int i=0;i<512;++i)CHECK(std::isfinite(f.b.write[p][i]));
            }
            if(times.size()==eightHours)break;
        }else if(end-start>=std::chrono::seconds(seconds))break;
    }
    CHECK(m.metrics.voice==(n?1:0)&&m.metrics.count==n);
    std::sort(times.begin(),times.end());
    auto at=[&](double p){return times[size_t(p*(times.size()-1))];};
    if(!optimized)std::cout<<"Scalar reference. ";
    std::cout<<"Synthetic OUT 48k/512 "<<(n?"Dispatch":"Clean")<<" + "<<n<<" looping pads + duck + A1. Blocks "<<times.size()
        <<", microseconds p50 "<<at(.5)<<", p99 "<<at(.99)<<", p99.9 "<<at(.999)<<", max "<<times.back()
        <<", deadline misses "<<(times.end()-std::lower_bound(times.begin(),times.end(),512.0/48000*1e6))<<"\n";
    if(endurance&&warm){
        std::cout<<"Measured private bytes warm "<<warm<<", peak "<<maximum<<", growth "<<(maximum-warm)
            <<" after 10000 blocks, sampled every 10000 blocks\n";
        CHECK(maximum-warm<10*1024*1024);
    }
    if(endurance){
        bool ok=at(.99)<=.20*period&&at(.999)<=.35*period&&times.back()<period;
        std::cout<<(ok?"PASS":"FAIL")<<" accelerated callback timing budgets, including zero missed periods\n";
    }
    if(diagnose){
        // Raw executing-thread cycles are diagnostic only. Never convert them
        // to duration, discard outliers or adjust the measured wall time.
        auto report=[](const char* label,Sample s){
            const auto first=(s.index*512)%48000;
            std::cout<<label<<" block "<<s.index+1<<", wall us "<<s.wall<<", thread cycles "<<s.cycles
                <<", crosses loop boundary "<<(first+512>48000)<<"\n";
        };
        std::cout<<"Diagnostic only. Mean thread cycles per block "<<totalCycles/times.size()<<"\n";
        report("Longest wall interval",longest);report("Highest cycle count",mostCycles);
        for(size_t i=0;i<kept;i++)report("Miss",overdue[i]);
    }
}
#include "TransportTests.inl"
#include "SignalTests.inl"
#include "PlaneSafetyTests.inl"
int main(int argc,char** argv){
    try{
        planeSafetyTests();
        tests();padMixTests();transportTests();priorityTests();streamSpanTests();referenceTests();preparationTests();mixTakeTests();voicePrivacy::run();signalTests();
        if(argc>1&&std::string(argv[1])=="--eight-hour-equivalent")benchmark(0,16,true);
        else if(argc>1&&std::string(argv[1])=="--diagnose-timing")benchmark(0,16,true,true,true);
        else if(argc>1&&std::string(argv[1])=="--compare-paths"){
            for(int n:{0,16,32})for(bool fast:{false,true})benchmark(2,n,false,fast);
        }
        else if(argc>1)benchmark(std::clamp(std::atoi(argv[1]),1,60),argc>2?32:16);
        return 0;
    } catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<"\n";return 1;}
}
