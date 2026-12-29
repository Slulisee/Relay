// Deterministic neural packet transport. Never launches a worker or opens a device.
// Opposite-polarity samples isolate the independent pad from the centered voice.
namespace voicePrivacy {
struct Link {
    std::unique_ptr<neural::Shared> data=std::make_unique<neural::Shared>();
    Link(){CHECK(!neural::link.load());neural::paused=0;neural::link=data.get();}
    ~Link(){neural::link=nullptr;neural::paused=0;}
};
struct Rig {
    Link link;
    Clip clip;
    std::unique_ptr<Mixer> owner=std::make_unique<Mixer>();
    Mixer& m=*owner;
    Fixture f;
    Command voice;
    int timeline=0;
    static float cue(int i){return (i*37%83)<40?.0625f:-.0625f;}
    Rig(){
        std::fill(f.in.begin(),f.in.end(),0.f);
        clip.rate=48000;
        for(int i=0;i<83;++i){clip.pcm.push_back(cue(i));clip.pcm.push_back(-cue(i));}
        arm(m);
        Command options;options.op=Op::SetOptions;options.options.channel=1;
        options.options.duckDb=0;options.options.monitor=false;CHECK(m.send(options));
        play();
        voice.op=Op::SetVoice;voice.voice.id=21;voice.voice.lock=true;
    }
    void play(){
        auto p=pad(clip);p.play.duck=false;p.play.monitorSend=0;CHECK(m.send(p));timeline=0;
    }
    void select(bool adjust=false){
        if(!adjust){
            // Worker preflight can clear the global flag before the audio
            // thread sees a retry. The per-voice latch must survive until then.
            neural::paused=0;
            ++m.voiceSerial;
        }
        voice.adjustVoice=adjust;CHECK(m.send(voice));
    }
    float step(float gain=0,bool reply=true){
        for(int i=0;i<f.b.frames;++i)
            f.b.read[mic][i]=gain*float(std::sin((timeline+i)*(997.*6.283185307179586/48000.)));
        m.process(f.b);
        float peak=0;
        for(int i=0;i<f.b.frames;++i){
            const float l=f.b.write[mic][i],r=f.b.write[mic+1][i];
            CHECK(std::abs(.5f*(l-r)-cue(timeline+i))<1.e-6f);
            peak=std::max(peak,std::abs(.5f*(l+r)));
        }
        timeline+=f.b.frames;
        auto& sh=*link.data;
        while(const auto* raw=sh.input.read()){
            // Identity model retains packet indices and production lookahead.
            if(reply)CHECK(sh.output.send(*raw));
            sh.input.pop();
        }
        return peak;
    }
    void warm(){
        select();
        float peak=0;
        for(int i=0;i<10;i++)peak=std::max(peak,step(.1f));
        CHECK(peak>.005f&&!neural::paused.load());
    }
    void interrupt(){
        auto& sh=*link.data;
        while(sh.output.read())sh.output.pop();
        CHECK(step(0,false)==0);
        CHECK(step(0,false)==0);
        CHECK(sh.misses.load()==3&&neural::paused.load()==1);
    }
    void echo(bool before){
        auto& p=voice.voice.rack;
        p.rate=48000;p.count=2;
        p.steps[before?0:1]={RackSettings::Echo,1,{12000,0,.65f}};
        p.steps[before?1:0]={RackSettings::Source,1,{}};
    }
};
void run(){
    for(bool before:{true,false}){
        Rig r;r.echo(before);r.warm();r.interrupt();
        const auto old=r.link.data->generation.load();
        for(int i=0;i<10;++i)CHECK(r.step(.12f)==0);
        // Even a pitch or tone edit cannot retry the failed worker.
        r.voice.voice.tone=.3f;r.select(true);CHECK(r.step(.12f)==0);
        CHECK(r.link.data->generation.load()==old&&neural::paused.load());
        r.select();
        // A quiet fresh signal opens the post-source silence gate. A delayed
        // copy from before a failure must not ride on top of that signal.
        for(int i=0;i<40;++i)CHECK(r.step(before?0.f:.001f)<(before?1.e-7f:.002f));
        CHECK(r.link.data->generation.load()!=old);
        for(int i=0;i<4;i++)r.step(.12f);
        CHECK(r.step(.12f)>.05f);
    }
    std::cout<<"PASS worker loss, same-voice retry, pre/post echo isolation and continuous independent pad\n";
    {
        Rig r;r.voice.voice.pitch=4;r.warm();r.interrupt();
        const auto old=r.link.data->generation.load();
        for(int i=0;i<6;i++)CHECK(r.step(.12f)==0);
        r.voice.voice.lock=false;r.select(true);
        for(int i=0;i<12;i++)CHECK(r.step()==0);
        float peak=0;
        for(int i=0;i<12;i++)peak=std::max(peak,r.step(.1f));
        CHECK(peak>.01f);
        r.voice.voice.lock=true;r.select(true);
        for(int i=0;i<8;i++)CHECK(r.step(.12f)==0);
        CHECK(neural::paused.load()&&r.link.data->generation.load()==old);
    }
    std::cout<<"PASS paused pitch history, explicit fallback, re-lock and latch preservation\n";
    for(int id:{21,25}){
        Rig r;r.echo(true);r.voice.voice.id=id;r.warm();
        // Pending or failed selection freezes the old graph. Retrying
        // the earlier ID must invalidate old delay and packet history.
        r.m.silenceUntilReady=++r.m.voiceSerial;
        for(int i=0;i<8;i++)CHECK(r.step(.1f)==0);
        r.select();
        for(int i=0;i<40;i++)CHECK(r.step()==0);
        for(int i=0;i<8;i++)r.step(.12f);
        r.m.changeFlags(Mute,Live,true);r.m.process(r.f.b);
        r.f.preserved(false,false,true);CHECK(!r.clip.refs);
        r.m.changeFlags(0,Mute,true);
        Options settings;settings.channel=1;settings.monitor=false;
        CHECK(r.m.arm(settings));r.select();r.play();
        for(int i=0;i<40;i++)CHECK(r.step()==0);
        r.m.metrics.correlation=.8f;r.m.cleanup();
        CHECK(r.m.metrics.correlation==0);
    }
    std::cout<<"PASS pending selection, rack-only and neural recovery, mute, re-arm and meter reset\n";
}
}
