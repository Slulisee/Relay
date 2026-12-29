#pragma once
#include <algorithm>
#include <array>
#include <atomic>
#include <condition_variable>
#include <cstdint>
#include <list>
#include <memory>
#include <mutex>
#include <thread>

namespace relay {
// A provider translates host-frame ranges to decoded stereo floats. Its read
// method runs only on the file loader / stream worker, never on a callback.
struct Source {
    virtual ~Source()=default;
    virtual int frames()const noexcept=0;
    virtual bool read(int start,int count,float* out)=0;
};
class ReadAhead {
    static constexpr int length=32768;
    std::array<float,length*2> data;
    alignas(64) std::atomic<uint64_t> head{0}, tail{0};
    uint64_t cursor=0,available=0;
    std::shared_ptr<Source> file;
    int position,first,end;
    bool loop;
    std::atomic<bool> done{false},broken{false};
    bool fill();
    friend class Streamer;
public:
    ReadAhead(std::shared_ptr<Source> src,int start,int stop,bool repeat,int cursorFrame=-1):
        file(std::move(src)),position(cursorFrame<0?start:cursorFrame),first(start),end(stop),loop(repeat){}
    // Called after the last callback reference is released. Destruction always
    // occurs on the streaming worker or at quiescent process shutdown.
    void release() noexcept{done.store(true,std::memory_order_release);}
    bool failed()const noexcept{return broken.load(std::memory_order_relaxed);}
    // Audio consumer only. A pointer is stable until consumeBlock advances the
    // ring. A wrap or a late reader falls back to the single-frame path.
    const float* peekBlock(int frames) noexcept {
        const auto offset=unsigned(cursor&(length-1));
        if(offset+frames>length)return nullptr;
        if(available-cursor<uint64_t(frames))available=head.load(std::memory_order_acquire);
        return available-cursor>=uint64_t(frames)?data.data()+offset*2:nullptr;
    }
    void consumeBlock(int frames) noexcept {
        const auto prior=cursor;
        cursor+=frames;
        if((prior>>9)!=(cursor>>9))tail.store(cursor&~uint64_t(511),std::memory_order_release);
    }
    bool pull(float& l,float& r) noexcept{
        if(cursor==available){
            available=head.load(std::memory_order_acquire);
            if(cursor==available)return false;
        }
        const unsigned pos=unsigned(cursor&(length-1))*2;
        l=data[pos];r=data[pos+1];
        if(!(++cursor&511))tail.store(cursor,std::memory_order_release);
        return true;
    }
};
class Streamer {
    using Items=std::list<std::unique_ptr<ReadAhead>>;
    std::atomic<int> count{0};
    std::atomic<bool> quit{false};
    std::mutex guard;
    std::condition_variable cv;
    Items arriving;
    std::thread worker;
    void run();
public:
    ~Streamer();
    ReadAhead* start(const std::shared_ptr<Source>& file,int first,int end,bool loop,int cursor=-1);
    int streams()const noexcept{return count.load();}
};
}
