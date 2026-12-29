#include "Streaming.h"
#include <chrono>
#include <cstring>

namespace relay {
bool ReadAhead::fill(){
    const uint64_t at=head.load(std::memory_order_relaxed);
    const auto spare=length-int(at-tail.load(std::memory_order_acquire));
    if(spare<4096||position==end||broken.load(std::memory_order_relaxed))return false;
    const int base=int(at&(length-1));
    const int wanted=std::min({8192,spare,length-base});
    const int n=std::min(wanted,end-position);
    if(n<=0)return false;
    if(!file->read(position,n,data.data()+size_t(base)*2)){
        broken.store(true);return false;
    }
    const int period=end-first;
    int added=n;
    position+=n;
    if(loop&&position>=end){
        position=first;
        // Repeat short loop windows in RAM instead of reading one sample per I/O.
        if(period==n&&period<=wanted/2){
            while(added+period<=wanted){
                int more=std::min(added,((wanted-added)/period)*period);
                std::memcpy(data.data()+size_t(base+added)*2,data.data()+size_t(base)*2,size_t(more)*8);
                added+=more;
            }
        }
    }
    head.store(at+added,std::memory_order_release);
    return true;
}
Streamer::~Streamer(){
    {std::lock_guard lock(guard);quit=true;}
    cv.notify_all();
    if(worker.joinable())worker.join();
}
ReadAhead* Streamer::start(const std::shared_ptr<Source>& file,int first,int end,bool loop,int cursor){
    if(!file||first<0||end>file->frames()||first>=end||count.load()>=64)return nullptr;
    if(cursor!=-1&&(cursor<first||cursor>=end))return nullptr;
    auto stream=std::make_unique<ReadAhead>(file,first,end,loop,cursor);
    auto* out=stream.get();
    if(!worker.joinable())worker=std::thread([this]{run();});
    {std::lock_guard lock(guard);arriving.push_back(std::move(stream));++count;}
    cv.notify_one();
    return out;
}
void Streamer::run(){
    Items active;
    while(!quit.load()){
        {
            std::unique_lock lock(guard);
            if(active.empty())cv.wait(lock,[&]{return quit.load()||!arriving.empty();});
            active.splice(active.begin(),arriving);
        }
        bool more=false;
        for(auto it=active.begin();it!=active.end();){
            auto& stream=**it;
            if(stream.done.load(std::memory_order_acquire)){
                it=active.erase(it);--count;continue;
            }
            try {more|=stream.fill();}
            catch(...){stream.broken=true;}
            ++it;
        }
        if(!more&&!active.empty()){
            std::unique_lock lock(guard);
            cv.wait_for(lock,std::chrono::milliseconds(4),[&]{return quit.load()||!arriving.empty();});
        }
    }
}
}
