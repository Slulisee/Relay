// Offline, single-use stdin -> stdout. This mode returns before the service,
// devices, owner mutex or control pipe are created. No paths in the protocol.
namespace scene_audition {
using namespace relay;
constexpr int frames=48000*3, quantum=48, maxClip=frames+9600;
static_assert(frames%quantum==0 && sizeof(int)==4 && sizeof(float)==4);

void check(bool valid){
    if(!valid)throw std::runtime_error("Invalid private scene mix");
}
void transfer(void* data,size_t n,bool output=false){
    auto handle=GetStdHandle(output?STD_OUTPUT_HANDLE:STD_INPUT_HANDLE);
    auto* bytes=static_cast<unsigned char*>(data);
    while(n){
        DWORD count=0;
        auto amount=static_cast<DWORD>(std::min(n,size_t(65536)));
        auto ok=output?WriteFile(handle,bytes,amount,&count,nullptr):ReadFile(handle,bytes,amount,&count,nullptr);
        check(ok && count && count<=amount);
        n-=count;bytes+=count;
    }
}
int integer(int lo,int hi){
    int value=0;transfer(&value,sizeof value);check(value>=lo&&value<=hi);return value;
}
float real(float lo,float hi){
    float value=0;transfer(&value,sizeof value);check(value>=lo&&value<=hi);return value;
}
struct Track {
    std::vector<float> pcm;
    ~Track(){if(!pcm.empty())SecureZeroMemory(pcm.data(),pcm.size()*sizeof(float));}
    void read(){
        pcm.resize(frames);transfer(pcm.data(),frames*sizeof(float));
        for(auto sample:pcm)check(std::abs(sample)<64);
    }
};
struct Sound {
    Clip clip;
    Play play;
    int linked=-1,originalLength=0,oneShotFade=0;
    static void bakeFade(Clip& source,int length,int fade){
        for(int i=0;i<source.frames();++i){
            float k=std::min(1.f,float(length-1-i)/fade);
            source.pcm[i*2]*=k;source.pcm[i*2+1]*=k;
        }
    }
    void read(int id){
        auto& p=play;
        p.id=id;p.clip=&clip;clip.rate=48000;
        const int length=integer(1,4*3600*48000);
        p.end=std::min(length,maxClip);
        p.gain=real(0,4);p.liveSend=real(0,2);p.duck=integer(0,1)!=0;
        p.loop=integer(0,1)!=0;
        p.fadeIn=integer(0,14400000);p.fadeOut=integer(0,14400000);
        const int seam=integer(0,9600);
        if(p.loop)p.crossfade=std::min(seam,length/2);
        p.group=integer(0,64);p.copies=integer(1,32);
        p.priority=integer(0,2);p.protect=integer(0,1)!=0;p.others=integer(0,2);
        linked=integer(-1,25);
        clip.pcm.resize(size_t(p.end)*2);
        transfer(clip.pcm.data(),clip.pcm.size()*sizeof(float));
        for(auto sample:clip.pcm)check(std::abs(sample)<64);
        // Long pads have no wrap in the window. Keep distance to the true
        // tail for fade-out, including a long fade that starts before 3 s.
        if(length>maxClip){
            if(p.crossfade){
                // A normal loop ignores its out fade. A release plays once
                // and can share this pad with a loop still fading underneath.
                originalLength=length;
                oneShotFade=p.fadeOut;
            }else if(p.fadeOut)bakeFade(clip,length,p.fadeOut);
            p.fadeOut=0;p.loop=false;p.crossfade=0;
        }
    }
};
enum CueKind {Start,Stop,Change,Restore,End,Ending,Ramp};
struct Cue {int tick,kind,value,permille=0,rampMs=0;};
struct Override {int token,pad,voice;};
struct Session {
    std::array<Track,26> tracks{};
    std::array<Sound,64> sounds{};
    std::vector<Cue> cues;
    std::vector<Override> stack;
    Options settings;
    int base=0;
    Track result;
    Clip ending;
    std::array<std::array<float,quantum>,outputs> planes{};
    // Mixer is destroyed first so any queued Clip references are valid.
    Mixer mixer;
    ~Session(){SecureZeroMemory(planes.data(),sizeof planes);}
    bool hasTrack(int id)const{return id>=0&&id<int(tracks.size())&&!tracks[id].pcm.empty();}
    void read(){
        integer(0x314d5352,0x314d5352);
        settings.monitor=false;settings.channel=1;settings.center=true;
        settings.live=real(0,4);settings.duckDb=real(0,40);
        base=integer(0,25);
        int voices=integer(1,26);
        for(int i=0;i<voices;i++){
            int id=integer(0,25);check(!hasTrack(id));tracks[id].read();
        }
        check(hasTrack(base));
        const int count=integer(0,64);
        for(int i=0;i<count;i++){
            sounds[i].read(i+1);
            check(sounds[i].linked<0||hasTrack(sounds[i].linked));
        }
        int n=integer(0,65),last=0;
        bool ended=false,hasEnding=false;
        for(int i=0;i<n;++i){
            int tick=integer(last,2999),kind=integer(Start,Ramp),value=integer(0,63);
            check(!ended||(kind==Ending&&tick==last&&!hasEnding));
            if(kind==Start||kind==Stop||kind==Ending||kind==Ramp)check(value<count);
            if(kind==Change)check(hasTrack(value));
            if(kind==End)ended=true;
            if(kind==Ending){check(ended);hasEnding=true;}
            last=tick;
            Cue entry{tick,kind,value};
            if(kind==Ramp){
                entry.permille=integer(0,2000);
                entry.rampMs=integer(1,180000);
            }
            cues.push_back(entry);
        }
    }
    void apply(Cue c,int token){
        Command cmd;
        if(c.kind==End){mixer.stopSounds();stack.clear();return;}
        if(c.kind==Change||c.kind==Restore){
            std::erase_if(stack,[](Override v){return !v.token;});
            if(c.kind==Change)stack.push_back({0,0,c.value});
            return;
        }
        const auto& sound=sounds[c.value];
        if(c.kind==Ramp){
            cmd.op=Op::SceneRamp;cmd.id=sound.play.id;
            cmd.itemLevel=c.permille/1000.f;cmd.itemValue=c.rampMs*48;
        }else if(c.kind==Stop){
            cmd.op=Op::StopId;cmd.id=sound.play.id;
            std::erase_if(stack,[&](Override v){return v.pad==cmd.id;});
        }else{
            cmd.play=sound.play;cmd.play.token=token;
            if(c.kind==Ending){
                cmd.play.loop=false;cmd.play.crossfade=0;cmd.play.group=0;cmd.play.others=Mix;
                if(sound.oneShotFade){
                    ending.rate=48000;ending.pcm=sound.clip.pcm;
                    Sound::bakeFade(ending,sound.originalLength,sound.oneShotFade);
                    cmd.play.clip=&ending;
                }
            }else if(sound.linked>=0&&cmd.play.liveSend>0){
                stack.push_back({token,cmd.play.id,sound.linked});
            }
        }
        check(mixer.send(cmd));
    }
    void run(){
        Block block;block.frames=quantum;block.rate=48000;block.inputs=block.outputs=outputs;
        for(int i=0;i<outputs;++i)block.read[i]=block.write[i]=planes[i].data();
        mixer.enabled=true;
        mixer.changeFlags(Online|Route,0,true);check(mixer.arm(settings));
        for(int i=0;i<8;i++)mixer.processAudition(block); // Settle options before time zero.
        size_t next=0;
        result.pcm.resize(frames);
        for(int pos=0;pos<frames;pos+=quantum){
            std::erase_if(stack,[&](Override entry){
                TransportItem item;
                return entry.token&&!mixer.findItem(entry.token,item);
            });
            while(next<cues.size()&&cues[next].tick*48<=pos){
                apply(cues[next],int(next)+1);++next;
            }
            const auto& voice=tracks[stack.empty()?base:stack.back().voice].pcm;
            for(int i=0;i<quantum;++i)planes[mic][i]=planes[mic+1][i]=voice[pos+i];
            mixer.processAudition(block);
            if(mixer.metrics.rejected.load())throw std::runtime_error("Scene capacity exceeded");
            check(!mixer.fault.load()&&!mixer.metrics.drops.load()&&!mixer.metrics.overflows.load());
            for(int i=0;i<quantum;++i){
                const float v=(planes[mic][i]+planes[mic+1][i])*.5f;
                check(std::abs(v)<=1.f);result.pcm[pos+i]=v;
            }
        }
        transfer(result.pcm.data(),frames*sizeof(float),true);
    }
};
int render(){
    auto session=std::make_unique<Session>();
    session->read();session->run();
    return 0;
}
}
