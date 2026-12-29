#pragma once
#include "dsp/Voice.h"
#include "Streaming.h"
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
    std::array<T, N> data{};
    alignas(64) std::atomic<unsigned> head{0}, tail{0};
    bool push(T const& v) noexcept {
        const auto h=head.load(std::memory_order_relaxed);
        if(h-tail.load(std::memory_order_acquire)>=N) return false;
        data[h&(N-1)]=v;
        head.store(h+1, std::memory_order_release);
        return true;
    }
    bool pop(T& v) noexcept {
        const auto t=tail.load(std::memory_order_relaxed);
        if(t==head.load(std::memory_order_acquire)) return false;
        v=data[t&(N-1)];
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
};
enum OtherPads : int { Mix=0, MuteOthers=1, StopOthers=2 };
struct Play {
    Clip* clip=nullptr;
    ReadAhead* stream=nullptr;
    int residentEnd=0;
    int id=0,token=0,start=0,end=0,fadeIn=0,fadeOut=0,group=0,copies=2;
    float gain=1,pan=0;
    bool preview=false,loop=false;
    float liveSend=1,monitorSend=1;
    bool duck=true;
    int others=Mix,crossfade=0;
    void releaseClip() noexcept {
        if(stream){stream->release();stream=nullptr;}
        if(clip){clip->refs.fetch_sub(1,std::memory_order_release);clip=nullptr;}
    }
};
enum class Op {Trigger, StopId, StopGroup, Release, Pause, SetVoice, SetOptions};
struct Command {
    Op op=Op::Trigger;
    uint64_t generation=0, stop=0;
    Play play{};
    VoiceSettings voice{};
    Options options{};
    int id=0;
    uint64_t voiceSerial=0;
};
enum Flags : uint64_t {Online=1, Route=2, Headphones=4, Live=8, Mute=16, FlagMask=31};
enum Fault : int {NoFault, FormatChanged, InvalidLayout, Ended, SignalLost};
constexpr bool has(uint64_t f,uint64_t m) noexcept {return (f&m)==m;}
constexpr uint64_t epoch(uint64_t f) noexcept {return f&~FlagMask;}

// Atomic cells let the UI take a consistent snapshot without a lock or file
// write on the host's deadline. A spare second covers reads near wraparound.
class History {
    static constexpr int total=31*96000;
    std::unique_ptr<std::atomic<uint64_t>[]> ring{new std::atomic<uint64_t>[total]{}};
    std::atomic<uint64_t> published{0}; // generation number, then visible frame count
    std::atomic<uint64_t> request{0}; // generation number, then seconds or record bit
    uint64_t active=0, written=0;
public:
    static constexpr uint32_t recording=256;
    static constexpr uint64_t increment=uint64_t(1)<<32;
    void configure(uint32_t seconds) noexcept {
        uint64_t prev=request.load();
        do {} while(!request.compare_exchange_weak(prev,((prev&~0xffffffffULL)+increment)|seconds));
    }
    uint32_t mode()const noexcept{return uint32_t(request.load());}
    void push(const float* l,const float* r,int n,int rate, int channel) noexcept;
    std::vector<float> snapshot(int seconds,int rate) const;
};
struct Metrics {
    std::atomic<float> left{0},right{0},b1{0},a1{0},correlation{0};
    std::atomic<float> guardGain{1};
    std::atomic<int> rate{0}, frames{0}, voice{0},count{0};
    std::atomic<bool> preview{false};
    std::atomic<uint64_t> callbacks{0}, misses{0}, drops{0}, overflows{0}, peakUs{0}, lastUs{0}, totalUs{0};
    std::array<std::atomic<int>,34> tokens{};
    void duration(uint64_t micros,int sampleRate,int n) noexcept;
};

class Mixer {
    struct Slot : Play {
        uint64_t order=0;
        int pos=0,release=0,waiting=0;
        bool paused=false,firstPass=true,started=false;
        float gainLeft=0, gainRight=0, gate=1, fadeStep=0;
        void clear() noexcept {
            releaseClip();
        }
    };
    static constexpr int MaxPads=32, TailCount=8;
    static constexpr int Preview=MaxPads, Tails=MaxPads+1;
    std::array<Slot,Tails+TailCount> slots{};
    std::array<Voice,3> voices{};
    Voice* voice=nullptr;
    uint64_t playingOrder=0, lastEpoch=0, lastStop=0;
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
    std::atomic<uint64_t> stopRequest{0};
    uint64_t producerStop=0;
    std::array<std::array<float,maxFrames>,outputs> aliasScratch{};
    void resetVoices() noexcept;
    void trigger(const Play& p) noexcept;
    void fade(Slot& s) noexcept;
    void consume(uint64_t state) noexcept;
    void render(Block& b,uint64_t state) noexcept;
    bool copy(Block& b) noexcept;
public:
    std::atomic<uint64_t> status{0};
    std::atomic<int> fault{NoFault};
    std::atomic<bool> enabled{false};
    std::atomic<uint64_t> voiceSerial{0};
    std::atomic<uint64_t> silenceUntilReady{0};
    History history;
    Metrics metrics;
    explicit Mixer(int voices=16);
    ~Mixer();
    void changeFlags(uint64_t set,uint64_t clear,bool invalidate) noexcept;
    void fail(Fault reason) noexcept;
    bool send(Command c) noexcept;
    bool send(Command c, uint64_t expectedState) noexcept;
    void stopSounds() noexcept {stopRequest.store(++producerStop);}
    void process(Block& b) noexcept;
    // Run only when the callback has stopped and the pipe producer is idle.
    void cleanup() noexcept;
};
}
