#include "Mixer.h"
#include <chrono>
#include <iostream>
#include <iomanip>
#include <numeric>
#include <new>
#include <random>
#include <stdexcept>
#include <string>

namespace {
thread_local unsigned allocations=0;
thread_local bool countAlloc=false;
}
void* operator new(std::size_t n){
    if(countAlloc)++allocations;
    if(auto p=std::malloc(n?n:1))return p;
    throw std::bad_alloc();
}
void operator delete(void* p) noexcept {std::free(p);}
void operator delete(void* p,std::size_t) noexcept {std::free(p);}
void* operator new[](std::size_t n){return ::operator new(n);}
void operator delete[](void* p) noexcept {std::free(p);}
void operator delete[](void* p,std::size_t) noexcept {std::free(p);}
#define CHECK(expr) do{if(!(expr))throw std::runtime_error(std::string("line ")+std::to_string(__LINE__)+" " #expr);}while(0)
using namespace relay;
using R=RackSettings;
using Row=std::array<int,5>;
using Rows=std::array<Row,R::Count>;
constexpr Rows initial={{
    {0,1,0,0,0},{1,0,100,0,0},{2,0,-45,-18,160},{3,0,-24,4,0},{4,0,3500,-42,14},
    {5,0,1800,6,9},{6,0,17,75,0},{7,0,53,85,80},{8,0,14,60,8},{9,0,125,35,28},
    {10,0,82,3200,38},{11,0,-6,0,0},{12,0,50,100,0},{13,0,6,5,65},{14,0,2000,9,65},
    {15,0,3200,0,0}
}};
std::string wire(const Rows& rows){
    std::string text="1";
    for(auto& row:rows)for(auto x:row)text+=","+std::to_string(x);
    return text;
}
R decode(const Rows& rows,int sr){
    R result;CHECK(R::decode(wire(rows),sr,result));return result;
}
R one(int id,int rate=48000,int mode=1){
    auto rows=initial;rows[id][1]=mode;return decode(rows,rate);
}
float identity(float x) noexcept {return x;}
void malformed(){
    auto raw=wire(initial);R checked{};
    CHECK(R::decode(raw,48000,checked));
    auto previous=checked;
    for(const auto& text:std::array<std::string,8>{{"",raw+",",raw.substr(0,raw.size()-1),raw+"0a","2"+raw.substr(1),"1,nan","1,429496729600",std::string(769,'0')}})
        CHECK(!R::decode(text,48000,checked)&&checked==previous);
    CHECK(!R::decode(raw,22050,checked));
    for(int id=0;id<R::Count;++id){
        auto rows=initial;rows[id][0]=(id+1)%R::Count;
        CHECK(!R::decode(wire(rows),48000,checked));
        for(int field=1;field<5;field++){
            rows=initial;rows[id][field]=100000;
            CHECK(!R::decode(wire(rows),48000,checked));
        }
    }
    auto disabled=initial;disabled[0][1]=2;
    CHECK(!R::decode(wire(disabled),48000,checked));
    CHECK(R::decode("-",0,checked)&&!checked.count);
    std::cout<<"PASS bounded parser rejects malformed, duplicate, missing, bypassed source and unsupported rate\n";
}
double transfer(int id,double frequency,double amplitude=.12,int sr=48000){
    VoiceRack test;
    test.set(one(id,sr),sr,true);
    double before=0,after=0;
    for(int i=0;i<sr;i++){
        float x=float(std::sin(i*(6.283185307179586*frequency/sr))*amplitude);
        float y=test.process(x,identity);
        CHECK(std::isfinite(y));
        if(i>sr/2){before+=x*x;after+=y*y;}
    }
    return 10*std::log10(after/before);
}
void measure(){
    for(int sr:{44100,48000,96000}){
        double low=transfer(1,20,.12,sr),pass=transfer(1,900,.12,sr),bell=transfer(5,1800,.12,sr);
        double hum=transfer(12,50,.12,sr),high=transfer(15,10000,.12,sr);
        CHECK(low<-26&&std::abs(pass)<.05&&std::abs(bell-6)<.05&&hum<-50&&high<-19);
        std::cout<<"PASS "<<sr<<" Hz: 20 Hz "<<low<<" dB, 900 Hz "<<pass<<" dB, EQ "<<bell
                 <<" dB, hum "<<hum<<" dB, 10 kHz "<<high<<" dB\n";
    }
    double noise=transfer(2,440,.0002),quiet=transfer(3,440,.01),loud=transfer(3,440,.45);
    double lowS=transfer(4,240),highS=transfer(4,9000),trim=transfer(11,800);
    CHECK(noise<-16&&std::abs(quiet)<.05&&loud<-10&&std::abs(lowS)<.2&&highS<-3&&std::abs(trim+6)<.01);
    std::cout<<"PASS floor "<<noise<<" dB, compression "<<quiet<<" / "<<loud
             <<" dB, de-ess low/high "<<lowS<<" / "<<highS<<" dB, trim "<<trim<<" dB\n";
    VoiceRack test;
    for(int id=1;id<R::Count;id++){
        test.set(one(id),48000,true);
        double error=0;
        for(int i=0;i<24000;i++){
            float x=.1f*std::sin(i*.1f)+.05f*std::sin(i*.5f)+.05f*std::sin(i*1.1f);
            if(id==2)x*=.002f;
            float y=test.process(x,identity);
            error+=std::abs(y-x);
        }
        CHECK(error>.01);
    }
    std::cout<<"PASS all 15 blocks produce measurable changes\n";
}
void transitions(){
    VoiceRack rack;
    rack.set(one(9),48000,true);
    for(int i=0;i<=6000;i++){
        float y=rack.process(i==0?.5f:0.f,identity);
        CHECK(std::abs(y-(i==0?.5f:i==6000?.14f:0.f))<.0002f);
    }
    rack.reset();rack.set(one(9),48000,true);
    for(int i=0;i<12001;i++)CHECK(rack.process(0,identity)==0);
    rack.set(one(11),48000,true);
    for(int i=0;i<48000;i++)rack.process(.12f,identity);
    rack.set(one(11,48000,2),48000,false);
    float last=0;
    for(int i=0;i<24000;i++)last=rack.process(.12f,identity);
    CHECK(std::abs(last-.12f*.5011872f)<.0002f);
    auto rows=initial;rows[11][1]=1;rows[11][2]=-18;
    auto next=decode(rows,48000);
    rack.set(next,48000,false);
    for(int i=0;i<4800;i++){
        auto y=rack.process(.12f,identity);
        CHECK(std::abs(y-last)<.001f);last=y;
    }
    CHECK(std::abs(last-.12f*.1258925f)<.0001f);
    rows[6][1]=1;
    auto reverse=rows;std::swap(reverse[11],reverse[6]);
    float first=0,second=0;
    for(bool rev:{false,true}){
        rack.set(decode(rev?reverse:rows,48000),48000,true);
        for(int i=0;i<512;i++)(rev?second:first)=rack.process(.4f,identity);
    }
    CHECK(std::abs(first-second)>.01f);
    rack.set(one(9),48000,true);
    for(int i=0;i<10000;i++){
        auto v=rack.process(i?0:.5f,identity,true);
        if(i)CHECK(v==0);
    }
    auto all=initial;for(auto& r:all)r[1]=1;
    rack.set(decode(all,48000),48000,true);
    for(auto x:{NAN,INFINITY,-INFINITY,3.4e38f,-3.4e38f,0.f,.2f})
        CHECK(std::isfinite(rack.process(x,identity)));
    std::cout<<"PASS exact 125 ms echo, O(1) mute reset, RMS match, smoothing, reorder, locked silence, invalid inputs\n";
}
struct Fixture {
    std::array<std::array<float,256>,64> in{},out{};
    Block block{48000,256,64,64};
    Fixture(){
        for(int i=0;i<64;i++){block.read[i]=in[i].data();block.write[i]=out[i].data();}
    }
};
void integration(){
    Clip clip;clip.rate=48000;clip.pcm.resize(4096);
    for(int i=0;i<2048;i++){clip.pcm[i*2]=.04f;clip.pcm[i*2+1]=-.03f;}
    auto mixer=std::make_unique<Mixer>();
    auto& m=*mixer;
    m.enabled=true;m.changeFlags(Online|Live|Route|Headphones,Mute,true);
    Fixture f;
    for(int p=0;p<64;p++)f.in[p].fill(.001f*(p+1));
    f.in[40].fill(.2f);f.in[41].fill(-.1f);
    Command opt;opt.op=Op::SetOptions;opt.options.channel=1;opt.options.duckDb=0;
    Command fx;fx.op=Op::SetVoice;fx.voice.rack=one(11);
    CHECK(m.send(opt)&&m.send(fx));m.process(f.block);CHECK(f.in==f.out);
    fx.voice.id=25;CHECK(m.send(fx));m.process(f.block);
    CHECK(std::abs(f.out[40][80]-.10023744f)<.0001f&&f.out[41]==f.out[40]);
    Command play;play.play.clip=&clip;play.play.end=2048;play.play.token=1;play.play.loop=true;
    CHECK(m.send(play));m.process(f.block);
    CHECK(std::abs(f.out[40][80]-.14023744f)<.0001f&&std::abs(f.out[41][80]-.07023744f)<.0001f);
    for(int p=2;p<64;p++)if(p!=40&&p!=41)CHECK(f.in[p]==f.out[p]);
    m.changeFlags(Mute,0,true);m.process(f.block);
    for(int p=40;p<48;p++)for(auto sample:f.out[p])CHECK(sample==0);
    CHECK(!m.send(fx));
    m.changeFlags(0,Mute,true);m.process(f.block);CHECK(f.in==f.out);
    auto all=initial;for(auto& r:all)r[1]=1;
    fx.voice.rack=decode(all,48000);fx.voice.id=9;
    CHECK(m.send(opt)&&m.send(fx));
    for(int i=0;i<32;i++){
        play.play.token=i+1;play.play.id=i+1;play.play.gain=.015f;
        CHECK(m.send(play));
    }
    countAlloc=true;
    for(int i=0;i<1024;i++){
        if(i%20==0){fx.voice.id=i%40?9:25;CHECK(m.send(fx));}
        m.process(f.block);
    }
    countAlloc=false;CHECK(!allocations);
    std::cout<<"PASS bit-identical Clean, per-side unaffected pad levels, unrelated planes, mute, no callback heap allocations\n";
}
void stress(int sr){
    VoiceRack rack;
    auto all=initial;for(auto& r:all)r[1]=r[0]&&r[0]%2?2:1;
    std::mt19937 rng(1701);
    std::vector<R> plans;
    for(int i=0;i<32;i++){
        std::shuffle(all.begin(),all.end(),rng);
        plans.push_back(decode(all,sr));
    }
    std::vector<float> speech(sr);
    double phase=0;
    for(int i=0;i<sr;i++){
        double t=double(i)/sr;
        phase+=(153+19*std::sin(t*12))*6.283185307/sr;
        float rand=float((rng()&4095)/2048.0-1.0);
        speech[i]=t>.92?0:t>.75?.09f*rand:float((.14*std::sin(phase)+.05*std::sin(phase*4)+.034*std::sin(phase*8))*(.6+.4*std::sin(t*20)));
        if(i==sr/2)speech[i]=.95f;
    }
    constexpr int frames=128,N=10000;
    std::vector<double> timings(N);
    using Timer=std::chrono::steady_clock;
    rack.set(plans[0],sr,true);
    int calls=0,pos=0;
    double energy=0;
    countAlloc=true;
    for(int j=0;j<N;j++){
        auto t=Timer::now();
        if(j%53==0)rack.set(plans[(j/53)%32],sr,false);
        for(int i=0;i<frames;i++){
            auto y=rack.process(speech[pos],[&](float x){++calls;return x;});
            energy+=y*y;if(++pos==sr)pos=0;
        }
        timings[j]=std::chrono::duration<double,std::micro>(Timer::now()-t).count();
    }
    countAlloc=false;
    CHECK(calls==frames*N&&!allocations&&std::isfinite(energy)&&energy>2);
    std::sort(timings.begin(),timings.end());
    auto average=std::accumulate(timings.begin(),timings.end(),0.)/N;
    double budget=frames*1e6/sr;
    CHECK(timings[N*99/100]<budget);
    std::cout<<"PASS 15 effects "<<sr<<" Hz, "<<frames<<" frames x "<<N
        <<": mean "<<average<<" us, p99 "<<timings[N*99/100]<<" us, max "<<timings.back()
        <<" us, budget "<<budget<<" us, CPU "<<100*average/budget<<"%, allocations "<<allocations<<"\n";
}
int main(){
    try{
        std::cout<<std::fixed<<std::setprecision(3);
        malformed();measure();transitions();integration();
        for(int sr:{44100,48000,96000})stress(sr);
        return 0;
    }catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<"\n";return 1;}
}
