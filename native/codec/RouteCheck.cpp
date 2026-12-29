// Read-only Windows metadata and endpoint meter. Never initialize an audio stream.
#include <windows.h>
#include <mmdeviceapi.h>
#include <audiopolicy.h>
#include <endpointvolume.h>
#include <functiondiscoverykeys_devpkey.h>
#include <wrl/client.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <set>
#include <string>
#pragma comment(lib,"ole32.lib")
#pragma comment(lib,"uuid.lib")

namespace {
using Microsoft::WRL::ComPtr;
struct Report {
    const char* status="ok";
    int sessions=0;
    std::set<DWORD> clients;
    bool partial=false;
    float peak=-1; // -1 not requested, -2 unavailable
    void session(bool active,DWORD process=0){
        if(!active)return;
        ++sessions;
        if(process)clients.insert(process);else partial=true;
    }
    void addPeak(float value){
        if(value>=0&&value<=1)peak=std::max(peak,value);
    }
    void write()const{
        std::printf("RelayRoute1\t%s\t%d\t%zu\t%d\t%.8f\n",status,sessions,clients.size(),partial?1:0,peak);
    }
};
bool b1(const wchar_t* name){
    if(!name)return false;
    const std::wstring s(name);
    auto main=s.substr(0,s.find(L" ("));
    return !_wcsicmp(main.c_str(),L"Voicemeeter Out B1")||
        !_wcsicmp(s.c_str(),L"Voicemeeter Output (VB-Audio Voicemeeter VAIO)");
}
void check(HRESULT hr){if(FAILED(hr))throw hr;}
void read(Report& result,bool meter){
    ComPtr<IMMDeviceEnumerator> en;
    check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&en)));
    ComPtr<IMMDeviceCollection> devices;
    check(en->EnumAudioEndpoints(eCapture,DEVICE_STATE_ACTIVE,&devices));
    ComPtr<IMMDevice> target;
    UINT n=0;check(devices->GetCount(&n));
    for(UINT i=0;i<n;++i){
        ComPtr<IMMDevice> d;ComPtr<IPropertyStore> props;PROPVARIANT x{};
        if(FAILED(devices->Item(i,&d))||FAILED(d->OpenPropertyStore(STGM_READ,&props))||
           FAILED(props->GetValue(PKEY_Device_FriendlyName,&x))){
            PropVariantClear(&x);result.partial=true;continue;
        }
        bool match=x.vt==VT_LPWSTR&&b1(x.pwszVal);
        PropVariantClear(&x);
        if(!match)continue;
        if(target){result.status="ambiguous";return;}
        target=d;
    }
    if(!target){result.status=result.partial?"unavailable":"missing";return;}
    ComPtr<IAudioSessionManager2> manager;
    ComPtr<IAudioSessionEnumerator> sessions;
    check(target->Activate(__uuidof(IAudioSessionManager2),CLSCTX_INPROC_SERVER,nullptr,&manager));
    check(manager->GetSessionEnumerator(&sessions));
    int count=0;check(sessions->GetCount(&count));
    for(int i=0;i<count;++i){
        ComPtr<IAudioSessionControl> control;
        AudioSessionState state{};
        if(FAILED(sessions->GetSession(i,&control))||FAILED(control->GetState(&state))){result.partial=true;continue;}
        if(state!=AudioSessionStateActive)continue;
        ComPtr<IAudioSessionControl2> details;
        DWORD pid=0;
        if(FAILED(control.As(&details))||details->GetProcessId(&pid)!=S_OK)pid=0;
        result.session(true,pid);
    }
    if(!meter)return;
    result.peak=-2;
    ComPtr<IAudioMeterInformation> gauge;
    if(FAILED(target->Activate(__uuidof(IAudioMeterInformation),CLSCTX_INPROC_SERVER,nullptr,&gauge)))return;
    const auto start=GetTickCount64();
    do{
        float value=0;
        if(FAILED(gauge->GetPeakValue(&value))){result.peak=-2;return;}
        result.addPeak(value);
        Sleep(10);
    }while(GetTickCount64()-start<1000);
}
bool fixture(Report& r,const std::wstring& name){
    if(!b1(L"VoiceMeeter Out B1 (VB-Audio VoiceMeeter VAIO)")||
        b1(L"Voicemeeter Out B10")||b1(L"Voicemeeter Out B2")||b1(L"Voicemeeter Out A1"))return false;
    if(name==L"missing")r.status="missing";
    else if(name==L"ambiguous")r.status="ambiguous";
    else if(name==L"unavailable")r.status="unavailable";
    else if(name==L"idle")r.session(false,88);
    else if(name==L"partial"){r.session(true);r.peak=-2;}
    else if(name==L"quiet")r.addPeak(0);
    else if(name==L"active"){
        r.session(true,11);r.session(true,11);r.session(true,12);r.session(false,13);
        r.addPeak(.02f);r.addPeak(.5f);r.addPeak(.13f);r.addPeak(2.f);
    }else return false;
    return true;
}
}
int wmain(int argc,wchar_t** argv){
    Report r;
    if(argc==3&&!wcscmp(argv[1],L"--fixture")){
        if(!fixture(r,argv[2]))return 2;
    }else if(argc==2&&(!wcscmp(argv[1],L"--status")||!wcscmp(argv[1],L"--peak"))){
        HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
        try{check(hr);read(r,!wcscmp(argv[1],L"--peak"));}
        catch(...){r=Report{};r.status="unavailable";}
        if(SUCCEEDED(hr))CoUninitialize();
    }else return 2;
    r.write();return 0;
}
