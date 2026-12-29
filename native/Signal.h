#pragma once
#include <atomic>
#include <cstdint>

namespace relay {
// A single audio writer. The control thread reads four peaks from one
// completed block, or no block if a route change or publication intervenes.
struct SignalPeaks {
    float speech=0,pads=0,mix=0,monitor=0;
};
class SignalMeter {
    std::atomic<uint64_t> sequence{0},state{0};
    std::atomic<float> speech{0},pads{0},mix{0},monitor{0};
public:
    void publish(uint64_t flags,SignalPeaks p)noexcept{
        const auto before=sequence.load(std::memory_order_relaxed);
        sequence.store(before+1,std::memory_order_relaxed);
        std::atomic_thread_fence(std::memory_order_release);
        state.store(flags,std::memory_order_relaxed);
        speech.store(p.speech,std::memory_order_relaxed);
        pads.store(p.pads,std::memory_order_relaxed);
        mix.store(p.mix,std::memory_order_relaxed);
        monitor.store(p.monitor,std::memory_order_relaxed);
        sequence.store(before+2,std::memory_order_release);
    }
    bool read(uint64_t flags,SignalPeaks& result)const noexcept{
        result={};
        for(int attempt=0;attempt<3;attempt++){
            const auto before=sequence.load(std::memory_order_acquire);
            if(!before||(before&1))continue;
            if(state.load(std::memory_order_relaxed)!=flags)return false;
            const SignalPeaks p{speech.load(std::memory_order_relaxed),pads.load(std::memory_order_relaxed),
                mix.load(std::memory_order_relaxed),monitor.load(std::memory_order_relaxed)};
            std::atomic_thread_fence(std::memory_order_acquire);
            if(before==sequence.load(std::memory_order_relaxed)){result=p;return true;}
        }
        return false;
    }
};

struct PacketCounts {
    std::atomic<uint64_t> discontinuities{0},micMissing{0},sendMissing{0},micDiscarded{0},sendDiscarded{0};
    void clear()noexcept{discontinuities=0;micMissing=0;sendMissing=0;micDiscarded=0;sendDiscarded=0;}
};
}
