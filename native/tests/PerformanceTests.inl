// Test-only heap instrumentation. The audio thread may neither create nor
// destroy C++ objects with ordinary or aligned operator new/delete.
#include <cstdlib>
#include <new>
#ifdef _WIN32
#include <windows.h>
#include <psapi.h>
#include <malloc.h>
#undef near
#pragma comment(lib,"psapi.lib")
#endif
static thread_local bool trackHeap=false;
static thread_local unsigned heapCalls=0;
void* operator new(std::size_t n){
    if(trackHeap)++heapCalls;
    if(auto p=std::malloc(n?n:1))return p;
    throw std::bad_alloc{};
}
void* operator new[](std::size_t n){return ::operator new(n);}
void operator delete(void* p)noexcept{if(trackHeap&&p)++heapCalls;std::free(p);}
void operator delete(void* p,std::size_t)noexcept{::operator delete(p);}
void operator delete[](void* p)noexcept{::operator delete(p);}
void operator delete[](void* p,std::size_t)noexcept{::operator delete(p);}
#ifdef _WIN32
void* operator new(std::size_t n,std::align_val_t align){
    if(trackHeap)++heapCalls;
    if(auto p=_aligned_malloc(n?n:1,std::size_t(align)))return p;
    throw std::bad_alloc{};
}
void* operator new[](std::size_t n,std::align_val_t align){return ::operator new(n,align);}
void operator delete(void* p,std::align_val_t)noexcept{if(trackHeap&&p)++heapCalls;_aligned_free(p);}
void operator delete(void* p,std::size_t,std::align_val_t a)noexcept{::operator delete(p,a);}
void operator delete[](void* p,std::align_val_t a)noexcept{::operator delete(p,a);}
void operator delete[](void* p,std::size_t,std::align_val_t a)noexcept{::operator delete(p,a);}
#endif
static uint64_t privateBytes(){
#ifdef _WIN32
    PROCESS_MEMORY_COUNTERS_EX data{};
    CHECK(GetProcessMemoryInfo(GetCurrentProcess(),reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&data),sizeof(data)));
    return data.PrivateUsage;
#else
    return 0;
#endif
}
void priorityTests(){
    Clip clip;clip.rate=48000;clip.pcm.resize(48000*2,.03f);
    Clip quiet;quiet.rate=48000;quiet.pcm.resize(48000*2,.0002f);
    auto owner=std::make_unique<Mixer>(3);
    auto& m=*owner;
    Fixture f(48000,64);
    arm(m);
    auto start=[&](int token,int priority,bool protect=false,bool soft=false,int id=0){
        auto c=pad(soft?quiet:clip,token);
        c.play.id=id?id:token;c.play.copies=1;
        c.play.priority=priority;c.play.protect=protect;
        CHECK(m.send(c));m.process(f.b);
    };
    auto active=[&](int token){TransportItem item;return m.findItem(token,item);};
    start(1,1,true);start(2,1);start(3,1,false,true);
    start(4,1);
    CHECK(active(1)&&active(2)&&!active(3)&&active(4));
    CHECK(quiet.refs==1);m.process(f.b);m.process(f.b);CHECK(quiet.refs==0);
    start(5,0);
    CHECK(!active(5)&&m.metrics.rejected==1&&m.metrics.drops==1);
    start(6,2,true);
    CHECK(!active(2)&&active(1)&&active(4)&&active(6));
    start(7,2,true);
    CHECK(active(1)&&active(6)&&active(7));
    start(8,2);
    CHECK(!active(8)&&m.metrics.rejected==2);
    CHECK(m.send(pad(clip,9,true)));m.process(f.b);
    CHECK(active(9)&&m.metrics.count==3&&m.metrics.preview);
    start(10,0,true,false,1);
    CHECK(active(10)&&!active(1)&&active(9));
    m.stopSounds();for(int i=0;i<3;i++)m.process(f.b);
    CHECK(!clip.refs.load()&&!m.metrics.count&&!m.metrics.preview);
    auto burst=std::make_unique<Mixer>();
    arm(*burst);
    for(int i=1;i<=16;i++)CHECK(burst->send(pad(clip,i)));
    burst->process(f.b);
    for(int i=21;i<=29;i++)CHECK(burst->send(pad(clip,i)));
    burst->process(f.b);
    CHECK(burst->metrics.count==16&&burst->metrics.rejected==1&&clip.refs==24);
    burst->stopSounds();for(int i=0;i<3;i++)burst->process(f.b);
    CHECK(!clip.refs.load()&&!burst->metrics.count);
    std::cout<<"PASS protected slots, lower-priority rejection, quiet then oldest steal, 3 ms tails, explicit restart and reserved preview\n";
}
void streamSpanTests(){
    struct Pattern final : Source {
        int frames()const noexcept override{return 80000;}
        bool read(int start,int count,float* out)override{
            for(int i=0;i<count;i++){out[i*2]=float(i+start);out[i*2+1]=-out[i*2];}
            return true;
        }
    };
    auto pattern=std::make_shared<Pattern>();
    Streamer worker;
    auto* stream=worker.start(pattern,0,80000,false);
    CHECK(stream);
    auto wait=[&](int count){
        for(int i=0;i<100&&!stream->peekBlock(count);i++)std::this_thread::sleep_for(std::chrono::milliseconds(2));
        CHECK(stream->peekBlock(count));
    };
    for(int pass=0;pass<2;pass++){
        for(int cursor=0;cursor<32766;){
            int n=std::min(513,32766-cursor);wait(n);
            const auto* values=stream->peekBlock(n);
            CHECK(values&&values[0]==float(pass*32768+cursor)&&values[2*n-1]==-float(pass*32768+cursor+n-1));
            CHECK(stream->peekBlock(n)==values);
            stream->consumeBlock(n);cursor+=n;
        }
        CHECK(!stream->peekBlock(3));
        wait(2);
        for(int i=0;i<2;i++){
            float left,right;CHECK(stream->pull(left,right)&&left==float(pass*32768+32766+i)&&right==-left);
        }
    }
    wait(512);CHECK(stream->peekBlock(512)[0]==65536);
    stream->release();
    std::cout<<"PASS unaligned stream spans, non-consuming probe and scalar fallback across two ring wraps\n";
}
void referenceTests(){
    // Distinct trim positions and odd callback sizes exercise unaligned stereo
    // spans. The scalar constructor switch is for direct output comparison.
    Clip clip;clip.pcm.resize(2*48000);
    std::mt19937 rng(2107);
    std::uniform_real_distribution<float> sample(-.06f,.06f);
    for(auto& x:clip.pcm)x=sample(rng);
    auto batch=std::make_unique<Mixer>(32),scalar=std::make_unique<Mixer>(32,false);
    auto both=[&](Command c){CHECK(batch->send(c));CHECK(scalar->send(c));};
    unsigned blocks=0;
    for(int rate:{44100,48000,96000}){
        clip.rate=rate;
        for(int frames:{64,127,128,256,480,512,513,960,1024,2048}){
            Fixture a(rate,frames),b(rate,frames);
            auto compare=[&](){
                trackHeap=true;
                batch->process(a.b);scalar->process(b.b);
                trackHeap=false;
                CHECK(!heapCalls);
                CHECK(!std::memcmp(a.out.data(),b.out.data(),a.out.size()*sizeof(float)));
                CHECK(batch->metrics.left.load()==scalar->metrics.left.load());
                CHECK(batch->metrics.right.load()==scalar->metrics.right.load());
                CHECK(batch->metrics.correlation.load()==scalar->metrics.correlation.load());
                CHECK(batch->metrics.guardGain.load()==scalar->metrics.guardGain.load());
                CHECK(batch->metrics.a1.load()==scalar->metrics.a1.load());
                CHECK(batch->metrics.b1.load()==scalar->metrics.b1.load());
                CHECK(batch->metrics.count.load()==scalar->metrics.count.load());
                ++blocks;
            };
            for(int mode=0;mode<3;mode++){
                batch->cleanup();scalar->cleanup();arm(*batch);arm(*scalar);
                Command opt;opt.op=Op::SetOptions;opt.options.channel=1;
                opt.options.live=.81f;opt.options.local=.6f;opt.options.duckDb=11;
                both(opt);compare();
                if(mode){
                    opt.options.listen=true;both(opt);
                    Command v;v.op=Op::SetVoice;v.voice.id=mode==1?1:3;both(v);
                }
                int count=mode==1?16:32;
                for(int i=1;i<=count;i++){
                    auto c=pad(clip,i);
                    auto& p=c.play;p.id=i;p.start=i*37;p.end=p.start+5*frames+13;
                    p.duck=i%4!=0;
                    if(mode==2){
                        p.gain=.63f;p.liveSend=1.6f;p.monitorSend=.13f*i/4;
                        p.pan=float((i%5)-2)/2;p.fadeIn=rate/100;
                        p.crossfade=frames/3;
                    }
                    both(c);
                }
                for(int i=0;i<9;i++)compare();
                TransportItem row;CHECK(batch->findItem(4,row));
                Command level;level.id=4;level.op=Op::Level;level.itemOrder=row.order;level.itemLevel=1.31f;
                both(level);
                for(int i=0;i<7;i++)compare();
                both(pad(clip,40,true));compare();
                batch->stopSounds();scalar->stopSounds();
                for(int i=0;i<6;i++)compare();
                batch->changeFlags(Mute,Live,true);scalar->changeFlags(Mute,Live,true);compare();
                CHECK(clip.refs==0);
            }
        }
    }
    std::cout<<"PASS "<<blocks<<" optimized vs scalar blocks, bit-exact 64 planes, 3 rates, 10 sizes, DSP, independent sends and ramps, "<<heapCalls<<" C++ heap calls\n";
}
