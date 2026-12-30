#pragma once
#include "Vm.h"
#include <condition_variable>
#include <deque>
#include <future>
#include <mutex>
#include <unordered_map>
#ifdef RELAY_STANDALONE
#include "standalone/Standalone.h"
#endif

namespace relay {
struct CacheItem {
    std::unique_ptr<Clip> clip;
    uint64_t touched=0;
    bool pinned=false;
};
class Controller {
    using Args=std::vector<std::string>;
    Mixer mixer{16,true,Mixer::Preparation::OnAttach};
    Streamer streamer;
    Vm vm;
#ifdef RELAY_STANDALONE
    Standalone windowsAudio;
#endif
    bool windowsMode=false,attached=false,locked=false,simulated=false;
    std::string phase="offline",note="Connect to inspect your route";
    RouteCheck route;
    Options settings;
    std::atomic<int> selectedChannel{0};
    // Access only on the control thread. One pending selection, latest edits win.
    uint64_t stagedSerial=0;
    Args stagedVoice;
    // Control thread only. Keep earlier desktop requests out of the mixer
    // until the regular connection has drained through the matching CUTEND.
    int cutTicket=0;
    uint64_t stamp=0,lastCallback=0,lastTick=0,interruptions=0;
    uint64_t initialMisses=0,initialDrops=0,initialOverflows=0;
    std::string health(int version)const;
    std::unordered_map<int,CacheItem> cache;
    std::vector<std::unique_ptr<Clip>> retired;
    struct Phrase {
        std::string key;
        HANDLE mapping=nullptr;
        float* memory=nullptr;
        uint64_t state=0,ticket=0,deadline=0;
        int channel=0,rate=0;
        bool ready=false;
        Clip playback;
        bool active()const noexcept{return !key.empty();}
        bool busy()const noexcept{return active()||playback.refs.load()!=0;}
    } phrase;
    void finishPhrase() noexcept;
    void servicePhrase() noexcept;
    std::string tryPhrase(const Args&);
    std::mutex guard,workerGuard,loaderGuard,mixExport;
    std::deque<std::packaged_task<std::string()>> tasks;
    std::condition_variable waiting;
    bool ending=false,quitting=false,ownerGone=false;
    std::thread thread;
    void loop();
    std::string onControl(std::packaged_task<std::string()> task);
    std::string endMix(const std::string& path,uint64_t flags);
    std::string dispatch(const Args&,std::unique_ptr<Clip>&,uint64_t,uint64_t);
    Command playCommand(const Args&,uint64_t flags,bool timed);
    std::string scheduleScene(const Args&,uint64_t flags);
    std::string status()const;
    std::string close();
    std::string open();
    std::string inspect();
    void poll(bool force=false);
    void invalidate(const std::string&);
    void discard(int id);
    std::string add(int,std::unique_ptr<Clip>);
public:
    explicit Controller(bool fake=false);
    ~Controller();
    std::string execute(std::string line);
    bool ownerExited();
    std::string recoverMuted(const std::string& request);
    uint64_t count()const{return mixer.metrics.callbacks.load();}
    uint64_t failures()const{return mixer.metrics.misses.load();}
    uint64_t maximum()const{return mixer.metrics.peakUs.load();}
    uint64_t average()const{return mixer.metrics.totalUs.load()/std::max<uint64_t>(1,count());}
};
}
