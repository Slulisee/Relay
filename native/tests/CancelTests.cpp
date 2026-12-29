// Hardware-free regression tests against the production mixer and stream worker.
#include "MixerFixture.h"
#include <barrier>
#include <limits>
#include <thread>
#include <atomic>

namespace {
Command halt(Op op,int id){Command c;c.op=op;c.id=id;return c;}
Command filler(){Command c;c.op=Op::Level;c.id=77777;c.itemLevel=.4f;return c;}
Command play(Clip& clip,int token,int id=1,bool preview=false,int group=11){
    auto c=pad(clip,token,preview);
    c.play.id=id;c.play.group=group;c.play.duck=false;c.play.monitorSend=0;return c;
}
void quiet(Fixture& f,int p){
    for(int i=0;i<f.b.frames;++i)CHECK(f.b.write[p][i]==0.f);
}
void step(Mixer& mixer,Fixture& f){
    auto before=heapCalls;trackHeap=true;mixer.process(f.b);trackHeap=false;
    CHECK(heapCalls==before&&mixer.fault==NoFault);
}
void fill(Mixer& mixer,int n){for(int i=0;i<n;++i)CHECK(mixer.send(filler()));}
void ring(){
    Queue<unsigned,8> q;
    q.head=std::numeric_limits<unsigned>::max()-3;q.tail=q.head.load();
    for(unsigned pass=0;pass<70;++pass){
        for(unsigned i=0;i<8;i++)CHECK(q.push(i));
        CHECK(q.pending()==8&&!q.push(50));
        if(pass%2==0)q.cancelIf([](unsigned i){return !(i%2);});
        for(unsigned i=0;i<8;i++){
            unsigned n;bool canceled;
            CHECK(q.pop(n,&canceled)&&n==i&&canceled==(!(i%2)&&!(pass%2)));
        }
        CHECK(!q.pending());
    }
    std::cout<<"PASS 32-bit sequence wrap, capacity, 70 full reuse cycles, no stale marks\n";
}
void unheard(){
    Clip a;a.rate=48000;a.pcm.assign(8192,.125f);
    auto h=std::make_unique<Mixer>();
    auto& m=*h;Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);
    for(int controls:{0,63,512,1023})for(bool preview:{false,true}){
        arm(m);
        CHECK(m.send(play(a,73,1,preview)));
        fill(m,controls);
        CHECK(m.send(halt(Op::Release,73)));
        for(int i=0;i<20;++i){
            step(m,f);quiet(f,0);quiet(f,1);quiet(f,40);quiet(f,41);
            CHECK(!m.metrics.preview&&!m.metrics.count);
        }
        CHECK(!a.refs);m.cleanup();
    }
    std::cout<<"PASS paired trigger and release before first callback, 0 nonzero frames with 0/63/512/1023 controls\n";
}
void pressure(){
    Clip a,b;a.rate=b.rate=48000;a.pcm.assign(8192,.125f);b.pcm.assign(8192,.03125f);
    auto h=std::make_unique<Mixer>();
    auto& m=*h;Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);
    for(auto op:{Op::Release,Op::StopId,Op::StopGroup})for(int kind=0;kind<3;++kind){
        arm(m);
        // RELEASE can target a private preview explicitly. ID and group never do.
        int id=op==Op::Release?7:op==Op::StopId?1:11;
        CHECK(m.send(play(a,7)));CHECK(m.send(play(b,8,2,false,12)));
        CHECK(m.send(play(a,9,1,true,11)));step(m,f);
        if(kind==1){fill(m,512);CHECK(m.send(play(a,7)));fill(m,511);}
        if(kind==2)fill(m,1024);
        const auto drops=m.metrics.overflows.load();
        CHECK(m.send(halt(op,id)));
        CHECK(m.metrics.overflows.load()==drops);
        step(m,f);
        for(int i=0;i<512;i++){
            float ramp=float(std::max(0,144-i))/144.f;
            CHECK(std::abs(f.b.write[40][i]-(.03125f+.125f*ramp))<.000001f);
            CHECK(f.b.write[0][i]>.03f);
        }
        TransportItem row;CHECK(!m.findItem(7,row)&&m.findItem(8,row)&&m.findItem(9,row));
        // Pending matching work never starts. The unrelated pad and local cue survive.
        for(int i=0;i<16;++i){step(m,f);CHECK(m.metrics.count==1&&m.metrics.preview);CHECK(f.b.write[40][11]==.03125f);}
        CHECK(m.send(halt(Op::Release,9)));step(m,f);
        CHECK(f.b.write[0][0]>.03f&&f.b.write[0][144]==0.f&&m.metrics.count==1);
        m.cleanup();CHECK(!a.refs.load()&&!b.refs.load());
    }
    std::cout<<"PASS active token/id/group release bypasses 1024 controls, 3 ms already-audible fades, preview and other pad preserved\n";
    for(auto op:{Op::Release,Op::StopId,Op::StopGroup}){
        arm(m);
        int id=op==Op::Release?77:op==Op::StopId?1:11;
        CHECK(m.send(play(a,77)));CHECK(m.send(halt(op,id)));CHECK(m.send(play(b,77)));
        step(m,f);CHECK(m.metrics.count==1&&a.refs==0&&b.refs==1);
        for(int i=0;i<512;++i)CHECK(f.b.write[40][i]==.03125f);
        m.cleanup();
        // Releasing and quickly re-pressing under pressure survives the old key.
        arm(m);fill(m,62);CHECK(m.send(play(a,77)));fill(m,2);
        CHECK(m.send(halt(op,id)));CHECK(m.send(play(b,77)));
        step(m,f);quiet(f,40);CHECK(!m.metrics.count);
        step(m,f);CHECK(m.metrics.count==1&&f.b.write[40][100]==.03125f);
        m.cleanup();
    }
    std::cout<<"PASS same token, same ID and same group retrigger before next block and across 64-command boundary\n";
    arm(m);CHECK(m.send(play(a,7)));step(m,f);
    fill(m,1023);
    for(int i=0;i<64;i++)CHECK(m.send(halt(Op::Release,1000+i)));
    CHECK(m.send(play(b,8,2,false,12)));
    CHECK(!m.send(filler()));
    auto full=m.metrics.overflows.load();
    CHECK(!m.send(halt(Op::Release,9999)));CHECK(m.metrics.overflows.load()==full+1);
    step(m,f);CHECK(f.b.write[40][0]>.12f&&f.b.write[40][144]==0.f);
    CHECK(m.send(play(b,8,2,false,12)));
    for(int i=0;i<15;++i){step(m,f);quiet(f,40);}
    step(m,f);CHECK(m.metrics.count==1&&f.b.write[40][0]==.03125f);
    m.cleanup();
    std::cout<<"PASS dedicated 64 releases retain last ordinary cell, overflow invokes all-stop, subsequent fresh play survives\n";
    arm(m);CHECK(m.send(play(a,77)));CHECK(m.send(halt(Op::Release,77)));m.changeFlags(Mute,Live,true);
    step(m,f);quiet(f,40);quiet(f,0);
    arm(m);CHECK(m.send(play(a,77)));step(m,f);CHECK(f.b.write[40][0]>.12f);
    CHECK(m.send(halt(Op::Release,77)));m.cleanup();arm(m);CHECK(m.send(play(a,77)));step(m,f);
    CHECK(m.metrics.count==1&&a.refs==1);m.cleanup();
    std::cout<<"PASS mute, route generation and cleanup discard obsolete releases\n";
}
struct HeldSource:Source {
    std::atomic<bool> allowed{false},entered{false};
    int frames()const noexcept override{return 50000;}
    bool read(int start,int count,float* out)override{
        entered=true;
        for(int n=0;n<1000&&!allowed;++n)std::this_thread::sleep_for(std::chrono::milliseconds(1));
        if(!allowed||start<0||start+count>frames())return false;
        std::fill_n(out,count*2,.125f);return true;
    }
};
template<class Ready>void wait(Ready ok){
    for(int i=0;i<500&&!ok();i++)std::this_thread::sleep_for(std::chrono::milliseconds(1));
    CHECK(ok());
}
void streaming(){
    Streamer worker;
    auto source=std::make_shared<HeldSource>();
    Clip a;a.rate=48000;a.stream=source;
    auto h=std::make_unique<Mixer>();auto& m=*h;
    Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);
    auto start=[&](int token,bool preview){
        auto c=play(a,token,1,preview);c.play.stream=worker.start(source,0,source->frames(),true);
        CHECK(c.play.stream);return c;
    };
    for(bool preview:{false,true}){
        arm(m);source->allowed=false;source->entered=false;
        auto c=start(217,preview);CHECK(m.send(c));
        wait([&]{return source->entered.load();});step(m,f);quiet(f,40);quiet(f,0);
        // Worker data arrives *after* the user released the waiting pad.
        CHECK(m.send(halt(Op::Release,217)));source->allowed=true;
        wait([&]{return c.play.stream->peekBlock(512)!=nullptr;});
        step(m,f);quiet(f,40);quiet(f,0);CHECK(!a.refs);
        wait([&]{return worker.streams()==0;});m.cleanup();
    }
    std::cout<<"PASS held worker, late streamed frames after release stay silent on live and private paths\n";
    arm(m);fill(m,960);
    for(int i=0;i<64;i++)CHECK(m.send(start(i+1,false)));
    CHECK(worker.streams()==64);CHECK(m.send(halt(Op::StopGroup,11)));
    for(int i=0;i<16;++i){step(m,f);quiet(f,40);quiet(f,0);}
    wait([&]{return !worker.streams();});CHECK(!a.refs&&!m.metrics.drops);
    auto active=start(44,false);wait([&]{return active.play.stream->peekBlock(512)!=nullptr;});
    CHECK(m.send(active));step(m,f);
    TransportItem row;CHECK(m.findItem(44,row));CHECK(f.b.write[40][0]>.12f);
    auto solo=halt(Op::Solo,44);solo.itemOrder=row.order;solo.itemValue=row.pos;solo.play.token=45;
    solo.play.stream=worker.start(source,0,source->frames(),true,row.pos);CHECK(solo.play.stream);
    CHECK(m.send(solo));CHECK(m.send(halt(Op::Release,45)));step(m,f);quiet(f,0);
    CHECK(m.metrics.count==1&&!m.metrics.preview);
    m.cleanup();wait([&]{return !worker.streams();});CHECK(!a.refs);
    std::cout<<"PASS 64 queued stream cancellations, private solo cancellation, refs retired on worker\n";
}
void concurrent(){
    Clip a;a.rate=48000;a.pcm.assign(8192,.125f);
    auto h=std::make_unique<Mixer>();auto& m=*h;
    Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);arm(m);
    std::barrier<> gate(2);
    std::atomic<bool> good{true};
    constexpr int n=1200;
    std::thread producer([&]{
        for(int i=0;i<n;i++){
            gate.arrive_and_wait();
            if(!m.send(halt(Op::StopId,1))||!m.send(play(a,i+1)))good=false;
            gate.arrive_and_wait();
        }
    });
    // Finish each barrier even when an invariant fails so the thread can join.
    auto checkedStep=[&]{
        const auto before=heapCalls;trackHeap=true;m.process(f.b);trackHeap=false;
        if(heapCalls!=before||m.fault.load()!=NoFault)good=false;
    };
    for(int i=0;i<n;i++){
        gate.arrive_and_wait();
        checkedStep();
        gate.arrive_and_wait();
        checkedStep();
        TransportItem item;if(!m.findItem(i+1,item)||m.metrics.count!=1)good=false;
    }
    producer.join();CHECK(good);m.cleanup();CHECK(!a.refs);
    std::cout<<"PASS 1200 concurrent stop/retrigger races followed by settled callback, no stale cancellation\n";
}
}
int main(){try{ring();unheard();pressure();streaming();concurrent();CHECK(!heapCalls);std::cout<<"PASS 0 audio-thread C++ heap calls\n";return 0;}
catch(const std::exception& e){std::cerr<<e.what()<<"\n";return 1;}}
