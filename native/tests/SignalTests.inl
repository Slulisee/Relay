#include "standalone/PacketQueue.h"
// Generated samples only. These paths share the production mixer and the
// standalone packet queues, without creating any endpoint or audio session.
void signalTests(){
    auto near=[](float a,float b){return std::abs(a-b)<.00001f;};
    for(bool fast:{false,true}){
        Clip clip;clip.rate=48000;clip.pcm.resize(8192);
        for(int i=0;i<clip.frames();++i){clip.pcm[i*2]=-.25f;clip.pcm[i*2+1]=.125f;}
        auto holder=std::make_unique<Mixer>(16,fast);auto& m=*holder;
        Fixture f;std::fill(f.in.begin(),f.in.end(),0.f);
        std::fill_n(f.b.read[40],512,.125f);std::fill_n(f.b.read[41],512,-.0625f);
        SignalPeaks p;
        auto block=[&]{
            m.process(f.b);
            InputLevels dry;
            CHECK(m.metrics.signal.readBlock(m.status.load(),p,dry));
            CHECK(dry.callback==m.metrics.callbacks.load()+1);
            CHECK(near(dry.left,m.metrics.left)&&near(dry.right,m.metrics.right)&&near(dry.correlation,m.metrics.correlation));
            float left=0,local=0;
            for(int i=0;i<f.b.frames;++i){
                left=std::max({left,std::abs(f.b.write[40][i]),std::abs(f.b.write[41][i])});
                local=std::max({local,std::abs(f.b.write[0][i]),std::abs(f.b.write[1][i])});
            }
            CHECK(near(left,p.mix)&&near(local,p.monitor));
        };
        arm(m);CHECK(!m.metrics.signal.read(m.status.load(),p));
        Command options;options.op=Op::SetOptions;options.options.channel=1;
        options.options.live=.5f;options.options.local=1;options.options.duckDb=0;
        CHECK(m.send(options));block();CHECK(near(p.speech,.125f)&&p.pads==0&&near(p.mix,.125f));
        CHECK(m.send(pad(clip)));block();block();
        CHECK(near(p.speech,.125f)&&near(p.pads,.125f)&&p.mix==0&&near(p.monitor,.25f));
        CHECK(m.send(pad(clip,2,true)));block();
        CHECK(near(p.speech,.125f)&&near(p.pads,.125f)&&p.mix==0&&near(p.monitor,.5f));
        options.options.center=true;options.options.channel=2;CHECK(m.send(options));block();
        CHECK(near(p.speech,.0625f)&&near(p.pads,.125f)&&near(p.mix,.1875f));
        options.options.duckDb=12;CHECK(m.send(options));for(int i=0;i<24;i++)block();
        CHECK(p.pads<.032f&&p.pads>.030f&&near(p.mix,p.speech+p.pads));
        m.changeFlags(Mute,Live,true);
        SignalPeaks held;
        CHECK(!m.metrics.signal.read(m.status.load(),p,&held)&&p.mix==0&&p.monitor==0&&held.mix==0);
        CHECK(m.send(pad(clip,3,true)));block();
        CHECK(!p.speech&&!p.pads&&!p.mix&&near(p.monitor,.25f));
        CHECK(m.metrics.signal.read(m.status.load(),p,&held)&&held.speech==0&&held.pads==0&&held.mix==0&&near(held.monitor,.25f));
        m.changeFlags(0,Mute,true);block();CHECK(near(p.speech,.125f)&&!p.pads&&!p.monitor);
        CHECK(m.metrics.signal.read(m.status.load(),p,&held)&&held.pads==0&&held.monitor==0);
        arm(m);Command voice;voice.op=Op::SetVoice;voice.voice.id=3;CHECK(m.send(voice));
        for(int i=0;i<512;i++)f.b.read[41][i]=.04f*std::sin(.1f*i);
        block();CHECK(p.speech>0&&near(p.mix,p.speech)&&!p.pads&&!near(p.speech,.125f));
        voice.voice.id=0;CHECK(m.send(voice));
        auto loud=pad(clip);loud.play.gain=12;loud.play.duck=false;CHECK(m.send(loud));block();
        CHECK(near(p.pads,1.5f)&&p.mix<=.89126f&&p.mix>.1f);
        m.changeFlags(0,Online|Route|Live|Headphones,true);CHECK(!m.metrics.signal.read(m.status.load(),p,&held));
        CHECK(held.speech==0&&held.pads==0&&held.mix==0&&held.monitor==0);
        m.cleanup();CHECK(!clip.refs&&p.speech==0&&p.pads==0&&p.monitor==0);
    }
    std::cout<<"PASS coherent speech, live pad, guarded mix and monitor peaks under phase cancellation, FX, ducking, private preview, mute and route loss in both mixer paths\n";

    {
        SignalMeter meter;
        SignalPeaks live,held;
        meter.publish(1,{.8f,0,.8f,.3f},1000);
        meter.publish(1,{0,.7f,.7f,.5f},1000);
        meter.publish(1,{.1f,0,.1f,.6f},1001);
        CHECK(meter.read(1,live,&held,1099));
        CHECK(live.speech==.1f&&live.pads==0&&live.mix==.1f&&live.monitor==.6f);
        CHECK(held.speech==.8f&&held.pads==.7f&&held.mix==.8f&&held.monitor==.6f);
        CHECK(meter.read(1,live,&held,1100)&&held.speech==.1f&&held.pads==0&&held.mix==.1f);
        CHECK(!meter.read(1,live,&held,1101)&&!held.monitor&&!live.monitor);
        meter.publish(1,{.2f,.2f,.4f,.1f},1101);
        CHECK(meter.read(1,live,&held,1101)&&held.monitor==.1f&&held.pads==.2f);
        meter.publish(2,{},1101);
        CHECK(meter.read(2,live,&held,1101)&&!held.speech&&!held.pads&&!held.mix&&!held.monitor);
        // Even a full wrap with sparse, nonuniform publication cannot revive old values.
        for(uint64_t t=1102;t<1600;t+=3)meter.publish(2,{0,.25f,.25f,0},t);
        CHECK(meter.read(2,live,&held,1600)&&held.pads==.25f&&!held.monitor&&!held.speech);
        meter.publish(2,{},1900);
        CHECK(meter.read(2,live,&held,1900)&&!held.mix&&!held.pads);
    }
    for(int rate:{44100,48000,96000}){
        Clip blink;blink.rate=rate;blink.pcm.resize(1024);
        blink.pcm[20]=.25f;
        auto mixer=std::make_unique<Mixer>();
        arm(*mixer);Fixture f(rate,64);
        std::fill(f.in.begin(),f.in.end(),0.f);
        f.b.read[mic][10]=.125f;
        Command options;options.op=Op::SetOptions;options.options.local=1;
        CHECK(mixer->send(options));
        auto play=pad(blink);play.play.duck=false;CHECK(mixer->send(play));
        mixer->process(f.b);
        f.b.read[mic][10]=0;
        mixer->process(f.b);
        SignalPeaks live,held;
        CHECK(mixer->metrics.signal.read(mixer->status.load(),live,&held));
        CHECK(!live.speech&&!live.pads&&!live.mix&&!live.monitor);
        CHECK(held.speech==.125f&&held.pads==.25f&&held.mix==.375f&&held.monitor>.05f);
    }
    std::cout<<"PASS one-sample peaks at three rates between polls, independent maxima, same-tick reset, expiry, sparse ring wrap and stalled clock\n";

    SignalMeter signal;
    std::atomic<bool> done=false,observed=false;
    std::thread writer([&]{
        const auto limit=std::chrono::steady_clock::now()+std::chrono::seconds(5);
        for(int i=1;i<=200000;++i){
            const float n=float(i);
            signal.publishBlock(1,{n,n+1,n+2,n+3},{n+4,n+5,-n,uint64_t(i)});
            if(i==100000)while(!observed&&std::chrono::steady_clock::now()<limit)std::this_thread::yield();
        }
        done=true;
    });
    bool coherent=true;
    do{
        SignalPeaks p,held;
        InputLevels dry;
        if(signal.readBlock(1,p,dry)){
            coherent&=dry.callback==uint64_t(p.speech)&&dry.left==p.speech+4&&dry.right==p.speech+5&&
                dry.correlation==-p.speech&&p.mix==p.speech+2&&p.monitor==p.speech+3;
            if(dry.callback<=100000&&!observed)observed=true;
        }
        if(signal.read(1,p,&held))coherent&=p.speech+1==p.pads&&p.speech+2==p.mix&&p.speech+3==p.monitor&&
            held.speech==p.speech&&held.pads==p.pads&&held.mix==p.mix&&held.monitor==p.monitor;
    }while(!done);
    writer.join();CHECK(coherent&&observed);
    SignalPeaks finalPeaks;
    InputLevels finalInput;
    CHECK(signal.readBlock(1,finalPeaks,finalInput)&&finalInput.left==200004&&finalInput.right==200005&&
          finalInput.callback==200000&&finalInput.correlation==-200000&&finalPeaks.mix==200002&&finalPeaks.monitor==200003);
    CHECK(!signal.readBlock(2,finalPeaks,finalInput)&&!finalPeaks.mix&&!finalPeaks.monitor&&
          !finalInput.callback&&!finalInput.left&&!finalInput.right&&!finalInput.correlation);
    std::cout<<"PASS 200,000 four-peak publications with concurrent reads, coherent dry inputs, correlation and sends\n";

    PacketCounts c;
    auto input=std::make_unique<PacketQueue>(),output=std::make_unique<PacketQueue>();
    std::vector<float> l(10000),r(10000),stereo(20000);
    for(int i=0;i<10000;++i){l[i]=stereo[i*2]=float(i+1);r[i]=stereo[i*2+1]=-l[i];}
    input->readMic(l.data(),r.data(),64,c);CHECK(!c.micMissing&&l[0]==0&&r[63]==0);
    input->microphone(nullptr,128,false,c);input->readMic(l.data(),r.data(),128,c);
    CHECK(!c.micMissing&&l[0]==0&&r[127]==0);
    input->microphone(stereo.data(),48,false,c);input->readMic(l.data(),r.data(),64,c);
    CHECK(c.micMissing==16&&l[47]==48&&r[47]==-48&&r[48]==0);
    input->microphone(stereo.data(),72,false,c);input->microphone(stereo.data()+200,24,true,c);
    input->readMic(l.data(),r.data(),24,c);
    CHECK(c.discontinuities==1&&c.micDiscarded==72&&l[0]==101&&r[23]==-124);
    input->microphone(stereo.data(),10000,false,c);input->trimMic(c);input->readMic(l.data(),r.data(),1920,c);
    CHECK(c.micDiscarded==72+8080&&c.micMissing==16&&l[0]==8081&&r[1919]==-10000);
    input->reset();input->readMic(l.data(),r.data(),64,c);CHECK(c.micMissing==16);
    output->readOutput(stereo.data(),64,c);CHECK(!c.sendMissing);
    output->output(l.data(),r.data(),10000,c);output->readOutput(stereo.data(),2048,c);
    CHECK(c.sendDiscarded==8080&&c.sendMissing==128&&stereo[0]==8081&&stereo[3839]==-10000&&stereo[3840]==0);
    output->reset();output->readOutput(stereo.data(),32,c);CHECK(c.sendMissing==128);
    c.clear();CHECK(!c.micMissing&&!c.micDiscarded&&!c.sendMissing&&!c.sendDiscarded&&!c.discontinuities);
    std::cout<<"PASS standalone capture gap, silent frames, queue shortage, overflow, latency trim, priming, route reset and counter reset on generated stereo packets\n";
}
