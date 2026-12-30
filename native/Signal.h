#pragma once
#include <algorithm>
#include <array>
#include <atomic>
#include <chrono>
#include <cstdint>

namespace relay {
// A single audio writer. The control thread reads four peaks from one
// completed block, or no block if a route change or publication intervenes.
struct SignalPeaks {
    float speech=0,pads=0,mix=0,monitor=0;
    void include(const SignalPeaks& other)noexcept{
        speech=std::max(speech,other.speech);pads=std::max(pads,other.pads);
        mix=std::max(mix,other.mix);monitor=std::max(monitor,other.monitor);
    }
};
struct InputLevels {
    float left=0,right=0,correlation=0;
    uint64_t callback=0;
};
class SignalMeter {
    // One publication per block. Only the control thread
    // walks the 10 ms buckets. The clock keeps moving if the host stalls.
    static constexpr unsigned bins=100;
    static uint64_t clockTick()noexcept{
        using namespace std::chrono;
        return uint64_t(duration_cast<milliseconds>(steady_clock::now().time_since_epoch()).count())/10+1;
    }
    struct Bucket {
        std::atomic<uint64_t> tick{0};
        std::atomic<float> speech{0},pads{0},mix{0},monitor{0};
        void set(uint64_t stamp,SignalPeaks p)noexcept{
            tick.store(stamp,std::memory_order_relaxed);
            speech.store(p.speech,std::memory_order_relaxed);
            pads.store(p.pads,std::memory_order_relaxed);
            mix.store(p.mix,std::memory_order_relaxed);
            monitor.store(p.monitor,std::memory_order_relaxed);
        }
        SignalPeaks get()const noexcept{
            return {speech.load(std::memory_order_relaxed),pads.load(std::memory_order_relaxed),
                    mix.load(std::memory_order_relaxed),monitor.load(std::memory_order_relaxed)};
        }
    };
    std::array<Bucket,bins> history{};
    Bucket latest;
    std::atomic<float> left{0},right{0},correlation{0};
    std::atomic<uint64_t> first{0},callback{0};
    std::atomic<uint64_t> sequence{0},state{0};
    // Only the callback touches this accumulator. A new route can reuse a
    // bucket in the same tick without carrying over any prior peak.
    uint64_t lastTick=0,lastFlags=0;
    SignalPeaks running{};
public:
    void publishBlock(uint64_t flags,SignalPeaks p,InputLevels input)noexcept{
        publish(flags,p,clockTick(),input);
    }
    void publish(uint64_t flags,SignalPeaks p,uint64_t tick=clockTick(),InputLevels input={})noexcept{
        const bool changed=!lastTick||lastFlags!=flags;
        if(changed||tick!=lastTick)running=p;
        else running.include(p);
        lastTick=tick;lastFlags=flags;
        const auto before=sequence.load(std::memory_order_relaxed);
        sequence.store(before+1,std::memory_order_relaxed);
        std::atomic_thread_fence(std::memory_order_release);
        state.store(flags,std::memory_order_relaxed);
        if(changed)first.store(tick,std::memory_order_relaxed);
        // Keep dry input and send levels in the same generation. STATUS can
        // take longer to format than the time remaining in the current block.
        callback.store(input.callback,std::memory_order_relaxed);
        left.store(input.left,std::memory_order_relaxed);
        right.store(input.right,std::memory_order_relaxed);
        correlation.store(input.correlation,std::memory_order_relaxed);
        latest.set(tick,p);
        history[tick%bins].set(tick,running);
        sequence.store(before+2,std::memory_order_release);
    }
    bool readBlock(uint64_t flags,SignalPeaks& result,InputLevels& input)const noexcept{
        return read(flags,result,nullptr,0,&input);
    }
    bool read(uint64_t flags,SignalPeaks& result,SignalPeaks* hold=nullptr,uint64_t at=0,InputLevels* input=nullptr)const noexcept{
        if(input)*input={};
        result={};
        if(hold)*hold={};
        for(int attempt=0;attempt<3;attempt++){
            const auto before=sequence.load(std::memory_order_acquire);
            if(!before||(before&1))continue;
            if(state.load(std::memory_order_relaxed)!=flags)return false;
            const auto p=latest.get();
            InputLevels dry;
            if(input)dry={left.load(std::memory_order_relaxed),right.load(std::memory_order_relaxed),
                          correlation.load(std::memory_order_relaxed),callback.load(std::memory_order_relaxed)};
            SignalPeaks held=p;
            if(hold){
                const auto start=first.load(std::memory_order_relaxed);
                const auto end=latest.tick.load(std::memory_order_relaxed);
                const auto now=at?at:clockTick();
                if(now<end||now-end>=bins)return false;
                for(const auto& entry:history){
                    const auto t=entry.tick.load(std::memory_order_relaxed);
                    if(t>=start&&t<=end&&now-t<bins)held.include(entry.get());
                }
            }
            std::atomic_thread_fence(std::memory_order_acquire);
            if(before==sequence.load(std::memory_order_relaxed)){
                if(input)*input=dry;
                result=p;if(hold)*hold=held;return true;
            }
        }
        return false;
    }
};

struct PacketCounts {
    std::atomic<uint64_t> discontinuities{0},micMissing{0},sendMissing{0},micDiscarded{0},sendDiscarded{0};
    void clear()noexcept{discontinuities=0;micMissing=0;sendMissing=0;micDiscarded=0;sendDiscarded=0;}
};
}
