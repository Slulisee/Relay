// One VST3 module per process. No audio devices, live engine handles or persistent state.
#include <windows.h>
#include <objbase.h>
#include "pluginterfaces/vst/ivstaudioprocessor.h"
#include "pluginterfaces/vst/ivsteditcontroller.h"
#include "pluginterfaces/vst/ivsthostapplication.h"
#include "pluginterfaces/vst/ivstmessage.h"
#include "pluginterfaces/vst/ivstparameterchanges.h"
#include "pluginterfaces/vst/ivstprocesscontext.h"
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <filesystem>
#include <iomanip>
#include <memory>
#include <sstream>
#include <string>
#include <vector>

using namespace Steinberg;
using namespace Steinberg::Vst;
namespace fs=std::filesystem;
namespace {
constexpr int rate=48000,block=512,maxParams=48;
constexpr int64 maxFrames=128LL*1024*1024/8;
enum Failure { Arguments=2,Load=3,Incompatible=4,Io=5,Failed=6,InvalidSamples=7,Latency=8 };
bool eq(const char* a,const char* b){return std::memcmp(a,b,16)==0;}
void require(bool ok,Failure code){if(!ok)throw code;}

template<class Face,const TUID& iid> struct Borrowed:Face {
    tresult PLUGIN_API queryInterface(const TUID id,void** out) override{
        if(!out)return kInvalidArgument;
        *out=eq(id,iid)||eq(id,FUnknown_iid)?static_cast<Face*>(this):nullptr;
        if(!*out)return kNoInterface;
        addRef();return kResultOk;
    }
    // Host, input changes and parameter values live for the complete processor lifetime.
    uint32 PLUGIN_API addRef() override{return 1;}
    uint32 PLUGIN_API release() override{return 1;}
};
struct Host final:Borrowed<IHostApplication,IHostApplication_iid>{
    tresult PLUGIN_API getName(String128 name) override{
        const char16_t n[]=u"Relay offline";std::copy(std::begin(n),std::end(n),name);return kResultOk;
    }
    tresult PLUGIN_API createInstance(TUID,TUID,void** out) override{if(out)*out=nullptr;return kNoInterface;}
};
struct Point final:Borrowed<IParamValueQueue,IParamValueQueue_iid>{
    ParamID id=0;
    ParamValue value=0;
    ParamID PLUGIN_API getParameterId() override{return id;}
    int32 PLUGIN_API getPointCount() override{return 1;}
    tresult PLUGIN_API getPoint(int32 n,int32& offset,ParamValue& v) override{
        if(n)return kInvalidArgument;offset=0;v=value;return kResultOk;
    }
    tresult PLUGIN_API addPoint(int32,ParamValue,int32&) override{return kNotImplemented;}
};
struct Changes final:Borrowed<IParameterChanges,IParameterChanges_iid>{
    std::array<Point,maxParams> points;
    int32 n=0;
    int32 PLUGIN_API getParameterCount() override{return n;}
    IParamValueQueue* PLUGIN_API getParameterData(int32 i) override{return i>=0&&i<n?&points[i]:nullptr;}
    IParamValueQueue* PLUGIN_API addParameterData(const ParamID&,int32&) override{return nullptr;}
};
template<class T> void drop(T*& p){if(p){p->release();p=nullptr;}}
template<class T> T* query(FUnknown* obj,const TUID iid){
    void* out=nullptr;
    return obj&&obj->queryInterface(iid,&out)==kResultOk?static_cast<T*>(out):nullptr;
}
struct Module {
    Host host;
    HMODULE dll=nullptr;
    bool started=false,initialized=false,split=false,active=false,running=false,linked=false;
    IPluginFactory* factory=nullptr;
    IComponent* part=nullptr;
    IAudioProcessor* processor=nullptr;
    IEditController* knobs=nullptr;
    IConnectionPoint* from=nullptr;
    IConnectionPoint* to=nullptr;
    std::string name;
    std::vector<ParameterInfo> params;
    uint32 latency=0;
    using InitFn=bool(PLUGIN_API*)();
    ~Module(){
        if(running)processor->setProcessing(false);
        if(active)part->setActive(false);
        if(linked){from->disconnect(to);to->disconnect(from);}
        drop(from);drop(to);
        if(split&&knobs)knobs->terminate();
        drop(knobs);drop(processor);
        if(initialized)part->terminate();
        drop(part);drop(factory);
        if(started){
            auto exit=reinterpret_cast<InitFn>(GetProcAddress(dll,"ExitDll"));
            if(exit)exit();
        }
        if(dll)FreeLibrary(dll);
    }
    void open(fs::path path){
        require(path.is_absolute()&&!_wcsicmp(path.extension().c_str(),L".vst3"),Load);
        if(fs::is_directory(path))path=path/L"Contents"/L"x86_64-win"/path.filename();
        require(fs::is_regular_file(path),Load);
        dll=LoadLibraryExW(path.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
        require(dll!=nullptr,Load);
        auto init=reinterpret_cast<InitFn>(GetProcAddress(dll,"InitDll"));
        require(!init||init(),Load);started=true;
        auto get=reinterpret_cast<decltype(&GetPluginFactory)>(GetProcAddress(dll,"GetPluginFactory"));
        require(get&&(factory=get())!=nullptr,Load);
        auto* v3=query<IPluginFactory3>(factory,IPluginFactory3_iid);
        if(v3){v3->setHostContext(&host);drop(v3);}
        int count=std::clamp<int>(factory->countClasses(),0,256);
        for(int i=0;i<count&&!part;++i){
            PClassInfo info{};
            if(factory->getClassInfo(i,&info)!=kResultOk||strncmp(info.category,kVstAudioEffectClass,sizeof(info.category)))continue;
            void* p=nullptr;
            if(factory->createInstance(info.cid,IComponent_iid,&p)!=kResultOk||!p)continue;
            part=static_cast<IComponent*>(p);
            name.assign(info.name,strnlen(info.name,sizeof(info.name)));
            for(char& c:name)if((unsigned char)c<32)c=' ';
        }
        require(part!=nullptr,Incompatible);
        part->setIoMode(IoModes::kOfflineProcessing);
        require(part->initialize(&host)==kResultOk,Incompatible);initialized=true;
        processor=query<IAudioProcessor>(part,IAudioProcessor_iid);
        require(processor&&processor->canProcessSampleSize(kSample32)==kResultOk,Incompatible);
        knobs=query<IEditController>(part,IEditController_iid);
        if(!knobs){
            TUID cid{};void* edit=nullptr;
            if(part->getControllerClassId(cid)==kResultOk&&factory->createInstance(cid,IEditController_iid,&edit)==kResultOk&&edit){
                knobs=static_cast<IEditController*>(edit);
                if(knobs->initialize(&host)!=kResultOk)drop(knobs);
                else split=true;
            }
        }
        if(split){
            from=query<IConnectionPoint>(part,IConnectionPoint_iid);
            to=query<IConnectionPoint>(knobs,IConnectionPoint_iid);
            if(from&&to){from->connect(to);to->connect(from);linked=true;}
        }
        if(knobs){
            int n=std::clamp<int>(knobs->getParameterCount(),0,4096);
            for(int i=0;i<n&&params.size()<maxParams;i++){
                ParameterInfo p{};
                if(knobs->getParameterInfo(i,p)!=kResultOk||!(p.flags&ParameterInfo::kCanAutomate)||
                   p.flags&(ParameterInfo::kIsReadOnly|ParameterInfo::kIsHidden|ParameterInfo::kIsBypass|ParameterInfo::kIsProgramChange))continue;
                double v=knobs->getParamNormalized(p.id);
                if(v>=0&&v<=1)p.defaultNormalizedValue=v;
                if(p.defaultNormalizedValue>=0&&p.defaultNormalizedValue<=1)params.push_back(p);
            }
        }
        require(part->getBusCount(kAudio,kInput)==1&&part->getBusCount(kAudio,kOutput)==1,Incompatible);
        SpeakerArrangement in=SpeakerArr::kStereo,out=SpeakerArr::kStereo;
        processor->setBusArrangements(&in,1,&out,1);
        for(auto dir:{kInput,kOutput}){
            BusInfo bus{};SpeakerArrangement layout=0;
            require(part->getBusInfo(kAudio,dir,0,bus)==kResultOk&&bus.channelCount==2&&
                processor->getBusArrangement(dir,0,layout)==kResultOk&&layout==SpeakerArr::kStereo,Incompatible);
        }
        ProcessSetup setup{kOffline,kSample32,block,double(rate)};
        require(processor->setupProcessing(setup)==kResultOk,Incompatible);
        for(auto dir:{kInput,kOutput})require(part->activateBus(kAudio,dir,0,true)==kResultOk,Incompatible);
        require(part->setActive(true)==kResultOk,Incompatible);active=true;
        latency=processor->getLatencySamples();
        require(latency<=10*rate,Latency);
    }
};
struct File {
    FILE* f=nullptr;
    File(const wchar_t* path,const wchar_t* mode){require(_wfopen_s(&f,path,mode)==0&&f,Io);}
    ~File(){if(f)fclose(f);}
    void finish(){auto p=f;f=nullptr;require(fclose(p)==0,Io);}
};
void inspect(Module& m,const wchar_t* path){
    std::ostringstream data;
    data<<std::setprecision(12)<<"RelayVst1\t"<<m.latency<<'\t'<<m.name<<'\n';
    for(const auto& p:m.params){
        char text[512]{};
        int n=0;while(n<128&&p.title[n])n++;
        const auto count=WideCharToMultiByte(CP_UTF8,0,reinterpret_cast<const wchar_t*>(p.title),n,text,511,nullptr,nullptr);
        for(int i=0;i<count;i++)if((unsigned char)text[i]<32)text[i]=' ';
        data<<p.id<<'\t'<<p.defaultNormalizedValue<<'\t'<<std::clamp(p.stepCount,0,1000000)<<'\t'<<text<<'\n';
    }
    const auto str=data.str();File out(path,L"wbx");
    require(fwrite(str.data(),1,str.size(),out.f)==str.size(),Io);out.finish();
}
void readKnobs(Module& m,Changes& list,int argc,wchar_t** argv){
    for(int i=7;i<argc;i++){
        wchar_t* field=nullptr;
        auto id=std::wcstoul(argv[i],&field,10);require(field!=argv[i]&&*field==L'=',Arguments);
        wchar_t* end=nullptr;
        double v=std::wcstod(field+1,&end);
        require(end>field+1&&!*end&&v>=0&&v<=1&&list.n<maxParams,Arguments);
        require(std::any_of(m.params.begin(),m.params.end(),[&](auto& p){return p.id==id;}),Incompatible);
        auto& point=list.points[list.n++];point.id=id;point.value=v;
        m.knobs->setParamNormalized(id,v);
    }
}
void render(Module& m,Changes& changes,wchar_t** argv){
    wchar_t* end=nullptr;
    auto wet=std::wcstof(argv[5],&end);require(end!=argv[5]&&!*end&&wet>=0&&wet<=1,Arguments);
    long tail=std::wcstol(argv[6],&end,10);require(end!=argv[6]&&!*end&&tail>=0&&tail<=rate*10,Arguments);
    File input(argv[3],L"rb");
    require(_fseeki64(input.f,0,SEEK_END)==0,Io);
    const auto bytes=_ftelli64(input.f),frames=bytes/8;
    require(bytes>=8&&bytes%8==0&&frames+tail<=maxFrames,Io);
    rewind(input.f);
    File output(argv[4],L"wbx");
    require(m.processor->setProcessing(true)==kResultOk,Failed);m.running=true;
    const auto latency=m.latency;
    std::vector<float> dry(2*(latency+block));
    std::array<float,block*2> io{};
    float il[block],ir[block],ol[block],orr[block];
    float* src[2]={il,ir},*dst[2]={ol,orr};
    AudioBusBuffers in{},out{};in.numChannels=out.numChannels=2;
    in.channelBuffers32=src;out.channelBuffers32=dst;
    ProcessContext context{};context.state=ProcessContext::kPlaying|ProcessContext::kTempoValid;
    context.tempo=120.;context.sampleRate=rate;
    const auto total=frames+tail+latency;
    for(int64 pos=0;pos<total;pos+=block){
        int n=int(std::min<int64>(total-pos,block)),read=int(std::clamp<int64>(frames-pos,0,n));
        require(fread(io.data(),8,read,input.f)==size_t(read),Io);
        for(int i=0;i<n;i++){
            int idx=2*int((pos+i)%(latency+block));
            dry[idx]=il[i]=i<read?io[2*i]:0;
            dry[idx+1]=ir[i]=i<read?io[2*i+1]:0;
            ol[i]=orr[i]=0;
        }
        ProcessData data{};
        data.processMode=kOffline;data.symbolicSampleSize=kSample32;data.numSamples=n;
        data.numInputs=data.numOutputs=1;data.inputs=&in;data.outputs=&out;
        context.projectTimeSamples=pos;data.processContext=&context;
        in.silenceFlags=read?0:3;out.silenceFlags=0;
        data.inputParameterChanges=pos?nullptr:&changes;
        require(m.processor->process(data)==kResultOk,Failed);
        require(m.processor->getLatencySamples()==latency,Latency);
        int write=0;
        for(int i=0;i<n;i++){
            if(pos+i<latency)continue;
            int idx=2*int((pos+i-latency)%(latency+block));
            for(int ch=0;ch<2;ch++){
                float value=(out.silenceFlags&(1ull<<ch))?0:dst[ch][i];
                float sample=dry[idx+ch]*(1-wet)+value*wet;
                require(std::isfinite(sample)&&std::abs(sample)<=64,InvalidSamples);
                io[write++]=std::clamp(sample,-1.f,1.f);
            }
        }
        require(fwrite(io.data(),4,write,output.f)==size_t(write),Io);
    }
    output.finish();
}
}
int wmain(int argc,wchar_t** argv){
    SetErrorMode(SEM_FAILCRITICALERRORS|SEM_NOGPFAULTERRORBOX|SEM_NOOPENFILEERRORBOX);
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
    bool scan=argc==4&&!wcscmp(argv[1],L"--inspect");
    if(!scan&&!(argc>=7&&argc<=7+maxParams&&!wcscmp(argv[1],L"--render")))return Arguments;
    const auto hr=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
    int status=0;
    try{
        Changes changes;Module module;
        module.open(argv[2]);
        if(scan)inspect(module,argv[3]);
        else{readKnobs(module,changes,argc,argv);render(module,changes,argv);}
    }catch(Failure code){status=code;}
    catch(...){status=Failed;}
    if(SUCCEEDED(hr))CoUninitialize();
    return status;
}
