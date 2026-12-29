#pragma once
#include <array>
#include <atomic>
#include <cstdint>
#include <algorithm>

namespace relay {
// The control thread alone scans buckets. Keep wall time separate from the
// fraction of each block's deadline so a new size cannot rewrite prior budgets.
struct CallbackStats {
    static constexpr unsigned bins=897;
    std::array<std::atomic<uint64_t>,bins> histogram{};
    std::array<std::atomic<uint64_t>,1002> periods{}; // thousandths, 1001 means >100%
    static constexpr unsigned bucket(uint64_t us)noexcept{
        if(us<=1024)return unsigned(us?((us-1)>>2):0);
        if(us<=9216)return 256+unsigned((us-1025)>>5);
        if(us<=107520)return 512+unsigned((us-9217)>>8);
        return bins-1;
    }
    static constexpr unsigned ceiling(unsigned i)noexcept{
        return i<256?(i+1)*4:i<512?1024+(i-255)*32:i<bins-1?9216+(i-511)*256:0;
    }
    void observe(uint64_t us)noexcept{histogram[bucket(us)].fetch_add(1,std::memory_order_relaxed);}
    void observePeriod(unsigned fraction)noexcept{
        periods[std::min(fraction,1001u)].fetch_add(1,std::memory_order_relaxed);
    }
    void clear()noexcept{
        for(auto& cell:histogram)cell.store(0,std::memory_order_relaxed);
        for(auto& cell:periods)cell.store(0,std::memory_order_relaxed);
    }
    struct Summary {uint64_t total=0;unsigned median=0,p99=0,p999=0;};
    template<std::size_t N,typename Bound>
    static Summary summarizeCells(const std::array<std::atomic<uint64_t>,N>& cells,Bound upper)noexcept{
        std::array<uint64_t,N> readings{};
        Summary result;
        for(unsigned i=0;i<N;i++)result.total+=readings[i]=cells[i].load(std::memory_order_relaxed);
        if(!result.total)return result;
        auto get=[&](uint64_t permille){
            auto need=(result.total*permille+999)/1000;
            for(unsigned i=0;i<N;i++){
                if(readings[i]>=need)return upper(i);
                need-=readings[i];
            }
            return 0u;
        };
        result.median=get(500);result.p99=get(990);result.p999=get(999);return result;
    }
    Summary summarize()const noexcept{return summarizeCells(histogram,ceiling);}
    Summary summarizePeriods()const noexcept{return summarizeCells(periods,[](unsigned i){return i;});}
};
}
