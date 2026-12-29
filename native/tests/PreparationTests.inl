// Hardware-free lifetime and exact retention tests for deferred audio storage.
static void preparationTests(){
    auto holder=std::make_unique<Mixer>(16,true,Mixer::Preparation::OnAttach);
    auto& m=*holder;
    auto noStorage=[&]{
        CHECK(!m.prepared()&&!m.history.preparedSeconds()&&!m.mix.preparedSeconds());
        CHECK(!m.history.mode()&&!m.mix.view().ticket);
    };
    noStorage();
    m.cleanup();noStorage();
    CHECK(!m.history.start(0,48000)&&!m.history.start(5,32000)&&!m.history.start(6,48000));
    CHECK(!m.mix.start(11,48000));
    noStorage();
    for(int rate:{44100,48000,96000}){
        m.prepare();CHECK(m.prepared());arm(m);
        Fixture f(rate,513);
        for(int p=0;p<64;++p)f.b.write[p]=f.b.read[(p+17)%64];
        // First callback, including alias scratch, must already be prepared.
        trackHeap=true;m.process(f.b);trackHeap=false;
        CHECK(heapCalls==0&&m.fault==NoFault&&m.metrics.rate==rate);
        CHECK(!m.history.preparedSeconds()&&!m.mix.preparedSeconds());
        CHECK(m.history.start(5,rate)&&m.history.preparedSeconds()==6);
        CHECK(m.mix.start(1,rate)&&m.mix.preparedSeconds()==1);
        CHECK(!m.history.start(30,rate==48000?44100:48000)&&m.history.mode()==5);
        trackHeap=true;m.process(f.b);m.changeFlags(Mute,Live,true);m.process(f.b);trackHeap=false;
        CHECK(heapCalls==0&&!m.history.mode()&&!m.mix.view().ticket);
        CHECK(m.history.preparedSeconds()==6&&m.mix.preparedSeconds()==1);
        for(int p=40;p<48;p++)for(int i=0;i<513;i++)CHECK(f.b.write[p][i]==0);
        arm(m);
        CHECK(m.history.start(15,rate)&&m.history.preparedSeconds()==16);
        CHECK(m.mix.start(10,rate)&&m.mix.preparedSeconds()==10);
        trackHeap=true;m.process(f.b);m.fail(Ended);m.process(f.b);trackHeap=false;
        CHECK(heapCalls==0&&m.history.snapshot(1,rate).empty()&&!m.mix.view().ticket);
        m.cleanup();noStorage();
    }
    std::cout<<"PASS deferred DSP, cross-plane aliases, three rates, no initial callback allocations, mute, fault, detach and reconnect\n";

    // Capture on distinct rates with unaligned blocks crossing every second.
    // A replay wraps twice. A recording accepts the first 30 s, never the tail.
    History h;
    std::array<float,513> left{},right{};
    for(auto mode:{5u,15u,30u,History::recording}){
        const int rate=mode==5?96000:mode==15?48000:44100;
        const bool recording=mode==History::recording;
        const int seconds=recording?30:int(mode);
        CHECK(h.start(mode,rate));
        CHECK(h.preparedSeconds()==seconds+(recording?0:1));
        const auto initial=h.ticket();
        const int count=seconds*rate;
        const int frames=recording?count+919:2*(count+rate)+919;
        trackHeap=true;
        for(int frame=0;frame<frames;frame+=513){
            const int n=std::min(513,frames-frame);
            for(int i=0;i<n;++i){
                left[i]=float(frame+i+1);right[i]=-left[i];
            }
            h.push(left.data(),right.data(),n,rate,0);
        }
        trackHeap=false;
        CHECK(heapCalls==0);
        const auto saved=h.snapshot(30,rate,initial);
        CHECK(saved.size()==size_t(count)*2);
        for(int i=0;i<count;++i){
            const float expected=float((recording?0:frames-count)+i+1);
            CHECK(saved[2*i]==expected&&saved[2*i+1]==-expected);
        }
        h.release();
        CHECK(!h.preparedSeconds()&&h.snapshot(30,rate,initial).empty());
        CHECK(h.start(History::recording,rate));
        h.push(left.data(),right.data(),513,rate,0);
        // An older CAPTURE END may finish after a subsequent attachment.
        CHECK(!h.finish(initial)&&h.mode()==History::recording);
        CHECK(h.snapshot(30,rate,initial).empty());
        CHECK(h.snapshot(30,rate).size()==1026);
        CHECK(h.finish(h.ticket())&&!h.mode());
        h.release();
    }
    std::cout<<"PASS exact 5/15/30 s replays across two wraps, first 30 s recording cap and stale export completion\n";

    // Hold the same read lease an exporter acquires, then detach and reconnect
    // while it is outstanding. The new route uses separate, zeroed storage.
    CapturePages pages;
    CHECK(pages.prepare(1,48000));
    auto reader=pages.pin();
    std::weak_ptr<const CapturePages::Bank> previous=reader;
    pages.writer().pages[0][31].store(73);
    CHECK(pages.prepare(2,48000)&&reader.get()==pages.pin().get());
    pages.release();
    CHECK(!previous.expired()&&pages.prepare(1,96000));
    CHECK(reader->rate==48000&&reader->pages[0][31].load()==73);
    CHECK(pages.writer().rate==96000&&pages.writer().pages[0][31].load()==0);
    reader.reset();CHECK(previous.expired());
    std::cout<<"PASS outstanding exporter keeps detached storage alive, no sharing with a new route, final reader releases storage\n";
}
