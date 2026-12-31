// Included by MixerTests. Hold the consumer, never the audio thread, while a
// queued trigger ages. All other cases use fixed past or distant deadlines.
namespace cueDeadlineTests {
using rampTests::Session;
constexpr uint64_t future=INT64_MAX;

uint64_t submit(Session& s,Command c,uint64_t deadline=future){
    c.cueDeadline=deadline;
    uint64_t receipt=0;
    CHECK(s.m.send(c,s.m.status.load(),&receipt));
    CHECK(receipt!=0&&s.m.cueState(receipt)==Mixer::CuePending);
    return receipt;
}
void stalled(){
    Session s;
    auto bed=pad(s.source,11);bed.play.group=5;bed.play.copies=1;
    s.send(bed);s.block(128);
    TransportItem before,after;
    CHECK(s.m.findItem(11,before)&&before.pos==128);
    // A scheduled cue must retain its exact sample offset, even when a
    // delayed direct trigger asks to stop every other sound and steal a slot.
    TimedCue events[]={timelineTests::play(s,173,12,2)};
    events[0].action.play.gain=.5f;
    CHECK(timelineTests::admit(s,22,4096,events));
    auto delayed=bed;delayed.play.token=13;delayed.play.others=StopOthers;
#ifdef _WIN32
    LARGE_INTEGER hz{};
    CHECK(QueryPerformanceFrequency(&hz)&&hz.QuadPart>0);
    const uint64_t delta=uint64_t(hz.QuadPart)/200;
#else
    const uint64_t delta=std::chrono::duration_cast<std::chrono::steady_clock::duration>(
        std::chrono::milliseconds(5)).count();
#endif
    auto now=Mixer::cueClock();
    CHECK(now>1&&now<future&&delta>0);
    auto expired=submit(s,delayed,now+delta);
    CHECK(s.source.refs==3);
    while(Mixer::cueClock()<=now+delta)std::this_thread::yield();
    CHECK(s.m.cueState(expired)==Mixer::CuePending);
    s.block(512);
    CHECK(s.m.cueState(expired)==Mixer::CueExpired&&s.source.refs==2);
    CHECK(!s.m.findItem(13,after)&&!s.m.levelTarget(13,after));
    CHECK(s.m.findItem(11,after)&&after.order==before.order&&after.pos==640&&!(after.flags&ItemFading));
    CHECK(s.m.findItem(12,after)&&after.pos==512-173);
    timelineTests::progress(s,22,512,1);
    for(int i=0;i<512;i++){
        float sample=i<173?.125f:.1875f;
        CHECK(s.live(i)==sample&&s.local(i)==sample);
    }
    s.block(512);
    CHECK(s.m.findItem(11,after)&&after.pos==128&&s.m.metrics.count==2);
    CHECK(s.m.metrics.drops==0&&s.m.metrics.overflows==0);
    timelineTests::progress(s,22,1024,1);
    s.m.stopSounds();s.block(512);CHECK(!s.source.refs);
    // Same token, fresh order. A tap can finish before the first status poll.
    auto fresh=pad(s.source,13);fresh.play.loop=false;fresh.play.end=37;
    auto started=submit(s,fresh);
    CHECK(started!=expired);
    s.block(512);
    for(int i=0;i<512;i++)CHECK(s.live(i)==(i<37?.125f:0.f));
    CHECK(!s.source.refs&&!s.m.findItem(13,after));
    CHECK(s.m.cueResult(started)==4);
    CHECK(s.m.cueState(started)==Mixer::CueStarted&&s.m.cueState(expired)==Mixer::CueExpired);
}
void interrupted(){
    Session s;
    auto cue=pad(s.source,7);
    for(int reason=0;reason<4;reason++){
        auto flags=s.m.status.load();
        auto receipt=submit(s,cue);
        if(reason==0){Command release;release.op=Op::Release;release.id=7;s.send(release);}
        if(reason==1)s.m.stopSounds();
        if(reason==2)s.m.changeFlags(Mute,Live,true);
        if(reason==3)arm(s.m); // New route epoch, still armed.
        s.block(512);
        CHECK(s.m.cueState(receipt)==Mixer::CueRejected&&!s.source.refs&&s.m.metrics.count==0);
        s.f.preserved();
        if(reason==2){arm(s.m);s.block(512);s.f.preserved();}
        if(reason>=2){
            uint64_t stale=123;
            auto c=cue;c.cueDeadline=future;
            CHECK(!s.m.send(c,flags,&stale)&&!stale&&!s.source.refs);
        }
    }
    uint64_t receipt=123;
    auto preview=pad(s.source,8,true);preview.cueDeadline=future;
    CHECK(!s.m.send(preview,s.m.status.load(),&receipt)&&!receipt&&!s.source.refs);
    preview.cueDeadline=0;
    CHECK(s.m.send(preview,s.m.status.load(),&receipt)&&!receipt);
    s.block(512);
    CHECK(!s.live(300)&&s.local(300)==.125f&&s.m.metrics.preview);
    s.m.stopSounds();s.block(512);CHECK(!s.source.refs);
    auto invalid=cue;invalid.play.end=0;
    auto bad=submit(s,invalid);
    s.block(512);
    CHECK(s.m.cueState(bad)==Mixer::CueRejected&&!s.source.refs);
    auto pending=submit(s,cue);
    s.m.cleanup();
    CHECK(s.m.cueState(pending)==Mixer::CueRejected&&!s.source.refs);
}
void retained(){
    Session s;
    padsOnlyTests::strip(s.m);s.block(512);
    Options options;options.live=1;
    CHECK(s.m.armPads(options));
    auto cue=padsOnlyTests::direct(s.source,9);
    const auto before=Mixer::cueClock();
    auto old=submit(s,cue,1),fresh=submit(s,cue);
    int pos=123;
    CHECK(!s.m.cueTime(fresh,pos)&&pos==-1);
    s.block(512);
    CHECK(s.m.cueState(old)==Mixer::CueExpired&&s.m.cueState(fresh)==Mixer::CueStarted);
    CHECK(s.m.cueResult(fresh)==Mixer::CueStarted);
    const auto rendered=s.m.cueTime(fresh,pos);
    CHECK(rendered>=before&&rendered<=Mixer::cueClock()&&pos==-1);
    CHECK(!s.m.cueTime(old,pos)&&pos==-1);
    CHECK(s.source.refs==1&&s.m.metrics.count==1&&s.live(300)==.125f);
    s.m.stopSounds();s.block(512);
    CHECK(!s.source.refs&&s.m.cueState(fresh)==Mixer::CueStarted);
    CHECK(s.m.cueTime(fresh,pos)==rendered&&pos==-1);
    // Reuse every receipt slot. A stale query must never answer for a new
    // press, and every discarded command must release its own clip.
    uint64_t newest=0;
    for(int i=0;i<2048;i++){
        newest=submit(s,cue,1);
        if(i%32==31){s.block(64);CHECK(!s.source.refs&&s.m.metrics.count==0);}
    }
    CHECK(s.m.cueState(0)==Mixer::CueRejected&&s.m.cueState(fresh)==Mixer::CueRejected);
    CHECK(s.m.cueState(newest)==Mixer::CueExpired&&!s.m.metrics.overflows);
    CHECK(!s.m.cueTime(fresh,pos)&&pos==-1&&!s.m.cueTime(newest,pos)&&pos==-1);
}
void run(){
    stalled();interrupted();retained();
    std::cout<<"PASS cue expiry after enqueue, uninterrupted loop and scene clock, short taps, cancellation, preview, pads-only and receipt reuse\n";
}
}
