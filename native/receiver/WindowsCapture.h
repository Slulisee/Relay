#pragma once
#include "Take.h"
#include <initguid.h>
#include <mmdeviceapi.h>
#include <audiopolicy.h>
#include <functiondiscoverykeys_devpkey.h>
#include <wrl.h>
#include <memory>
#include <set>
#pragma comment(lib,"mmdevapi.lib")
#pragma comment(lib,"ole32.lib")
#pragma comment(lib,"uuid.lib")

namespace receiver {
using Microsoft::WRL::ComPtr;
using Microsoft::WRL::Make;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::ClassicCom;
struct Com {
    Com(){check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));}
    ~Com(){CoUninitialize();}
};
template<typename T> struct ComBuffer {
    T* value=nullptr;
    ~ComBuffer(){CoTaskMemFree(value);}
};
struct Event {
    HANDLE value=CreateEventW(nullptr,FALSE,FALSE,nullptr);
    Event(){require(value!=nullptr);}
    ~Event(){CloseHandle(value);}
};
struct Property {
    PROPVARIANT value{};
    ~Property(){PropVariantClear(&value);}
};
// Callbacks only latch a fault. No endpoint calls, waits, or control writes in
// a Windows notification. Polling separately checks the active session owners.
class Changes final:public RuntimeClass<RuntimeClassFlags<ClassicCom>,IMMNotificationClient,IAudioSessionNotification,IAudioSessionEvents> {
    std::shared_ptr<Guard> guard;
public:
    explicit Changes(std::shared_ptr<Guard> state):guard(std::move(state)){}
    STDMETHOD(OnDeviceStateChanged)(LPCWSTR,DWORD) override {guard->invalidate(Error::changed);return S_OK;}
    STDMETHOD(OnDeviceAdded)(LPCWSTR) override {guard->invalidate(Error::changed);return S_OK;}
    STDMETHOD(OnDeviceRemoved)(LPCWSTR) override {guard->invalidate(Error::changed);return S_OK;}
    STDMETHOD(OnDefaultDeviceChanged)(EDataFlow,ERole,LPCWSTR) override {return S_OK;}
    STDMETHOD(OnPropertyValueChanged)(LPCWSTR,const PROPERTYKEY key) override {
        if(IsEqualPropertyKey(key,PKEY_Device_FriendlyName)||IsEqualPropertyKey(key,PKEY_AudioEngine_DeviceFormat))
            guard->invalidate(Error::changed);
        return S_OK;
    }
    // Registered after our private session starts. Any new session during
    // the take is treated conservatively, even if it ends between snapshots.
    STDMETHOD(OnSessionCreated)(IAudioSessionControl*) override {guard->invalidate(Error::busy);return S_OK;}
    STDMETHOD(OnStateChanged)(AudioSessionState state) override {
        if(state==AudioSessionStateActive)guard->invalidate(Error::busy);
        return S_OK;
    }
    STDMETHOD(OnSessionDisconnected)(AudioSessionDisconnectReason) override {return S_OK;}
    STDMETHOD(OnDisplayNameChanged)(LPCWSTR,LPCGUID) override {return S_OK;}
    STDMETHOD(OnIconPathChanged)(LPCWSTR,LPCGUID) override {return S_OK;}
    STDMETHOD(OnSimpleVolumeChanged)(float,BOOL,LPCGUID) override {return S_OK;}
    STDMETHOD(OnChannelVolumeChanged)(DWORD,float[],DWORD,LPCGUID) override {return S_OK;}
    STDMETHOD(OnGroupingParamChanged)(LPCGUID,LPCGUID) override {return S_OK;}
};

struct Watch {
    std::shared_ptr<Guard> guard=std::make_shared<Guard>();
    ComPtr<Changes> changes=Make<Changes>(guard);
    ComPtr<IMMDeviceEnumerator> enumerator;
    ComPtr<IAudioSessionManager2> manager;
    ComPtr<IMMDevice> target;
    std::wstring owner;
    Endpoint chosen;
    std::set<std::wstring> known;
    std::vector<ComPtr<IAudioSessionControl>> controls;
    bool deviceEvents=false,sessionEvents=false;
    ~Watch(){
        if(sessionEvents)manager->UnregisterSessionNotification(changes.Get());
        for(auto& c:controls)c->UnregisterAudioSessionNotification(changes.Get());
        if(deviceEvents)enumerator->UnregisterEndpointNotificationCallback(changes.Get());
    }
    void endpoints(bool initial){
        ComPtr<IMMDeviceCollection> devices;
        check(enumerator->EnumAudioEndpoints(eCapture,DEVICE_STATE_ACTIVE,&devices));
        UINT size=0;check(devices->GetCount(&size));require(size<=1024);
        Endpoint found;
        for(UINT i=0;i<size;i++){
            ComPtr<IMMDevice> d;ComPtr<IPropertyStore> props;
            Property label;ComBuffer<wchar_t> key;
            check(devices->Item(i,&d));check(d->GetId(&key.value));
            check(d->OpenPropertyStore(STGM_READ,&props));
            check(props->GetValue(PKEY_Device_FriendlyName,&label.value));
            require(key.value&&label.value.vt==VT_LPWSTR&&label.value.pwszVal);
            if(found.consider(key.value,label.value.pwszVal)&&initial)target=d;
        }
        found.validate(initial?nullptr:&chosen);
        if(initial)chosen=std::move(found);
        DWORD state=0;check(target->GetState(&state),Error::changed);
        require(state==DEVICE_STATE_ACTIVE,Error::changed);
        guard->verify();
    }
    static std::wstring sessionId(IAudioSessionControl2* details){
        ComBuffer<wchar_t> id;
        check(details->GetSessionInstanceIdentifier(&id.value));
        require(id.value&&*id.value);return id.value;
    }
    static void activeOwner(bool ownId,bool single,DWORD pid,DWORD process,unsigned& ours){
        require(ownId&&single&&pid&&pid==process&&!ours,Error::busy);
        ++ours;
    }
    bool sessions(bool needOwner){
        guard->verify();
        ComPtr<IAudioSessionEnumerator> current;
        check(manager->GetSessionEnumerator(&current));
        int n=0;check(current->GetCount(&n));require(n>=0&&n<=256);
        unsigned ours=0;
        for(int i=0;i<n;++i){
            ComPtr<IAudioSessionControl> control;ComPtr<IAudioSessionControl2> details;
            check(current->GetSession(i,&control));check(control.As(&details));
            auto id=sessionId(details.Get());
            const bool own=!owner.empty()&&owner==id;
            if(!own&&known.insert(id).second){
                // Inactive sessions can resume without OnSessionCreated.
                require(!sessionEvents&&controls.size()<256,Error::busy);
                controls.push_back(control);
                check(control->RegisterAudioSessionNotification(changes.Get()));
            }
            AudioSessionState state{};check(control->GetState(&state));
            if(state==AudioSessionStateActive){
                DWORD pid=0;
                bool single=details->GetProcessId(&pid)==S_OK;
                activeOwner(own,single,pid,GetCurrentProcessId(),ours);
            }else require(state==AudioSessionStateInactive||state==AudioSessionStateExpired);
        }
        require(!needOwner||ours==1);guard->verify();
        return ours==1;
    }
    void open(){
        require(changes.Get()!=nullptr);
        check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&enumerator)));
        check(enumerator->RegisterEndpointNotificationCallback(changes.Get()));deviceEvents=true;
        endpoints(true);
        check(target->Activate(__uuidof(IAudioSessionManager2),CLSCTX_INPROC_SERVER,nullptr,&manager));
        sessions(false);
    }
};

struct Input {
    Event event;
    ComPtr<IAudioClient> client;
    ComPtr<IAudioCaptureClient> source;
    bool running=false;
    ~Input(){if(running)client->Stop();}
    Format open(Watch& watch){
        check(watch.target->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,&client));
        ComBuffer<WAVEFORMATEX> spec;check(client->GetMixFormat(&spec.value));require(spec.value!=nullptr);
        const auto format=Format::parse(*spec.value);
        GUID session{};check(CoCreateGuid(&session));
        constexpr DWORD flags=AUDCLNT_STREAMFLAGS_EVENTCALLBACK|AUDCLNT_STREAMFLAGS_NOPERSIST;
        check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,flags,800000,0,spec.value,&session));
        check(client->SetEventHandle(event.value));
        check(client->GetService(IID_PPV_ARGS(&source)));
        ComPtr<IAudioSessionControl> control;ComPtr<IAudioSessionControl2> details;
        check(client->GetService(IID_PPV_ARGS(&control)));check(control.As(&details));
        watch.owner=Watch::sessionId(details.Get());
        require(!watch.known.contains(watch.owner),Error::busy);
        return format;
    }
    void verify(const Format& expected){
        ComBuffer<WAVEFORMATEX> spec;check(client->GetMixFormat(&spec.value),Error::changed);
        require(spec.value!=nullptr,Error::changed);expected.verify(Format::parse(*spec.value));
    }
    void start(Watch& watch,Channels& pipe){
        watch.sessions(false);
        check(client->Start());running=true;
        // The session list can lag Start. Wait only for our exact session to
        // appear, never for a competing one to disappear. No frames retained.
        const auto started=GetTickCount64();
        while(!watch.sessions(false)){
            require(!pipe.poll(),Error::empty);
            require(GetTickCount64()-started<150);
            Sleep(5);
        }
        check(watch.manager->RegisterSessionNotification(watch.changes.Get()));watch.sessionEvents=true;
        watch.sessions(true);watch.endpoints(false);
    }
    void stop(){check(client->Stop(),Error::changed);running=false;}
    bool read(Take* take){
        UINT32 n=0;check(source->GetNextPacketSize(&n),Error::changed);
        if(!n)return false;
        BYTE* data=nullptr;DWORD flags=0;UINT64 position=0,time=0;
        auto hr=source->GetBuffer(&data,&n,&flags,&position,&time);
        if(hr==AUDCLNT_S_BUFFER_EMPTY)return false;
        check(hr,Error::changed);
        try{if(take)take->packet(data,n,flags,position,time);}
        catch(...){source->ReleaseBuffer(n);throw;}
        check(source->ReleaseBuffer(n),Error::changed);return true;
    }
};

inline void capture(unsigned seconds,Channels& pipe){
    require(!pipe.poll(),Error::empty);
    Com com;Watch watch;watch.open();
    require(!pipe.poll(),Error::empty);
    Input input;auto format=input.open(watch);
    Take take(format,seconds);
    require(!pipe.poll(),Error::empty);
    input.start(watch,pipe);
    // Do not retain any setup audio accumulated before all guards are ready.
    for(unsigned i=0;input.read(nullptr);i++)require(i<128,Error::gap);
    watch.guard->verify();require(!pipe.poll(),Error::empty);
    require(pipe.message("READY\n"),Error::pipe);
    auto start=GetTickCount64(),lastData=start,nextSessions=start+25,nextDevices=start+100;
    while(!take.full()){
        if(pipe.poll())break;
        watch.guard->verify();
        const auto now=GetTickCount64();
        if(now>=nextSessions){watch.sessions(true);nextSessions=now+25;}
        if(now>=nextDevices){watch.endpoints(false);input.verify(format);nextDevices=now+100;}
        require(now-start<=seconds*1000ULL+400&&now-lastData<=400,take.frames?Error::gap:Error::empty);
        if(input.read(&take))lastData=GetTickCount64();
        else require(WaitForSingleObject(input.event.value,5)!=WAIT_FAILED);
    }
    watch.sessions(true);watch.endpoints(false);input.verify(format);
    input.stop();
    watch.sessions(false);watch.endpoints(false);
    take.publish(pipe,*watch.guard);
}
}
