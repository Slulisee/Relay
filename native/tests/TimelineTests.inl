// Real mixer, generated input only. Frame numbers are absolute offsets
// from the first accepted callback, never rounded to a block boundary.
#include <barrier>
#include <thread>
namespace timelineTests {
using rampTests::Session;
TimedCue play(Session& s,int frame,int token,int id=1){
    auto c=pad(s.source,token);
    c.play.id=id;c.play.duck=false;c.play.group=0;
    return {frame,c};
}
TimedCue stop(int frame,int id=1){
    Command c;c.op=Op::StopId;c.id=id;return {frame,c};
}
TimedCue ramp(int frame,int length,float level,int id=1){
    Command c;c.op=Op::SceneRamp;c.id=id;c.itemValue=length;c.itemLevel=level;
    return {frame,c};
}
template<size_t N>
bool admit(Session& s,int handle,int duration,const TimedCue(&actions)[N]){
    return s.m.schedule(handle,duration,actions,int(N),s.m.status.load());
}
void progress(Session& s,int handle,int frame,uint64_t mask){
    int cursor;uint64_t started;
    CHECK(s.m.scheduleProgress(handle,cursor,started));
    CHECK(cursor==frame&&started==mask);
}
void missing(Session& s,int handle){
    int cursor;uint64_t started;
    CHECK(!s.m.scheduleProgress(handle,cursor,started));
}
void precision(){
    for(const int rate:{44100,48000,96000})for(bool fast:{false,true})
    for(int frames:{64,65,128,256,480,512,701,960,1024,1543,2048}){
        Session s(rate,fast);
        const TimedCue cues[]={play(s,17,1),ramp(73,127,0),ramp(467,173,1),stop(701),play(s,1107,2)};
        CHECK(admit(s,1,1543,cues));progress(s,1,0,0);
        const int fade=rate*3/1000;
        for(int base=0;base<1543+fade+1;base+=frames){
            s.block(frames);
            CHECK(s.m.metrics.frames==frames&&s.m.metrics.rate==rate);
            float peak=0;
            for(int i=0;i<frames;i++){
                const int t=base+i;
                const float amplitude=t<17?0:t<73?1:t<200?float(199-t)/127:
                    t<467?0:t<640?float(t-466)/173:t<701?1:
                    t<1107?float(std::max(0,701+fade-t))/fade:
                    t<1543?1:float(std::max(0,1543+fade-t))/fade;
                const float v=.125f*amplitude;
                CHECK(rampTests::near(v,s.live(i))&&rampTests::near(v,s.local(i)));
                CHECK(s.live(i)==s.f.b.write[mic+1][i]&&s.local(i)==s.f.b.write[1][i]);
                peak=std::max(peak,v);
            }
            CHECK(rampTests::near(s.m.metrics.b1,peak)&&rampTests::near(s.m.metrics.a1,peak));
            progress(s,1,std::min(base+frames,1543),base+frames>1107?17:1);
        }
        CHECK(s.source.refs==0&&s.m.metrics.drops==0&&s.m.metrics.count==0);
    }
    std::cout<<"PASS CLOCK 66 rate, scalar/optimized and block combinations, every sample on both sends, full-block peaks and zero callback heap calls\n";
}
void order(){
    Session s;
    auto direct=play(s,0,80).action;direct.play.gain=.5f;s.send(direct);
    TimedCue independent[]={play(s,0,90)};
    independent[0].action.play.gain=.25f;
    CHECK(admit(s,90,6000,independent));
    TimedCue cues[]={play(s,65,1),ramp(65,1,0),play(s,65,2),stop(211),play(s,211,3),
                     play(s,580,4),stop(580),play(s,700,5)};
    CHECK(admit(s,1,1200,cues));
    s.block(512);
    constexpr float base=.125f*.75f;
    CHECK(s.live(64)==base&&s.live(65)==base+.125f&&s.live(210)==base+.125f);
    CHECK(s.live(211)==base+.25f&&s.live(355)==base+.125f);
    progress(s,1,512,21);progress(s,90,512,1);
    s.block(128);progress(s,1,640,53); // A same-frame stop admits a start but emits no samples.
    CHECK(s.live(580-512)==base+.125f);
    s.m.cancelSchedule(1);s.m.cancelSchedule(1);s.m.cancelSchedule(444);
    s.block(512);missing(s,1);progress(s,90,1152,1);
    CHECK(s.live(100)==base&&s.live(511)==base&&s.source.refs==2);
    TransportItem row;CHECK(s.m.findItem(80,row)&&s.m.findItem(90,row));
    s.m.cancelSchedule(90);s.block(256);CHECK(s.live(255)==.0625f&&s.source.refs==1);
    s.m.stopSounds();s.block(256);CHECK(!s.source.refs);
    // Muters use actual start order, even when enqueued long before a normal pad.
    auto future=play(s,500,18,18);future.action.play.others=MuteOthers;
    future.action.play.gain=.5f;
    TimedCue delayed[]={future};
    CHECK(admit(s,5,3000,delayed));s.block(128);
    auto now=play(s,0,19,19).action;now.play.others=MuteOthers;s.send(now);
    s.block(1024);
    CHECK(s.live(300)==.125f&&s.live(1000)==.0625f);
    s.m.cancelSchedule(5);s.block(512);CHECK(s.live(511)==.125f);
    std::cout<<"PASS CLOCK FIFO at equal offsets, instance-local fades, stops and cancellation, direct copies and actual muter onset order\n";
}
void masks(){
    Session s;
    TimedCue pulses[64];
    for(int i=0;i<64;i++){
        pulses[i]=play(s,3*i,i+1);
        pulses[i].action.play.loop=false;pulses[i].action.play.end=1;
    }
    CHECK(admit(s,25,192,pulses));
    s.block(64);progress(s,25,64,(1ull<<22)-1);
    s.block(128);progress(s,25,192,~uint64_t(0));
    for(int i=0;i<128;i++)CHECK(s.live(i)==((i+64)%3?0.f:.125f));
    CHECK(!s.m.metrics.count&&!s.source.refs);
    // Clear and reuse a completed handle, with no inherited completion mask.
    CHECK(admit(s,25,192,pulses));progress(s,25,0,0);
    s.m.cancelSchedule(25);s.block(192);missing(s,25);CHECK(!s.source.refs);
    for(int i=0;i<16;i++){
        auto c=play(s,0,400+i,400+i).action;c.play.protect=true;c.play.gain=.01f;
        s.send(c);
    }
    s.block(128);
    TimedCue rejected[]={play(s,7,5)};
    CHECK(admit(s,5,64,rejected));s.block(128);
    progress(s,5,64,0);
    CHECK(s.m.metrics.rejected==1&&s.m.metrics.count==16&&s.source.refs==16);
    s.m.cleanup();CHECK(!s.source.refs);
    std::cout<<"PASS CLOCK all 64 started bits including vanished one-frame clips, completed handles, protected rejection and balanced refs\n";
}
void cancel(){
    for(auto op:{Op::Release,Op::StopId,Op::StopGroup})for(bool active:{false,true}){
        Session s;
        TimedCue cues[]={play(s,0,11,101),play(s,301,12,101),play(s,500,13,102)};
        cues[0].action.play.group=cues[1].action.play.group=8;
        CHECK(admit(s,6,1400,cues));
        if(active)s.block(128);
        Command c;c.op=op;c.id=op==Op::Release?12:op==Op::StopId?101:8;
        s.send(c);
        if(op==Op::Release){c.id=11;s.send(c);}
        // This later board press must survive the old release.
        auto newer=play(s,0,12,101).action;newer.play.group=8;newer.play.gain=.5f;
        s.send(newer);s.block(256);
        CHECK(s.live(255)==.0625f&&s.source.refs==2);
        s.block(512);CHECK(s.live(511)==.1875f&&s.source.refs==2);
        progress(s,6,active?896:768,active?5:4);
        s.m.cancelSchedule(6);s.block(256);CHECK(s.live(255)==.0625f&&s.source.refs==1);
        s.m.cleanup();CHECK(!s.source.refs);
    }
    for(int reason=0;reason<8;reason++){
        Session s;
        TimedCue cues[]={play(s,0,1),play(s,600,2)};
        CHECK(admit(s,2,5000,cues));
        if(reason!=7)s.block(128);
        switch(reason){
            case 0:s.m.stopSounds();break;
            case 1:s.m.changeFlags(0,Live,true);break;
            case 2:s.m.changeFlags(Mute,Live,true);break;
            case 3:s.m.changeFlags(0,Online|Route|Live,true);break;
            case 4:s.m.fail(SignalLost);break;
            case 5:s.f.b.frames=48;break;
            case 6:s.m.cancelSchedule(2);break;
            case 7:s.m.cleanup();break;
        }
        if(reason==0||reason==6)s.f.b.frames=512; // allow the 3 ms release to finish
        if(reason!=7)s.m.process(s.f.b);
        if(reason==5)CHECK(s.m.fault==InvalidLayout);
        missing(s,2);
        CHECK(!s.source.refs);
        arm(s.m);s.block(1024);
        CHECK(!s.source.refs&&s.live(999)==0&&s.local(999)==0);
    }
    Session s;
    TimedCue old[]={play(s,10,10)};
    CHECK(admit(s,81,1024,old));s.m.stopSounds();
    TimedCue fresh[]={play(s,40,11)};
    CHECK(admit(s,82,1024,fresh));s.block(512);missing(s,81);progress(s,82,512,1);
    CHECK(s.live(10)==0&&s.live(40)==.125f&&s.source.refs==1);
    std::cout<<"PASS CLOCK token, pad and group cancellation before and after admission, Stop, mute, disarm, fault, cleanup and fresh rearm\n";
}
void pressure(){
    Session s;
    TimedCue cues[]={play(s,410,1)};
    for(int i=0;i<8;i++){
        cues[0].action.play.token=i+1;
        CHECK(admit(s,i+1,6000,cues));
        CHECK(!admit(s,i+1,6000,cues)); // duplicate handle
    }
    CHECK(!admit(s,9,6000,cues)&&s.source.refs==8);
    s.block(128);
    Command filler;filler.op=Op::Level;filler.id=932;
    for(int i=0;i<1024;i++)s.send(filler);
    for(int i=0;i<8;i++)s.m.cancelSchedule(i+1);
    s.block(256);CHECK(!s.source.refs);
    CHECK(!admit(s,9,6000,cues)&&s.source.refs==0);
    for(int i=0;i<15;i++){s.block(128);CHECK(s.live(110)==0);}
    for(int i=0;i<63;i++)s.send(filler);
    CHECK(admit(s,9,6000,cues));CHECK(!admit(s,10,6000,cues));
    s.block(512);CHECK(s.live(410)==.125f);progress(s,9,512,1);
    s.m.cleanup();CHECK(s.source.refs==0);
    std::cout<<"PASS CLOCK 8 timeline slots, duplicate refusal, all-or-none reservation at 64 actions and cancellation behind 1024 commands\n";
}
void invalid(){
    Session s;
    TimedCue cues[]={play(s,5,1),play(s,6,2)};
    CHECK(!admit(s,0,500,cues)&&!admit(s,1,6,cues));
    CHECK(!s.m.schedule(1,500,nullptr,1,s.m.status));
    CHECK(!s.m.schedule(1,500,cues,65,s.m.status));
    const auto old=s.m.status.load();arm(s.m);
    CHECK(!s.m.schedule(1,500,cues,2,old));
    for(int test=0;test<9;test++){
        auto& e=cues[1];e=play(s,6,2);
        switch(test){
            case 0:e.frame=3;break;
            case 1:e.action.play.preview=true;break;
            case 2:e.action.play.end=12345;break;
            case 3:e.action.play.token=1;break;
            case 4:e.action.op=Op::SetVoice;break;
            case 5:e.action.play.clip=nullptr;break;
            case 6:e=ramp(9,0,1);break;
            case 7:e=ramp(9,50,3);break;
            case 8:e=stop(10,0);break;
        }
        CHECK(!admit(s,5,12345,cues)&&s.source.refs==0);
    }
    s.block(512);CHECK(s.live(100)==0);
    s.f.b.frames=48;s.m.processAudition(s.f.b);CHECK(s.m.fault==NoFault);
    s.f.b.frames=47;s.m.processAudition(s.f.b);CHECK(s.m.fault==InvalidLayout);
    std::cout<<"PASS CLOCK invalid plan rejection, stale epoch, exact 48-frame offline tick and separate 64-frame hardware floor\n";
}
void faultBeforeStart(){
    for(int reason=0;reason<3;reason++){
        Session s;
        TimedCue plan[]={play(s,0,1),play(s,750,2)};
        CHECK(admit(s,1,4096,plan));
        if(reason==0)s.m.fail(SignalLost);
        if(reason==1)s.m.changeFlags(0,Online|Route|Live,true);
        if(reason==2)s.f.b.frames=48;
        s.m.process(s.f.b);
        missing(s,1);
        CHECK(!s.source.refs);
        arm(s.m);s.block(1024);
        CHECK(!s.source.refs&&s.live(777)==0);
    }
    std::cout<<"PASS CLOCK stale queued references released at first offline or invalid callback\n";
}
void concurrent(){
    Session s;
    constexpr int n=1200;
    std::barrier<> gate(2);
    std::atomic<bool> good{true};
    s.f.b.frames=256;
    std::thread producer([&]{
        for(int i=1;i<=n;i++){
            // Cancellation races the callback after publication. A second
            // plan is independent and survives both possible start orders.
            gate.arrive_and_wait();
            s.m.cancelSchedule(2*i-1);
            TimedCue fresh[]={play(s,0,2*i),play(s,256,2*i+1)};
            if(!admit(s,2*i,5000,fresh))good=false;
            int frame;uint64_t started;
            if(!s.m.scheduleProgress(2*i,frame,started)||
               (frame==0?started!=0:frame!=256||started!=1))good=false;
            gate.arrive_and_wait();
        }
    });
    auto block=[&]{
        const auto before=heapCalls;trackHeap=true;s.m.process(s.f.b);trackHeap=false;
        if(heapCalls!=before||s.m.fault.load()!=NoFault)good=false;
    };
    for(int i=1;i<=n;i++){
        TimedCue old[]={play(s,47,3*i+10000),play(s,988,3*i+10001)};
        if(!admit(s,2*i-1,4096,old))good=false;
        gate.arrive_and_wait();block();gate.arrive_and_wait();
        block();
        int at;uint64_t mask;
        if(s.m.scheduleProgress(2*i-1,at,mask)||!s.m.scheduleProgress(2*i,at,mask)||
           !((at==256&&mask==1)||(at==512&&mask==3))||s.source.refs!=2)good=false;
        s.m.cancelSchedule(2*i);block();
        if(s.source.refs||s.m.metrics.count||s.live(255))good=false;
    }
    producer.join();
    CHECK(good&&!s.m.metrics.overflows);
    std::cout<<"PASS CLOCK 1200 concurrent cancel, resubmit and progress races with slot reuse and no retained refs\n";
}
void run(){precision();order();masks();cancel();pressure();invalid();faultBeforeStart();concurrent();}
}
