#include "Commands.h"
#include "dsp/Neural.h"
#include <objbase.h>
#include <bcrypt.h>
#include <sddl.h>
#pragma comment(lib,"bcrypt.lib")
#include <charconv>
#include <chrono>
#include <filesystem>
#include <functional>
#include <sstream>
#include <iomanip>
#include <numbers>
#include <stdexcept>
using namespace std::chrono_literals;
namespace relay {
#ifdef RELAY_MIX_EXPORT_TEST
// Deterministic interruption point for the standalone synthetic export test.
void mixExportFlushed();
#endif
namespace {
using std::string;
constexpr size_t MaxCache=128ULL*1024*1024;
// Invalidation can be caused by a stopped audio clock. In that case there
// is no last callback to publish silence. A verified but muted route still
// meters the input and A1, and its actual B1 samples are zeroed by the mixer.
bool currentTelemetry(const Mixer& mixer,uint64_t flags)noexcept{
    return (flags&Online)&&(flags&(Headphones|Route))&&mixer.fault.load()==NoFault;
}
void require(bool b,const char* why){if(!b)throw std::runtime_error(why);}
std::string inputBinding(std::string key,bool windows){
    require(!key.empty(),"No verified microphone identity");
    key.insert(0,windows?"Relay/Input/WASAPI/1/":"Relay/Input/Potato/1/");
    UCHAR digest[32]{};
    require(BCryptHash(BCRYPT_SHA256_ALG_HANDLE,nullptr,0,reinterpret_cast<PUCHAR>(key.data()),ULONG(key.size()),
                       digest,sizeof digest)>=0,"Microphone identity unavailable");
    static constexpr char hex[]="0123456789abcdef";
    std::string token;
    for(auto byte:digest){token+=hex[byte>>4];token+=hex[byte&15];}
    return token;
}
template<typename T> T num(const string& s,T low,T high){
    T v{};
    auto end=s.data()+s.size();
    auto result=std::from_chars(s.data(),end,v);
    require(result.ec==std::errc{}&&result.ptr==end&&v>=low&&v<=high,"Invalid or out-of-range parameter");
    return v;
}
int id(const string&s){return num(s,1,INT_MAX);}
bool flag(const string&s){return num(s,0,1)!=0;}
std::wstring checkedPath(const string& value,const wchar_t* ext){
    auto path=wide(value);
    require(path.size()>=6&&path.size()<32000&&path[1]==L':'&&
        (path[2]==L'\\'||path[2]==L'/')&&path.find(L':',2)==std::wstring::npos,
        "Expected an absolute local path");
    std::wstring drive=path.substr(0,2)+L"\\";
    auto type=GetDriveTypeW(drive.c_str());
    require(type==DRIVE_FIXED||type==DRIVE_REMOVABLE||type==DRIVE_RAMDISK,"Expected a local drive");
    require(!_wcsicmp(std::filesystem::path(path).extension().c_str(),ext),"Unexpected file extension");
    return path;
}
struct File {
    HANDLE value=INVALID_HANDLE_VALUE;
    ~File(){if(value!=INVALID_HANDLE_VALUE)CloseHandle(value);}
};
// File offsets always use the declared 48 kHz stereo source timeline. The
// windowed-sinc resampler computes absolute positions, so trims and loops do
// not accumulate rounding error across asynchronous page boundaries.
struct Kernel {
    static constexpr int phases=320,taps=32;
    std::array<std::array<float,taps>,phases> table{};
    explicit Kernel(int rate) {
        const double cutoff=std::min(1.0,rate/48000.0);
        for(int p=0;p<phases;p++){
            double total=0;
            for(int k=0;k<taps;k++){
                double d=(k-15)-double(p)/phases;
                double x=std::numbers::pi*d;
                double h=(d==0?cutoff:std::sin(x*cutoff)/x)*(.5+.5*std::cos(x/16));
                table[p][k]=float(h);total+=h;
            }
            for(auto& t:table[p])t/=float(total);
        }
    }
};
class DiskSource final : public Source {
    File file;
    int rate=0,original=0,total=0;
    bool fetch(int first,int count,float* dst){
        LARGE_INTEGER offset{};offset.QuadPart=int64_t(first)*8;
        DWORD bytes=DWORD(count)*8,n=0;
        if(!SetFilePointerEx(file.value,offset,nullptr,FILE_BEGIN)||
             !ReadFile(file.value,dst,bytes,&n,nullptr)||n!=bytes)return false;
        for(int i=0;i<2*count;i++)if(!(std::abs(dst[i])<=32))return false;
        return true;
    }
public:
    DiskSource(const string& path,int sr):rate(sr){
        auto name=checkedPath(path,L".f32");
        file.value=CreateFileW(name.c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,nullptr,
                         OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL|FILE_FLAG_RANDOM_ACCESS,nullptr);
        LARGE_INTEGER bytes{};
        require(file.value!=INVALID_HANDLE_VALUE&&GetFileType(file.value)==FILE_TYPE_DISK&&
            GetFileSizeEx(file.value,&bytes),"Prepared clip unavailable");
        require(bytes.QuadPart>0&&bytes.QuadPart%8==0&&bytes.QuadPart<=4LL*3600*48000*8,
                "Prepared clip must be 48 kHz stereo float32 up to 4 hours");
        original=int(bytes.QuadPart/8);
        total=int((int64_t(original)*rate+24000)/48000);
    }
    int frames()const noexcept override{return total;}
    bool read(int start,int count,float* out)override{
        if(start<0||count<=0||count>total-start)return false;
        if(rate==48000)return fetch(start,count,out);
        static const Kernel down(44100),up(96000);
        const auto& kernel=rate==44100?down:up;
        const int from=std::max(0,int(int64_t(start)*48000/rate)-16);
        const int to=std::min(original,int(int64_t(start+count)*48000/rate)+19);
        thread_local std::vector<float> src;
        src.resize(size_t(to-from)*2);
        if(!fetch(from,to-from,src.data()))return false;
        for(int i=0;i<count;i++){
            int64_t phase=(int64_t(start+i)*48000*Kernel::phases+rate/2)/rate;
            int offset=int(phase/Kernel::phases)-15-from;
            const auto& coefs=kernel.table[size_t(phase%Kernel::phases)];
            float l=0,r=0;
            for(int k=0;k<Kernel::taps;k++){
                const size_t j=2*size_t(std::clamp(offset+k,0,to-from-1));
                l+=coefs[k]*src[j];r+=coefs[k]*src[j+1];
            }
            out[2*i]=l;out[2*i+1]=r;
        }
        return true;
    }
};
std::unique_ptr<Clip> loadPcm(const string& path,int rate,int start){
    auto src=std::make_shared<DiskSource>(path,rate);
    auto clip=std::make_unique<Clip>();
    clip->rate=rate;
    auto frames=src->frames();
    if(frames>8*rate){
        clip->stream=src;
        clip->headStart=int((int64_t(start)*rate+24000)/48000);
        require(clip->headStart<frames,"Invalid start of clip");
        frames=std::min(rate/4,frames-clip->headStart);
    }
    clip->pcm.resize(size_t(frames)*2);
    require(src->read(clip->headStart,frames,clip->pcm.data()),"Invalid prepared audio or truncated data");
    return clip;
}
template<class T> struct WipeOnExit {
    std::vector<T>& buffer;
    ~WipeOnExit(){if(!buffer.empty())SecureZeroMemory(buffer.data(),buffer.size()*sizeof(T));}
};
void saveWav(const string& path,int rate,const std::vector<float>& values,
             const char* canceled,const std::function<bool()>& commit){
    auto dest=checkedPath(path,L".wav");
    require(!values.empty(),"No audio recorded yet");
    uint32_t size=uint32_t(values.size()*2);
    std::array<uint32_t,11> header{0x46464952,36+size,0x45564157,0x20746d66,16,
        0x00020001,uint32_t(rate),uint32_t(rate*4),0x00100004,0x61746164,size};
    std::vector<short> pcm(values.size());
    WipeOnExit<short> clear{pcm};
    for(size_t i=0;i<values.size();i++)pcm[i]=short(std::lround(32767.f*std::clamp(values[i],-1.f,1.f)));
    File out{CreateFileW(dest.c_str(),GENERIC_WRITE|DELETE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr)};
    require(out.value!=INVALID_HANDLE_VALUE,"Choose a new writable WAV path");
    // Keep each uncommitted WAV exclusive and delete-pending. If the
    // control owner rejects the final check, unwinding closes and removes it.
    FILE_DISPOSITION_INFO remove{TRUE};
    require(SetFileInformationByHandle(out.value,FileDispositionInfo,&remove,sizeof remove)!=0,
            "Destination cannot stage a private WAV file");
    DWORD written=0;
    if(!WriteFile(out.value,header.data(),44,&written,nullptr)||written!=44||
       !WriteFile(out.value,pcm.data(),size,&written,nullptr)||written!=size||!FlushFileBuffers(out.value)){
        throw std::runtime_error("Cannot finish WAV file");
    }
#ifdef RELAY_MIX_EXPORT_TEST
    mixExportFlushed();
#endif
    require(commit(),canceled);
    remove.DeleteFile=FALSE;
    require(SetFileInformationByHandle(out.value,FileDispositionInfo,&remove,sizeof remove)!=0,
            "Cannot commit WAV file");
}
}
Controller::Controller(bool fake):vm(mixer,fake),
#ifdef RELAY_STANDALONE
    windowsAudio(mixer),
#endif
    simulated(fake) {
    if(fake)note="SIMULATION - synthetic signal only";
    thread=std::thread([this]{loop();});
}
Controller::~Controller(){
    {std::lock_guard lock(guard);ending=true;}
    waiting.notify_all();
    if(thread.joinable())thread.join();
    // In a failed unregister scenario process teardown is preferable to a
    // dangling callback reading storage after its owner is destroyed.
    if(vm.isOpen())ExitProcess(8);
    mixer.cleanup();
}
void Controller::loop(){
    auto hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    auto nextPoll=std::chrono::steady_clock::now()+20ms;
    for(;;){
        std::packaged_task<std::string()> task;
        {
            std::unique_lock lock(guard);
            if(attached)waiting.wait_until(lock,nextPoll,[&]{return ending||!tasks.empty();});
            else waiting.wait(lock,[&]{return ending||!tasks.empty();});
            if(tasks.empty()&&ending)break;
            if(!tasks.empty()){task=std::move(tasks.front());tasks.pop_front();}
        }
        auto now=std::chrono::steady_clock::now();
        if(attached&&now>=nextPoll){
            try {poll();}catch(...){invalidate("Route check failed");}
            nextPoll=now+20ms;
        }
        if(task.valid())task();
        mixer.mix.scrub();
        servicePhrase();
    }
    close();
    finishPhrase();
    if(SUCCEEDED(hr))CoUninitialize();
}
std::string Controller::onControl(std::packaged_task<std::string()> task){
    auto result=task.get_future();
    {std::lock_guard lock(guard);require(!ending,"Engine closing");tasks.push_back(std::move(task));}
    waiting.notify_one();
    return result.get();
}
bool Controller::ownerExited(){
    // Keep an active Potato insert in place. Unregistering it would expose
    // the dry bus to callers. A Windows audio stream owns no such insert.
    return onControl(std::packaged_task<std::string()>([this]() -> std::string {
        ownerGone=true;
        const bool hold=attached&&!windowsMode&&!quitting&&(mixer.status.load()&(Live|Mute));
        mixer.changeFlags(hold?uint64_t(Mute):0ULL,Online|Route|Live|Headphones,true);
        mixer.stopSounds();
        if(hold){
            ++interruptions;
            stagedVoice.clear();stagedSerial=0;cutTicket=0;
            settings=Options{};selectedChannel=0;
            phase="fault";
            note="Previous session interrupted. Recover while muted in Audio setup.";
            return "hold";
        }
        quitting=true;
        close();
        return "exit";
    }))=="exit";
}
std::string Controller::recoverMuted(const std::string& request){
    // Called only by the authenticated owner watcher. A fresh clock edge
    // must arrive *after* the request, without blocking the control thread.
    try{
        require(request=="RECOVER\tVM","Recovery requires the previous Potato route.");
        const auto first=count();
        const auto until=GetTickCount64()+180;
        while(count()==first&&GetTickCount64()<until)Sleep(4);
        return onControl(std::packaged_task<std::string()>([this,first]() -> std::string {
            auto state=mixer.status.load();
            require(ownerGone&&!quitting&&attached&&!windowsMode&&!locked&&phase=="fault"&&
                    mixer.enabled.load()&&(state&FlagMask)==Mute,"No interrupted Potato session is ready.");
            require(first!=count()&&!mixer.fault.load(),"Check the Potato audio clock before recovery.");
            auto check=vm.poll(true);
            require(check.phones&&!check.identities.empty()&&check.identities==route.identities,
                    "Restore the previous B1 and A1 route before recovery.");
            auto message=check.note;
            while(!cache.empty())discard(cache.begin()->first);
            const auto next=(epoch(state)+FlagMask+1)|Mute|Online|Headphones|(check.verified?uint64_t(Route):0ULL);
            require(!mixer.fault.load()&&mixer.status.compare_exchange_strong(state,next),
                    "The audio route changed during recovery.");
            route=std::move(check);note=std::move(message);
            lastCallback=count();lastTick=GetTickCount64();
            phase="attached";ownerGone=false;
            return "OK";
        }));
    }catch(const std::exception& e){return "ERR\t"+field(e.what());}
    catch(...){return "ERR\tRecovery failed.";}
}
std::string Controller::endMix(const std::string& path,uint64_t flags){
    std::unique_lock lock(mixExport,std::try_to_lock);
    require(lock.owns_lock(),"A mix export is already in progress");
    const auto take=mixer.mix.view();
    require(take.ticket&&has(flags,Online|Route|Live)&&!(flags&Mute),"Start an armed mix first");
    require(take.frames>=take.rate,"Wait for at least one second of mix audio");
    auto samples=mixer.mix.snapshot(take);
    WipeOnExit<float> clear{samples};
    require(!samples.empty()&&mixer.status.load()==flags,"Mix was canceled or the route changed");
    // WAV conversion, writing and flushing run on the requesting pipe thread.
    // The control owner keeps processing mute, reset and route interruptions.
    saveWav(path,take.rate,samples,"Mix canceled or route changed while saving",[&]{
        return onControl(std::packaged_task<std::string()>([&]() -> std::string {
            if(!attached||phase!="attached"||locked||quitting)return "invalid";
            poll(true);
            if(!attached||phase!="attached"||locked||mixer.fault||
               mixer.status.load()!=flags||mixer.metrics.rate.load()!=take.rate||
               !mixer.mix.finish(take.ticket))return "invalid";
            return !mixer.fault&&mixer.status.load()==flags?"OK":"invalid";
        }))=="OK";
    });
    return "OK\t"+std::to_string(take.rate)+"\t"+std::to_string(take.frames);
}
std::string Controller::execute(std::string line){
    try{
        if(line.starts_with("\xEF\xBB\xBF"))line.erase(0,3);
        if(line.ends_with('\r'))line.pop_back();
        require(!line.empty()&&line.size()<=65535,"Bad command length");
        for(unsigned char c:line)require(c>=32||c=='\t',"Invalid control character");
        Args args;
        for(size_t from=0;;){
            size_t end=line.find('\t',from);
            args.push_back(line.substr(from,end-from));
            require(args.size()<=32,"Too many parameters");
            if(end==string::npos)break;
            from=end+1;
        }
        std::unique_ptr<Clip> incoming;
        auto& op=args[0];
        const auto snapshot=mixer.status.load();
        if(op=="LOAD"&&(args.size()==3||args.size()==4)){
            std::lock_guard lock(loaderGuard);
            id(args[1]);
            auto rate=mixer.metrics.rate.load();
            incoming=loadPcm(args[2],supported(rate)?rate:48000,args.size()==4?num(args[3],0,691200000):0);
        }
        uint64_t serial=0;
        if(op=="VCOMMIT"){
            require(args.size()==2,"Expected a voice selection ticket");
            const auto ticket=num<uint64_t>(args[1],1,UINT64_MAX);
            std::lock_guard lock(workerGuard);
            int voice=0;
            auto check=[&]{
                require(ticket==stagedSerial&&ticket==mixer.voiceSerial.load()&&
                    epoch(snapshot)==epoch(mixer.status.load()),"Voice request superseded");
            };
            onControl(std::packaged_task<string()>([&]{
                check();
                voice=num(stagedVoice[1],21,24);
                return "OK";
            }));
            // This wait runs only on the requesting preparation connection.
            // The control owner can still dispatch PLAY, RELEASE, STOP and Clean.
            bool ok=ensureNeuralWorker(mixer.metrics.rate,mixer.metrics.frames,voice);
            return onControl(std::packaged_task<string()>([&]{
                check();
                stagedSerial=0;
                Args selection=std::move(stagedVoice);
                if(!ok&&(selection.size()==6||flag(selection[6])))mixer.silenceUntilReady=ticket;
                require(ok,voice==24?"Train or restore a valid local voice profile first":"Neural worker unavailable");
                return dispatch(selection,incoming,ticket,snapshot);
            }));
        }
        if(op=="VOICE"||op=="VADJUST"||op=="VSTAGE"){
            require(args.size()==6||args.size()==7||args.size()==9||args.size()==10,"Expected ID, amount, pitch, tone, room and optional lock, studio, formant, rack");
            auto voice=num(args[1],0,25);
            num(args[2],0.f,1.f);num(args[3],-12.f,12.f);num(args[4],0.f,1.f);num(args[5],0.f,1.f);
            bool failQuiet=args.size()==6||flag(args[6]);
            if(args.size()>=9){flag(args[7]);num(args[8],-6.f,6.f);}
            RackSettings checked{};
            if(args.size()==10)require(RackSettings::decode(args[9],mixer.metrics.rate,checked),"Invalid voice rack");
            require(!voice||(has(snapshot,Live|Route|Online)&&!(snapshot&Mute)),"Arm B1 before selecting a voice");
            require(!voice||selectedChannel.load()!=0,"Confirm a microphone channel first");
            const bool adjust=op=="VADJUST";
            if(adjust||op=="VSTAGE")require(voice>=21&&voice<=24,"Select a neural voice first");
            // Parameter edits follow the last selection in FIFO order. They
            // cannot supersede a selection, read a profile, or restart a worker.
            serial=adjust?mixer.voiceSerial.load():++mixer.voiceSerial;
            if(op=="VOICE"&&voice>=21&&voice<=24){
                std::lock_guard lock(workerGuard);
                require(serial==mixer.voiceSerial.load(),"Voice request superseded");
                if(failQuiet&&(mixer.metrics.voice.load()!=voice||neuralStatus()!=1))mixer.silenceUntilReady=serial;
                bool ok=ensureNeuralWorker(mixer.metrics.rate,mixer.metrics.frames,voice);
                if(epoch(snapshot)!=epoch(mixer.status)){
                    auto previous=serial;mixer.silenceUntilReady.compare_exchange_strong(previous,0);
                    return "ERR\tRoute changed while preparing voice";
                }
                if(!ok&&failQuiet&&serial==mixer.voiceSerial.load())mixer.silenceUntilReady=serial;
                require(ok,voice==24?"Train or restore a valid local voice profile first":"Neural worker unavailable");
            }
        }
        if(op=="MIX"&&args.size()==3&&args[1]=="END")return endMix(args[2],snapshot);
        if((op=="SAVE"&&args.size()==3)||(op=="CAPTURE"&&args.size()==3&&args[1]=="END")){
            const auto take=mixer.history.ticket();
            const auto mode=uint32_t(take);
            const auto recording=op=="CAPTURE";
            require(mode&&recording==(mode==History::recording),"Enable replay or start recording first");
            auto rate=mixer.metrics.rate.load();
            require(has(snapshot,Route|Online)&&!(snapshot&Mute),"No recordable mic");
            auto samples=mixer.history.snapshot(recording?30:num(args[1],1,30),rate,take);
            WipeOnExit<float> clear{samples};
            require(epoch(snapshot)==epoch(mixer.status),"Recording invalidated by a route change");
            // A cancellation can arrive on another connection during conversion
            // or disk I/O. Only publish the same session and take. A successful
            // recording is consumed once, while replay remains available.
            saveWav(args[2],rate,samples,"Recording canceled or route changed while saving",[&]{
                return onControl(std::packaged_task<std::string()>([&]() -> std::string {
                    if(!attached||phase!="attached"||locked||ownerGone||quitting)return "invalid";
                    poll(true);
                    auto valid=[&]{
                        const auto flags=mixer.status.load();
                        return attached&&phase=="attached"&&!mixer.fault&&
                               epoch(flags)==epoch(snapshot)&&has(flags,Route|Online)&&!(flags&Mute)&&
                               mixer.metrics.rate.load()==rate;
                    };
                    if(!valid())return "invalid";
                    const bool current=recording?mixer.history.finish(take):mixer.history.ticket()==take;
                    return current&&valid()?"OK":"invalid";
                }))=="OK";
            });
            return "OK";
        }
        std::packaged_task<std::string()> task([&]{
            require(!serial||serial==mixer.voiceSerial.load(),"Voice request superseded");
            if(op=="CLOCK"||op=="PLAY"||op=="PLAYPADS"||(op=="ARM"&&args.size()==2&&args[1]!="0"))
                require(epoch(snapshot)==epoch(mixer.status.load()),"Audio route changed");
            if(op=="VSTAGE"||(op=="VADJUST"&&serial&&serial==stagedSerial)){
                if(op=="VADJUST"&&args[1]!=stagedVoice[1])return string("OK");
                require(epoch(snapshot)==epoch(mixer.status.load()),"Route changed while preparing voice");
                stagedVoice=args;stagedVoice[0]="VOICE";stagedSerial=serial;
                if((args.size()==6||flag(args[6]))&&
                   (mixer.metrics.voice.load()!=num(args[1],21,24)||neuralStatus()!=1))
                    mixer.silenceUntilReady=serial;
                return op=="VSTAGE"?"OK\t"+std::to_string(serial):string("OK");
            }
            return dispatch(args,incoming,serial,snapshot);
        });
        return onControl(std::move(task));
    }catch(const std::exception& e){return "ERR\t"+field(e.what());}
}
std::string Controller::status()const{
    const auto& m=mixer.metrics;
    auto flags=mixer.status.load();
    const bool current=currentTelemetry(mixer,flags);
    InputLevels input;
    SignalPeaks peaks;
    if(current){
        if(!m.signal.readBlock(flags,peaks,input)){
            std::this_thread::yield();
            m.signal.readBlock(flags,peaks,input);
        }
        if(flags!=mixer.status.load()||!currentTelemetry(mixer,flags)){peaks={};input={};}
    }
    std::ostringstream result;
    result<<std::setprecision(7)<<"OK\t"<<phase<<'\t'<<field(note)<<'\t'<<m.rate.load()<<'\t'<<m.frames.load()
        <<'\t'<<bool(flags&Live)<<'\t'<<bool(flags&Mute)<<'\t'<<input.left<<'\t'<<input.right
        <<'\t'<<peaks.mix<<'\t'<<peaks.monitor<<'\t'<<(current?m.count.load():0)
        <<'\t'<<(current?m.voice.load():0)<<'\t'<<(current&&m.preview.load())
        <<'\t'<<m.misses.load()<<'\t'<<m.lastUs.load()<<'\t';
    bool first=true;
    if(current)for(auto& t:m.tokens){auto token=t.load();if(!token)break;if(!first)result<<',';first=false;result<<token;}
    result<<'\t'<<neuralStatus()<<'\t'<<input.correlation<<'\t'<<m.drops.load()<<'\t'<<m.overflows.load()
          <<'\t'<<(input.callback?input.callback:m.callbacks.load())<<'\t'<<m.peakUs.load()<<'\t'<<mixer.history.mode()
          <<'\t'<<(mixer.silenceUntilReady.load()!=0)<<'\t'<<streamer.streams()<<'\t'<<(current?m.guardGain.load():1);
    result<<'\t';
    const int rate=m.rate.load();
    if(current&&supported(rate)){
        auto source=[rate](int frames){return (int64_t(frames)*48000+rate/2)/rate;};
        TransportItem row;
        for(int i=0;mixer.readItem(i,row);++i){
            if(i)result<<',';
            result<<row.token<<':'<<source(row.pos-row.start)<<':'<<source(row.end-row.start)<<':'<<row.flags
                <<':'<<std::lround(row.level*1000)<<':'<<(int64_t(row.fadeLeft)*1000+rate-1)/rate;
        }
    }
    result<<'\t'<<m.rejected.load()<<'\t'<<interruptions<<'\t'<<locked;
    if(ownerGone)result<<"\t1";
    else if(!windowsMode&&phase=="attached"&&has(flags,Online|Headphones)&&!(flags&Route)){
        // Keep legacy STATUS and the ownerGone position intact. Only a
        // verified strip mute has this extension. Token 0 is preview-only.
        result<<"\t0\t1\t"<<(padsOnly(flags)?epoch(flags):0);
    }
    return result.str();
}
std::string Controller::health(int version)const{
    const auto& m=mixer.metrics;
    const auto times=m.timing.summarize();
    const auto flags=mixer.status.load();
    const bool current=currentTelemetry(mixer,flags);
    std::ostringstream out;
    out<<"OK\t"<<version<<'\t'<<times.total<<'\t'<<times.median<<'\t'<<times.p99<<'\t'<<times.p999
       <<'\t'<<m.misses.load()-initialMisses<<'\t'<<m.drops.load()-initialDrops<<'\t'<<m.overflows.load()-initialOverflows
       <<'\t'<<std::setprecision(7)<<(current?m.guardGain.load():1)<<'\t'<<route.masterDb<<'\t'<<(windowsMode?-1:route.equalizer)
       <<'\t'<<(current?m.correlation.load():0)<<'\t'<<m.rate.load()<<'\t'<<m.frames.load();
    if(version>=2){
        const auto usage=m.timing.summarizePeriods();
        out<<'\t'<<usage.total<<'\t'<<usage.p99<<'\t'<<usage.p999;
    }
    if(version>=3){
        SignalPeaks peaks,held;
        const bool valid=current&&m.signal.read(flags,peaks,version>=4?&held:nullptr)&&flags==mixer.status.load()&&currentTelemetry(mixer,flags);
        if(!valid){peaks={};held={};}
        const auto& c=m.packets;
        out<<'\t'<<peaks.speech<<'\t'<<peaks.pads<<'\t'<<peaks.mix<<'\t'<<peaks.monitor<<'\t'<<valid
           <<'\t'<<c.discontinuities.load()<<'\t'<<c.micMissing.load()<<'\t'<<c.sendMissing.load()
           <<'\t'<<c.micDiscarded.load()<<'\t'<<c.sendDiscarded.load()<<'\t'<<windowsMode;
        if(version>=4)out<<'\t'<<held.speech<<'\t'<<held.pads<<'\t'<<held.mix<<'\t'<<held.monitor;
    }
    return out.str();
}
std::string Controller::inspect(){
    if(attached){poll(true);return phase=="attached"?"OK":"ERR\t"+note;}
#ifdef RELAY_STANDALONE
    if(windowsMode){phase="ready";note="Windows audio - choose mic and headphones";return "OK";}
#endif
    auto result=vm.inspect();
    if(result!="OK"){phase="offline";note=result.substr(4);return result;}
    route=vm.poll(true);
    note=route.note;
    phase=route.phones?"ready":"fault";
    return route.phones?"OK":"ERR\t"+note;
}
std::string Controller::open(){
    if(attached)return phase=="attached"?"OK":"ERR\tDisconnect and retry";
    require(!locked,"Unlock Windows before connecting");
    auto check=inspect();if(check!="OK")return check;
    require(!vm.isOpen(),"Disconnect the previous audio callback before attaching");
    mixer.prepare();
    mixer.metrics.timing.clear();
    mixer.metrics.packets.clear();
    initialMisses=mixer.metrics.misses.load();initialDrops=mixer.metrics.drops.load();initialOverflows=mixer.metrics.overflows.load();
    mixer.fault=NoFault;
    mixer.enabled=false;
    mixer.changeFlags(0,FlagMask,true);
    auto result=
#ifdef RELAY_STANDALONE
        windowsMode?windowsAudio.attach():
#endif
        vm.attach();
    if(result!="OK"){
        phase="fault";note=result.substr(4);
        if(!vm.isOpen())mixer.cleanup();
        return result;
    }
    attached=true;
    phase="attached";
    lastCallback=mixer.metrics.callbacks.load();lastTick=GetTickCount64();
    poll(true);
    if(phase!="attached"){auto msg=note;close();note=msg;phase="fault";return "ERR\t"+note;}
    mixer.changeFlags(Online|Headphones|((windowsMode||route.verified)?uint64_t(Route):0ULL),Live|Mute|Route,true);
    mixer.enabled=true;
    Command options;options.op=Op::SetOptions;options.options=settings;mixer.send(options);
    return "OK";
}
std::string Controller::close(){
    mixer.changeFlags(0,Online|Live|Route|Headphones,true);
    mixer.enabled=false;
    auto result=
#ifdef RELAY_STANDALONE
        windowsMode?windowsAudio.detach():
#endif
        vm.close();
    if(result!="OK"){phase="fault";note=result.substr(4);return result;}
    attached=false;
    for(auto& entry:cache)entry.second.pinned=false;
    mixer.cleanup();
    mixer.changeFlags(0,FlagMask,true);
    phase="offline";
    note=simulated?"SIMULATION - disconnected":"Disconnected";
    return "OK";
}
void Controller::invalidate(const std::string& reason){
    if(phase!="fault")mixer.changeFlags(0,Online|Route|Live|Headphones,true);
    phase="fault";note=reason+" - Disconnect and reconnect";
}
void Controller::poll(bool force){
    if(!attached||phase=="fault")return;
    if(mixer.fault.load()!=NoFault){
        const auto why=mixer.fault.load()==InvalidLayout?"Unexpected layout":mixer.fault.load()==FormatChanged?
            "Audio format changed":"Audio stream lost";
        // Never detach a latched mute behind the user's back.
        if(!(mixer.status.load()&Mute))close();
        invalidate(why);return;
    }
    auto count=mixer.metrics.callbacks.load(),tick=GetTickCount64();
    if(lastCallback!=count){lastCallback=count;lastTick=tick;}
    if(tick-lastTick>1000){invalidate("Audio clock stopped");return;}
#ifdef RELAY_STANDALONE
    if(windowsMode){
        if(!windowsAudio.healthy())invalidate("Windows audio stopped");
        else note=windowsAudio.note();
        return;
    }
#endif
    auto check=vm.poll(force);
    if(!check.phones){invalidate(check.note);return;}
    if(!route.identities.empty()&&route.identities!=check.identities){invalidate("Audio device identity changed");return;}
    if(check.verified!=route.verified&&(mixer.status.load()&Online)){
        // A strip transition invalidates every take, voice and playback.
        // Leave Online/Headphones untouched in case the callback just failed.
        ++interruptions;
        settings.listen=false;
        mixer.changeFlags(check.verified?uint64_t(Route):0ULL,Live|Route,true);
    }
    note=check.note;
    route=check;
}
void Controller::discard(int key){
    auto it=cache.find(key);
    if(it==cache.end())return;
    if(it->second.clip->refs.load())retired.push_back(std::move(it->second.clip));
    cache.erase(it);
}
std::string Controller::add(int key,std::unique_ptr<Clip> c){
    int rate=mixer.metrics.rate.load();
    require(c&&(!rate||c->rate==rate),"Audio rate changed. Reload this pad.");
    std::erase_if(retired,[](auto& p){return !p->refs.load();});
    size_t total=c->pcm.size()*4;
    for(auto& p:retired)total+=p->pcm.size()*4;
    for(auto& [k,v]:cache)if(k!=key||v.clip->refs.load())total+=v.clip->pcm.size()*4;
    while(total>MaxCache||cache.size()>=50000){
        auto victim=cache.end();
        for(auto it=cache.begin();it!=cache.end();++it)if(it->first!=key&&!it->second.pinned&&!it->second.clip->refs.load()&&
              (victim==cache.end()||it->second.touched<victim->second.touched))victim=it;
        require(victim!=cache.end(),"Active or pinned clips fill the audio cache");
        total-=victim->second.clip->pcm.size()*4;
        cache.erase(victim);
    }
    discard(key);cache[key]={std::move(c),++stamp};
    return "OK";
}
#include "Phrase.inl"
Command Controller::playCommand(const Args& a,uint64_t flags,bool timed){
    Command c;
    require(!phrase.active(),"Finish the current recording or preview first.");
    const bool deadline=!timed&&(a.size()==19||a.size()==21);
    require(deadline||a.size()==13||a.size()==18||a.size()==20,"Incorrect number of PLAY parameters");
    if(deadline){
        c.cueDeadline=num<uint64_t>(a.back(),1,INT64_MAX);
        require(!flag(a[3]),"Previews cannot have a live expiry");
        require(Mixer::cueClock()<=c.cueDeadline,"Clip loaded too late. Press again to play.");
    }
    auto& p=c.play;
    p.id=id(a[1]);p.token=id(a[2]);p.preview=flag(a[3]);p.loop=flag(a[4]);
    require(p.preview?bool(flags&Headphones):((flags&Live)&&!(flags&Mute)),
            "Arm B1 before playing live. Use preview for headphones");
    auto it=cache.find(p.id);
    int sr=mixer.metrics.rate.load();
    require(it!=cache.end()&&it->second.clip->rate==sr,"Clip not loaded");
    it->second.touched=++stamp;
    p.clip=it->second.clip.get();
    p.gain=num(a[5],0.f,4.f);p.pan=num(a[6],-1.f,1.f);
    auto frame=[sr](int v){return int((int64_t(v)*sr+24000)/48000);};
    p.start=frame(num(a[7],0,INT_MAX/2));
    int end=num(a[8],0,INT_MAX/2);
    p.end=end?std::min(frame(end),p.clip->frames()):p.clip->frames();
    require(p.end>p.start,"Empty trim range");
    p.fadeIn=int(double(num(a[9],0.f,300000.f))*sr*.001);
    p.fadeOut=int(double(num(a[10],0.f,300000.f))*sr*.001);
    p.group=num(a[11],0,INT_MAX);p.copies=num(a[12],1,32);
    if(a.size()>=18){
        p.liveSend=num(a[13],0.f,2.f);
        p.monitorSend=num(a[14],0.f,2.f);
        p.duck=flag(a[15]);
        p.others=num(a[16],0,2);
        int overlap=int(std::lround(double(num(a[17],0.f,200.f))*sr*.001));
        if(p.loop)p.crossfade=std::min(overlap,(p.end-p.start)/2);
    }
    if(a.size()>=20){p.priority=num(a[18],0,2);p.protect=flag(a[19]);}
    if(p.clip->stream){
        const auto headEnd=p.clip->headStart+int(p.clip->pcm.size()/2);
        p.residentEnd=p.start>=p.clip->headStart&&p.start<headEnd?std::min(headEnd,p.end):p.start;
        require(!c.cueDeadline||p.residentEnd>p.start,"Reload at the trim start before timed playback");
        require(p.crossfade<=p.residentEnd-p.start,"Reload at the trim start to crossfade this loop");
        if(p.residentEnd<p.end){
            require(!timed,"Audio clock needs short sounds that fit in memory.");
            p.stream=streamer.start(p.clip->stream,p.residentEnd,p.end,p.loop);
            require(p.stream,"Too many active sound streams");
        }
    }
    return c;
}
// Control-thread wire format. Parse the entire plan and hold no extra audio
// references until admission. The mixer retains them in one transaction.
std::string Controller::scheduleScene(const Args& a,uint64_t flags){
    require(a.size()==5,"Expected a clock handle, duration, sample rate and cue list");
    require(has(flags,Online|Route|Live)&&!(flags&Mute)&&!mixer.fault.load(),"Enable live output to start a scene. Nothing was queued.");
    require(!phrase.active(),"Finish the current recording or preview first.");
    const int handle=id(a[1]),duration=num(a[2],100,180000),sr=num(a[3],44100,96000);
    require(supported(sr)&&sr==mixer.metrics.rate.load(),"Audio route changed");
    const auto frame=[sr](int ms){return int((int64_t(ms)*sr+500)/1000);};
    const auto& text=a[4];
    require(!text.empty()&&text.size()<=32768,"Invalid audio clock length");
    std::vector<TimedCue> events;
    events.reserve(64);
    int last=0;
    bool any=false;
    for(size_t start=0;;){
        require(events.size()<64,"Each scene holds up to 64 cues.");
        auto end=text.find(';',start);
        auto line=text.substr(start,end-start);
        auto first=line.find(',');
        require(first!=std::string::npos,"Invalid audio clock cue");
        last=num(line.substr(0,first),last,duration-1);
        Args fields;
        for(size_t pos=first+1;;){
            auto next=line.find(',',pos);
            require(fields.size()<20&&next!=pos&&pos<line.size(),"Invalid audio clock parameters");
            fields.push_back(line.substr(pos,next-pos));
            if(next==std::string::npos)break;
            pos=next+1;
        }
        Command action;
        if(fields[0]=="PLAY"){
            require(fields.size()==20&&!flag(fields[3]),"Audio clock requires a live pad");
            action=playCommand(fields,flags,true);
            for(const auto& earlier:events)require(earlier.action.op!=Op::Trigger||
                earlier.action.play.token!=action.play.token,"Duplicate audio clock token");
            any=true;
        }else if(fields[0]=="STOPID"&&fields.size()==2){
            action.op=Op::StopId;action.id=id(fields[1]);
        }else if(fields[0]=="RAMP"&&fields.size()==4){
            action.op=Op::SceneRamp;action.id=id(fields[1]);
            action.itemLevel=num(fields[2],0.f,2.f);
            action.itemValue=frame(num(fields[3],1,180000));
        }else throw std::runtime_error("Invalid audio clock action");
        events.push_back({frame(last),action});
        if(end==std::string::npos)break;
        start=end+1;
    }
    require(any,"Audio clock needs a Play sound cue.");
    require(mixer.schedule(handle,frame(duration),events.data(),int(events.size()),flags),
            "Audio clock busy or route changed. Nothing was queued.");
    return "OK";
}
std::string Controller::dispatch(const Args& a,std::unique_ptr<Clip>& incoming,uint64_t serial,uint64_t snapshot){
    auto& op=a[0];
    const auto arity=[&](size_t n){require(a.size()==n,"Incorrect number of parameters");};
    if(op=="STATUS"){arity(1);return status();}
    if(op=="HEALTH"){
        if(a.size()==2&&a[1]=="HOLD")return health(4);
        if(a.size()==2&&a[1]=="SIGNAL")return health(3);
        if(a.size()==2&&a[1]=="PERIOD")return health(2);
        arity(1);return health(1);
    }
    if(op=="QUIT"){arity(1);auto r=close();if(r=="OK")quitting=true;return r;}
    if(op=="LOCK"||op=="UNLOCK"||op=="SUSPEND"){
        arity(1);
        if(op!="SUSPEND")locked=op=="LOCK";
        if(locked||op=="SUSPEND"){++interruptions;mixer.changeFlags(0,Live,true);mixer.stopSounds();}
        return "OK";
    }
    require(!ownerGone,"The previous Relay session is muted. Reconnect to continue.");
    require(!quitting,"Engine closing");
    const auto interrupted="Playback interrupted. Try again.";
    const auto mute=[&](bool on){
        require(attached,"No active route");
        require(!locked||on,"Unlock Windows before unmuting");
        require(!cutTicket||on,interrupted);
        if(on){mixer.changeFlags(Mute,Live,true);return;}
        require(!padsOnly(snapshot),"Stop pads-only output before unmuting");
        poll(true);
        require(phase=="attached"&&mixer.unmute(snapshot),"Route changed. Check the route before unmuting.");
    };
    if(op=="CUT"){
        arity(3);
        const int ticket=id(a[1]);
        if(flag(a[2]))mute(true);
        else mixer.stopSounds();
        // A second emergency supersedes a lost client. A failed request
        // must leave the preceding ticket intact.
        cutTicket=ticket;
        return "OK";
    }
    if(op=="CUTEND"){
        arity(2);
        if(id(a[1])==cutTicket)cutTicket=0;
        return "OK";
    }
    if(cutTicket&&(op=="PLAY"||op=="PLAYPADS"||op=="CLOCK"||op=="SOLO"||
                   (op=="PHRASE"&&a.size()>1&&a[1]=="PLAY")))
        return string("ERR\t")+interrupted;
    if(op=="PHRASE")return tryPhrase(a);
    if(op=="SIMSTRIP"){
        arity(2);
        require(simulated&&attached&&!windowsMode&&!locked,"Simulation only");
        vm.simulateStrip(flag(a[1]));
        poll(true);
        return "OK";
    }
    if(op=="INSPECT"){arity(1);return inspect();}
    if(op=="INPUTID"){
        arity(1);poll(true);
        require(attached&&phase=="attached"&&!locked&&!mixer.fault&&has(mixer.status,Online|Headphones),
                "Connect a verified input before checking its identity");
        auto source=
#ifdef RELAY_STANDALONE
            windowsMode?windowsAudio.inputId():
#endif
            vm.inputId();
        return "OK\t"+inputBinding(std::move(source),windowsMode);
    }
    if(op=="ATTACH"){arity(1);return open();}
    if(op=="DETACH"){arity(1);return close();}
#ifdef RELAY_STANDALONE
    if(op=="BACKEND"){
        arity(2);
        require(!attached&&!vm.isOpen(),"Disconnect before changing backend");
        require(a[1]=="VM"||a[1]=="WASAPI","Expected VM or WASAPI");
        require(!simulated||a[1]=="VM","WASAPI unavailable in fake mode");
        if(vm.close()!="OK")return "ERR\tClose failed";
        windowsMode=a[1]=="WASAPI";
        phase="offline";
        note=windowsMode?"Windows audio - disconnected":simulated?"SIMULATION - disconnected":"Potato - disconnected";
        return "OK";
    }
    if(op=="WASAPI"){require(!simulated,"WASAPI unavailable in fake mode");return windowsAudio.command(a);}
#endif
    if(op=="UNCLOCK"){arity(2);mixer.cancelSchedule(id(a[1]));return "OK";}
    if(op=="CLOCKINFO"){
        arity(2);
        int frame=0;uint64_t started=0;
        if(!mixer.scheduleProgress(id(a[1]),frame,started))return "OK\t-1\t0";
        return "OK\t"+std::to_string(frame)+"\t"+std::to_string(started);
    }
    if(op=="STOP"){arity(1);mixer.stopSounds();return "OK";}
    if(op=="MIX"){
        require(a.size()>=2,"Expected MIX START, STATUS, END, CANCEL or RESET");
        if(a[1]=="CANCEL"||a[1]=="RESET"){
            arity(2);mixer.mix.cancel();return "OK";
        }
        if(a[1]=="STATUS"){
            arity(2);
            auto take=mixer.mix.view();
            if(!take.ticket)return "OK\tidle\t0\t0\t0";
            return string("OK\t")+(take.frames==take.target?"ready":"capturing")+
                "\t"+std::to_string(take.frames)+"\t"+std::to_string(take.target)+"\t"+std::to_string(take.rate);
        }
        require(a[1]=="START","Expected MIX START, STATUS, END, CANCEL or RESET");
        arity(3);
        const int seconds=num(a[2],1,10);
        require(attached&&phase=="attached"&&!locked,"Connect a valid route first");
        poll(true);
        const auto flags=mixer.status.load();
        int rate=mixer.metrics.rate.load();
        require(attached&&phase=="attached"&&!mixer.fault&&supported(rate)&&
                has(flags,Online|Route|Live)&&!(flags&Mute),"Arm a verified route before recording the mix");
        require(mixer.mix.start(seconds,rate),"Finish or reset the current mix first");
        if(flags!=mixer.status.load()||mixer.fault.load()){
            mixer.mix.cancel();return "ERR\tAudio route changed before mix capture";
        }
        return "OK";
    }
    if(op=="MUTE"){
        arity(2);mute(flag(a[1]));
        return "OK";
    }
    if(op=="ARM"){
        arity(2);
        const bool pads=a[1]=="PADS";
        if(!pads&&!flag(a[1])){mixer.changeFlags(0,Live,true);return "OK";}
        require(!cutTicket,interrupted);
        require(!phrase.busy(),"Finish the current recording or preview first.");
        const auto before=mixer.status.load();
        poll(true);
        require(attached&&phase=="attached"&&!locked&&!mixer.fault,"Check the route first");
        const auto now=mixer.status.load();
        require(epoch(before)==epoch(now),"Route changed. Check the route and enable output again.");
        require(!(now&Mute),"Unmute B1 first");
        if(pads){
            require(!windowsMode&&!route.verified&&route.phones&&has(now,Online|Headphones)&&
                    !(now&(Live|Route)),"Mute strip 1 and verify A1 before enabling pads");
            settings.listen=false;
            require(mixer.armPads(settings),"Route changed or controls busy. Check the route and enable output again.");
            return "OK";
        }
        require(now&Route,"Mic strip muted. Only sound pads are available.");
        // An old sidetone must never resume on the first newly armed block,
        // even if the desktop is hidden or its OPTIONS refresh is delayed.
        if(!(mixer.status.load()&Live))settings.listen=false;
        require(mixer.arm(settings),"Route changed or controls busy. Check the route and enable output again.");
        return "OK";
    }
    if(op=="LOAD"){require(a.size()==3||a.size()==4,"Expected clip ID, .f32 path and optional start frame");return add(id(a[1]),std::move(incoming));}
    if(op=="UNLOAD"){arity(2);discard(id(a[1]));return "OK";}
    // Only the serialized control owner mutates residency. The callback
    // already holds independent references to each active clip.
    if(op=="PIN"||op=="UNPIN"){
        arity(2);
        auto it=cache.find(id(a[1]));
        if(op=="UNPIN"){
            if(it!=cache.end())it->second.pinned=false;
            return "OK";
        }
        require(attached&&phase=="attached"&&!locked&&!mixer.fault,"Connect audio before pinning");
        if(it==cache.end()||it->second.clip->rate!=mixer.metrics.rate.load())return "OK\t0";
        auto& item=it->second;
        const size_t bytes=item.clip->pcm.size()*sizeof(float);
        if(!item.pinned){
            size_t count=0,total=bytes;
            for(const auto& entry:cache)if(entry.second.pinned){
                ++count;total+=entry.second.clip->pcm.size()*sizeof(float);
            }
            require(count<64,"Keep up to 64 sounds ready.");
            require(total<=MaxCache/2,"The ready list exceeds 64 MiB.");
            item.pinned=true;
        }
        return "OK\t"+std::to_string(bytes);
    }
    if(op=="PLAYRESULT"){
        const bool timing=a.size()==3&&a[2]=="TIME";
        if(!timing)arity(2);
        const auto order=num<uint64_t>(a[1],1,INT64_MAX);
        const auto state=mixer.cueResult(order);
        auto result="OK\t"+std::to_string(state);
        if(timing&&(state==Mixer::CueStarted||state==4)){
            int offset=-1;
            const auto when=mixer.cueTime(order,offset);
            result+="\t"+std::to_string(when)+"\t"+std::to_string(offset);
        }
        return result;
    }
    if(op=="PINNED"){
        arity(2);
        auto it=cache.find(id(a[1]));
        if(!attached||phase!="attached"||it==cache.end()||!it->second.pinned||
           it->second.clip->rate!=mixer.metrics.rate.load())return "OK\t0";
        return "OK\t"+std::to_string(it->second.clip->pcm.size()*sizeof(float));
    }
    if(op=="CACHED"){
        arity(2);
        auto it=cache.find(id(a[1]));
        return it!=cache.end()&&it->second.clip->rate==mixer.metrics.rate.load()?"OK\t1":"OK\t0";
    }
    Command c;
    if(op=="OPTIONS"){
        arity(8);
        Options options{};
        options.channel=num(a[1],0,3);options.monitor=flag(a[2]);options.listen=flag(a[3]);
        options.live=num(a[4],0.f,4.f);options.local=num(a[5],0.f,4.f);
        options.duckDb=num(a[6],0.f,40.f);options.center=flag(a[7]);
        if(attached&&phase=="attached"){
            require(!options.listen||(mixer.status.load()&Route),"Mic strip muted. Only sound pads are available.");
            c.op=Op::SetOptions;c.options=options;
            require(mixer.send(c),"Options queue busy");
        }
        selectedChannel=options.channel;settings=options;
        return "OK";
    }
    if(op=="CAPTURE"&&a.size()==2&&a[1]=="CANCEL"){mixer.history.cancel();return "OK";}
    if(op=="REPLAY"&&a.size()==2&&a[1]=="0"){mixer.history.cancel();return "OK";}
    require(attached&&phase=="attached"&&!locked,"Connect a valid route first");
    auto flags=mixer.status.load();
    if(op=="CLOCK")return scheduleScene(a,flags);
    if(op=="CAPTURE"||op=="REPLAY"){
        arity(2);
        require(!phrase.active(),"Finish the current recording or preview first.");
        require(!(flags&Mute)&&has(flags,Route|Online),"No recordable mic");
        require(mixer.history.mode()!=History::recording,"Finish the current recording first");
        uint32_t mode=History::recording;
        if(op=="CAPTURE"){
            require(a[1]=="BEGIN","Expected BEGIN, END or CANCEL");
        }else{
            int seconds=num(a[1],5,30);
            require(seconds==5||seconds==15||seconds==30,"Use a 5, 15 or 30 second replay");
            mode=uint32_t(seconds);
        }
        require(mixer.history.start(mode,mixer.metrics.rate.load()),"Cannot prepare replay or recording");
        if(flags!=mixer.status.load()||mixer.fault.load()){
            mixer.history.cancel();return "ERR\tAudio route changed before recording";
        }
        return "OK";
    }
    if(op=="VOICE"||op=="VADJUST"){
        c.op=Op::SetVoice;c.voiceSerial=serial;c.adjustVoice=op=="VADJUST";
        c.voice={num(a[1],0,25),num(a[2],0.f,1.f),num(a[3],-12.f,12.f),num(a[4],0.f,1.f),num(a[5],0.f,1.f)};
        c.voice.lock=a.size()==6||flag(a[6]);
        if(a.size()==10)require(RackSettings::decode(a[9],mixer.metrics.rate,c.voice.rack),"Invalid voice rack");
        if(a.size()>=9&&c.voice.id>=21&&c.voice.id<=24){
            c.voice.studio=flag(a[7]);c.voice.formant=num(a[8],-6.f,6.f);
        }
        require(!c.voice.id||settings.channel,"Confirm a microphone channel first");
        require(!c.voice.id||(has(flags,Live|Route)&&!(flags&Mute)),"Arm B1 before selecting a voice");
    }else if(op=="PLAYPADS"){
        // A late normal PLAY cannot become a pads-only trigger, and an old
        // pads-only request cannot cross a mute, re-arm or route transition.
        require(!windowsMode&&padsOnly(flags)&&a.size()>4&&
                a[1]==std::to_string(epoch(flags))&&!flag(a[4]),"Pads-only session changed");
        Args pad(a.begin()+1,a.end());
        c=playCommand(pad,flags,false);
        c.directPad=true;
    }else if(op=="PLAY"){
        require(!padsOnly(flags)||(a.size()>3&&flag(a[3])),"Use a fresh pads-only trigger");
        c=playCommand(a,flags,false);
    }else if(op=="SEEK"||op=="LEVEL"||op=="RAMP"||op=="FADE"||op=="PAUSETOKEN"||op=="SOLO"){
        arity(op=="RAMP"?4:3);c.id=id(a[1]);
        TransportItem row;
        const bool level=op=="LEVEL"||op=="RAMP";
        require(level?mixer.levelTarget(c.id,row):mixer.findItem(c.id,row),"Playback has ended");
        require(!(row.flags&ItemFading),"Playback is fading out");
        c.itemOrder=row.order;
        const int sr=mixer.metrics.rate.load();
        require(supported(sr),"Audio route changed");
        if(level){
            c.op=op=="RAMP"?Op::Ramp:Op::Level;
            c.itemLevel=num(a[2],0.f,2.f);
            if(c.op==Op::Ramp)c.itemValue=int((int64_t(num(a[3],1,180000))*sr+500)/1000);
        }
        else if(op=="PAUSETOKEN"){c.op=Op::SetPaused;c.itemValue=flag(a[2])?1:0;}
        else if(op=="FADE"){
            c.op=Op::Fade;c.itemValue=int((int64_t(num(a[2],10,30000))*sr+500)/1000);
        }else{
            if(op=="SOLO"){
                require(!(row.flags&ItemPreview)&&(flags&Headphones)&&has(flags,Route|Live)&&!(flags&Mute),
                        "A live sound and a monitor are required");
                c.op=Op::Solo;c.play.token=id(a[2]);c.itemValue=row.pos;
                TransportItem used;
                require(c.play.token!=c.id&&!mixer.findItem(c.play.token,used),"Token already in use");
            }else{
                c.op=Op::Seek;
                int offset=num(a[2],0,691200000);
                const int length=row.end-row.start;
                const int64_t frames48=(int64_t(length)*48000+sr/2)/sr;
                require(offset<frames48,"Seek outside the current selection");
                // A 44.1 kHz conversion can round the last displayed tick up to
                // the exclusive end. Preserve the final in-range host sample.
                c.itemValue=row.start+std::min(length-1,int((int64_t(offset)*sr+24000)/48000));
            }
            // A playing item can outlast an edited or unloaded cache entry.
            // Resolve its exact clip on the cache owner, never the latest ID by itself.
            Clip* original=nullptr;
            auto it=cache.find(row.id);
            if(it!=cache.end()&&it->second.clip.get()==row.clip)original=it->second.clip.get();
            if(!original)for(auto& old:retired)if(old.get()==row.clip){original=old.get();break;}
            require(original&&original->rate==sr&&original->refs.load()>0,"Playback has ended");
            if(original->stream&&row.residentEnd<row.end){
                c.play.stream=streamer.start(original->stream,row.residentEnd,row.end,bool(row.flags&ItemLoop),
                                             std::max(row.residentEnd,c.itemValue));
                require(c.play.stream,"Too many active sound streams");
            }
        }
    }else if(op=="RELEASE"||op=="STOPID"||op=="STOPGROUP"||op=="PAUSE"){
        arity(2);c.id=id(a[1]);
        c.op=op=="RELEASE"?Op::Release:op=="STOPID"?Op::StopId:op=="STOPGROUP"?Op::StopGroup:Op::Pause;
    }else return "ERR\tUnknown command";
    uint64_t receipt=0;
    if(!mixer.send(c,flags,&receipt)){
        if(c.play.stream)c.play.stream->release();
        return "ERR\tCommand queue busy or route changed";
    }
    return receipt?"OK\t"+std::to_string(receipt):"OK";
}
}
