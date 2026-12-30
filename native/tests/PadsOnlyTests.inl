// No host, endpoint or worker. The physical strip is reported muted, yet
// every plane (including all eight B1 channels) carries a changing signal.
#include <thread>
namespace padsOnlyTests {
static constexpr float leftPad=.125f,rightPad=-.0625f;
static void sample(Clip& clip,int rate){
    clip.rate=rate;clip.pcm.resize(32768);
    for(int i=0;i<clip.frames();++i){
        clip.pcm[2*i]=leftPad;clip.pcm[2*i+1]=rightPad;
    }
}
static Command direct(Clip& clip,int token){
    auto c=pad(clip,token);c.directPad=true;return c;
}
static void strip(Mixer& m){
    m.enabled=true;
    m.changeFlags(Online|Headphones,Route|Live,true);
}
static void callback(Mixer& m,Block& b){
    auto before=heapCalls;trackHeap=true;m.process(b);trackHeap=false;
    CHECK(before==heapCalls);
}
static void isolation(){
    uint64_t samples=0;
    for(int rate:{44100,48000,96000})for(bool fast:{false,true}){
        Clip clip;sample(clip,rate);
        auto owner=std::make_unique<Mixer>(16,fast);auto& m=*owner;
        for(int size:{64,512,2048})for(int layout:{0,1,2})for(bool monitor:{false,true}){
            Fixture f(rate,size);
            if(layout)for(int p=0;p<64;++p)f.b.write[p]=f.b.read[layout==1?p:(17*p+3)%64];
            int block=0;
            auto tagged=[&](int p,int i){
                int tag=(p+1)*65536+((block*8317+i*47)&65535);
                return ((p+i)&1?-1.f:1.f)*float(tag)/8388608.f;
            };
            auto check=[&](bool playing,bool preview,bool muted=false,bool paused=false){
                ++block;
                for(int p=0;p<64;p++)for(int i=0;i<size;i++)f.b.read[p][i]=tagged(p,i);
                callback(m,f.b);
                for(int p=0;p<64;p++)for(int i=0;i<size;i++){
                    float expected=tagged(p,i);
                    if(p>=40&&p<=47)expected=playing&&p<42?(p==40?leftPad:rightPad):0.f;
                    if(p<2){
                        float v=p==0?leftPad:rightPad;
                        if(playing&&monitor)expected+=v*.25f;
                        if(preview)expected+=v*.125f;
                    }
                    CHECK(std::bit_cast<uint32_t>(f.b.write[p][i])==std::bit_cast<uint32_t>(expected));
                }
                samples+=64*size;
                SignalPeaks peaks;InputLevels in;
                CHECK(m.metrics.signal.readBlock(m.status.load(),peaks,in));
                CHECK(!peaks.speech&&peaks.pads==(playing?leftPad:0.f)&&peaks.mix==peaks.pads);
                CHECK(!m.metrics.voice&&m.metrics.count==int(playing||paused)&&m.metrics.preview==preview);
                CHECK(muted?bool(m.status.load()&Mute):padsOnly(m.status.load()));
                if(!muted)CHECK(!in.left&&!in.right&&!in.correlation&&!m.metrics.left&&!m.metrics.right);
            };
            m.changeFlags(0,FlagMask,true);strip(m);
            Options opts;opts.channel=1;opts.center=true;opts.listen=true;
            opts.monitor=monitor;opts.local=.25f;opts.duckDb=40;
            CHECK(m.armPads(opts));
            for(int i=0;i<3;i++)check(false,false);
            auto play=direct(clip,1);CHECK(m.send(play));
            for(int i=0;i<5;i++)check(true,false);
            auto cue=pad(clip,2,true);cue.play.gain=.5f;CHECK(m.send(cue));
            check(true,true);
            Command pause;pause.op=Op::Pause;pause.id=1;CHECK(m.send(pause));check(false,true,false,true);
            CHECK(m.send(pause));check(true,true);
            m.changeFlags(Mute,Live|Mute,true);check(false,false,true);
            CHECK(!clip.refs&&m.send(cue));check(false,true,true);
            m.changeFlags(0,Live,true);check(false,false,true);
            CHECK(!clip.refs);
        }
    }
    std::cout<<"PASS pads-only "<<samples<<" exact samples, 64 planes, B1 source isolation, A1 monitor and private cue, aliases, pause, mute, no callback heap calls\n";
}
static void freshGains(){
    Clip clip;sample(clip,48000);
    auto owner=std::make_unique<Mixer>();auto& m=*owner;
    Fixture f;
    arm(m);
    Command loud;loud.op=Op::SetOptions;loud.options.live=2;loud.options.local=2;
    CHECK(m.send(loud));callback(m,f.b);
    strip(m);callback(m,f.b);f.preserved();
    SignalPeaks peaks;InputLevels input;
    CHECK(m.metrics.signal.readBlock(m.status.load(),peaks,input));
    CHECK(!peaks.speech&&!input.left&&!input.right&&!input.correlation&&peaks.mix>0);
    Options zero;zero.monitor=false;zero.live=0;
    CHECK(m.armPads(zero)&&m.send(direct(clip,8)));
    callback(m,f.b);f.preserved(false,false,true);
    CHECK(m.metrics.count==1&&!m.metrics.b1);
    const auto stale=m.status.load();
    CHECK(!m.unmute(stale));
    m.changeFlags(Route,Live,true);callback(m,f.b);f.preserved(false,false,true);
    CHECK((m.status.load()&Mute)&&m.metrics.left>0&&m.metrics.right>0);
    CHECK(!m.unmute(stale));
    const auto oldMute=m.status.load();
    m.changeFlags(Mute,Live,true);
    CHECK(!m.unmute(oldMute)&&(m.status.load()&Mute));
    CHECK(m.unmute(m.status.load()));callback(m,f.b);f.preserved();
    CHECK(!clip.refs&&!(m.status.load()&(Live|Mute)));
    std::cout<<"PASS unavailable strip meters, zero gains on first pad frame, explicit unmute to disarmed stereo\n";
}
static void transitions(){
    Clip clip;sample(clip,48000);
    auto owner=std::make_unique<Mixer>();auto& m=*owner;
    Fixture f;
    Options opts;opts.channel=1;opts.listen=true;opts.center=true;
    Command options;options.op=Op::SetOptions;options.options=opts;
    Command fx;fx.op=Op::SetVoice;fx.voice.id=20;fx.voice.room=1;
    auto press=direct(clip,7);
    CHECK(!m.armPads(opts));arm(m);
    CHECK(!m.armPads(opts)&&!m.send(press));
    CHECK(m.send(options)&&m.send(fx)&&m.send(pad(clip)));
    CHECK(m.send(pad(clip,2,true)));
    callback(m,f.b);CHECK(m.metrics.voice==20&&m.metrics.count&&m.metrics.preview);
    TimedCue cue{4096,pad(clip,3)};
    CHECK(m.schedule(1,8192,&cue,1,m.status.load()));
    CHECK(m.send(pad(clip,4))&&m.send(fx));
    callback(m,f.b);
    // Losing just the Route bit must never implicitly enter pads-only.
    m.changeFlags(0,Route,false);
    CHECK(!(m.status.load()&Live)&&!m.arm(opts));
    const auto stale=m.status.load();
    CHECK(m.send(pad(clip,5,true)));
    CHECK(m.history.start(5,48000)&&m.mix.start(1,48000)&&m.phrase.start(1,48000));
    m.silenceUntilReady=8;
    CHECK(m.armPads(opts)&&!m.armPads(opts));
    CHECK(epoch(m.status.load())==epoch(stale)+FlagMask+1);
    CHECK(!m.history.mode()&&!m.mix.view().ticket&&!m.phrase.view().ticket&&!m.silenceUntilReady);
    CHECK(!m.send(press,stale)&&!m.send(pad(clip))&&!m.send(fx)&&!m.arm(opts));
    CHECK(!m.schedule(2,8192,&cue,1,m.status.load()));
    Command solo;solo.op=Op::Solo;CHECK(!m.send(solo));
    auto wrong=press;wrong.play.preview=true;CHECK(!m.send(wrong));
    // Even an erroneously prepared capture must never receive this input.
    CHECK(m.history.start(5,48000)&&m.mix.start(1,48000)&&m.phrase.start(1,48000));
    CHECK(m.send(options));
    for(int i=0;i<20;i++){callback(m,f.b);f.preserved(false,false,true);}
    CHECK(!clip.refs&&!m.metrics.voice&&!m.metrics.count&&!m.metrics.preview);
    CHECK(!m.mix.view().frames&&!m.phrase.view().frames&&m.history.snapshot(1,48000).empty());
    // A full queue cannot prevent disarm. The old epoch must drain without
    // emitting anything, even after the operator explicitly releases mute.
    int accepted=0;
    while(accepted<1100&&m.send(direct(clip,100+accepted)))++accepted;
    CHECK(accepted==1024);
    m.changeFlags(0,Live,true);
    CHECK((m.status.load()&Mute)&&!m.armPads(opts));
    callback(m,f.b);f.preserved(false,false,true);
    m.changeFlags(0,Live|Mute,true);
    CHECK(!m.armPads(opts));
    for(int i=0;i<17;i++){callback(m,f.b);f.preserved();}
    CHECK(!clip.refs&&m.armPads(opts));
    for(int i=0;i<12;i++){
        CHECK(m.send(press));callback(m,f.b);CHECK(m.metrics.count==1);
        CHECK(m.send(direct(clip,8)));
        switch(i){
            case 0:m.changeFlags(0,Live,true);break; // ARM 0, lock or suspend
            case 1:m.changeFlags(Route,Live,true);break; // strip unmuted
            case 2:m.changeFlags(0,Online|Route|Live|Headphones,true);break; // owner lost
            case 3:m.changeFlags(0,Headphones,false);break;
            case 4:m.changeFlags(0,Live|Mute,true);break; // no direct release
            case 5:m.changeFlags(Mute,Live,true);break;
            case 6:m.fail(Ended);break;
            case 7:m.fail(SignalLost);break;
            case 8:{Fixture other(96000,512);callback(m,other.b);other.preserved(false,false,true);break;}
            case 9:{Fixture wide(48000,2049);callback(m,wide.b);wide.preserved(false,false,true);break;}
            case 10:m.changeFlags(0,0,true);break;
            case 11:m.enabled=false;callback(m,f.b);f.preserved(false,false,true);m.fail(FormatChanged);break;
        }
        CHECK((m.status.load()&(Live|Mute))==Mute&&!m.send(press));
        callback(m,f.b);f.preserved(false,false,true);
        CHECK(!clip.refs&&!m.metrics.count);
        m.cleanup();m.changeFlags(0,FlagMask,true);m.fault=NoFault;strip(m);
        CHECK(m.armPads(opts));
    }
    m.changeFlags(0,FlagMask,true);CHECK(!(m.status.load()&FlagMask));
    std::cout<<"PASS pads-only rejects stale and unmarked plays, voice and scenes, clears tails and captures, saturates 1024 triggers, latches mute on 12 exit paths\n";
}
static void racingExit(){
    Clip clip;sample(clip,48000);
    auto owner=std::make_unique<Mixer>();auto& m=*owner;
    Fixture f(48000,2048);
    Options opts;opts.monitor=false;
    strip(m);
    for(int i=0;i<64;i++){
        CHECK(m.armPads(opts)&&m.send(direct(clip,i+1)));
        callback(m,f.b);
        std::atomic<bool> ready{false};
        std::thread audio([&]{ready=true;m.process(f.b);});
        while(!ready.load())std::this_thread::yield();
        if(i&1)m.changeFlags(0,Live,true);
        else m.changeFlags(Route,Live,true);
        audio.join();
        CHECK((m.status.load()&(Live|Mute))==Mute);
        // The block may have finished before the cut or observed it. Both
        // outcomes must exclude every sample of the synthetic microphone.
        bool played=f.b.write[mic][0]!=0;
        for(int p=0;p<64;p++)for(int j=0;j<f.b.frames;j++){
            float expected=f.b.read[p][j];
            if(p>=40&&p<=47)expected=played&&p<42?(p==40?leftPad:rightPad):0.f;
            CHECK(f.b.write[p][j]==expected);
        }
        callback(m,f.b);f.preserved(false,false,true);
        m.changeFlags(0,Live|Route|Mute,true);
    }
    std::cout<<"PASS 64 concurrent pads-only exit trials, no dry mic or stale continuation\n";
}
static void run(){isolation();freshGains();transitions();racingExit();}
}
