#ifndef NOMINMAX
#define NOMINMAX
#endif
#include "Standalone.h"
#include "../Mixer.h"
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <functiondiscoverykeys_devpkey.h>
#include <avrt.h>
#include <wrl/client.h>
#include <thread>
#include <atomic>
#include <stdexcept>
#include <cstdio>
#include <chrono>

namespace relay {
namespace {
using Microsoft::WRL::ComPtr;
using std::string;
void check(HRESULT hr, const char* step){
    if(FAILED(hr)){
        char msg[256]; std::snprintf(msg,sizeof msg,"%s (Windows audio 0x%08lX)",step,(unsigned long)hr);
        throw std::runtime_error(msg);
    }
}
struct ComThread {
    HRESULT h=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    ComThread(){if(h!=RPC_E_CHANGED_MODE) check(h,"COM startup");}
    ~ComThread(){if(SUCCEEDED(h)) CoUninitialize();}
};
struct Event {
    HANDLE value=CreateEventW(nullptr,FALSE,FALSE,nullptr);
    Event(){if(!value)throw std::runtime_error("No audio event");}
    Event(const Event&)=delete;
    ~Event(){CloseHandle(value);}
};
string text(const wchar_t* w){
    if(!w||!*w)return {};
    int n=WideCharToMultiByte(CP_UTF8,0,w,-1,nullptr,0,nullptr,nullptr);
    if(n<=0)return {};
    string v(n,'\0');WideCharToMultiByte(CP_UTF8,0,w,-1,v.data(),n,nullptr,nullptr);
    v.pop_back();for(char& c:v)if((unsigned char)c<32)c=' ';return v;
}
ComPtr<IMMDeviceEnumerator> enumerator(){
    ComPtr<IMMDeviceEnumerator> dev;
    check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&dev)),"Device list");
    return dev;
}
string endpointId(IMMDevice* d){
    wchar_t* x=nullptr;check(d->GetId(&x),"Audio endpoint ID");
    auto id=text(x);CoTaskMemFree(x);return id;
}
string label(IMMDevice* d){
    ComPtr<IPropertyStore> props;PROPVARIANT x{};
    if(SUCCEEDED(d->OpenPropertyStore(STGM_READ,&props))&&SUCCEEDED(props->GetValue(PKEY_Device_FriendlyName,&x))){
        auto s=x.vt==VT_LPWSTR?text(x.pwszVal):string{};PropVariantClear(&x);
        if(!s.empty())return s;
    }
    return "Unnamed audio device";
}
template<class T> void each(IMMDeviceEnumerator* en,EDataFlow flow,T emit){
    ComPtr<IMMDeviceCollection> all;
    check(en->EnumAudioEndpoints(flow,DEVICE_STATE_ACTIVE,&all),"Enumerate audio endpoints");
    UINT count=0;check(all->GetCount(&count),"Endpoint count");
    for(UINT i=0;i<count;i++){
        ComPtr<IMMDevice> d;if(SUCCEEDED(all->Item(i,&d)))emit(d.Get(),endpointId(d.Get()));
    }
}
ComPtr<IMMDevice> find(IMMDeviceEnumerator* en,EDataFlow f,const string& id){
    ComPtr<IMMDevice> device;
    if(id.empty()||id=="-")check(en->GetDefaultAudioEndpoint(f,eConsole,&device),"No default audio device");
    else each(en,f,[&](IMMDevice*d,const string& key){if(id==key)device=d;});
    if(!device)throw std::runtime_error("Selected Windows device is no longer available. Refresh devices.");
    return device;
}
struct Stream {
    Event ready;
    ComPtr<IAudioClient> client;
    ComPtr<IAudioCaptureClient> input;
    ComPtr<IAudioRenderClient> output;
    UINT32 length=0;
    bool started=false;
    void open(IMMDevice* d,bool capture,bool clock=false){
        check(d->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,&client),"Activate endpoint");
        WAVEFORMATEX fmt{WAVE_FORMAT_IEEE_FLOAT,2,48000,384000,8,32,0};
        DWORD flags=AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY|AUDCLNT_STREAMFLAGS_NOPERSIST;
        if(clock)flags|=AUDCLNT_STREAMFLAGS_EVENTCALLBACK;
        check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,flags,400000,0,&fmt,nullptr),
              capture?"Open mic. Check Windows mic access or exclusive mode":"Open playback. Check exclusive mode");
        if(clock) check(client->SetEventHandle(ready.value),"Set clock");
        check(client->GetBufferSize(&length),"Read device period");
        if(capture)check(client->GetService(IID_PPV_ARGS(&input)),"Capture client");
        else check(client->GetService(IID_PPV_ARGS(&output)),"Playback client");
    }
    void start(){check(client->Start(),"Start audio endpoint");started=true;}
    ~Stream(){if(started)client->Stop();}
    UINT32 available(){
        UINT32 queued=0;check(client->GetCurrentPadding(&queued),"Endpoint lost");
        // Only keep about two periods queued even when the device supplies more space.
        const auto target=std::min(length,UINT32(960));
        return queued<target?target-queued:0;
    }
};
struct StereoFifo {
    static constexpr int len=8192;
    float data[len][2]{};
    unsigned rd=0,wr=0;
    void clear() noexcept {rd=wr;}
    void push(float l,float r) noexcept {
        if(wr-rd>=len)++rd;
        auto& v=data[wr++%len];v[0]=l;v[1]=r;
    }
    void take(float& l,float& r) noexcept {
        if(rd==wr){l=r=0;return;}
        const auto& v=data[rd++%len];l=v[0];r=v[1];
    }
    void limit(unsigned max) noexcept {if(wr-rd>max)rd=wr-max;}
};
struct Planes {
    Block b;
    float src[4][maxFrames]{}, dst[4][maxFrames]{}, zero[maxFrames]{}, sink[maxFrames]{};
    StereoFifo capture,send;
    Planes(){
        b.rate=48000;b.inputs=b.outputs=64;
        for(int i=0;i<64;i++){b.read[i]=zero;b.write[i]=sink;}
        for(int i=0;i<4;i++){int p=i<=1?i:mic+i-2;b.read[p]=src[i];b.write[p]=dst[i];}
    }
    void gather(Stream& device){
        for(int packet=0;packet<16;packet++){
            UINT32 pending=0;check(device.input->GetNextPacketSize(&pending),"Read mic queue");
            if(pending==0)break;
            BYTE* bytes=nullptr;UINT32 frames=0;DWORD flags=0;
            check(device.input->GetBuffer(&bytes,&frames,&flags,nullptr,nullptr),"Microphone disconnected");
            if(flags&AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY)capture.clear();
            float* pcm=reinterpret_cast<float*>(bytes);
            for(UINT32 i=0;i<frames;i++){
                if((flags&AUDCLNT_BUFFERFLAGS_SILENT)||!pcm)capture.push(0,0);
                else capture.push(pcm[i*2],pcm[i*2+1]);
            }
            check(device.input->ReleaseBuffer(frames),"Read mic");
        }
        capture.limit(1920);
    }
};
struct Priority {
    DWORD task=0;
    HANDLE h=AvSetMmThreadCharacteristicsW(L"Pro Audio",&task);
    ~Priority(){if(h)AvRevertMmThreadCharacteristics(h);}
};
}

struct Standalone::Impl {
    Mixer& mixer;
    std::string input="-",phones="-",destination="-",message="Windows audio · disconnected",captureId;
    std::thread worker;
    Event initialized,cancel;
    std::atomic<bool> running{false};
    explicit Impl(Mixer& m):mixer(m){}
    bool live()const noexcept{
        const auto s=mixer.status.load();
        return has(s,Online|Route|Live)&&!(s&Mute)&&!mixer.fault.load()&&mixer.enabled.load();
    }
    void run(){
        bool boot=true;
        try{
            ComThread apartment;
            auto en=enumerator();
            auto local=find(en.Get(),eRender,phones);
            auto micDevice=input=="none"?ComPtr<IMMDevice>():find(en.Get(),eCapture,input);
            // Resolve the default once and bind the actual opened input.
            captureId=micDevice?endpointId(micDevice.Get()):"pads-only";
            if(captureId.empty())throw std::runtime_error("Cannot identify the selected microphone.");
            Stream capture,monitor,broadcast;
            if(micDevice)capture.open(micDevice.Get(),true);
            monitor.open(local.Get(),false,true);
            string outName="local only";
            if(destination!="-"){
                auto target=find(en.Get(),eRender,destination);
                if(endpointId(target.Get())==endpointId(local.Get()))throw std::runtime_error("Choose separate monitor and send devices.");
                outName=label(target.Get());
                const string src=micDevice?label(micDevice.Get()):"";
                if((outName.find("CABLE Input")!=string::npos && src.find("CABLE Output")!=string::npos)
                  || (outName.find("Voicemeeter")!=string::npos && src.find("Voicemeeter")!=string::npos))
                    throw std::runtime_error("Feedback risk. Pick your physical mic and a separate output.");
                broadcast.open(target.Get(),false);
            }
            auto mem=std::make_unique<Planes>();
            if(capture.input)capture.start();
            if(broadcast.output)broadcast.start();
            monitor.start();
            message="Windows audio / "+(micDevice?label(micDevice.Get()):"Pads only")+" / A1 "+label(local.Get())+" / B1 "+outName;
            Priority prio;
            HANDLE events[]={cancel.value,monitor.ready.value};
            uint64_t generation=mixer.status.load();
            for(;;){
                auto wait=WaitForMultipleObjects(2,events,FALSE,1200);
                if(wait==WAIT_OBJECT_0)break;
                if(wait!=WAIT_OBJECT_0+1)throw std::runtime_error("Audio device clock stopped");
                if(capture.input)mem->gather(capture);
                const UINT32 frames=std::min(monitor.available(),UINT32(maxFrames));
                auto state=mixer.status.load();
                if(generation!=state||!live())mem->send.clear();
                if(generation!=state)mem->capture.clear();
                generation=state;
                if(frames>=64){
                    mem->b.frames=frames;
                    for(UINT32 i=0;i<frames;i++)mem->capture.take(mem->src[2][i],mem->src[3][i]);
                    auto t=std::chrono::steady_clock::now();
                    mixer.process(mem->b);
                    mixer.metrics.duration(std::chrono::duration_cast<std::chrono::nanoseconds>(std::chrono::steady_clock::now()-t).count(),48000,frames,1000000000);
                    bool canSend=broadcast.output&&live()&&state==mixer.status.load();
                    BYTE* data=nullptr;check(monitor.output->GetBuffer(frames,&data),"Write monitor");
                    auto p=reinterpret_cast<float*>(data);
                    for(UINT32 i=0;i<frames;i++){
                        *p++=mem->dst[0][i];*p++=mem->dst[1][i];
                        if(canSend)mem->send.push(mem->dst[2][i],mem->dst[3][i]);
                    }
                    check(monitor.output->ReleaseBuffer(frames,0),"Monitor disconnected");
                    if(boot){boot=false;running=true;SetEvent(initialized.value);}
                }
                if(broadcast.output){
                    const UINT32 count=broadcast.available();
                    if(!count)continue;
                    mem->send.limit(1920);
                    BYTE* data=nullptr;check(broadcast.output->GetBuffer(count,&data),"Write live output");
                    auto p=reinterpret_cast<float*>(data);
                    const bool allow=live()&&state==mixer.status.load();
                    if(allow)for(UINT32 i=0;i<count;i++)mem->send.take(p[2*i],p[2*i+1]);
                    check(broadcast.output->ReleaseBuffer(count,allow?0:AUDCLNT_BUFFERFLAGS_SILENT),"Live output disconnected");
                }
            }
        } catch(const std::exception& e){
            if(boot)message=e.what();else mixer.fail(SignalLost);
        }
        running=false;
        if(boot)SetEvent(initialized.value);
    }
};

Standalone::Standalone(Mixer& m):impl(std::make_unique<Impl>(m)){}
Standalone::~Standalone(){detach();}
string Standalone::command(const std::vector<string>& args){
    try{
        if(args.size()==2&&args[1]=="DEVICES"){
            ComThread apartment;
            auto en=enumerator();
            string out="OK";
            for(auto flow:{eCapture,eRender}) each(en.Get(),flow,[&](IMMDevice*d,const string& id){
                out+=flow==eCapture?"\tin\t":"\tout\t";out+=id+"\t"+label(d);
            });
            return out;
        }
        if(args.size()==5&&args[1]=="CONFIG"){
            if(impl->worker.joinable())return "ERR\tDisconnect before changing devices.";
            impl->input=args[2];impl->phones=args[3];impl->destination=args[4];
            return "OK";
        }
    }catch(const std::exception& e){return "ERR\t"+std::string(e.what());}
    return "ERR\tUnknown WASAPI operation";
}
string Standalone::attach(){
    if(impl->worker.joinable())return "ERR\tAlready connected";
    ResetEvent(impl->cancel.value);ResetEvent(impl->initialized.value);
    impl->worker=std::thread([this]{impl->run();});
    if(WaitForSingleObject(impl->initialized.value,6000)!=WAIT_OBJECT_0){
        detach();return "ERR\tAudio startup timed out";
    }
    if(!impl->running){detach();return "ERR\t"+impl->message;}
    return "OK";
}
string Standalone::detach(){
    if(impl->worker.joinable()){SetEvent(impl->cancel.value);impl->worker.join();}
    return "OK";
}
string Standalone::note(){return impl->message;}
string Standalone::inputId()const{return impl->captureId;}
bool Standalone::healthy(){return impl->running.load();}
}
