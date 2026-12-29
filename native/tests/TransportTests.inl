struct CursorFixture final : Source {
    int frames()const noexcept override{return 96000;}
    static float at(int i){return .01f+.001f*(i%73);}
    bool read(int start,int count,float* out)override{
        if(start<0||start+count>frames())return false;
        for(int i=0;i<count;i++){out[i*2]=at(start+i);out[i*2+1]=-at(start+i);}
        return true;
    }
};
void transportTests(){
    auto near=[](float a,float b){return std::abs(a-b)<.00001f;};
    Streamer worker;
    Clip clip;clip.rate=48000;
    auto src=std::make_shared<CursorFixture>();
    clip.pcm.resize(src->frames()*2);
    CHECK(src->read(0,clip.frames(),clip.pcm.data()));
    auto holder=std::make_unique<Mixer>();
    auto& m=*holder;
    Fixture f;
    std::fill(f.in.begin(),f.in.end(),0.f);
    Command options;options.op=Op::SetOptions;options.options.local=1;options.options.duckDb=0;
    arm(m);CHECK(m.send(options));m.process(f.b);
    auto edit=[&](Op op,int token,int value=0){
        TransportItem row;CHECK(m.findItem(token,row));
        Command c;c.op=op;c.id=token;c.itemOrder=row.order;c.itemValue=value;return c;
    };
    auto run=[&](Command c){CHECK(m.send(c));m.process(f.b);};
    auto a=pad(clip,11);a.play.start=320;
    auto b=a;b.play.token=12;
    CHECK(m.send(a));run(b);
    auto stale=edit(Op::Seek,11,8111);
    run(edit(Op::SetPaused,11,1));
    run(edit(Op::Seek,11,12345));
    TransportItem row;
    CHECK(m.findItem(11,row)&&row.pos==12345&&(row.flags&ItemPaused));
    CHECK(m.findItem(12,row)&&row.pos==320+3*512&&!(row.flags&ItemPaused));
    run(edit(Op::SetPaused,12,1));run(edit(Op::SetPaused,11,0));
    CHECK(near(f.b.write[40][300],src->at(12345+300)));
    auto level=edit(Op::Level,11);level.itemLevel=.4f;
    run(level);
    CHECK(near(f.b.write[40][300],src->at(12345+512+300)*.4f));
    CHECK(m.findItem(11,row)&&near(row.level,.4f));
    run(edit(Op::SetPaused,12,0));CHECK(m.findItem(11,row));
    int liveStart=row.pos;
    CHECK(m.findItem(12,row));int otherStart=row.pos;
    auto solo=edit(Op::Solo,11,liveStart);solo.play.token=13;run(solo);
    CHECK(m.findItem(13,row)&&(row.flags&ItemSolo)&&(row.flags&ItemPreview));
    CHECK(near(f.b.write[0][300],src->at(liveStart+300)*.4f));
    CHECK(near(f.b.write[40][300],src->at(liveStart+300)*.4f+src->at(otherStart+300)));
    run(edit(Op::Seek,13,45678));
    CHECK(near(f.b.write[0][300],src->at(45678+300)*.4f));
    CHECK(near(f.b.write[40][300],src->at(liveStart+812)*.4f+src->at(otherStart+812)));
    run(edit(Op::Release,13));
    CHECK(!m.findItem(13,row)&&near(f.b.write[0][300],f.b.write[40][300]));
    CHECK(m.findItem(11,row));liveStart=row.pos;
    CHECK(m.findItem(12,row));otherStart=row.pos;
    run(edit(Op::Fade,11,1024));
    CHECK(m.findItem(11,row)&&row.fadeLeft==512&&(row.flags&ItemFading));
    CHECK(near(f.b.write[40][256],src->at(liveStart+256)*.3f+src->at(otherStart+256)));
    m.process(f.b);CHECK(!m.findItem(11,row)&&m.findItem(12,row));
    run(a);run(stale);
    CHECK(m.findItem(11,row)&&row.pos==320+1024);
    m.stopSounds();m.process(f.b);CHECK(clip.refs==0);
    std::cout<<"PASS per-copy pause, exact resident seek, gain, solo isolation, fade envelope and stale token cancellation\n";

    constexpr int prefix=2048;
    clip.stream=src;clip.pcm.resize(prefix*2);
    a.play.residentEnd=prefix;a.play.stream=worker.start(src,prefix,clip.frames(),true);
    CHECK(a.play.stream);run(a);
    auto jump=[&](int pos){
        auto c=edit(Op::Seek,11,pos);
        c.play.stream=worker.start(src,prefix,clip.frames(),true,std::max(prefix,pos));
        CHECK(c.play.stream);return c;
    };
    auto streamJump=jump(67007);
    std::this_thread::sleep_for(std::chrono::milliseconds(20));
    run(streamJump);
    CHECK(m.findItem(11,row)&&row.pos==67007+512);
    CHECK(near(f.b.write[40][301],src->at(67007+301)));
    auto wrap=jump(clip.frames()-200);
    std::this_thread::sleep_for(std::chrono::milliseconds(20));
    run(wrap);CHECK(near(f.b.write[40][300],src->at(420)));
    for(int i=0;i<4;i++)m.process(f.b);
    CHECK(near(f.b.write[40][300],src->at(420+2048)));
    auto beginning=jump(600);run(beginning);
    CHECK(near(f.b.write[40][300],src->at(900)));
    auto canceled=jump(15000);CHECK(m.send(canceled));m.stopSounds();m.process(f.b);
    CHECK(!m.findItem(11,row)&&!clip.refs.load());
    for(int i=0;i<100&&worker.streams();i++)std::this_thread::sleep_for(std::chrono::milliseconds(5));
    CHECK(!worker.streams()&&m.metrics.drops==0);
    CHECK(!worker.start(src,prefix,clip.frames(),true,prefix-1));
    std::cout<<"PASS exact streamed seek, wrap to trimmed start, rewind to resident prefix, stop and release all rings\n";
}
