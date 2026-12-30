// Included by MixerTests. The same token and order lookup as the pipe handler
// is used before and after the first callback. No device or clock is involved.
namespace rampTests {
struct Session {
    Clip source;
    std::unique_ptr<Mixer> owner;
    Mixer& m;
    Fixture f;
    explicit Session(int sr=48000,bool fast=true):
        owner(std::make_unique<Mixer>(16,fast)),m(*owner),f(sr,maxFrames){
        source.rate=sr;source.pcm.assign(1024*2,.125f);
        std::fill(f.in.begin(),f.in.end(),0.f);
        Command options;options.op=Op::SetOptions;options.options.local=1;options.options.duckDb=0;
        arm(m);CHECK(m.send(options));block(512);
    }
    void block(int frames){
        f.b.frames=frames;
        const unsigned before=heapCalls;
        trackHeap=true;m.process(f.b);trackHeap=false;
        CHECK(heapCalls==before&&m.fault==NoFault);
    }
    Command edit(Op op,int token,int value=0,float level=1){
        TransportItem row;
        CHECK(m.levelTarget(token,row));
        Command c;c.op=op;c.id=token;c.itemOrder=row.order;
        c.itemValue=value;c.itemLevel=level;
        return c;
    }
    void send(Command c){CHECK(m.send(c));}
    float live(int i)const{return f.b.write[mic][i];}
    float local(int i)const{return f.b.write[0][i];}
};
bool near(float a,float b){return std::abs(a-b)<.0000001f;}
void rates(){
    for(int sr:{44100,48000,96000})for(bool fast:{false,true}){
        Session t(sr,fast);
        const int length=(sr*37+500)/1000;
        t.send(pad(t.source,1));
        auto ramp=t.edit(Op::Ramp,1,length,0);
        t.send(ramp);
        int elapsed=0;
        for(int count:{65,127,513,128,2048,1024,64}){
            t.block(count);
            for(int i=0;i<count;++i){
                const float expected=.125f*float(std::max(0.,1.-double(++elapsed)/length));
                CHECK(near(t.live(i),expected)&&near(t.local(i),expected));
                CHECK(t.live(i)==t.f.b.write[mic+1][i]&&t.local(i)==t.f.b.write[1][i]);
                if(elapsed>=length)CHECK(t.live(i)==0&&t.local(i)==0);
            }
        }
        TransportItem row;
        CHECK(t.m.findItem(1,row)&&row.order==ramp.itemOrder&&row.level==0&&row.pos==elapsed%1024);
        // Gain zero is still a running pad. Its next ramp starts from zero.
        t.send(t.edit(Op::Ramp,1,128,2));t.block(256);
        CHECK(t.live(0)==.25f/128&&t.live(127)==.25f&&t.live(255)==.25f);
        // A 180 s ramp at 96 kHz runs longer than the float integer range.
        // Detect accumulated float error long before the end of that ramp.
        t.send(t.edit(Op::Ramp,1,180*sr,0));t.block(2048);
        CHECK(near(t.live(2047),.25f*float(1.-2048./(180*sr))));
        CHECK(!t.m.metrics.drops.load());
    }
    std::cout<<"PASS queued ramps, 44.1/48/96 kHz, both paths, odd blocks, loops, exact endpoints, long precision, zero callback heap calls\n";
}
void transport(){
    Session t;
    t.send(pad(t.source,1));
    auto old=t.edit(Op::Ramp,1,1024,0);
    t.send(old);t.block(256);
    CHECK(t.live(255)==.125f*.75f);
    t.send(t.edit(Op::SetPaused,1,1));t.block(512);
    CHECK(t.live(511)==0);
    t.send(t.edit(Op::SetPaused,1,0));t.block(256);
    CHECK(t.live(255)==.125f*.5f);
    t.send(t.edit(Op::Seek,1,330));t.block(256);
    CHECK(t.live(255)==.125f*.25f);
    t.send(t.edit(Op::Ramp,1,512,1.25f));t.block(128);
    CHECK(t.live(0)==.125f*(.25f+1.f/512)&&t.live(127)==.125f*.5f);
    t.send(t.edit(Op::Level,1,0,.75f));t.block(512);
    CHECK(t.live(511)==.125f*.75f);
    t.send(t.edit(Op::Level,1,0,0));t.send(t.edit(Op::Ramp,1,512,1.75f));t.block(128);
    CHECK(t.live(127)==.125f);
    t.send(t.edit(Op::Fade,1,256));t.block(256);
    CHECK(t.live(0)==.125f&&t.live(128)==.0625f&&t.live(255)==.125f/256);
    TransportItem row;
    CHECK(!t.m.levelTarget(1,row));
    t.send(pad(t.source,1));t.send(old);t.block(256);
    CHECK(t.live(255)==.125f);
    // Cancel a queued press, then reuse the token before any callback.
    t.send(pad(t.source,2));t.send(t.edit(Op::Ramp,2,128,0));
    Command release;release.op=Op::Release;release.id=2;t.send(release);
    CHECK(!t.m.levelTarget(2,row));
    t.send(pad(t.source,2));t.block(256);CHECK(t.live(255)==.25f);
    t.send(t.edit(Op::Ramp,2,128,2));t.m.stopSounds();t.block(256);
    CHECK(t.live(255)==0&&!t.source.refs.load()&&!t.m.levelTarget(2,row));
    std::cout<<"PASS paused clock, seek, retarget, LEVEL override, fade, stale token, cancellation, retrigger and Stop\n";
}
void isolation(){
    Session t;
    t.send(pad(t.source,11));t.send(pad(t.source,12));
    t.send(pad(t.source,13,true));
    t.send(t.edit(Op::Ramp,11,256,0));t.send(t.edit(Op::Ramp,13,256,2));
    t.block(256);
    for(int i=0;i<256;++i){
        CHECK(t.live(i)==.125f*(2-(i+1)/256.f));
        CHECK(t.local(i)==.375f);
    }
    Command all;all.op=Op::SceneRamp;all.id=1;all.itemValue=128;all.itemLevel=.5f;
    t.send(all);t.block(128);
    CHECK(t.live(127)==.125f&&t.local(127)==.375f);
    t.m.changeFlags(0,Live,true);
    // In-place aliasing across a read and a different output is valid.
    // A write/write collision must instead invalidate the host layout.
    t.f.b.write[0]=t.f.b.read[mic];t.f.b.write[mic]=t.f.b.read[0];
    t.send(pad(t.source,14,true));t.send(t.edit(Op::Ramp,14,256,0));
    t.block(128);
    CHECK(t.local(127)==.0625f&&t.live(127)==0);
    t.f.b.write[0]=t.f.b.write[mic];t.m.process(t.f.b);
    CHECK(t.m.fault==InvalidLayout&&!(t.m.status.load()&Live));
    for(int i=0;i<128;++i)CHECK(t.live(i)==0);
    std::cout<<"PASS overlapping live copies, private ramps, disarm, valid alias and rejected preview/live output collision\n";
}
void pressure(){
    Session t;
    Command filler;filler.op=Op::Level;filler.id=777;
    TransportItem row;
    for(int pass=0;pass<4;++pass){
        // Use the entire ordinary queue and cross the ring boundary.
        // The last two controls enter the same 64-command consume pass.
        for(int i=0;i<1022;++i)t.send(filler);
        t.send(pad(t.source,81));t.send(t.edit(Op::Ramp,81,128,0));
        CHECK(t.m.levelTarget(81,row));
        if(pass%2){
            Command cancel;cancel.op=Op::Release;cancel.id=81;
            t.send(cancel);CHECK(!t.m.levelTarget(81,row));
        }
        for(int i=0;i<15;++i){
            t.block(128);CHECK(t.live(0)==0&&t.live(127)==0);
        }
        t.block(128);
        CHECK(t.live(0)==(pass%2?0:.125f*127/128)&&t.live(127)==0);
        t.m.stopSounds();t.block(256);
        CHECK(!t.m.levelTarget(81,row)&&!t.source.refs.load());
    }
    // At a zero endpoint, a dry input over the mix ceiling must be
    // preserved starting on the exact sample where the pad stops contributing.
    std::fill_n(t.f.b.read[mic],512,.95f);
    t.send(pad(t.source,93));t.send(t.edit(Op::Ramp,93,300,0));
    t.block(256);t.block(256);
    CHECK(t.live(42)<.90f&&t.live(43)==.95f&&t.live(255)==.95f);
    std::cout<<"PASS full 1024-command queue, wrap, cancellation priority and dry-only ceiling bypass at zero\n";
}
void run(){rates();transport();isolation();pressure();}
}
