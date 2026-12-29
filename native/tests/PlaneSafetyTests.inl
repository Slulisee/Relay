// Actual mixer, synthetic host memory only. A shared *destination* has a
// different contract from a dry source that also backs a different output.
static void planeSafetyTests(){
    Clip cue;cue.rate=48000;cue.pcm.assign(4096,.5f);
    auto hold=std::make_unique<Mixer>();
    auto& m=*hold;
    auto begin=[&](bool mute=false){
        m.cleanup();arm(m);m.changeFlags(mute?uint64_t(Mute):0,Live,true);
        CHECK(!cue.refs.load());
    };
    auto block=[&](Block& b,bool fault){
        auto prior=heapCalls;trackHeap=true;m.process(b);trackHeap=false;
        CHECK(prior==heapCalls&&m.fault.load()==(fault?InvalidLayout:NoFault));
        if(fault)CHECK(!(m.status.load()&(Online|Live|Headphones|Route)));
    };
    auto zero=[](const float* plane,int frames){
        for(int i=0;i<frames;++i)CHECK(!plane[i]);
    };
    for(bool inPlace:{false,true})for(bool live:{false,true}){
        begin();
        Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);
        if(inPlace)for(int i=0;i<64;i++)f.b.write[i]=f.b.read[i];
        f.b.write[0]=f.b.write[mic];
        if(inPlace)f.b.read[0]=f.b.write[0];
        CHECK(m.send(pad(cue,7,true)));
        if(live){CHECK(m.arm(Options{}));CHECK(m.send(pad(cue,8)));}
        block(f.b,true);
        zero(f.b.write[mic],f.b.frames);zero(f.b.write[1],f.b.frames);
        CHECK(!m.send(pad(cue,9,true)));
        Fixture recovered;block(recovered.b,true);recovered.preserved();
        // Even a new explicit generation must not consume the old queued cue.
        arm(m);block(recovered.b,false);recovered.preserved();
        CHECK(!cue.refs.load()&&!m.metrics.preview&&!m.metrics.count);
    }
    for(int overlap:{1,257,511,512}){
        begin();
        Fixture f;
        std::vector<float> spans(2*512-overlap+2,-17.f);
        f.b.write[mic+1]=spans.data()+1;
        f.b.write[1]=spans.data()+1+512-overlap;
        CHECK(m.send(pad(cue,10,true)));block(f.b,true);
        CHECK(spans.front()==-17.f&&spans.back()==-17.f);
        for(int i=0;i<512;++i){
            CHECK(f.b.write[mic+1][i]==(i>=512-overlap?0:f.b.read[mic+1][i]));
            CHECK(f.b.write[1][i]==(i<overlap?0:f.b.read[1][i]));
        }
        for(int p=0;p<64;++p)if(p!=1&&p!=mic+1)
            CHECK(!std::memcmp(f.b.read[p],f.b.write[p],512*sizeof(float)));
    }
    std::cout<<"PASS shared and partial A1/B1 writes blocked disarmed and armed, in place, no stale cue or allocation\n";

    // This is the Windows adapter's layout, including its compact silent sinks.
    for(bool mute:{false,true}){
        begin(mute);Fixture f;
        std::array<float,512> silent{},normalSink{},mutedSink{};
        for(int p=2;p<64;++p)if(p!=mic&&p!=mic+1){
            f.b.read[p]=silent.data();
            f.b.write[p]=p>=mic&&p<mic+8?mutedSink.data():normalSink.data();
        }
        CHECK(m.send(pad(cue,11,true)));block(f.b,false);
        CHECK(f.b.write[0][100]>f.b.read[0][100]);f.preserved(false,true,mute);
        // Identical silent transfers cannot straddle the B1 mute boundary.
        f.b.write[mic+2]=normalSink.data();block(f.b,true);
        zero(normalSink.data(),512);zero(mutedSink.data(),512);
        CHECK(f.b.write[0][100]==f.b.read[0][100]);
    }
    begin();Fixture shuffled;
    for(int p=0;p<64;++p)shuffled.b.write[p]=shuffled.b.read[(17*p+3)%64];
    auto old=shuffled.in;
    CHECK(m.send(pad(cue,12,true)));block(shuffled.b,false);
    for(int p=2;p<64;++p)CHECK(!std::memcmp(shuffled.b.write[p],old.data()+512*p,512*sizeof(float)));
    CHECK(shuffled.b.write[0][200]>old[200]);
    std::cout<<"PASS separated Windows sinks, mute domains, valid cross-alias shuffle with private cue\n";

    for(int kind=0;kind<6;++kind){
        begin(true);
        Fixture f(kind==0?32000:48000,kind==1?32:kind==2?2051:512);
        if(kind==3)f.b.read[15]=nullptr;
        if(kind==4)f.b.read[15]=reinterpret_cast<float*>(reinterpret_cast<uintptr_t>(f.b.read[15])+1);
        if(kind==5)f.b.read[15]=reinterpret_cast<float*>(UINTPTR_MAX-3);
        CHECK(m.send(pad(cue,13,true)));block(f.b,true);
        for(int p=0;p<64;++p){
            if((p>=mic&&p<mic+8)||(p==15&&kind>=3))zero(f.b.write[p],f.b.frames);
            else CHECK(!std::memcmp(f.b.read[p],f.b.write[p],f.b.frames*sizeof(float)));
        }
        Fixture next;block(next.b,true);next.preserved(false,false,true);
    }
    begin(true);Fixture missing;
    std::fill(missing.out.begin(),missing.out.end(),-1.f);
    missing.b.write[42]=nullptr;
    missing.b.write[43]=reinterpret_cast<float*>(uintptr_t(4));
    missing.b.write[44]=reinterpret_cast<float*>(reinterpret_cast<uintptr_t>(missing.b.write[44])+1);
    block(missing.b,true);
    for(int i=40;i<48;++i)for(int j=0;j<512;++j)
        CHECK(missing.out[512*i+j]==(i>=42&&i<=44?-1.f:0.f));
    begin(true);Fixture partial;partial.b.outputs=39;
    std::fill(partial.out.begin(),partial.out.end(),-1.f);
    block(partial.b,true);
    for(int i=0;i<64*512;++i)CHECK(partial.out[i]==(i<39*512?partial.in[i]:-1.f));
    for(int n:{0,-1,65537}){
        begin(true);Fixture bad;bad.b.frames=n;
        std::fill(bad.out.begin(),bad.out.end(),-1.f);
        block(bad.b,true);for(float v:bad.out)CHECK(v==-1.f);
    }
    std::cout<<"PASS mute on recoverable 64-output faults, invalid pointers skipped, no writes beyond declared outputs\n";

    for(int n:{64,128}){
        begin();constexpr int frames=2051;
        std::vector<float> pcm(n*frames);
        for(size_t i=0;i<pcm.size();++i)pcm[i]=float(i)*.00001f;
        Block b{48000,frames,n,n};
        for(int i=0;i<n;++i){b.read[i]=pcm.data()+i*frames;b.write[i]=pcm.data()+((i+9)%n)*frames;}
        auto expected=pcm;block(b,true);
        for(int i=0;i<n;++i)CHECK(!std::memcmp(expected.data()+i*frames,b.write[i],frames*sizeof(float)));
    }
    for(int offset:{-129,129}){
        begin();Fixture f(48000,5003);
        std::vector<float> data(5003+129);
        f.b.read[mic]=data.data()+std::max(0,-offset);
        f.b.write[mic]=f.b.read[mic]+offset;
        std::copy_n(f.in.data()+mic*5003,5003,f.b.read[mic]);
        block(f.b,true);
        CHECK(!std::memcmp(f.in.data()+mic*5003,f.b.write[mic],5003*sizeof(float)));
    }
    begin();Fixture conflict;
    conflict.b.write[8]=conflict.b.write[9];
    block(conflict.b,true);zero(conflict.b.write[8],512);
    std::cout<<"PASS oversized plane permutations at 64 and 128 planes, shifted aliases across scratch pages and conflicting dry outputs\n";
}
