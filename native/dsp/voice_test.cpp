// Standalone offline checks. Does not access audio interfaces or open a mixer.
#include "Voice.h"
#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <new>
#include <limits>
#include <vector>

static bool countAllocations=false;
static unsigned heapCalls=0;
void* operator new(std::size_t n) {
    if (countAllocations) ++heapCalls;
    if (auto* ptr=std::malloc(n ? n : 1)) return ptr;
    throw std::bad_alloc{};
}
void operator delete(void* ptr) noexcept { std::free(ptr); }
void operator delete(void* ptr,std::size_t) noexcept { std::free(ptr); }
void* operator new[](std::size_t n) { return ::operator new(n); }
void operator delete[](void* ptr) noexcept { std::free(ptr); }
void operator delete[](void* ptr,std::size_t) noexcept { std::free(ptr); }

static void require(bool condition,const char* text) {
    if(!condition){ std::fprintf(stderr,"FAIL %s\n",text); std::exit(1); }
}
static float tone(int sample,int rate,float hz=180.f){
    return .18f*float(std::sin(6.283185307179586*sample*hz/rate));
}
static float speech(int sample,int rate){
    return tone(sample,rate)+.46f*tone(sample,rate,950.f)+.21f*tone(sample,rate,2900.f)
        +.11f*tone(sample,rate,6550.f);
}
static double hzOf(relay::Voice& voice,int rate,int id,float transpose,float hz){
    voice.reset();
    voice.set(id,1,transpose,.5f,.5f);
    double sum=0;
    int previous=-1,first=-1,count=0;
    float last=0;
    for(int i=0;i<rate;++i) {
        const float y=voice.process(tone(i,rate,hz));
        if(i>rate/5){
            if (last<0 && y>=0) {
                if(first<0) first=i;
                previous=i;
                ++count;
            }
            sum+=y*y;
        }
        last=y;
    }
    if(sum/rate<=.0005) std::fprintf(stderr,"Low energy: id=%d transpose=%.1f Hz=%.1f rms=%.5f\n",id,transpose,hz,std::sqrt(sum/rate));
    require(sum/rate>.0005,"pitch test has audible energy");
    require(previous>first,"pitch did not oscillate");
    return double(count-1)*rate/(previous-first);
}
static void tests(){
    relay::Voice voice;
    for(auto rate:{44100,48000,96000}){
        countAllocations=true;
        voice.prepare(rate);
        voice.set(0,1,0,.5f,.5f);
        for(int i=0;i<rate;++i){
            const auto v=speech(i,rate);
            require(v==voice.process(v),"Clean preserves sample identity");
        }
        for(int id=0;id<relay::Voice::dspCount;++id){
            voice.reset();
            voice.set(id,1,0,.5f,.5f);
            double diff=0,rms=0;
            int first=-1;
            for(int i=0;i<rate;++i) {
                const auto input=speech(i,rate);
                const auto y=voice.process(input);
                require(std::isfinite(y) && std::abs(y)<=1.f,"invalid output");
                if(first==-1 && std::abs(y)>.0001f)first=i;
                diff+=(input-y)*(input-y);
                rms+=y*y;
            }
            require(rms/rate>.00005,"muted voice");
            require(!id || diff/rate>.000001,"preset ignored");
            require(first>=0 && first<rate*.025,"onset over 25 ms");
            if(id<=6) require(first<rate*.005,"fast voice over 5 ms");
            if(rate==48000)std::printf("voice=%2d rms=%.4f delta=%.4f onset=%d samples\n",
                id,std::sqrt(rms/rate),std::sqrt(diff/rate),first);
            voice.reset();
            for(int i=0;i<rate/2;++i)require(voice.process(0)==0.f,"stale sample after reset");
            voice.reset();
            voice.set(id,0,9,.8f,.9f);
            for(int i=0;i<rate/100;++i){
                const float v=speech(i,rate);
                require(v==voice.process(v),"zero amount not bypassed");
            }
        }
        // Amount zero bypasses the DSP. A prior phrase must not remain frozen
        // in a delay or filter and become audible after the effect returns.
        voice.reset();
        voice.set(20,1,0,1,1);
        for(int i=0;i<rate;++i)voice.process(speech(i,rate));
        voice.set(20,0,0,1,1);
        for(int i=0;i<rate;++i)voice.process(0);
        voice.set(20,1,0,1,1);
        for(int i=0;i<rate;++i)require(voice.process(0)==0.f,"stale echo after amount bypass");
        double maxCents=0;
        for(int id:{0,7,8})
        for(float t:{-12.f,-7.f,0.f,6.f,12.f})
        for(float hz:{104.f,181.f,340.f}){
            const double st=std::clamp<double>(t+(id==7?-4.f:id==8?5.f:0.f),-16.,17.);
            const double measured=hzOf(voice,rate,id,t,hz);
            const double expected=hz*std::exp2(st/12.);
            const double cents=1200*std::log2(measured/expected);
            maxCents=std::max(maxCents,std::abs(cents));
            if(std::abs(cents)>24) std::fprintf(stderr,"F0 rate=%d id=%d shift=%.2f hz=%.2f expected %.4f, got %.4f\n",rate,id,st,hz,expected,measured);
            require(std::abs(cents)<24,"pitch error over 24 cents");
        }
        std::printf("rate=%d, 45 pure-tone F0 comparisons: max error %.3f cents\n",rate,maxCents);
        const auto nan=std::numeric_limits<float>::quiet_NaN(),inf=std::numeric_limits<float>::infinity();
        for(int i=0;i<rate*8;++i) {
            if(i%257==0)voice.set((i/257)%24,1.f,(i%3-1)*12.f,(i%4)*.3f,(i%5)*.25f);
            if(i%6001==0)voice.set(100,nan,inf,-inf,nan);
            const float sample=i%491==0?nan:i%677==0?inf:speech(i,rate);
            const float y=voice.process(sample);
            require(std::isfinite(y),"nonfinite after hostile input");
        }
        countAllocations=false;
        require(heapCalls==0,"allocation in audio path");
    }
    std::puts("PASS 21 voices, 3 rates, dry identity, invalid input, pitch, switching, O(1) mute history, zero callback new calls");
}

static void benchmark(){
    using clock=std::chrono::steady_clock;
    constexpr int blocks=2048,frames=512,sr=48000;
    float source[frames];
    for(int i=0;i<frames;++i)source[i]=speech(i,sr);
    relay::Voice voice;
    std::vector<double> times(blocks);
    float checksum=0;
    for(int id=0;id<relay::Voice::dspCount;++id){
        voice.reset();
        voice.set(id,1,0,.5f,.5f);
        for(int block=-10;block<blocks;++block) {
            const auto start=clock::now();
            for(float x:source)checksum+=voice.process(x);
            const auto end=clock::now();
            if(block>=0)times[block]=std::chrono::duration<double,std::micro>(end-start).count();
        }
        std::sort(times.begin(),times.end());
        std::printf("voice=%2d 512@48k us p50=%6.1f p99=%6.1f p99.9=%6.1f max=%6.1f\n",
            id,times[blocks/2],times[(99*blocks)/100],times[(999*blocks)/1000],times.back());
    }
    std::printf("Benchmark checksum %.5f\n",checksum);
}

int main(){std::setvbuf(stdout,nullptr,_IONBF,0);tests();benchmark();}
