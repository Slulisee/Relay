#include "Mixer.h"
#include <numbers>
#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#else
#include <chrono>
#endif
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
bool CapturePages::prepare(int seconds,int rate){
    if(seconds<1||seconds>31||!supported(rate)||(active&&active->rate!=rate))return false;
    if(!active){
        auto bank=std::make_shared<Bank>(rate);
        owner.store(bank);
        active=bank.get();
    }
    // Value-initialize every atomic cell and explicitly fault in every page.
    // A failed growth leaves the preceding published range intact.
    for(;prepared<seconds;++prepared){
        auto page=std::make_unique<Frame[]>(rate);
        for(int i=0;i<rate;i+=4096/sizeof(Frame))page[i].store(0,std::memory_order_relaxed);
        page[rate-1].store(0,std::memory_order_relaxed);
        active->pages[prepared]=std::move(page);
    }
    return true;
}
bool History::start(uint32_t seconds,int rate){
    if(seconds!=5&&seconds!=15&&seconds!=30&&seconds!=recording)return false;
    auto prior=request.load();
    if(!ring.prepare(seconds==recording?30:int(seconds)+1,rate))return false;
    // A simultaneous format or device fault must win over a pending request.
    return request.compare_exchange_strong(prior,((prior&~0xffffffffULL)+increment)|seconds);
}
void History::push(const float* l,const float* r,int n,int rate,int channel) noexcept {
    const auto req=request.load(std::memory_order_acquire);
    if(!uint32_t(req)||rate!=ring.writer().rate)return;
    if(req!=active){active=req;written=0;}
    const bool record=uint32_t(req)==recording;
    if(record)n=std::min(n,30*rate-int(written));
    if(n<=0)return;
    const int span=record?30:int(uint32_t(req))+1;
    ring.writer().visit(int(written%(span*rate)),n,span,[&](auto* dst,int amount){
        for(int i=0;i<amount;++i){
            float a=clean(*l++),b=clean(*r++);
            if(channel)a=b=choose(a,b,channel);
            auto pair=std::bit_cast<uint32_t>(a)|(uint64_t(std::bit_cast<uint32_t>(b))<<32);
            dst[i].store(pair,std::memory_order_relaxed);
        }
    });
    written+=n;
    if(written>=0xffffffffULL){cancel();return;} // exceeds twelve hours at 96 kHz
    published.store((active&~0xffffffffULL)|written,std::memory_order_release);
}
std::vector<float> History::snapshot(int seconds,int rate,uint64_t expected)const {
    auto req=request.load(),reported=published.load(std::memory_order_acquire);
    const auto mode=uint32_t(req);
    if(!mode||(expected&&req!=expected)||uint32_t(reported>>32)!=uint32_t(req>>32)||!supported(rate))return {};
    auto bank=ring.pin();
    if(!bank||bank->rate!=rate||req!=request.load())return {};
    const uint32_t end=uint32_t(reported);
    int count=std::min({int(std::min<uint32_t>(end,30U*rate)),seconds*rate,
                        (mode==recording?30:int(mode))*rate});
    if(count<=0)return {};
    std::vector<float> samples(size_t(count)*2);
    const int span=mode==recording?30:int(mode)+1,total=span*rate;
    auto dst=samples.data();
    bank->visit(int((end-count)%total),count,span,[&](const auto* src,int amount){
        for(int i=0;i<amount;++i){
            uint64_t v=src[i].load(std::memory_order_relaxed);
            *dst++=std::bit_cast<float>(uint32_t(v));
            *dst++=std::bit_cast<float>(uint32_t(v>>32));
        }
    });
    if(req!=request.load()||(mode!=recording&&
       uint64_t(uint32_t(published.load()))+maxFrames>uint64_t(end)-count+total))return {};
    return samples;
}
bool MixTake::start(int seconds,int rate){
    if(seconds<1||seconds>10||!supported(rate)||uint32_t(ticket()))return false;
    scrub();
    if(!samples.prepare(seconds,rate))return false;
    dirty=seconds*rate;
    const uint64_t tag=(ticket()&generationMask)+generation;
    requested.store(tag|(uint32_t(seconds)<<20)|uint32_t(rate),std::memory_order_release);
    return true;
}
void MixTake::scrub() noexcept {
    if(!dirty||uint32_t(ticket()))return;
    // Never called from process(). A late callback zeros its own small span
    // below if invalidation races this control-thread scrub.
    samples.writer().visit(0,dirty,10,[](auto* dst,int count){
        for(int i=0;i<count;++i)dst[i].store(0,std::memory_order_relaxed);
    });
    dirty=0;
}
void MixTake::cancel() noexcept {
    requested.fetch_and(generationMask,std::memory_order_acq_rel);
}
bool MixTake::finish(uint64_t expected) noexcept {
    const auto idle=expected&generationMask;
    return uint32_t(expected)&&requested.compare_exchange_strong(expected,idle,std::memory_order_acq_rel);
}
MixTake::View MixTake::view()const noexcept {
    const auto id=ticket();
    if(!uint32_t(id))return {};
    const auto active=published.load(std::memory_order_acquire);
    const int rate=int(id&0xfffff);
    const int frames=((active^id)&generationMask)?0:int(uint32_t(active));
    if(ticket()!=id)return {};
    return {id,rate,frames,rate*int(uint32_t(id)>>20)};
}
void MixTake::push(uint64_t id,const float* l,const float* r,int n,int rate,int channel) noexcept {
    if(!uint32_t(id)||ticket()!=id||rate!=int(id&0xfffff))return;
    if(current!=id){current=id;written=0;}
    n=std::min(n,rate*int(uint32_t(id)>>20)-written);
    if(n<=0)return;
    samples.writer().visit(written,n,10,[&](auto* dst,int count){
        for(int i=0;i<count;++i){
            float left=clean(*l++),right=clean(*r++);
            if(channel)left=right=choose(left,right,channel);
            auto bits=std::bit_cast<uint32_t>(left)|(uint64_t(std::bit_cast<uint32_t>(right))<<32);
            dst[i].store(bits,std::memory_order_relaxed);
        }
    });
    if(ticket()!=id){
        samples.writer().visit(written,n,10,[](auto* dst,int count){
            for(int i=0;i<count;++i)dst[i].store(0,std::memory_order_relaxed);
        });
        return;
    }
    written+=n;
    published.store((id&generationMask)|uint32_t(written),std::memory_order_release);
}
std::vector<float> MixTake::snapshot(View take)const {
    const auto now=view();
    if(!take.ticket||take.ticket!=now.ticket||take.rate!=now.rate||
       take.frames<now.rate||take.frames>now.frames)return {};
    auto bank=samples.pin();
    if(!bank||bank->rate!=take.rate||take.ticket!=ticket())return {};
    std::vector<float> out(size_t(take.frames)*2);
    auto dst=out.data();
    bank->visit(0,take.frames,10,[&](const auto* src,int amount){
        for(int i=0;i<amount;++i){
            const auto bits=src[i].load(std::memory_order_relaxed);
            *dst++=std::bit_cast<float>(uint32_t(bits));
            *dst++=std::bit_cast<float>(uint32_t(bits>>32));
        }
    });
    if(take.ticket!=ticket()){
        std::fill(out.begin(),out.end(),0.f);
        return {};
    }
    return out;
}
void Metrics::duration(uint64_t ticks,int sampleRate,int n,uint64_t frequency) noexcept {
    // Measure against the actual period before rounding wall time. The
    // normalized histogram's 200 and 350 bin edges are the budget cutoffs.
    const auto micros=uint64_t(std::ceil(double(ticks)*1000000.0/double(frequency)));
    timing.observe(micros);
    ++callbacks;
    lastUs.store(micros);
    if(micros>peakUs.load())peakUs.store(micros);
    totalUs.fetch_add(micros);
    if(sampleRate>0&&n>0){
        const double elapsed=double(ticks)*sampleRate,period=double(frequency)*n;
        if(elapsed>=period)++misses;
        timing.observePeriod(elapsed>period?1001u:unsigned(std::ceil(elapsed*1000.0/period)));
    }
}
Mixer::Session::Session(){
    voices[0].prepare(44100);voices[1].prepare(48000);voices[2].prepare(96000);
}
void Mixer::prepare(){
    if(!session)session=std::make_unique<Session>();
}
Mixer::Mixer(int voicesAllowed,bool optimized,Preparation when):optimize(optimized),
        deferred(when==Preparation::OnAttach),limit(std::clamp(voicesAllowed,1,MaxPads)){
    if(!deferred)prepare();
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
#include "Timeline.inl"
void Mixer::resetVoices()noexcept {
    for(auto& s:slots)s.clear();
    while(runningCount)finishTimeline(*running[--runningCount],false);
    effect={};
    if(voice)voice->reset();
    if(session)session->rack.reset();
    env=0;duck=1;hold=0;voiceMonitor=0;
    prior={};guardGain=1;metrics.guardGain=1;
    metrics.voice=0;metrics.count=0;metrics.preview=false;
    for(auto& t:metrics.tokens)t.store(0,std::memory_order_relaxed);
    publishItems();
}
void Mixer::cleanup()noexcept {
    resetVoices();
    ReleaseKey release;
    while(releases.pop(release)){}
    if(session)for(auto& t:session->timelines){t.discard(t.pending);t.owner=0;}
    Command c;
    while(queue.pop(c)){
        answerCue(c,CueRejected);
        if(c.op==Op::Trigger||c.op==Op::Seek||c.op==Op::Solo)c.play.releaseClip();
    }
    publishedCursor.store(queue.tail.load(std::memory_order_relaxed),std::memory_order_release);
    history.release();mix.release();phrase.release();sr=0;voice=nullptr;
    if(deferred)session.reset();
    settings={};duckTarget=db(-settings.duckDb);
    metrics.signal.publish(0,{});
    metrics.left=0;metrics.right=0;metrics.a1=0;metrics.b1=0;metrics.correlation=0;metrics.rate=0;metrics.frames=0;
}
void Mixer::invalidateSources()noexcept {
    mix.cancel();phrase.cancel();history.cancel();silenceUntilReady=0;++voiceSerial;
}
void Mixer::changeFlags(uint64_t set,uint64_t clear,bool invalidate)noexcept {
    auto s=status.load();
    const auto original=s;
    const bool detach=!set&&clear==FlagMask;
    bool reset;
    for(;;){
        auto next=(s&~clear)|set;
        reset=invalidate;
        // A fault can win the CAS after an unmute request began. Never
        // apply an old request to the new generation's mute latch.
        if(!detach&&s!=original&&(s&Mute))next=(next&~Live)|Mute;
        // Only armPads may enter this mode. Removing Route from a live
        // microphone must never promote an existing clip to a direct pad.
        if(!padsOnly(s)&&padsOnly(next)){
            next&=~Live;reset=true;
        }else if(padsOnly(s)&&(reset||!padsOnly(next))&&!detach){
            // End the pad session and latch silence in the SAME transition.
            // Only a subsequent unmute or a full detach can release the mic.
            next=(next&~Live)|Mute;reset=true;
        }
        if(reset)next+=FlagMask+1;
        if(status.compare_exchange_weak(s,next))break;
    }
    if(reset){invalidateSources();return;}
    if((set&Mute)||(clear&(Live|Online|Route)))mix.cancel();
    if((set&(Mute|Live))||(clear&(Headphones|Online|Route)))phrase.cancel();
}
void Mixer::fail(Fault reason)noexcept {
    if(fault.exchange(reason)==NoFault)changeFlags(0,Online|Route|Live|Headphones,true);
}
bool Mixer::unmute(uint64_t expected)noexcept {
    // A queued unmute must never release a newer emergency or route latch.
    if(!(expected&Online)||padsOnly(expected)||fault.load())return false;
    const auto disarmed=(expected&~(Mute|Live))+(FlagMask+1);
    if(!status.compare_exchange_strong(expected,disarmed))return false;
    invalidateSources();
    return true;
}
bool Mixer::arm(const Options& current)noexcept {
    auto expected=status.load();
    if(!has(expected,Online|Route)||expected&Mute||fault.load())return false;
    if(expected&Live)return true;
    // Disarm and mute discard queued commands, including a channel selection
    // accepted since the last block. Re-publish the latest settings in this
    // generation before opening Live. They must fit in one consume() pass.
    if(queue.pending()>=commandBudget)return false;
    Command options;options.op=Op::SetOptions;options.options=current;
    if(!send(options,expected))return false;
    return status.compare_exchange_strong(expected,expected|Live);
}
bool Mixer::armPads(const Options& current)noexcept {
    auto expected=status.load();
    if((expected&FlagMask)!=(Online|Headphones)||fault.load()||!enabled.load()||
       queue.pending()>=commandBudget)return false;
    // The control owner is the only queue producer. The new epoch retires
    // every old cue and effect before any fresh pad command can be issued.
    auto armed=(expected|Live)+(FlagMask+1);
    if(!status.compare_exchange_strong(expected,armed))return false;
    invalidateSources();
    Command options;options.op=Op::SetOptions;options.options=current;
    if(send(options,armed)&&!fault.load()&&status.load()==armed)return true;
    // Fail closed without overwriting a concurrent fault or a full detach.
    const auto muted=((armed&~Live)|Mute)+(FlagMask+1);
    if(status.compare_exchange_strong(armed,muted))invalidateSources();
    return false;
}
static bool triggerAllowed(const Command& c,uint64_t state)noexcept {
    if(c.play.preview)return !c.directPad&&(state&Headphones);
    return c.directPad?padsOnly(state):has(state,Route|Live)&&!(state&Mute);
}
bool Mixer::send(Command c)noexcept {return send(c,status.load());}
uint64_t Mixer::cueClock()noexcept {
#ifdef _WIN32
    LARGE_INTEGER tick{};
    return QueryPerformanceCounter(&tick)?uint64_t(tick.QuadPart):UINT64_MAX;
#else
    return uint64_t(std::chrono::steady_clock::now().time_since_epoch().count());
#endif
}
Mixer::CueState Mixer::cueState(uint64_t order)const noexcept {
    const auto value=cueReplies[order%cueReplies.size()].load(std::memory_order_acquire);
    return order && (value>>2)==order ? CueState(value&3u) : CueRejected;
}
uint64_t Mixer::cueTime(uint64_t order,int& takeOffset)const noexcept {
    takeOffset=-1;
    if(cueState(order)!=CueStarted)return 0;
    const auto& stamp=cueStamps[order%cueStamps.size()];
    const auto when=stamp.rendered.load(std::memory_order_acquire);
    const auto offset=stamp.takeOffset.load(std::memory_order_acquire);
    if(cueState(order)!=CueStarted)return 0;
    takeOffset=offset;
    return when;
}
unsigned Mixer::cueResult(uint64_t order)const noexcept {
    const auto decision=cueState(order);
    if(decision!=CueStarted)return decision;
    // Read one coherent publication. A racing update means retry, never
    // "finished". Full order disambiguates two presses of the same pad.
    constexpr auto relaxed=std::memory_order_relaxed;
    const auto version=publication.load(std::memory_order_acquire);
    if(version&1)return CuePending;
    bool active=false;
    const int count=itemCount.load(relaxed);
    for(int i=0;i<count;i++)if(published[i].order.load(relaxed)==order){active=true;break;}
    std::atomic_thread_fence(std::memory_order_acquire);
    if(version!=publication.load(relaxed))return CuePending;
    return active?unsigned(CueStarted):4u; // admitted but already finished
}
void Mixer::answerCue(const Command& c,unsigned state)noexcept {
    if(c.cueDeadline)finishCue(c.play.order,state);
}
void Mixer::finishCue(uint64_t order,unsigned state)noexcept {
    auto pending=order<<2;
    cueReplies[order%cueReplies.size()].compare_exchange_strong(pending,(order<<2)|state,std::memory_order_release);
}
bool Mixer::send(Command c,uint64_t expectedState,uint64_t* receipt)noexcept {
    if(receipt)*receipt=0;
    if(c.cueDeadline&&(c.op!=Op::Trigger||c.play.preview))return false;
    const auto flags=status.load();
    if(c.op==Op::BeginSchedule||epoch(flags)!=epoch(expectedState)||!(flags&Online))return false;
    if(c.directPad&&c.op!=Op::Trigger)return false;
    if(padsOnly(flags)&&(c.op==Op::Solo||c.op==Op::SceneRamp))return false;
    c.generation=epoch(flags);
    if(c.op==Op::Release||c.op==Op::StopId||c.op==Op::StopGroup){
        const ReleaseKey release{c.generation,c.op,c.id};
        // Cancel only earlier triggers. This bounded scan runs on the control
        // owner. The audio consumer retains sole responsibility for the refs.
        queue.cancelIf([&](const Command& queued){
            if(queued.generation!=c.generation)return false;
            if(queued.op==Op::Trigger)return release.matches(queued.play);
            return queued.op==Op::Solo&&c.op==Op::Release&&queued.play.token==c.id;
        });
        if(session)for(auto& t:session->timelines){
            if(t.owner.load(std::memory_order_acquire)<=0||t.generation!=c.generation)continue;
            uint64_t skip=0;
            for(int i=0;i<t.count;++i){
                const auto& e=t.events[i];
                if(e.op==Op::Trigger&&release.matches(e.play))skip|=uint64_t(1)<<i;
            }
            if(skip)t.skip.fetch_or(skip,std::memory_order_release);
        }
        if(releases.push(release))return true;
        stopSounds();++metrics.overflows;return false;
    }
    if(c.op==Op::SetVoice&&!c.voice.id){
        // Clean must fit even when several blocks of ordinary work are queued.
        // Production reserves its serial during VOICE dispatch. A direct mixer
        // caller can also request Clean without first reserving a serial.
        if(c.adjustVoice)return false;
        const auto serial=c.voiceSerial?c.voiceSerial:++voiceSerial;
        if(serial!=voiceSerial.load())return false;
        cleanRequest.store(serial);
        return true;
    }
    if(c.op==Op::SetVoice&&!c.voiceSerial)c.voiceSerial=voiceSerial.load();
    c.stop=stopRequest.load();
    if(c.op==Op::Trigger){
        if(!c.play.clip||!triggerAllowed(c,flags))return false;
        c.play.clip->refs.fetch_add(1,std::memory_order_relaxed);
    }
    if(c.op==Op::SetVoice&&c.voice.id&&(!has(flags,Route|Live)||(flags&Mute)))return false;
    // Reserve identity at enqueue, including for a private solo. A same-tick
    // ramp can bind to this exact instance before its first published block.
    if(c.op==Op::Trigger||c.op==Op::Solo)c.play.order=++triggerOrder;
    if(c.cueDeadline)cueReplies[c.play.order%cueReplies.size()].store(c.play.order<<2,std::memory_order_release);
    if(queue.push(c)){
        if(receipt&&c.cueDeadline)*receipt=c.play.order;
        return true;
    }
    answerCue(c,CueRejected);
    if(c.op==Op::Trigger)c.play.clip->refs.fetch_sub(1);
    ++metrics.overflows;
    return false;
}
void Mixer::fade(Slot& s)noexcept {
    if(!s.clip)return;
    if(s.paused||!s.started){s.clear();return;}
    s.stopRamp();
    if(!s.release)s.release=releaseFrames;
}
bool Mixer::trigger(const Play& p,int schedule)noexcept {
    auto reject=[&](){auto discarded=p;discarded.releaseClip();++metrics.drops;};
    if(p.clip->rate!=sr||p.start<0||p.end>p.clip->frames()||p.end<=p.start){reject();return false;}
    if(p.crossfade<0||p.crossfade>(p.end-p.start)/2||
       (p.crossfade&&(!p.loop||p.start<p.clip->headStart||
          p.start+p.crossfade>p.clip->headStart+int(p.clip->pcm.size()/2)))){reject();return false;}
    if(p.clip->stream){
        const auto trimmed=p.stream?p.residentEnd:p.end;
        if(trimmed<p.start||trimmed>p.end||
           (trimmed>p.start&&(p.start<p.clip->headStart||trimmed>p.clip->headStart+int(p.clip->pcm.size()/2)))){
            reject();return false;
        }
    }
    Slot* dest=p.preview?&slots[Preview]:nullptr;
    if(!p.preview){
        Slot* victim=nullptr,*same=nullptr;
        // Last-block contribution, before the master level. A paused or
        // silent sound should be replaced before an audible sound.
        auto quiet=[](const Slot& s) noexcept {
            return s.paused||s.recentPeak*std::max({s.gain,s.gainLeft,s.gainRight})<=.00316228f;
        };
        auto prefer=[&](const Slot& a,const Slot& b) noexcept {
            if(bool(a.release)!=bool(b.release))return a.release!=0;
            if(quiet(a)!=quiet(b))return quiet(a);
            if(a.priority!=b.priority)return a.priority<b.priority;
            return a.arrival<b.arrival;
        };
        int copies=0;
        for(int i=0;i<limit;i++){
            Slot& s=slots[i];
            if(!s.clip){if(!dest)dest=&s;continue;}
            if(p.token==s.token||(p.liveSend>0&&((p.group>0&&p.group==s.group)||
                (p.others==StopOthers&&p.id!=s.id))))fade(s);
            if(!s.clip){if(!dest)dest=&s;continue;}
            // Explicit release, group exclusion or a matching pad's own copy
            // limit can end a protected sound. Automatic steals cannot.
            if((s.release||(!s.protect&&s.priority<=p.priority))&&
               (!victim||prefer(s,*victim)))victim=&s;
            if(p.id==s.id&&!s.release){
                if(!same||s.arrival<same->arrival)same=&s;
                copies++;
            }
        }
        if(copies>=std::max(1,p.copies))dest=same;
        if(!dest)dest=victim;
    }
    if(!dest){++metrics.rejected;reject();return false;}
    if(dest->clip){
        // Move the existing reference to a small tail pool, never allocate.
        // Never hard-cut a sounding live voice on a burst of steals.
        if(!dest->preview&&dest->started&&!dest->paused&&
           std::none_of(slots.begin()+Tails,slots.end(),[](const Slot& s){return !s.clip;})){
            ++metrics.rejected;reject();return false;
        }
        if(!dest->preview&&!dest->started)dest->clear();
        else fade(*dest);
        if(dest->clip){
            for(int i=Tails;i<int(slots.size());++i) if(!slots[i].clip){
                slots[i]=*dest;dest->clip=nullptr;dest->stream=nullptr;break;
            }
        }
        dest->clear();
    }
    *dest=Slot{};
    static_cast<Play&>(*dest)=p;
    dest->sourceGain=p.gain;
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
    dest->schedule=schedule;dest->arrival=++arrivalOrder;
    return true;
}
void Mixer::publishItems()noexcept {
    constexpr auto relaxed=std::memory_order_relaxed;
    publication.fetch_add(1,std::memory_order_acq_rel);
    int n=0;
    for(int i=0;i<=Preview;i++){
        const auto& s=slots[i];
        if(!s.clip||s.release)continue;
        auto& dst=published[n++];
        dst.order.store(s.order,relaxed);dst.clip.store(s.clip,relaxed);
        dst.token.store(s.token,relaxed);dst.id.store(s.id,relaxed);
        dst.start.store(s.start,relaxed);dst.end.store(s.end,relaxed);
        dst.pos.store(s.pos,relaxed);dst.residentEnd.store(s.residentEnd,relaxed);
        dst.flags.store((s.paused?ItemPaused:0)|(s.loop?ItemLoop:0)|(s.preview?ItemPreview:0)|
            (s.solo?ItemSolo:0)|(s.fadeLeft?ItemFading:0),relaxed);
        dst.fadeLeft.store(s.fadeLeft,relaxed);dst.level.store(s.targetLevel,relaxed);
    }
    itemCount.store(n,relaxed);
    publication.fetch_add(1,std::memory_order_release);
    publishedCursor.store(queue.tail.load(relaxed),std::memory_order_release);
}
bool Mixer::readItem(int index,TransportItem& dst)const noexcept {
    if(index<0||index>=Tails)return false;
    const auto& s=published[index];
    constexpr auto relaxed=std::memory_order_relaxed;
    for(int attempt=0;attempt<128;attempt++){
        const auto before=publication.load(std::memory_order_acquire);
        if(before&1)continue;
        if(index>=itemCount.load(relaxed))return false;
        dst.token=s.token.load(relaxed);dst.order=s.order.load(relaxed);
        dst.clip=s.clip.load(relaxed);dst.id=s.id.load(relaxed);dst.start=s.start.load(relaxed);
        dst.end=s.end.load(relaxed);dst.pos=s.pos.load(relaxed);dst.residentEnd=s.residentEnd.load(relaxed);
        dst.flags=s.flags.load(relaxed);dst.fadeLeft=s.fadeLeft.load(relaxed);dst.level=s.level.load(relaxed);
        std::atomic_thread_fence(std::memory_order_acquire);
        if(before==publication.load(relaxed))return dst.token>0;
    }
    return false;
}
bool Mixer::findItem(int token,TransportItem& item)const noexcept {
    for(int i=0;readItem(i,item);++i)if(item.token==token)return true;
    return false;
}
bool Mixer::levelTarget(int token,TransportItem& item)const noexcept {
    // Include commands already consumed by the current block but not yet
    // published. Only this producer overwrites ring cells. No audio pointers
    // are followed. A new play with a reused token takes precedence.
    const unsigned from=publishedCursor.load(std::memory_order_acquire);
    const unsigned head=queue.head.load(std::memory_order_relaxed);
    const unsigned count=std::min(head-from,unsigned(queue.data.size()));
    for(unsigned i=0;i<count;++i){
        const auto index=(head-1-i)&(queue.data.size()-1);
        const auto& c=queue.data[index];
        if((c.op==Op::Trigger||c.op==Op::Solo)&&c.play.token==token){
            if(queue.canceled[index].load(std::memory_order_acquire)||
               c.generation!=epoch(status.load())||c.stop!=stopRequest.load())return false;
            item={};item.token=token;item.order=c.play.order;return true;
        }
    }
    return findItem(token,item);
}
void Mixer::transport(Command& c,uint64_t state)noexcept {
    if(c.op==Op::SceneRamp){
        // Only the isolated, single-scene renderer sends this command. Resolve
        // after any preceding starts at the same tick, before any later ones.
        for(int i=0;i<Preview;++i){
            auto& s=slots[i];
            if(s.clip&&!s.release&&!s.fadeLeft&&s.id==c.id)s.setLevel(c.itemLevel,c.itemValue);
        }
        return;
    }
    // A replacement or release can win between the control-thread snapshot
    // and this block. Only the original instance may receive an operation.
    for(int i=0;i<=Preview;i++){
        auto& s=slots[i];
        if(!s.clip||s.release||s.token!=c.id||s.order!=c.itemOrder)continue;
        if(s.fadeLeft)break;
        if(c.op==Op::Level||c.op==Op::Ramp){
            s.setLevel(c.itemLevel,c.op==Op::Ramp?c.itemValue:0);return;
        }
        if(c.op==Op::SetPaused){
            if(s.paused&&!c.itemValue)s.seekAttack=releaseFrames;
            s.paused=c.itemValue!=0;return;
        }
        if(c.op==Op::Fade){
            s.stopRamp();
            if(s.paused)s.clear();
            else s.fadeLength=s.fadeLeft=std::max(1,c.itemValue);
            return;
        }
        if(c.itemValue<s.start||c.itemValue>=s.end||bool(c.play.stream)!=bool(s.stream))break;
        if(c.op==Op::Solo){
            if(s.preview||!(state&Headphones)||!(state&Live)||(state&Mute))break;
            Play cue=static_cast<const Play&>(s);
            cue.clip->refs.fetch_add(1,std::memory_order_relaxed);
            cue.stream=c.play.stream;cue.token=c.play.token;cue.order=c.play.order;cue.preview=true;
            cue.gain=s.sourceGain;cue.liveSend=1;cue.monitorSend=1;cue.others=Mix;cue.group=0;
            trigger(cue);
            auto& local=slots[Preview];
            if(local.clip&&local.token==cue.token){
                local.solo=true;local.pos=c.itemValue;local.seekAttack=releaseFrames;
                local.level=local.targetLevel=s.targetLevel;
                if(s.rampLeft){
                    local.level=s.level;local.rampLeft=s.rampLeft;local.rampSlope=s.rampSlope;
                }
            }
            return;
        }
        // Keep the old playhead for a short release while ramping in the new
        // position. The tail owns the original stream, never the replacement.
        if(!s.paused){
            for(int j=Tails;j<int(slots.size());++j)if(!slots[j].clip){
                auto& tail=slots[j];tail=s;
                tail.clip->refs.fetch_add(1,std::memory_order_relaxed);
                s.stream=nullptr;fade(tail);break;
            }
        }
        if(s.stream)s.stream->release();
        s.stream=c.play.stream;s.pos=c.itemValue;s.waiting=0;s.firstPass=true;s.streamPrimed=false;
        s.seekAttack=releaseFrames;
        return;
    }
    if(c.play.stream)c.play.stream->release();
}
// Invalid blocks do not call consume(). Retire stale commands there too,
// so a failed route cannot pin a complete plan indefinitely. A marker was
// admitted only in the first commandBudget entries. Leave new work untouched.
void Mixer::discardStale(uint64_t state)noexcept {
    const auto n=std::min(commandBudget,queue.pending());
    for(unsigned i=0;i<n;++i){
        const auto index=queue.tail.load(std::memory_order_relaxed)&(queue.data.size()-1);
        if(queue.data[index].generation>=epoch(state))break;
        Command c;
        if(!queue.pop(c))break;
        answerCue(c,CueRejected);
        if(c.op==Op::BeginSchedule)finishTimeline(session->timelines[c.id],false);
        if(c.op==Op::Trigger||c.op==Op::Seek||c.op==Op::Solo)c.play.releaseClip();
    }
}
void Mixer::consume(uint64_t state)noexcept {
    auto& rack=session->rack;
    if(epoch(state)!=lastEpoch){
        resetVoices();lastEpoch=epoch(state);
        awaitingPadOptions=padsOnly(state);
        if(awaitingPadOptions){
            settings={};settings.live=settings.local=0;
            liveLevel=monitorLevel=0;
        }
    }
    // Freeze the ordinary batch before sampling emergency state. A fresh
    // press published during this pass cannot overtake the preceding release.
    const unsigned ordinary=std::min(commandBudget,queue.pending());
    const unsigned pendingReleases=std::min(releaseBudget,releases.pending());
    // A previous callback snapshot must never consume a fresh generation.
    if(epoch(status.load())!=lastEpoch)return;
    const auto clean=cleanRequest.load();
    if(clean>appliedVoiceSerial){
        // A newer selection may have reached the previous consume pass after
        // it sampled cleanRequest. Never undo that selection or a newer lock.
        appliedVoiceSerial=clean;
        effect={};voice->reset();rack.reset();
        auto locked=silenceUntilReady.load();
        if(locked&&locked<=clean)silenceUntilReady.compare_exchange_strong(locked,0);
    }
    const auto stop=stopRequest.load();
    if(stop!=lastStop){
        for(auto& s:slots)fade(s);
        lastStop=stop;
    }
    ReleaseKey release;
    for(unsigned i=0;i<pendingReleases&&releases.pop(release);++i){
        if(release.generation!=lastEpoch)continue;
        for(auto& s:slots)if(s.clip&&release.matches(s))fade(s);
    }
    if(runningCount)advanceTimelines(0,state);
    Command c;
    bool canceled;
    for(unsigned i=0;i<ordinary&&queue.pop(c,&canceled);i++){
        if(c.op==Op::BeginSchedule){
            auto& t=session->timelines[c.id];
            if(canceled||c.generation!=lastEpoch||c.stop!=lastStop||t.canceled.load()||
               !has(state,Route|Live)||(state&Mute))finishTimeline(t,false);
            else {running[runningCount++]=&t;fire(t,0);}
            continue;
        }
        if(canceled||c.generation!=lastEpoch){
            answerCue(c,CueRejected);
            if(c.op==Op::Trigger||c.op==Op::Seek||c.op==Op::Solo)c.play.releaseClip();
            continue;
        }
        switch(c.op){
        case Op::Trigger:
            if(c.stop!=lastStop||!triggerAllowed(c,state)){
                answerCue(c,CueRejected);
                c.play.releaseClip();
            }else if(c.cueDeadline&&cueClock()>c.cueDeadline){
                answerCue(c,CueExpired);
                c.play.releaseClip();
            }else{
                const bool started=trigger(c.play);
                if(!started)answerCue(c,CueRejected);
                else if(c.cueDeadline)startedCues[startedCount++]=c.play.order;
            }
            break;
        case Op::SetVoice:
            if(c.voiceSerial!=voiceSerial.load())break;
            if(c.adjustVoice&&(effect.id!=c.voice.id||silenceUntilReady.load()))break;
            if(has(state,Live|Route)&&!(state&Mute)&&settings.channel){
                // A failed selection can freeze the previous rack and packets.
                // A retry can reuse the same ID. The worker's global status may
                // already say ready, so use the audio client's own pause latch.
                const bool resume=!c.adjustVoice&&(silenceUntilReady.load()||voice->neuralResetNeeded());
                rack.set(c.voice.rack,sr,resume||c.voice.id!=effect.id||c.voice.lock!=effect.lock);
                effect=c.voice;
                voice->setNeuralLock(effect.lock);
                voice->setStudio(effect.studio,effect.formant);
                if(effect.id==25)voice->reset();
                else {
                    if(resume)voice->reset();
                    voice->set(effect.id,effect.amount,effect.pitch,effect.tone,effect.room,!c.adjustVoice);
                }
                if(c.adjustVoice)break;
                appliedVoiceSerial=c.voiceSerial;
                auto serial=silenceUntilReady.load();
                if(serial<=c.voiceSerial)silenceUntilReady.compare_exchange_strong(serial,0);
            }
            break;
        case Op::SetOptions:
            if(settings.channel!=c.options.channel){
                if(effect.id>=21&&effect.id<=24&&effect.lock)silenceUntilReady=voiceSerial.load();
                effect={};voice->reset();rack.reset();
            }
            settings=c.options;
            if(awaitingPadOptions){
                // Do not ramp from pre-transition gains on the first press.
                liveLevel=settings.live;
                monitorLevel=settings.monitor?settings.local:0;
                awaitingPadOptions=false;
            }
            duckTarget=db(-settings.duckDb);
            break;
        case Op::Level:
        case Op::Ramp:
        case Op::SceneRamp:
        case Op::Fade:
        case Op::SetPaused:
        case Op::Seek:
        case Op::Solo:
            if(c.stop!=lastStop){if(c.play.stream)c.play.stream->release();}
            else transport(c,state);
            break;
        case Op::Pause:
            for(auto& s:slots)if(s.clip&&s.id==c.id&&!s.release&&!s.preview&&!s.fadeLeft)s.paused=!s.paused;
            break;
        case Op::BeginSchedule:break; // marker handled above, even on cancellation
        case Op::Release:case Op::StopId:case Op::StopGroup:break; // dedicated queue
        }
    }
}

namespace {
// The host supplies storage for each declared span. Never probe arbitrary
// memory from the callback. Reject null, misaligned and wrapping spans.
inline bool planeAddress(uintptr_t a,size_t bytes)noexcept {
    return a>=65536&&a<=UINTPTR_MAX-bytes&&!(a&(alignof(float)-1));
}
inline bool b1Plane(int p)noexcept{return p>=mic&&p<mic+8;}
inline bool stereoPlane(int p)noexcept{return p<2||p==mic||p==mic+1;}
// The Windows adapter sends its unused virtual planes to identical sinks.
// Only an exact duplicate dry transfer in the same mute domain can share one.
bool sharedSink(const Block& b,int p,int q)noexcept {
    return !stereoPlane(p)&&!stereoPlane(q)&&b1Plane(p)==b1Plane(q)&&
           b.write[p]==b.write[q]&&b.read[p]==b.read[q];
}
bool checkOutputs(const Block& b,size_t bytes,bool silence=false)noexcept {
    // Called only for out-of-order or invalid destinations. Adjacent spans in
    // address order cover every shared sample and bound the work of clearing
    // a bad block to one span per plane, even when all outputs coincide.
    struct Span{uintptr_t start;int plane;};
    std::array<Span,capacity> spans;
    int count=0;
    for(int i=0;i<std::min(b.outputs,capacity);++i){
        const auto start=reinterpret_cast<uintptr_t>(b.write[i]);
        if(planeAddress(start,bytes))spans[count++]={start,i};
    }
    std::sort(spans.begin(),spans.begin()+count,[](Span a,Span d){return a.start<d.start;});
    bool ok=true;
    for(int i=1;i<count;++i){
        auto [a,p]=spans[i-1];auto [d,q]=spans[i];
        if(d-a>=bytes||(p<b.inputs&&q<b.inputs&&sharedSink(b,p,q)))continue;
        if(!silence)return false;
        std::memset(b.write[q],0,bytes-(d-a));ok=false;
    }
    return ok;
}

// Unsupported blocks never enter the graph. Salvage identifiable dry spans
// using the preallocated alias scratch, including an exact plane permutation
// larger than the normal block. For shifted aliases, copy pages in the safe
// direction. When both directions are required, silence unsafe dependencies.
template<class Scratch>
void dryFallback(const Block& b,Scratch& scratch,size_t bytes)noexcept {
    const int nw=std::clamp(b.outputs,0,capacity),nr=std::clamp(b.inputs,0,nw);
    static_assert(capacity==2*outputs);
    const int page=nr>outputs?maxFrames/2:maxFrames;
    auto storage=[&](int p){return scratch[p%outputs].data()+(p/outputs)*page;};
    std::array<bool,capacity> read{},write{},backward{},forward{};
    int direction=0;
    for(int p=0;p<nw;++p){
        write[p]=planeAddress(reinterpret_cast<uintptr_t>(b.write[p]),bytes);
        const auto src=p<nr?reinterpret_cast<uintptr_t>(b.read[p]):0;
        read[p]=write[p]&&planeAddress(src,bytes);
        if(read[p]&&b.frames>page)for(int q=0;q<nw;++q){
            const auto dst=reinterpret_cast<uintptr_t>(b.write[q]);
            if(dst!=src&&planeAddress(dst,bytes)&&dst<src+bytes&&src<dst+bytes){
                if(dst>src)backward[p]=true;
                else forward[p]=true;
            }
        }
        direction+=int(backward[p])-int(forward[p]);
    }
    for(int p=0;p<nw;++p)if(direction>0?forward[p]:backward[p])read[p]=false;
    for(int done=0;done<b.frames;done+=page){
        const int frames=std::min(page,b.frames-done),start=direction>0?b.frames-done-frames:done;
        const size_t count=size_t(frames)*sizeof(float);
        for(int p=0;p<nw;++p)if(read[p])std::memcpy(storage(p),b.read[p]+start,count);
        for(int p=0;p<nw;++p)if(write[p]){
            if(read[p])std::memcpy(b.write[p]+start,storage(p),count);
            else std::memset(b.write[p]+start,0,count);
        }
    }
    checkOutputs(b,bytes,true);
}
}

bool Mixer::copy(Block& b,int minimum)noexcept {
    auto& aliasScratch=session->aliasScratch;
    if(b.frames<=0||b.frames>65536)return false;
    const size_t bytes=size_t(b.frames)*sizeof(float);
    bool ok=b.inputs==outputs&&b.outputs==outputs&&b.frames<=maxFrames&&b.frames>=minimum&&supported(b.rate);
    // Read/write aliasing is safe with a snapshot. Write/write aliasing can
    // turn a private A1 addition into B1 audio, even for in-place blocks.
    uintptr_t lowRead=UINTPTR_MAX,lowWrite=UINTPTR_MAX,highRead=0,highWrite=0;
    bool equal=true,ordered=true;
    if(ok)for(int p=0;p<outputs;++p){
        auto a=reinterpret_cast<uintptr_t>(b.read[p]),o=reinterpret_cast<uintptr_t>(b.write[p]);
        if(!planeAddress(a,bytes)||!planeAddress(o,bytes)){ok=false;break;}
        equal&=a==o;
        ordered&=o>=highWrite+bytes;
        lowRead=std::min(lowRead,a);highRead=std::max(highRead,a);
        lowWrite=std::min(lowWrite,o);highWrite=std::max(highWrite,o);
    }
    if(!ok||(!ordered&&!checkOutputs(b,bytes))){
        dryFallback(b,aliasScratch,bytes);
        return false;
    }
    if(equal)return true;
    const bool overlap=lowRead<highWrite+bytes&&lowWrite<highRead+bytes;
    if(overlap)for(int p=0;p<outputs;++p)std::memcpy(aliasScratch[p].data(),b.read[p],bytes);
    for(int p=0;p<outputs;++p)
        std::memcpy(b.write[p],overlap?aliasScratch[p].data():b.read[p],bytes);
    return true;
}

void Mixer::processImpl(Block& b,int minimum)noexcept {
    FpuGuard fpu;
    const auto take=mix.ticket();
    const auto rehearsal=phrase.ticket();
    if(!session||!copy(b,minimum)){
        fail(InvalidLayout);
        if(runningCount)resetVoices();
        if(session)discardStale(status.load());
        // A fault elsewhere must not lift app mute on a known OUT map.
        // Never guess B1 indices when the host changes the output count.
        if((status.load()&Mute)&&b.outputs==outputs&&b.frames>0&&b.frames<=65536){
            const size_t bytes=size_t(b.frames)*sizeof(float);
            for(int p=mic;p<mic+8;++p)
                if(planeAddress(reinterpret_cast<uintptr_t>(b.write[p]),bytes))std::memset(b.write[p],0,bytes);
        }
        return;
    }
    metrics.rate=b.rate;
    metrics.frames=b.frames;
    if(sr&&sr!=b.rate)fail(FormatChanged);
    if(!sr){
        sr=b.rate;
        voice=&session->voices[sr==44100?0:sr==48000?1:2];
        releaseFrames=sr*3/1000;
        attack=1-std::exp(-1.f/(sr*.010f));decay=1-std::exp(-1.f/(sr*.180f));
        duckTarget=db(-settings.duckDb);
    }
    const auto state=status.load();
    const auto bytes=size_t(b.frames)*sizeof(float);
    auto silenceB1=[&]()noexcept {
        for(int p=mic;p<mic+8;p++)std::memset(b.write[p],0,bytes);
    };
    // The OUT insert can still contain speech even when the last control
    // read reported a muted strip. Clear the complete bus before any DSP.
    if(padsOnly(state))silenceB1();
    if(!enabled.load()||fault.load()!=NoFault||!(state&Online)){
        if(epoch(state)!=lastEpoch){resetVoices();lastEpoch=epoch(state);awaitingPadOptions=padsOnly(state);}
        discardStale(state);
        if(state&Mute)silenceB1();
        return;
    }
    consume(state);
    if(uint32_t(rehearsal)&&has(state,Online|Route|Headphones)&&!(state&(Mute|Live))&&state==status.load())
        phrase.push(rehearsal,b.write[mic],b.write[mic+1],b.frames,b.rate,phraseChannel.load());
    // copy() has finished with the alias scratch. Preserve A1 program audio
    // in case a mute or a pads-only transition arrives during this block.
    if(state&Headphones)for(int p=0;p<2;p++)
        std::memcpy(session->aliasScratch[p].data(),b.write[p],bytes);
    render(b,state);
    // Each consume pass takes at most commandBudget ordinary commands.
    // Wait until render has published its tokens before acknowledging them.
    if(startedCount){
        // One clock read per block containing a timed start. Render has
        // finished, regardless of leading silence or downstream delivery.
        const auto now=cueClock();
        int offset=-1;
        if(uint32_t(take)){
            const auto view=mix.view();
            if(view.ticket==take&&view.frames<view.target)offset=view.frames;
        }
        for(unsigned i=0;i<startedCount;i++){
            const auto order=startedCues[i];
            auto& stamp=cueStamps[order%cueStamps.size()];
            stamp.rendered.store(now==UINT64_MAX?0:now,std::memory_order_release);
            stamp.takeOffset.store(offset,std::memory_order_release);
            finishCue(order,CueStarted);
        }
        startedCount=0;
    }
    if(uint32_t(take)&&has(state,Online|Route|Live)&&!(state&Mute)&&state==status.load())
        mix.push(take,b.write[mic],b.write[mic+1],b.frames,b.rate);
    const auto current=status.load();
    if(current!=state&&((current&Mute)||padsOnly(current)||padsOnly(state))){
        silenceB1();
        if(state&Headphones)for(int p=0;p<2;p++)
            std::memcpy(b.write[p],session->aliasScratch[p].data(),bytes);
    }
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
// Admit a complete block only when *every* playhead can progress linearly.
// No slot or ring is advanced during the check. Boundaries, envelopes,
// muters, previews and delayed I/O retain the exact one-frame mixer below.
bool Mixer::canBatch(const Active& playing,int count,int frames,SourceSpans& spans,bool& common) noexcept {
    for(int k=0;k<count;k++){
        const auto& s=*playing[k];
        const int remaining=s.end-s.pos;
        // A whole interior ramp block has nonzero gain throughout. Keep
        // endpoints and near-denormal levels on the per-frame path so a
        // silent send can never cause limiting on a dry-only frame.
        const bool transition=s.rampLeft
            ?s.rampLeft<=frames||std::max(s.level,s.targetLevel)<1.e-20f
            :s.level!=s.targetLevel;
        if(s.preview||s.release||s.seekAttack||s.fadeLeft||transition||s.gate!=1||
           remaining<frames||(!s.loop&&remaining==frames)||
           s.crossfade>remaining-frames||s.fadeOut>remaining-frames||
           (s.firstPass&&s.fadeIn>s.pos-s.start))return false;
        if(s.stream&&s.pos>=s.residentEnd){
            spans[k]=s.stream->peekBlock(frames);
            if(!spans[k])return false;
        }else{
            if(s.stream&&s.pos+frames>s.residentEnd)return false;
            spans[k]=s.clip->pcm.data()+size_t(s.pos-s.clip->headStart)*2;
        }
        common=common&&s.gain==s.gainLeft&&s.gain==s.gainRight;
    }
    return true;
}
template<bool Common>
bool Mixer::mixBatch(const Active& playing,int count,int frames,const SourceSpans& spans) noexcept {
    const int samples=frames*2;
    std::fill_n(scratch.live.data(),samples,0.f);
    if constexpr(!Common)std::fill_n(scratch.headphones.data(),samples,0.f);
    bool active=false;
    for(int k=0;k<count;k++){
        auto& s=*playing[k];
        s.started=true;
        const float* src=spans[k];
        int i=0;
        float peak=0;
        active|=s.gain>0&&(s.level>0||s.rampLeft);
#if defined(_M_X64) || defined(__x86_64__)
        // x64 always provides SSE2. Accumulate in playhead order, using the
        // scalar path's exact multiply order for both sends, without FMA.
        const auto level=_mm_set1_ps(s.level),liveGain=_mm_set1_ps(s.gain);
        const auto phones=_mm_setr_ps(s.gainLeft,s.gainRight,s.gainLeft,s.gainRight);
        const auto signMask=_mm_castsi128_ps(_mm_set1_epi32(0x7fffffff));
        auto largest=_mm_setzero_ps();
        for(;!s.rampLeft&&i+4<=samples;i+=4){
            auto gain=s.duck?_mm_mul_ps(level,_mm_load_ps(scratch.duck.data()+i)):level;
            auto sound=_mm_mul_ps(_mm_loadu_ps(src+i),gain);
            largest=_mm_max_ps(largest,_mm_and_ps(sound,signMask));
            auto* live=scratch.live.data()+i;
            _mm_store_ps(live,_mm_add_ps(_mm_load_ps(live),_mm_mul_ps(sound,liveGain)));
            if constexpr(!Common){
                auto* monitor=scratch.headphones.data()+i;
                _mm_store_ps(monitor,_mm_add_ps(_mm_load_ps(monitor),_mm_mul_ps(sound,phones)));
            }
        }
        alignas(16) float lanes[4];
        _mm_store_ps(lanes,largest);
        peak=std::max({lanes[0],lanes[1],lanes[2],lanes[3]});
#endif
        // Mix only the changing source one frame at a time. Other sources
        // in this block retain the constant-gain SIMD path.
        for(;i<samples;i+=2){
            if(s.rampLeft)s.advanceRamp();
            float gain=s.level*(s.duck?scratch.duck[i]:1.f);
            float l=src[i]*gain,r=src[i+1]*gain;
            peak=std::max({peak,std::abs(l),std::abs(r)});
            scratch.live[i]+=l*s.gain;scratch.live[i+1]+=r*s.gain;
            if constexpr(!Common){
                scratch.headphones[i]+=l*s.gainLeft;scratch.headphones[i+1]+=r*s.gainRight;
            }
        }
        s.recentPeak=peak;
        if(s.stream&&s.pos>=s.residentEnd){
            s.stream->consumeBlock(frames);
            s.streamPrimed=true;
        }
        s.pos+=frames;
        if(s.pos==s.end){s.pos=s.start+s.crossfade;s.firstPass=!s.crossfade;}
    }
    return active;
}
void Mixer::render(Block& b,uint64_t state)noexcept {
    auto& rack=session->rack;
    float *l=b.write[mic],*r=b.write[mic+1],*a=b.write[0],*z=b.write[1];
    const bool micLive=has(state,Live|Route)&&!(state&Mute);
    const bool live=micLive||padsOnly(state);
    const bool phones=state&Headphones;
    const bool locked=micLive&&silenceUntilReady.load()!=0;
    const bool fx=micLive&&effect.id&&settings.channel&&!locked;
    const bool useRack=fx&&rack.running();
    const bool strict=effect.lock&&effect.id>=21&&effect.id<=24;
    const bool center=micLive&&settings.center&&settings.channel;
    const bool hear=micLive&&phones&&settings.listen&&settings.channel;
    const float step=1.f/releaseFrames;
    if((state&Route)&&!(state&Mute))history.push(l,r,b.frames,sr,settings.channel);
    float left=0,right=0,peak=0,local=0,ll=0,rr=0,lr=0,speech=0,pads=0;
    bool touched=false;

    // Rebuild this list only at a block or scene boundary. Metering, voice,
    // protection, recording and publishing still run for one whole callback.
    Active playing;
    int n=0;
    for(auto& s:slots)if(s.clip&&!s.paused)playing[n++]=&s;
    // The newest active muter owns the gate. Older muters resume in order
    // without pausing, restarting or reallocating any other playhead.
    auto latestMuter=[&]()noexcept{
        Slot* found=nullptr;
        for(int k=0;k<n;k++){
            auto* s=playing[k];
            if(!s->release&&!s->preview&&s->liveSend>0&&s->others==MuteOthers&&
               (!found||s->arrival>found->arrival))found=s;
        }
        return found;
    };
    auto* muter=latestMuter();
    SourceSpans spans;
    bool common=true;
    int boundary=runningCount?nextBoundary(b.frames):b.frames;
    const bool batch=boundary==b.frames&&optimize&&live&&n&&!muter&&canBatch(playing,n,b.frames,spans,common);
    auto prepareSample=[&](float x,float y) noexcept {
        left=std::max(left,std::abs(x));right=std::max(right,std::abs(y));
        ll+=x*x;rr+=y*y;lr+=x*y;
        float m=choose(x,y,settings.channel);
        // A locked, paused worker must not leave new speech in a rack delay
        // before the voice source, or in the voice's pitch history.
        if(locked||(strict&&voice->neuralPaused()))m=0;
        else if(useRack)m=rack.process(m,[&](float v)noexcept{return effect.id==25?v:voice->process(v);},strict);
        else if(fx&&effect.id!=25)m=clean(voice->process(m));
        float detect=fx||center?std::abs(m):std::max(std::abs(x),std::abs(y));
        env+=(detect-env)*(detect>env?attack:decay);
        if(env>.025f)hold=sr*80/1000;
        else if(hold>0&&env<.017f)--hold;
        float target=hold?duckTarget:1.f;
        duck+=(target-duck)*(target<duck?attack:decay);
        return m;
    };
    bool batchActive=false;
    if(batch){
        for(int i=0;i<b.frames;i++){
            scratch.voice[i]=prepareSample(clean(l[i]),clean(r[i]));
            scratch.duck[2*i]=scratch.duck[2*i+1]=duck;
        }
        batchActive=common?mixBatch<true>(playing,n,b.frames,spans):mixBatch<false>(playing,n,b.frames,spans);
    }else{
        for(int k=0;k<n;k++)playing[k]->recentPeak=0;
    }
    const float* headphoneBus=common?scratch.live.data():scratch.headphones.data();
    if(boundary==b.frames&&optimize&&!n&&!hear&&!fx&&!center&&!locked){
        // Keep speech detection warm for the next cue. Neither destination
        // needs a mix, write, limiter or cue clamp in this state.
        const float localTarget=settings.monitor&&phones?settings.local:0;
        const bool moving=liveLevel!=settings.live||monitorLevel!=localTarget||voiceMonitor!=0;
        for(int i=0;i<b.frames;i++){
            prepareSample(clean(l[i]),clean(r[i]));
            local=std::max({local,std::abs(clean(a[i])),std::abs(clean(z[i]))});
            if(moving){
                ramp(liveLevel,settings.live,step);
                ramp(monitorLevel,localTarget,step);
                ramp(voiceMonitor,0,step);
            }
        }
        speech=peak=std::max(left,right);
    }else for(int first=0;first<b.frames;first=boundary){
        if(first){
            advanceTimelines(first,state);
            boundary=nextBoundary(b.frames);
            n=0;
            for(auto& s:slots)if(s.clip&&!s.paused)playing[n++]=&s;
            muter=latestMuter();
        }
        for(int i=first;i<boundary;i++){
            float x=clean(l[i]),y=clean(r[i]);
            const float m=batch?scratch.voice[i]:prepareSample(x,y);
            if(center||fx||locked)x=y=m;
            float pl=0,pr=0,hl=0,hr=0,ql=0,qr=0;
            bool pad=batchActive;
            if(batch){
                pl=scratch.live[2*i];pr=scratch.live[2*i+1];
                hl=headphoneBus[2*i];hr=headphoneBus[2*i+1];
            }else if(n){
                if(muter&&!muter->clip)muter=latestMuter();
                const int solo=muter?muter->id:0;
                for(int k=0;k<n;){
                    auto& s=*playing[k];
                    float leftSample,rightSample;
                    if(s.stream&&s.pos>=s.residentEnd){
                        if(!s.stream->pull(leftSample,rightSample)){
                            if(!s.streamPrimed&&!s.release&&!s.stream->failed()&&++s.waiting<sr/4){
                                ++k;continue;
                            }
                            if(!s.release)++metrics.drops;
                            s.clear();playing[k]=playing[--n];continue;
                        }
                        s.streamPrimed=true;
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
                    // One step per consumed source frame for both sends.
                    // A pause or missing frame holds time.
                    if(s.rampLeft)s.advanceRamp();
                    else if(s.level!=s.targetLevel)ramp(s.level,s.targetLevel,step);
                    float gain=s.level;
                    if(s.seekAttack){gain*=1.f-float(s.seekAttack)/releaseFrames;--s.seekAttack;}
                    if(s.fadeLeft)gain*=float(s.fadeLeft)/s.fadeLength;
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
                    s.recentPeak=std::max({s.recentPeak,std::abs(vl),std::abs(vr)});
                    if(s.preview){s.started=true;ql+=vl*s.gainLeft;qr+=vr*s.gainRight;}
                    else if(live){
                        pl+=vl*s.gain;pr+=vr*s.gain;
                        hl+=vl*s.gainLeft;hr+=vr*s.gainRight;
                        pad|=s.gain>0&&gain>0;
                    }
                    ++s.pos;
                    if(s.loop&&s.pos>=s.end){s.pos=s.start+s.crossfade;s.firstPass=!s.crossfade;}
                    if((s.release&&!--s.release)||(s.fadeLeft&&!--s.fadeLeft)||s.pos>=s.end){s.clear();playing[k]=playing[--n];}
                    else ++k;
                }
            }
            ramp(liveLevel,settings.live,step);
            const auto& cueSlot=slots[Preview];
            const bool soloCue=cueSlot.clip&&cueSlot.solo&&!cueSlot.paused&&!cueSlot.release;
            ramp(monitorLevel,settings.monitor&&phones&&!soloCue?settings.local:0,step);
            ramp(voiceMonitor,hear?settings.local:0,step);
            modified[i]=live&&(pad||center||fx||locked);
            speech=std::max({speech,std::abs(x),std::abs(y)});
            if(modified[i]){
                touched=true;
                const float sendL=pl*liveLevel,sendR=pr*liveLevel;
                pads=std::max({pads,std::abs(sendL),std::abs(sendR)});
                l[i]=limitMix(clean(x+sendL));
                r[i]=limitMix(clean(y+sendR));
            }
            if(phones){
                const auto sidetone=hear?m*voiceMonitor:0;
                a[i]=cue(a[i],clean(ql*settings.local+hl*monitorLevel+sidetone));
                z[i]=cue(z[i],clean(qr*settings.local+hr*monitorLevel+sidetone));
            }
            peak=std::max({peak,std::abs(clean(l[i])),std::abs(clean(r[i]))});
            local=std::max({local,std::abs(clean(a[i])),std::abs(clean(z[i]))});
        }
    }
    if(runningCount)publishTimelines(b.frames);
    if(state&Mute)for(int p=mic;p<mic+8;p++)std::memset(b.write[p],0,b.frames*sizeof(float));
    protect(l,r,b.frames,peak,touched);
    // A verified monitor can remain attached to an unavailable mic strip.
    // Report the actual pre-master mix independently of the input meters.
    if(!(state&Route))left=right=speech=ll=rr=lr=0;
    metrics.left=left;metrics.right=right;
    metrics.b1=(state&Mute)?0:peak;metrics.a1=local;
    const float correlation=ll>0&&rr>0?clean(lr/std::sqrt(ll*rr)):0;
    metrics.correlation=correlation;
    // The host records duration and advances callbacks just after process().
    // Include this block's number so calibration can deduplicate it reliably.
    metrics.signal.publishBlock(state,{state&Mute?0.f:speech,state&Mute?0.f:pads,state&Mute?0.f:peak,local},
                                {left,right,correlation,metrics.callbacks.load(std::memory_order_relaxed)+1});
    metrics.voice=fx?effect.id:0;
    int count=0;
    for(int i=0;i<=Preview;i++){
        auto& s=slots[i];
        if(s.clip&&!s.release){metrics.tokens[count++].store(s.token,std::memory_order_relaxed);}
    }
    metrics.tokens[count].store(0,std::memory_order_relaxed);
    bool preview=slots[Preview].clip&&!slots[Preview].release;
    metrics.preview=preview;metrics.count=count-(preview?1:0);
    publishItems();
}
}
