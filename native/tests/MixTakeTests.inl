// Hardware-free production mixer tests. Each comparison uses the unencoded
// samples that would be delivered to the host before the B1 master.
static void mixTakeTests(){
    Clip live,cue;live.pcm.resize(1024*2,.1f);cue.pcm.resize(1024*2,.55f);
    auto owner=std::make_unique<Mixer>();
    auto& m=*owner;
    CHECK(!m.mix.start(0,48000)&&!m.mix.start(11,48000)&&!m.mix.start(1,32000));
    auto process=[&](Fixture& f){
        trackHeap=true;m.process(f.b);trackHeap=false;
        CHECK(heapCalls==0);
    };
    for(int rate:{44100,48000,96000}){
        for(int n:{64,513,2048}){
            m.cleanup();arm(m);live.rate=cue.rate=rate;
            Fixture f(rate,n);
            std::fill(f.in.begin(),f.in.end(),0.f);
            std::fill_n(f.b.read[40],n,.05f);std::fill_n(f.b.read[41],n,-.03f);
            Command options;options.op=Op::SetOptions;options.options.local=1;options.options.duckDb=0;
            CHECK(m.send(options));
            process(f);
            CHECK(m.history.start(History::recording,rate));
            CHECK(m.mix.start(1,rate));CHECK(!m.mix.start(5,rate));
            auto p=pad(live,61);p.play.monitorSend=0;CHECK(m.send(p));
            p.play.token=62;p.play.gain=.5f;CHECK(m.send(p));
            CHECK(m.send(pad(cue,63,true)));
            auto original=m.mix.view();CHECK(original.rate==rate&&original.target==rate&&!original.frames);
            int total=0;
            do{
                process(f);total+=n;
                auto state=m.mix.view();
                CHECK(state.ticket==original.ticket&&state.frames==std::min(total,rate));
                CHECK(std::abs(f.b.write[40][0]-.2f)<1e-6f&&std::abs(f.b.write[41][0]-.12f)<1e-6f);
                CHECK(f.b.write[0][0]>.5f);
                if(total<rate)CHECK(m.mix.snapshot(state).empty());
            }while(total<rate);
            auto view=m.mix.view();
            CHECK(view.frames==rate&&!m.mix.start(1,rate));
            m.stopSounds();std::fill_n(f.b.read[40],n,-.4f);
            for(int j=0;j<4;j++)process(f);
            const auto saved=m.mix.snapshot(view),dry=m.history.snapshot(1,rate);
            CHECK(saved.size()==size_t(rate)*2&&dry.size()==saved.size());
            CHECK(dry[1]==-.03f&&dry[dry.size()-2]==-.4f);
            for(int i=0;i<rate;i++){
                CHECK(std::abs(saved[2*i]-.2f)<1e-6f);
                CHECK(std::abs(saved[2*i+1]-.12f)<1e-6f);
            }
            CHECK(m.mix.finish(view.ticket)&&!m.mix.finish(view.ticket)&&m.mix.snapshot(view).empty());
            CHECK(m.history.mode()==History::recording);
            m.mix.scrub();
        }
    }
    std::cout<<"PASS 9 format combinations, two live pads plus dry mic, isolated private preview, independent recording, exact cap and no wrap\n";

    Fixture f;live.rate=cue.rate=48000;
    std::fill(live.pcm.begin(),live.pcm.end(),.4f);
    m.cleanup();arm(m);
    Command options;options.op=Op::SetOptions;options.options.channel=1;
    Command v;v.op=Op::SetVoice;v.voice.id=1;
    CHECK(m.send(options));CHECK(m.send(v));process(f);
    for(int i=0;i<16;i++)CHECK(m.send(pad(live,i+1)));
    CHECK(m.send(pad(cue,75,true)));
    CHECK(m.history.start(5,48000));
    CHECK(m.mix.start(10,48000));
    std::vector<float> expected;
    expected.reserve(2*480000);
    std::array<double,938> times{};
    using clock=std::chrono::steady_clock;
    for(size_t block=0;block<times.size();block++){
        trackHeap=true;
        const auto start=clock::now();
        m.process(f.b);
        const auto elapsed=clock::now()-start;
        trackHeap=false;
        times[block]=std::chrono::duration<double,std::micro>(elapsed).count();
        CHECK(m.metrics.count==16&&m.metrics.voice==1&&m.metrics.preview);
        for(int i=0;i<512&&expected.size()<2*480000;i++){
            expected.push_back(f.b.write[40][i]);expected.push_back(f.b.write[41][i]);
        }
        if(block==135){
            auto early=m.mix.view();
            CHECK(early.frames==136*512&&early.target==480000);
            CHECK(m.mix.snapshot(early)==expected);
            CHECK(m.metrics.guardGain<1.f);
        }
    }
    auto take=m.mix.view();
    CHECK(take.frames==480000&&m.mix.snapshot(take)==expected);
    CHECK(m.history.snapshot(5,48000).size()==480000&&heapCalls==0);
    std::sort(times.begin(),times.end());
    std::cout<<"PASS ten seconds of guarded Dispatch + 16 pads + A1 preview + independent replay, exact post-guard signal, "<<heapCalls
        <<" C++ heap calls. Synthetic 48k/512 blocks "<<times.size()<<", microseconds p50 "<<times[468]<<", p99 "<<times[927]
        <<", max "<<times.back()<<", missed periods "<<(times.end()-std::lower_bound(times.begin(),times.end(),512.0/48000*1e6))<<"\n";
    m.changeFlags(Mute,Live,true);
    CHECK(!m.mix.view().ticket&&m.mix.snapshot(take).empty());
    m.mix.push(take.ticket,f.b.read[40],f.b.read[41],512,48000);
    CHECK(!m.mix.view().ticket);
    process(f);f.preserved(false,false,true);
    m.mix.scrub();
    arm(m);process(f);
    for(int cause=0;cause<5;cause++){
        CHECK(m.mix.start(1,48000));
        CHECK(!m.mix.finish(take.ticket)); // a previous export cannot clear a newer take
        process(f);
        const auto partial=m.mix.view();
        CHECK(partial.frames==512);
        if(cause==0)m.changeFlags(0,Live,true);
        else if(cause==1)m.changeFlags(0,Route,false);
        else if(cause==2)m.fail(SignalLost);
        else if(cause==3)m.mix.cancel();
        else m.cleanup();
        CHECK(!m.mix.view().ticket&&!m.mix.finish(partial.ticket));
        m.mix.scrub();arm(m);process(f);
    }
    CHECK(m.mix.start(1,48000));
    Fixture changed(96000,512);process(changed);
    CHECK(!m.mix.view().ticket&&m.fault==FormatChanged);
    std::cout<<"PASS cancel, disarm, route loss, rate fault, cleanup, no stale publication or stale export after reset\n";
}
