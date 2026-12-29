#include "Mixer.h"
#include <numbers>
#if defined(_M_X64) || defined(__x86_64__)
#include <immintrin.h>
#endif

namespace relay {

namespace {
struct FpuGuard {
#if defined(_M_X64) || defined(__x86_64__)
    unsigned old=_mm_getcsr();
    FpuGuard(){_mm_setcsr(old|0x8040);}
    ~FpuGuard(){_mm_setcsr(old);}
#endif
};
inline float clean(float x) noexcept {return std::isfinite(x)?x:0.0f;}
inline float choose(float l,float r,int c) noexcept {
    return c==1?l:c==2?r:l*.5f+r*.5f;
}
// Zero-latency soft knee. This limits samples, not downstream true peaks.
inline float limitMix(float x) noexcept {
    constexpr float knee=.76f, span=.1309f;
    const auto excess=std::abs(x)-knee;
    if(excess<=0)return x;
    return std::copysign(knee+span*excess/(span+excess),x);
}
inline float cue(float old,float added) noexcept {
    if(added==0 || !std::isfinite(old) || std::abs(old)>=1)return old;
    return old+std::clamp(added,-1.0f-old,1.0f-old);
}
inline void ramp(float& a,float b,float step) noexcept {a+=std::clamp(b-a,-step,step);}
inline float db(float decibels){return std::pow(10.f,decibels*.05f);}
}
void History::push(const float* l,const float* r,int n,int rate,int channel) noexcept {
    const auto req=request.load(std::memory_order_acquire);
    if(!uint32_t(req))return;
    if(req!=active){active=req;written=0;}
    const bool record=uint32_t(req)==recording;
    if(record)n=std::min(n,30*rate-int(written));
    if(n<=0)return;
    for(int i=0;i<n;++i){
        float a=clean(l[i]),b=clean(r[i]);
        if(channel)a=b=choose(a,b,channel);
        auto pair=std::bit_cast<uint32_t>(a)|(uint64_t(std::bit_cast<uint32_t>(b))<<32);
        ring[(written+i)%total].store(pair,std::memory_order_relaxed);
    }
    written+=n;
    if(written>=0xffffffffULL){configure(0);return;} // exceeds twelve hours at 96 kHz
    published.store((active&~0xffffffffULL)|written,std::memory_order_release);
}
std::vector<float> History::snapshot(int seconds,int rate)const {
    auto req=request.load(),reported=published.load(std::memory_order_acquire);
    const auto mode=uint32_t(req);
    if(!mode || uint32_t(reported>>32)!=uint32_t(req>>32) || !supported(rate))return {};
    const uint32_t end=uint32_t(reported);
    int count=std::min({int(std::min<uint32_t>(end,30U*rate)),seconds*rate,
                        (mode==recording?30:int(mode))*rate});
    if(count<=0)return {};
    std::vector<float> samples(size_t(count)*2);
    for(int i=0;i<count;++i){
        uint64_t v=ring[(uint64_t(end)-count+i)%total].load(std::memory_order_relaxed);
        samples[size_t(i)*2]=std::bit_cast<float>(uint32_t(v));
        samples[size_t(i)*2+1]=std::bit_cast<float>(uint32_t(v>>32));
    }
    if(req!=request.load() || uint64_t(uint32_t(published.load()))+maxFrames>uint64_t(end)-count+total)return {};
    return samples;
}
void Metrics::duration(uint64_t micros,int sampleRate,int n) noexcept {
    ++callbacks;
    lastUs.store(micros);
    if(micros>peakUs.load())peakUs.store(micros);
    totalUs.fetch_add(micros);
    if(sampleRate>0&&n>0&&micros*sampleRate>=uint64_t(n)*1000000)++misses;
}
Mixer::Mixer(int voicesAllowed):limit(std::clamp(voicesAllowed,1,MaxPads)){
    voices[0].prepare(44100);voices[1].prepare(48000);voices[2].prepare(96000);
    // Three quarter-frame offsets plus the original samples yield four
    // candidate peaks per interval. Coefficients are built off the audio path.
    for(int phase=0;phase<3;phase++){
        auto& kernel=interpolation[phase];
        double sum=0;
        for(int i=0;i<12;i++){
            double x=(i-5-(phase+1)*.25)*std::numbers::pi;
            double h=(std::sin(x)/x)*(.5+.5*std::cos(x/6));
            kernel[i]=float(h);sum+=h;
        }
        float bound=0;
        for(auto& h:kernel){h/=float(sum);bound+=std::abs(h);}
        reconstructionBound=std::max(reconstructionBound,bound);
    }
}
Mixer::~Mixer(){cleanup();}
void Mixer::resetVoices()noexcept {
    for(auto& s:slots)s.clear();
    effect={};
    if(voice)voice->reset();
    env=0;duck=1;hold=0;voiceMonitor=0;
    prior={};guardGain=1;metrics.guardGain=1;
    metrics.voice=0;metrics.count=0;metrics.preview=false;
    for(auto& t:metrics.tokens)t.store(0,std::memory_order_relaxed);
}
void Mixer::cleanup()noexcept {
    resetVoices();
    Command c;
    while(queue.pop(c))if(c.op==Op::Trigger)c.play.releaseClip();
    history.configure(0);sr=0;voice=nullptr;
    settings={};duckTarget=db(-settings.duckDb);
    metrics.left=0;metrics.right=0;metrics.a1=0;metrics.b1=0;metrics.rate=0;metrics.frames=0;
}
void Mixer::changeFlags(uint64_t set,uint64_t clear,bool invalidate)noexcept {
    auto s=status.load();
    for(;;){
        auto next=(s&~clear)|set;
        if(invalidate)next+=FlagMask+1;
        if(status.compare_exchange_weak(s,next))break;
    }
    if(invalidate){history.configure(0);silenceUntilReady=0;++voiceSerial;}
}
void Mixer::fail(Fault reason)noexcept {
    if(fault.exchange(reason)==NoFault)changeFlags(0,Online|Route|Live|Headphones,true);
}
bool Mixer::send(Command c)noexcept {return send(c,status.load());}
bool Mixer::send(Command c,uint64_t expectedState)noexcept {
    const auto flags=status.load();
    if(epoch(flags)!=epoch(expectedState)||!(flags&Online))return false;
    c.generation=epoch(flags);
    if(c.op==Op::SetVoice&&!c.voiceSerial)c.voiceSerial=voiceSerial.load();
    c.stop=stopRequest.load();
    if(c.op==Op::Trigger){
        if(!c.play.clip || (c.play.preview ? !(flags&Headphones) : (!has(flags,Route|Live)||(flags&Mute))))return false;
        c.play.clip->refs.fetch_add(1,std::memory_order_relaxed);
    }
    if(c.op==Op::SetVoice&&c.voice.id&&(!has(flags,Route|Live)||(flags&Mute)))return false;
    if(queue.push(c))return true;
    if(c.op==Op::Trigger)c.play.clip->refs.fetch_sub(1);
    if(c.op==Op::Release || c.op==Op::StopId || c.op==Op::StopGroup)stopSounds();
    ++metrics.overflows;
    return false;
}
void Mixer::fade(Slot& s)noexcept {
    if(!s.clip)return;
    if(s.paused){s.clear();return;}
    if(!s.release)s.release=releaseFrames;
}
void Mixer::trigger(const Play& p)noexcept {
    auto reject=[&](){auto discarded=p;discarded.releaseClip();++metrics.drops;};
    if(p.clip->rate!=sr||p.start<0||p.end>p.clip->frames()||p.end<=p.start){reject();return;}
    if(p.crossfade<0||p.crossfade>(p.end-p.start)/2||
       (p.crossfade&&(!p.loop||p.start<p.clip->headStart||
          p.start+p.crossfade>p.clip->headStart+int(p.clip->pcm.size()/2)))){reject();return;}
    if(p.clip->stream){
        const auto trimmed=p.stream?p.residentEnd:p.end;
        if(trimmed<p.start||trimmed>p.end||
           (trimmed>p.start&&(p.start<p.clip->headStart||trimmed>p.clip->headStart+int(p.clip->pcm.size()/2)))){
            reject();return;
        }
    }
    Slot* dest=p.preview?&slots[Preview]:nullptr;
    if(!p.preview){
        Slot* oldest=nullptr,*same=nullptr;
        int copies=0;
        for(int i=0;i<limit;i++){
            Slot& s=slots[i];
            if(!s.clip){if(!dest)dest=&s;continue;}
            if(p.token==s.token||(p.liveSend>0&&((p.group>0&&p.group==s.group)||
                (p.others==StopOthers&&p.id!=s.id))))fade(s);
            if(!s.clip){if(!dest)dest=&s;continue;}
            if(!oldest || s.order<oldest->order)oldest=&s;
            if(p.id==s.id){
                if(!same||s.order<same->order)same=&s;
                copies++;
            }
        }
        if(copies>=std::max(1,p.copies))dest=same;
        if(!dest)dest=oldest;
    }
    if(!dest){reject();return;}
    if(dest->clip){
        // Move the existing reference to a small tail pool, never allocate.
        fade(*dest);
        if(dest->clip){
            for(int i=Tails;i<int(slots.size());++i) if(!slots[i].clip){
                slots[i]=*dest;dest->clip=nullptr;dest->stream=nullptr;break;
            }
        }
        dest->clear();
    }
    *dest=Slot{};
    static_cast<Play&>(*dest)=p;
    const float monitor=p.gain*(p.preview?1:p.monitorSend);
    dest->gainLeft=monitor*(1-std::max(0.f,p.pan));
    dest->gainRight=monitor*(1+std::min(0.f,p.pan));
    dest->gain=p.gain*p.liveSend;
    if(p.crossfade){
        dest->fadeStep=1.f/std::max(1,p.crossfade-1);
        dest->fadeIn=std::min(p.fadeIn,p.end-p.start-p.crossfade);
        dest->fadeOut=0;
    }
    dest->pos=p.start;
    dest->order=++playingOrder;
}
void Mixer::consume(uint64_t state)noexcept {
    if(epoch(state)!=lastEpoch){resetVoices();lastEpoch=epoch(state);}
    const auto stop=stopRequest.load();
    if(stop!=lastStop){
        for(auto& s:slots)fade(s);
        lastStop=stop;
    }
    Command c;
    for(int i=0;i<64&&queue.pop(c);i++){
        if(c.generation!=lastEpoch){
            if(c.op==Op::Trigger)c.play.releaseClip();
            continue;
        }
        switch(c.op){
        case Op::Trigger:
            if(c.stop!=lastStop || (c.play.preview?!(state&Headphones):(!(state&Live)||(state&Mute)))){
                c.play.releaseClip();
            } else trigger(c.play);
            break;
        case Op::SetVoice:
            if(c.voiceSerial!=voiceSerial.load())break;
            if(!c.voice.id || (state&Live&&settings.channel)){
                effect=c.voice;
                voice->setNeuralLock(effect.lock);
                voice->setStudio(effect.studio,effect.formant);
                if(!effect.id)voice->reset();
                else voice->set(effect.id,effect.amount,effect.pitch,effect.tone,effect.room);
                auto serial=silenceUntilReady.load();
                if(serial<=c.voiceSerial)silenceUntilReady.compare_exchange_strong(serial,0);
            }
            break;
        case Op::SetOptions:
            if(settings.channel!=c.options.channel){
                if(effect.id>=21&&effect.lock)silenceUntilReady=voiceSerial.load();
                effect={};voice->reset();
            }
            settings=c.options;
            duckTarget=db(-settings.duckDb);
            break;
        case Op::Release:
        case Op::StopId:
        case Op::StopGroup:
        case Op::Pause:
            for(auto& s:slots)if(s.clip){
                if(c.op==Op::Release){if(s.token==c.id)fade(s);}
                else if(c.op==Op::StopId){if(s.id==c.id&&!s.preview)fade(s);}
                else if(c.op==Op::StopGroup){if(s.group==c.id&&c.id>0&&!s.preview)fade(s);}
                else if(s.id==c.id && !s.release && !s.preview)s.paused=!s.paused;
            }
            break;
        }
    }
}

bool Mixer::copy(Block& b)noexcept {
    if(b.frames<=0||b.frames>65536)return false;
    bool ok=b.inputs==outputs&&b.outputs==outputs&&b.frames<=maxFrames&&b.frames>=64&&supported(b.rate);
    int nr=std::clamp(b.inputs,0,capacity),nw=std::clamp(b.outputs,0,capacity);
    size_t bytes=size_t(b.frames)*sizeof(float);
    // Layouts with cross-plane aliases are copied through prepared scratch. The
    // normal separate-buffer case uses one linear scan and no scratch copies.
    uintptr_t lowRead=UINTPTR_MAX,lowWrite=UINTPTR_MAX,highRead=0,highWrite=0;
    bool equal=true;
    for(int p=0;p<std::max(nr,nw);p++){
        uintptr_t a=p<nr?reinterpret_cast<uintptr_t>(b.read[p]):0;
        uintptr_t o=p<nw?reinterpret_cast<uintptr_t>(b.write[p]):0;
        if(!a||!o||((a|o)&(alignof(float)-1)))ok=false;
        if(a!=o)equal=false;
        lowRead=std::min(lowRead,a);highRead=std::max(highRead,a);
        lowWrite=std::min(lowWrite,o);highWrite=std::max(highWrite,o);
    }
    if(equal)return ok;
    bool overlap=lowRead<highWrite+bytes && lowWrite<highRead+bytes && b.frames<=maxFrames&&nr<=outputs;
    if(overlap)for(int p=0;p<nr;p++)if(b.read[p])std::memcpy(aliasScratch[p].data(),b.read[p],bytes);
    for(int p=0;p<nw;p++){
        auto o=b.write[p];
        if(!o)continue;
        if(p>=nr||!b.read[p])std::memset(o,0,bytes);
        else if(overlap)std::memcpy(o,aliasScratch[p].data(),bytes);
        else if(o!=b.read[p])std::memmove(o,b.read[p],bytes);
    }
    return ok;
}

void Mixer::process(Block& b)noexcept {
    FpuGuard fpu;
    if(!copy(b)){
        fail(InvalidLayout);
        return;
    }
    metrics.rate=b.rate;
    metrics.frames=b.frames;
    if(sr&&sr!=b.rate)fail(FormatChanged);
    if(!sr){
        sr=b.rate;
        voice=&voices[sr==44100?0:sr==48000?1:2];
        releaseFrames=sr*3/1000;
        attack=1-std::exp(-1.f/(sr*.010f));decay=1-std::exp(-1.f/(sr*.180f));
        duckTarget=db(-settings.duckDb);
    }
    auto state=status.load();
    if(!enabled.load()||fault.load()!=NoFault||!(state&Online)){
        if(epoch(state)!=lastEpoch){resetVoices();lastEpoch=epoch(state);}
        if(state&Mute)for(int p=mic;p<mic+8;p++)std::memset(b.write[p],0,b.frames*sizeof(float));
        return;
    }
    consume(state);
    render(b,state);
}
float Mixer::interpolatedPeak(const float* plane,int frames,int channel,float peak)noexcept{
    const auto& previous=prior[channel];
    std::copy(previous.begin(),previous.end(),window.begin());
    for(int i=0;i<frames;++i)window[i+11]=clean(plane[i]);
    std::fill_n(window.begin()+frames+11,6,clean(plane[frames-1]));
    for(int i=0;i<frames+6;i++){
        float p0=0,p1=0,p2=0;
        for(int f=0;f<12;f++){
            float value=window[i+f];
            p0+=value*interpolation[0][f];
            p1+=value*interpolation[1][f];
            p2+=value*interpolation[2][f];
        }
        peak=std::max({peak,std::abs(p0),std::abs(p1),std::abs(p2)});
    }
    return peak;
}
void Mixer::protect(float* left,float* right,int frames,float& peak,bool active)noexcept{
    if(active){
        // Inspect the current callback before publishing it. The complete
        // stereo pair shares one gain. Never delay or scale a dry-only frame.
        constexpr float goal=.865f;
        float bound=peak;
        for(const auto& plane:prior)for(auto x:plane)bound=std::max(bound,std::abs(x));
        if(bound*reconstructionBound>goal){
            bound=interpolatedPeak(left,frames,0,peak);
            bound=interpolatedPeak(right,frames,1,bound);
        }
        float target=bound>goal?goal/bound:1.0f;
        guardGain=std::min(target,guardGain+float(frames)/(sr*.080f));
        if(guardGain<1){
            peak=0;
            for(int i=0;i<frames;++i){
                if(modified[i]){left[i]*=guardGain;right[i]*=guardGain;}
                peak=std::max({peak,std::abs(clean(left[i])),std::abs(clean(right[i]))});
            }
        }
    }else guardGain=1;
    metrics.guardGain=guardGain;
    for(int i=0;i<11;++i){
        prior[0][i]=clean(left[frames-11+i]);
        prior[1][i]=clean(right[frames-11+i]);
    }
}
void Mixer::render(Block& b,uint64_t state)noexcept {
    float *l=b.write[mic],*r=b.write[mic+1],*a=b.write[0],*z=b.write[1];
    const bool live=has(state,Live|Route)&&!(state&Mute);
    const bool phones=state&Headphones;
    const bool locked=live&&silenceUntilReady.load()!=0;
    const bool fx=live&&effect.id&&settings.channel&&!locked;
    const bool center=live&&settings.center&&settings.channel;
    const bool hear=live&&phones&&settings.listen&&settings.channel;
    const float step=1.f/releaseFrames;
    if((state&Route)&&!(state&Mute))history.push(l,r,b.frames,sr,settings.channel);
    float left=0,right=0,peak=0,local=0,ll=0,rr=0,lr=0;
    bool touched=false;

    // Compact the active set once per block. A playhead remains single-owner
    // even if it is heard at both destinations.
    std::array<Slot*,Tails+TailCount> playing{};
    int n=0;
    for(auto& s:slots)if(s.clip&&!s.paused)playing[n++]=&s;
    // The newest active muter owns the gate. Older muters resume in order
    // without pausing, restarting or reallocating any other playhead.
    auto latestMuter=[&]()noexcept{
        Slot* found=nullptr;
        for(int k=0;k<n;k++){
            auto* s=playing[k];
            if(!s->release&&!s->preview&&s->liveSend>0&&s->others==MuteOthers&&
               (!found||s->order>found->order))found=s;
        }
        return found;
    };
    auto* muter=latestMuter();
    for(int i=0;i<b.frames;i++){
        float x=clean(l[i]),y=clean(r[i]);
        left=std::max(left,std::abs(x));right=std::max(right,std::abs(y));
        ll+=x*x;rr+=y*y;lr+=x*y;
        float m=choose(x,y,settings.channel);
        if(locked)m=0;
        else if(fx)m=clean(voice->process(m));
        if(center||fx||locked)x=y=m;
        float detect=fx||center?std::abs(m):std::max(std::abs(x),std::abs(y));
        env+=(detect-env)*(detect>env?attack:decay);
        if(env>.025f)hold=sr*80/1000;
        else if(hold>0&&env<.017f)--hold;
        float target=hold?duckTarget:1.f;
        duck+=(target-duck)*(target<duck?attack:decay);

        float pl=0,pr=0,hl=0,hr=0,ql=0,qr=0;
        bool pad=false;
        if(muter&&!muter->clip)muter=latestMuter();
        const int solo=muter?muter->id:0;
        for(int k=0;k<n;){
            auto& s=*playing[k];
            float leftSample,rightSample;
            if(s.stream&&s.pos>=s.residentEnd){
                if(!s.stream->pull(leftSample,rightSample)){
                    if(s.pos==s.start&&!s.release&&!s.stream->failed()&&++s.waiting<sr/4){
                        ++k;continue;
                    }
                    ++metrics.drops;s.clear();playing[k]=playing[--n];continue;
                }
            }else{
                const float* sample=s.clip->pcm.data()+size_t(s.pos-s.clip->headStart)*2;
                leftSample=sample[0];rightSample=sample[1];
            }
            // The first crossfade frames are resident even for streamed pads.
            // Mix their contribution once, then skip the consumed head on wrap.
            if(s.crossfade&&s.end-s.pos<=s.crossfade){
                int j=s.crossfade-(s.end-s.pos);
                float t=s.crossfade==1?.5f:j*s.fadeStep;
                const float* head=s.clip->pcm.data()+size_t(s.start+j-s.clip->headStart)*2;
                leftSample+=(head[0]-leftSample)*t;
                rightSample+=(head[1]-rightSample)*t;
            }
            float gain=1;
            if(s.fadeIn&&s.firstPass&&s.pos-s.start<s.fadeIn)gain*=float(s.pos-s.start)/s.fadeIn;
            if(s.fadeOut&&s.end-s.pos<=s.fadeOut)gain*=float(s.end-1-s.pos)/s.fadeOut;
            if(s.release)gain*=float(s.release)/releaseFrames;
            if(!s.preview){
                const float targetGain=solo&&solo!=s.id?0.f:1.f;
                if(!s.started){s.started=true;s.gate=targetGain;}
                else if(s.gate!=targetGain)ramp(s.gate,targetGain,step);
                gain*=s.gate*(s.duck?duck:1.f);
            }
            float vl=leftSample*gain,vr=rightSample*gain;
            if(s.preview){ql+=vl*s.gainLeft;qr+=vr*s.gainRight;}
            else if(live){
                pl+=vl*s.gain;pr+=vr*s.gain;
                hl+=vl*s.gainLeft;hr+=vr*s.gainRight;
                pad|=s.gain>0&&gain>0;
            }
            ++s.pos;
            if(s.loop&&s.pos>=s.end){s.pos=s.start+s.crossfade;s.firstPass=!s.crossfade;}
            if((s.release&&!--s.release)||s.pos>=s.end){s.clear();playing[k]=playing[--n];}
            else ++k;
        }
        ramp(liveLevel,settings.live,step);
        ramp(monitorLevel,settings.monitor&&phones?settings.local:0,step);
        ramp(voiceMonitor,hear?settings.local:0,step);
        modified[i]=live&&(pad||center||fx||locked);
        if(modified[i]){
            touched=true;
            l[i]=limitMix(clean(x+pl*liveLevel));
            r[i]=limitMix(clean(y+pr*liveLevel));
        }
        if(phones){
            const auto sidetone=hear?m*voiceMonitor:0;
            a[i]=cue(a[i],clean(ql*settings.local+hl*monitorLevel+sidetone));
            z[i]=cue(z[i],clean(qr*settings.local+hr*monitorLevel+sidetone));
        }
        peak=std::max({peak,std::abs(clean(l[i])),std::abs(clean(r[i]))});
        local=std::max({local,std::abs(clean(a[i])),std::abs(clean(z[i]))});
    }
    if(state&Mute)for(int p=mic;p<mic+8;p++)std::memset(b.write[p],0,b.frames*sizeof(float));
    protect(l,r,b.frames,peak,touched);
    metrics.left=left;metrics.right=right;
    metrics.b1=(state&Mute)?0:peak;metrics.a1=local;
    metrics.correlation=ll>0&&rr>0?clean(lr/std::sqrt(ll*rr)):0;
    metrics.voice=fx?effect.id:0;
    int count=0;
    for(int i=0;i<=Preview;i++){
        auto& s=slots[i];
        if(s.clip&&!s.release){metrics.tokens[count++].store(s.token,std::memory_order_relaxed);}
    }
    metrics.tokens[count].store(0,std::memory_order_relaxed);
    bool preview=slots[Preview].clip&&!slots[Preview].release;
    metrics.preview=preview;metrics.count=count-(preview?1:0);
}
}
