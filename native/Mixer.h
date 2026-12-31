#pragma once
#include "dsp/Voice.h"
#include "dsp/Rack.h"
#include "Streaming.h"
#include "CallbackStats.h"
#include "Signal.h"
#include <algorithm>
#include <array>
#include <atomic>
#include <bit>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <memory>
#include <vector>

namespace relay {
static_assert(std::atomic<uint64_t>::is_always_lock_free && std::atomic<float>::is_always_lock_free);
constexpr int capacity = 128, outputs = 64, mic = 40, maxFrames = 2048;
constexpr bool supported(int rate) noexcept {return rate == 44100 || rate == 48000 || rate == 96000;}

// Binary layout of the VBVMR OUT stream, not the MAIN stream.
struct Block {
    int32_t rate=0, frames=0, inputs=0, outputs=0;
    float *read[capacity]{}, *write[capacity]{};
};
static_assert(sizeof(Block) == 2064 && offsetof(Block,write)==1040);

template<class T, unsigned N>
struct Queue {
    static_assert((N & (N-1)) == 0);
    static_assert(std::atomic<bool>::is_always_lock_free);
    std::array<T, N> data{};
    std::array<std::atomic<bool>,N> canceled{};
    alignas(64) std::atomic<unsigned> head{0}, tail{0};
    bool push(T const& v) noexcept {
        const auto h=head.load(std::memory_order_relaxed);
        if(h-tail.load(std::memory_order_acquire)>=N) return false;
        data[h&(N-1)]=v;
        canceled[h&(N-1)].store(false,std::memory_order_relaxed);
        head.store(h+1, std::memory_order_release);
        return true;
    }
    // Producer only. Published payloads are immutable until this same producer
    // reuses the cell. Never dereference a payload's audio pointers here.
    template<class Predicate>
    void cancelIf(Predicate match)noexcept {
        const auto h=head.load(std::memory_order_relaxed);
        for(auto t=tail.load(std::memory_order_acquire);t!=h;++t){
            const auto idx=t&(N-1);
            if(match(data[idx]))canceled[idx].store(true,std::memory_order_release);
        }
    }
    unsigned pending()const noexcept {
        return head.load(std::memory_order_acquire)-tail.load(std::memory_order_acquire);
    }
    bool pop(T& v,bool* wasCanceled=nullptr) noexcept {
        const auto t=tail.load(std::memory_order_relaxed);
        if(t==head.load(std::memory_order_acquire)) return false;
        v=data[t&(N-1)];
        if(wasCanceled)*wasCanceled=canceled[t&(N-1)].load(std::memory_order_acquire);
        tail.store(t+1, std::memory_order_release);
        return true;
    }
};

// Owned by the control-side cache. Each queued trigger and playing voice holds a
// reference. The audio thread may decrement but can never destroy a Clip.
struct Clip {
    std::vector<float> pcm;
    std::shared_ptr<Source> stream;
    int rate=0, headStart=0;
    std::atomic<int> refs{0};
    int frames()const noexcept{return stream?stream->frames():static_cast<int>(pcm.size()/2);}
};
struct Options {
    int channel=0; // 0=stereo dry, 1=left, 2=right, 3=average
    bool monitor=true,listen=false,center=false;
    float live=1,local=0.25118864f,duckDb=6;
};
struct VoiceSettings {
    int id=0;
    float amount=1,pitch=0,tone=.5f,room=.5f;
    bool lock=true;
    bool studio=false;
    float formant=0;
    RackSettings rack{};
};
enum OtherPads : int { Mix=0, MuteOthers=1, StopOthers=2 };
struct Play {
    Clip* clip=nullptr;
    ReadAhead* stream=nullptr;
    uint64_t order=0;
    int residentEnd=0;
    int id=0,token=0,start=0,end=0,fadeIn=0,fadeOut=0,group=0,copies=2;
    float gain=1,pan=0;
    bool preview=false,loop=false;
    float liveSend=1,monitorSend=1;
    bool duck=true;
    int others=Mix,crossfade=0;
    int priority=1;
    bool protect=false;
    void releaseClip() noexcept {
        if(stream){stream->release();stream=nullptr;}
        if(clip){clip->refs.fetch_sub(1,std::memory_order_release);clip=nullptr;}
    }
};
enum class Op {Trigger, StopId, StopGroup, Release, Pause, SetVoice, SetOptions, Seek, Level, Fade, SetPaused, Solo, Ramp, SceneRamp, BeginSchedule};
struct Command {
    Op op=Op::Trigger;
    uint64_t generation=0, stop=0;
    Play play{};
    VoiceSettings voice{};
    Options options{};
    int id=0;
    uint64_t voiceSerial=0;
    bool adjustVoice=false;
    bool directPad=false; // Only an explicit pads-only press can enter this route.
    uint64_t cueDeadline=0; // QPC ticks, direct live triggers only
    uint64_t itemOrder=0;
    int itemValue=0;
    float itemLevel=1;
};
// A clock starts when its one queue marker reaches the callback. A frame
// belongs to this scene, independent of the block size or the UI clock.
struct TimedCue {
    int frame=0;
    Command action{};
};
enum ItemFlag : int { ItemPaused=1,ItemLoop=2,ItemPreview=4,ItemSolo=8,ItemFading=16 };
struct TransportItem {
    uint64_t order=0;
    Clip* clip=nullptr;
    int token=0,id=0,start=0,end=0,pos=0,residentEnd=0,flags=0,fadeLeft=0;
    float level=1;
};
// Published only after a block. Never read a live Slot from another thread.
// The raw clip address is an identity hint. Control must resolve it through the
// cache/retired lists before dereferencing and may only do so on their owner.
struct PublishedItem {
    std::atomic<uint64_t> order{0};
    std::atomic<Clip*> clip{nullptr};
    std::atomic<int> token{0},id{0},start{0},end{0},pos{0},residentEnd{0},flags{0},fadeLeft{0};
    std::atomic<float> level{1};
};
enum Flags : uint64_t {Online=1, Route=2, Headphones=4, Live=8, Mute=16, FlagMask=31};
enum Fault : int {NoFault, FormatChanged, InvalidLayout, Ended, SignalLost};
constexpr bool has(uint64_t f,uint64_t m) noexcept {return (f&m)==m;}
constexpr uint64_t epoch(uint64_t f) noexcept {return f&~FlagMask;}
constexpr bool padsOnly(uint64_t state) noexcept {
    return (state&FlagMask)==(Online|Headphones|Live);
}

// One-second blocks grow only on the control thread, before publishing a
// capture ticket. No block is replaced or freed while a callback can run.
// Only file exporters and the control owner use shared ownership. The audio
// path sees an immutable address until successful host detachment.
class CapturePages {
public:
    using Frame=std::atomic<uint64_t>;
    struct Bank {
        const int rate;
        std::array<std::unique_ptr<Frame[]>,31> pages{};
        explicit Bank(int hz):rate(hz){}
        template<typename F>
        void visit(int first,int count,int span,F fn)const noexcept {
            int page=first/rate,offset=first%rate;
            while(count>0){
                const int amount=std::min(count,rate-offset);
                fn(pages[page].get()+offset,amount);
                count-=amount;offset=0;
                if(++page==span)page=0;
            }
        }
    };
private:
    std::atomic<std::shared_ptr<Bank>> owner;
    Bank* active=nullptr;
    int prepared=0;
public:
    bool prepare(int seconds,int rate);
    int seconds()const noexcept{return prepared;} // control thread only
    const Bank& writer()const noexcept{return *active;}
    std::shared_ptr<const Bank> pin()const noexcept{return owner.load();}
    void release()noexcept{active=nullptr;prepared=0;owner.store(nullptr);}
};

// Atomic cells let the UI take a consistent snapshot without a lock or file
// write on the host's deadline. A spare second covers reads near wraparound.
class History {
    CapturePages ring;
    std::atomic<uint64_t> published{0}; // generation number, then visible frame count
    std::atomic<uint64_t> request{0}; // generation number, then seconds or record bit
    uint64_t active=0, written=0;
public:
    static constexpr uint32_t recording=256;
    static constexpr uint64_t increment=uint64_t(1)<<32;
    bool start(uint32_t mode,int rate);
    void cancel() noexcept {
        uint64_t prev=request.load();
        do {} while(!request.compare_exchange_weak(prev,(prev&~0xffffffffULL)+increment));
    }
    void release()noexcept{cancel();ring.release();}
    int preparedSeconds()const noexcept{return ring.seconds();}
    uint64_t ticket()const noexcept{return request.load();}
    bool finish(uint64_t expected)noexcept{
        const auto idle=(expected&~0xffffffffULL)+increment;
        return uint32_t(expected)==recording&&request.compare_exchange_strong(expected,idle);
    }
    uint32_t mode()const noexcept{return uint32_t(request.load());}
    void push(const float* l,const float* r,int n,int rate, int channel) noexcept;
    std::vector<float> snapshot(int seconds,int rate,uint64_t expected=0) const;
};
// One explicit, non-wrapping stereo take. A ticket identifies both the
// generation and requested format. An inactive take has zero low bits.
class MixTake {
    static constexpr uint64_t generation=uint64_t(1)<<32;
    static constexpr uint64_t generationMask=~uint64_t(0xffffffff);
    CapturePages samples;
    std::atomic<uint64_t> requested{0},published{0};
    int dirty=0; // control thread only, maximum number of cells to scrub
    uint64_t current=0; // callback only
    int written=0;
public:
    struct View {uint64_t ticket=0;int rate=0,frames=0,target=0;};
    // Control owner only. Allocate and touch all pages on first explicit use.
    bool start(int seconds,int rate);
    int preparedSeconds()const noexcept{return samples.seconds();}
    void release()noexcept{cancel();scrub();samples.release();}
    void scrub() noexcept;
    // Cancellation also runs from fault paths on the audio thread. It must
    // invalidate access immediately without touching the bulk of the buffer.
    void cancel() noexcept;
    uint64_t ticket() const noexcept{return requested.load(std::memory_order_acquire);}
    View view() const noexcept;
    bool finish(uint64_t expected) noexcept;
    void push(uint64_t blockTicket,const float* l,const float* r,int n,int rate,int channel=0) noexcept;
    std::vector<float> snapshot(View take)const;
};
struct Metrics {
    CallbackStats timing;
    SignalMeter signal;
    PacketCounts packets;
    std::atomic<float> left{0},right{0},b1{0},a1{0},correlation{0};
    std::atomic<float> guardGain{1};
    std::atomic<int> rate{0}, frames{0}, voice{0},count{0};
    std::atomic<bool> preview{false};
    std::atomic<uint64_t> callbacks{0}, misses{0}, drops{0}, overflows{0}, peakUs{0}, lastUs{0}, totalUs{0};
    std::atomic<uint64_t> rejected{0};
    std::array<std::atomic<int>,34> tokens{};
    void duration(uint64_t ticks,int sampleRate,int n,uint64_t frequency=1000000) noexcept;
};

class Mixer {
    struct Slot : Play {
        int pos=0,release=0,waiting=0;
        int schedule=0;
        uint64_t arrival=0;
        bool paused=false,firstPass=true,started=false;
        float gainLeft=0, gainRight=0, gate=1, fadeStep=0;
        bool solo=false,streamPrimed=false;
        int fadeLeft=0,fadeLength=0,seekAttack=0;
        float sourceGain=1,level=1,targetLevel=1;
        int rampLeft=0;
        double rampSlope=0;
        void setLevel(float target,int frames) noexcept {
            targetLevel=target;
            rampLeft=level!=target?frames:0;
            if(rampLeft)rampSlope=(double(target)-level)/rampLeft;
        }
        void stopRamp() noexcept {
            if(rampLeft){targetLevel=level;rampLeft=0;}
        }
        void advanceRamp() noexcept {
            // Anchor to the endpoint instead of accumulating float rounding
            // over up to 17,280,000 frames. Frame N reaches the target exactly.
            --rampLeft;
            level=rampLeft?float(targetLevel-rampSlope*rampLeft):targetLevel;
        }
        float recentPeak=1;
        void clear() noexcept {
            releaseClip();
        }
    };
    static constexpr int MaxPads=32, TailCount=8;
    static constexpr int Preview=MaxPads, Tails=MaxPads+1;
    std::array<Slot,Tails+TailCount> slots{};
    using Active=std::array<Slot*,Tails+TailCount>;
    using SourceSpans=std::array<const float*,Tails+TailCount>;
    struct Scratch {
        alignas(32) std::array<float,maxFrames*2> live{},headphones{},duck{};
        std::array<float,maxFrames> voice{};
    } scratch;
    bool optimize=true;
    bool canBatch(const Active& playing,int count,int frames,SourceSpans& spans,bool& common) noexcept;
    template<bool Common>
    bool mixBatch(const Active& playing,int count,int frames,const SourceSpans& spans) noexcept;
    std::array<PublishedItem,Tails> published{};
    std::atomic<uint64_t> publication{0};
    std::atomic<unsigned> publishedCursor{0};
    std::atomic<int> itemCount{0};
    void publishItems() noexcept;
    void transport(Command& c,uint64_t state) noexcept;
    // Only the producer writes the plan. Audio transfers exactly one clip
    // reference per start to a slot, or releases it on rejection/cancellation.
    // The consumer publishes owner <= 0 once it has stopped using the record.
    static constexpr int timelineLimit=8, cueLimit=64;
    struct Timeline {
        struct Event {
            int frame=0;
            Op op=Op::Trigger;
            Play play{};
            int id=0,frames=0;
            float level=0;
        };
        std::array<Event,cueLimit> events{};
        int count=0,duration=0;
        uint64_t generation=0,stop=0;
        std::atomic<int> owner{0}; // positive pending/running, negative finished
        std::atomic<bool> canceled{false};
        std::atomic<uint64_t> skip{0};
        std::atomic<int> progress{0};
        std::atomic<uint64_t> started{0};
        int next=0,position=0; // consumer cursor after publication
        uint64_t pending=0,accepted=0;
        void discard(uint64_t mask) noexcept;
    };
    struct Session {
        std::array<Timeline,timelineLimit> timelines{};
        std::array<Voice,3> voices{};
        VoiceRack rack;
        std::array<std::array<float,maxFrames>,outputs> aliasScratch{};
        Session();
    };
    std::unique_ptr<Session> session;
    bool deferred=false;
    Voice* voice=nullptr;
    uint64_t triggerOrder=0; // producer identity, independent of delayed onset
    int nextTimeline=0; // producer only
    uint64_t arrivalOrder=0; // consumer, actual onset order for steals and gates
    std::array<Timeline*,timelineLimit> running{};
    int runningCount=0;
    void finishTimeline(Timeline& t,bool completed) noexcept;
    void fire(Timeline& t,int frame) noexcept;
    void advanceTimelines(int offset,uint64_t state) noexcept;
    void publishTimelines(int frames) noexcept;
    int nextBoundary(int frames) const noexcept;
    uint64_t lastEpoch=0, lastStop=0;
    bool awaitingPadOptions=false; // audio thread only
    int sr=0, releaseFrames=0, limit=16;
    float env=0,duck=1,attack=0,decay=0,duckTarget=1;
    int hold=0;
    float liveLevel=1, monitorLevel=.25118864f, voiceMonitor=0;
    std::array<std::array<float,12>,3> interpolation{};
    std::array<std::array<float,11>,2> prior{};
    std::array<float,maxFrames+17> window{};
    std::array<bool,maxFrames> modified{};
    float reconstructionBound=0, guardGain=1;
    float interpolatedPeak(const float* plane,int frames,int channel,float peak) noexcept;
    void protect(float* left,float* right,int frames,float& peak,bool active) noexcept;
    Options settings;
    VoiceSettings effect;
    Queue<Command,1024> queue;
    // Keep an answer even when a short pad has ended by the next UI poll.
    // The full order prevents a delayed query from observing a reused slot.
    std::array<std::atomic<uint64_t>,2048> cueReplies{};
    // The single audio consumer writes these before releasing CueStarted.
    // Index them by the same full-order identity as the playback receipt.
    struct CueStamp {
        std::atomic<uint64_t> rendered{0};
        std::atomic<int> takeOffset{-1};
    };
    std::array<CueStamp,2048> cueStamps{};
    void answerCue(const Command& c,unsigned state) noexcept;
    struct ReleaseKey {
        uint64_t generation;
        Op op;
        int id;
        bool matches(const Play& p)const noexcept {
            if(op==Op::Release)return p.token==id;
            if(p.preview)return false;
            return op==Op::StopId?p.id==id:(id>0&&p.group==id);
        }
    };
    static constexpr unsigned releaseBudget=64;
    Queue<ReleaseKey,releaseBudget> releases;
    static constexpr unsigned commandBudget=64;
    std::array<uint64_t,commandBudget> startedCues{};
    unsigned startedCount=0;
    void finishCue(uint64_t order,unsigned state) noexcept;
    std::atomic<uint64_t> stopRequest{0};
    std::atomic<uint64_t> cleanRequest{0};
    uint64_t appliedVoiceSerial=0; // audio thread only
    uint64_t producerStop=0;
    void resetVoices() noexcept;
    void invalidateSources() noexcept;
    bool trigger(const Play& p,int schedule=0) noexcept;
    void fade(Slot& s) noexcept;
    void discardStale(uint64_t state) noexcept;
    void consume(uint64_t state) noexcept;
    void render(Block& b,uint64_t state) noexcept;
    bool copy(Block& b,int minimum) noexcept;
    void processImpl(Block& b,int minimum) noexcept;
public:
    std::atomic<uint64_t> status{0};
    std::atomic<int> fault{NoFault};
    std::atomic<bool> enabled{false};
    std::atomic<uint64_t> voiceSerial{0};
    std::atomic<uint64_t> silenceUntilReady{0};
    History history;
    MixTake mix;
    // Disarmed rehearsal has no access to the replay or file capture buffers.
    MixTake phrase;
    std::atomic<int> phraseChannel{0};
    Metrics metrics;
    enum class Preparation { Immediate, OnAttach };
    explicit Mixer(int voices=16,bool optimized=true,Preparation when=Preparation::Immediate);
    ~Mixer();
    // Control thread only, before handing out a callback or starting WASAPI.
    void prepare();
    bool prepared()const noexcept{return bool(session);}
    void changeFlags(uint64_t set,uint64_t clear,bool invalidate) noexcept;
    bool unmute(uint64_t expected) noexcept;
    bool arm(const Options& current) noexcept;
    bool armPads(const Options& current) noexcept;
    void fail(Fault reason) noexcept;
    bool send(Command c) noexcept;
    bool send(Command c, uint64_t expectedState,uint64_t* receipt=nullptr) noexcept;
    enum CueState : unsigned { CuePending,CueStarted,CueExpired,CueRejected };
    static uint64_t cueClock() noexcept;
    CueState cueState(uint64_t order) const noexcept;
    unsigned cueResult(uint64_t order) const noexcept;
    uint64_t cueTime(uint64_t order,int& takeOffset) const noexcept;
    void stopSounds() noexcept {stopRequest.store(++producerStop);}
    // Single control producer. Input is copied before return. Each trigger
    // owns a unique token and a resident trim. Cancellation needs no queue cell.
    bool schedule(int handle,int durationFrames,const TimedCue* events,int count,uint64_t expectedState) noexcept;
    void cancelSchedule(int handle) noexcept;
    bool scheduleProgress(int handle,int& frame,uint64_t& started) const noexcept;
    void process(Block& b) noexcept {processImpl(b,64);}
    // Offline renderer only. At 48 kHz one millisecond is 48 frames.
    void processAudition(Block& b) noexcept {processImpl(b,48);}
    bool readItem(int index,TransportItem& item) const noexcept;
    bool findItem(int token,TransportItem& item) const noexcept;
    // Producer only. Supports a level change directly after a queued PLAY.
    bool levelTarget(int token,TransportItem& item) const noexcept;
    // Run only when the callback has stopped and the pipe producer is idle.
    void cleanup() noexcept;
};
}
