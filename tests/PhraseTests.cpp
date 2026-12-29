#include "Mixer.h"
#include <iostream>
#include <string>
#include <stdexcept>
using namespace relay;
#define EXPECT(x) do{if(!(x))throw std::runtime_error(std::string("line ")+std::to_string(__LINE__)+" " #x);}while(false)

// Host-independent buffers. Every plane has a different signal, including
// the existing mic mix, so replacing dry B1 with zeros would fail this test.
uint64_t check(int rate,int frames,int channel){
    Clip clip;
    auto mixer=std::make_unique<Mixer>();
    auto& m=*mixer;
    std::vector<float> input(outputs*frames),output(outputs*frames);
    Block block{rate,frames,outputs,outputs};
    for(int p=0;p<outputs;p++){
        block.read[p]=input.data()+p*frames;
        block.write[p]=output.data()+p*frames;
        for(int i=0;i<frames;i++)block.read[p][i]=float(p+1)/512.f+float(i%23)/2048.f;
    }
    m.enabled=true;
    m.changeFlags(Online|Route|Headphones,Live|Mute,true);
    EXPECT(m.phrase.preparedSeconds()==0);
    uint64_t unchanged=0;
    auto same=[&](int from){
        EXPECT(std::memcmp(input.data()+from*frames,output.data()+from*frames,(outputs-from)*frames*sizeof(float))==0);
        unchanged+=uint64_t(outputs-from)*frames;
    };
    m.phraseChannel=channel;
    EXPECT(m.phrase.start(3,rate));
    for(int elapsed=0;elapsed<3*rate+frames;elapsed+=frames){
        m.process(block);same(0);
        EXPECT(!m.metrics.preview.load()&&!m.metrics.count.load());
    }
    auto take=m.phrase.view();
    EXPECT(take.frames==3*rate&&take.target==take.frames);
    auto pcm=m.phrase.snapshot(take);
    EXPECT(int(pcm.size())==2*take.frames);
    for(int i=0;i<take.frames;i++){
        auto l=block.read[mic][i%frames],r=block.read[mic+1][i%frames];
        auto value=channel==1?l:channel==2?r:(l+r)*.5f;
        EXPECT(pcm[2*i]==value&&pcm[2*i+1]==value);
    }
    EXPECT(m.phrase.finish(take.ticket));
    m.phrase.scrub();
    EXPECT(m.phrase.snapshot(take).empty()&&m.history.snapshot(3,rate).empty()&&!m.mix.view().ticket);
    clip.pcm=std::move(pcm);clip.rate=rate;
    Command play;
    play.play.clip=&clip;play.play.id=INT_MAX;play.play.token=101;
    play.play.preview=true;play.play.liveSend=0;play.play.duck=false;play.play.copies=1;
    play.play.end=clip.frames();play.play.fadeIn=play.play.fadeOut=rate/200;
    EXPECT(m.send(play));
    for(int blockIndex=0;blockIndex<14;blockIndex++){
        m.process(block);same(2);
        EXPECT(m.metrics.preview.load()&&!m.metrics.count.load());
        EXPECT(std::memcmp(input.data(),output.data(),2*frames*sizeof(float))!=0);
    }
    m.changeFlags(Mute,Live,true);
    m.process(block);
    EXPECT(!clip.refs.load());
    for(int p=0;p<outputs;p++){
        if(p>=mic&&p<mic+8){
            for(int i=0;i<frames;i++)EXPECT(block.write[p][i]==0.f);
        }else EXPECT(std::memcmp(block.read[p],block.write[p],frames*sizeof(float))==0);
    }
    m.changeFlags(0,Mute,true);
    EXPECT(m.phrase.start(3,rate));
    m.process(block);same(0);
    m.fail(FormatChanged);m.phrase.scrub();
    EXPECT(!m.phrase.view().ticket&&m.phrase.snapshot(take).empty());
    m.cleanup();
    EXPECT(!m.phrase.preparedSeconds());
    return unchanged;
}
int main(){
    try{
        uint64_t total=0;
        for(int rate:{44100,48000,96000})for(int channel:{1,2,3})
            total+=check(rate,channel==1?64:channel==2?512:2048,channel);
        std::cout<<"PASS 9 dry taps, selected channel, 3-second cap, private preview, mute, format loss, detach. "
                 <<total<<" unchanged plane samples\n";
        return 0;
    }catch(const std::exception& e){std::cerr<<e.what()<<"\n";return 1;}
}
