#pragma once
#include <array>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <bit>
#include "Profile.h"

namespace relay::neural {
constexpr std::uint32_t version=0x524E0004u;
struct Packet {
    std::uint32_t epoch{},index{},rate{},color{},revision{};
    float amount{},tone{},room{},formant{};
    std::uint32_t studio{};
    float pcm[512]{};
};
struct Channel {
    static constexpr unsigned size=16;
    std::atomic<unsigned> head{0},tail{0};
    Packet slots[size];
    bool send(const Packet& p) noexcept {
        const unsigned h=head.load(std::memory_order_relaxed);
        if(h-tail.load(std::memory_order_acquire)>=size)return false;
        slots[h%size]=p;
        head.store(h+1,std::memory_order_release);
        return true;
    }
    const Packet* read() const noexcept {
        const unsigned t=tail.load(std::memory_order_relaxed);
        return t==head.load(std::memory_order_acquire)? nullptr:&slots[t%size];
    }
    void pop() noexcept {tail.fetch_add(1,std::memory_order_release);}
};
struct Shared {
    std::uint32_t magic{version};
    std::atomic<unsigned> warm{0},quit{0},generation{0},latest{0},reserve{4},heartbeat{0};
    std::atomic<unsigned> misses{0},processed{0},dropped{0};
    // Only the control thread and worker use the readiness handshake.
    std::atomic<unsigned> request{0},acknowledged{0};
    Channel input,output;
    using Words=std::array<std::uint32_t,sizeof(Profile)/4>;
    std::atomic<unsigned> revision{};
    std::atomic<unsigned> profileData[sizeof(Profile)/4]{};
    void offer(const Profile& p) noexcept {
        const auto w=std::bit_cast<Words>(p);
        ++revision;
        for(unsigned i=0;i<w.size();++i)profileData[i]=w[i];
        ++revision;
    }
    bool load(Profile& p,unsigned expected) const noexcept {
        if(!expected || expected%2 || expected!=revision.load())return false;
        Words w{};
        for(unsigned i=0;i<w.size();++i)w[i]=profileData[i].load();
        if(expected!=revision.load())return false;
        p=std::bit_cast<Profile>(w);
        return p.valid();
    }
};
// Access to the mapping starts and stops on a non-render thread. Its backing
// memory outlives every callback, including on worker failures/restarts.
inline std::atomic<Shared*> link{nullptr};
inline std::atomic<unsigned> nextGeneration{1},paused{0};
static_assert(std::atomic<Shared*>::is_always_lock_free && std::atomic<unsigned>::is_always_lock_free);

class Client {
    Packet input{},result{};
    std::uint32_t pos{},epoch{},seq{},reserve{},sampleRate{},hop{},lastMisses[3]{};
    unsigned missing{};
    float ramp{},lastSample{},fallLevel{};
    bool good{},locked{},fading{};
    void fetch(Shared& sh) noexcept {
        good=false;
        // A replacement worker must never play a reply from its predecessor.
        if(sh.generation.load(std::memory_order_acquire)!=epoch){locked=true;return;}
        // Release stale replies during priming so a large first batch fits.
        // Leave the first reply of the new generation queued until due.
        const bool priming=seq<reserve;
        const auto due=priming?0u:seq-reserve;
        for(unsigned i=0;i<Channel::size;++i) {
            const auto* p=sh.output.read();
            if(!p)break;
            if(p->epoch==epoch && (priming || p->index>due))break;
            if(p->epoch==epoch && p->index==due) {
                result=*p;
                good=true;
                sh.output.pop();
                break;
            }
            sh.output.pop();
        }
        if(!priming && !good) {
            sh.misses.fetch_add(1,std::memory_order_relaxed);
            lastMisses[missing%3]=seq;
            ++missing;
            if(missing>=3 && (seq-lastMisses[missing%3])*hop<2*sampleRate) {
                locked=true;
                paused.store(1,std::memory_order_release);
            }
            fading=true;
        }
    }
public:
    bool stalled() const noexcept {return locked;}
    bool retired() const noexcept {
        const auto* sh=link.load(std::memory_order_acquire);
        return epoch && sh && sh->generation.load(std::memory_order_acquire)!=epoch;
    }
    bool changed() const noexcept {
        const auto* sh=link.load(std::memory_order_acquire);
        return sh&&epoch&&input.revision!=sh->revision.load(std::memory_order_acquire);
    }
    void reset() noexcept {
        // Close only our own generation. Three prebuilt mixers can coexist.
        if(auto* sh=link.load(std::memory_order_acquire); sh && epoch) {
            auto expected=epoch;
            sh->generation.compare_exchange_strong(expected,0,std::memory_order_release);
        }
        input={};
        result={};
        pos=epoch=seq=reserve=missing=0;
        ramp=lastSample=fallLevel=0;
        good=locked=fading=false;
    }
    unsigned delayFrames() const noexcept {return (reserve+3)*hop;}
    float tick(float x,int sr,int color,float amount,float tone,float room,
               float substitute=0.f,bool lock=true,bool studio=false,float formant=0.f) noexcept {
        auto* sh=link.load(std::memory_order_acquire);
        if(!sh)return lock?0.f:substitute;
        if(!epoch) {
            epoch=nextGeneration.fetch_add(1,std::memory_order_relaxed);
            sampleRate=unsigned(sr);
            hop=sr>48000 ? 512u:256u;
            reserve=sh->reserve.load(std::memory_order_acquire);
            input.revision=sh->revision.load(std::memory_order_acquire);
            sh->latest.store(0,std::memory_order_release);
            sh->generation.store(epoch,std::memory_order_release);
        }
        if(!pos && !locked)fetch(*sh);
        float y=0.f;
        if(good && !locked) {
            const float target=result.pcm[pos];
            const float step=1000.f/float(sampleRate);
            ramp=(ramp+step>=1.f)?1.f:ramp+step;
            y=std::isfinite(target)?target*ramp:0.f;
            lastSample=y;
            fading=false;
        } else if (fading) {
            const float step=1000.f/float(sampleRate);
            ramp=ramp<step?0.f:ramp-step;
            y=lastSample*ramp;
        }
        if(lock) {
            fallLevel=0.f;
            if(!good||locked)y=0.f;
        }
        else {
            const float step=1000.f/float(sampleRate);
            fallLevel=(fading||locked)?(fallLevel+step<1.f?fallLevel+step:1.f):(fallLevel>step?fallLevel-step:0.f);
            y+=substitute*fallLevel;
        }
        input.pcm[pos]=x;
        if(++pos==hop) {
            pos=0;
            if(!locked) {
                input.epoch=epoch; input.index=seq; input.rate=sampleRate; input.color=unsigned(color);
                input.amount=amount; input.tone=tone; input.room=room;
                input.studio=studio?1u:0u;input.formant=formant;
                sh->latest.store(seq,std::memory_order_release);
                if(!sh->input.send(input))sh->dropped.fetch_add(1,std::memory_order_relaxed);
                ++seq;
            }
        }
        return y;
    }
};
}
