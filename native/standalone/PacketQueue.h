#pragma once
#include "../Signal.h"
#include <algorithm>
namespace relay {
// The capture and destination clocks may differ from the monitor clock.
// Count missing and discarded stereo frames at these software queues only.
// Neither counter estimates device glitches or the duration of a capture gap.
class PacketQueue {
    static constexpr unsigned len=8192;
    float data[len][2]{};
    unsigned rd=0,wr=0;
    bool priming=true;
    static void count(std::atomic<uint64_t>& counter,unsigned amount)noexcept{
        if(amount)counter.fetch_add(amount,std::memory_order_relaxed);
    }
    void push(float l,float r)noexcept{
        auto& v=data[wr++%len];v[0]=l;v[1]=r;
    }
    void limit(unsigned max,std::atomic<uint64_t>& discarded)noexcept{
        const auto size=wr-rd;
        if(size>max){count(discarded,size-max);rd=wr-max;}
    }
    template<class Write>
    void consume(unsigned frames,std::atomic<uint64_t>& shortage,Write write)noexcept{
        const unsigned n=std::min(wr-rd,frames);
        if(!priming)count(shortage,frames-n);
        priming=false;
        for(unsigned i=0;i<n;++i){
            const auto& v=data[rd++%len];write(i,v[0],v[1]);
        }
        for(unsigned i=n;i<frames;++i)write(i,0.f,0.f);
    }
public:
    void reset()noexcept{rd=wr;priming=true;}
    void microphone(const float* pcm,unsigned frames,bool gap,PacketCounts& c)noexcept{
        if(gap){
            count(c.discontinuities,1);
            limit(0,c.micDiscarded);
        }
        if(pcm)for(unsigned i=0;i<frames;i++)push(pcm[2*i],pcm[2*i+1]);
        else for(unsigned i=0;i<frames;i++)push(0,0);
        limit(len,c.micDiscarded);
    }
    void trimMic(PacketCounts& c)noexcept{limit(1920,c.micDiscarded);}
    void readMic(float* l,float* r,unsigned frames,PacketCounts& c)noexcept{
        consume(frames,c.micMissing,[&](unsigned i,float x,float y){l[i]=x;r[i]=y;});
    }
    void output(const float* l,const float* r,unsigned frames,PacketCounts& c)noexcept{
        for(unsigned i=0;i<frames;i++)push(l[i],r[i]);
        limit(len,c.sendDiscarded);
    }
    void readOutput(float* pcm,unsigned frames,PacketCounts& c)noexcept{
        limit(1920,c.sendDiscarded);
        consume(frames,c.sendMissing,[&](unsigned i,float x,float y){pcm[2*i]=x;pcm[2*i+1]=y;});
    }
};
}
