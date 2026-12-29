// An opt-in endpoint meter. Reports ONLY client counts or 997 Hz marker
// level in dBFS. Never writes or plays the signal, never changes mixer state.
#include <windows.h>
#include <mmdeviceapi.h>
#include <functiondiscoverykeys_devpkey.h>
#include <audioclient.h>
#include <audiopolicy.h>
#include <wrl/client.h>
#include <algorithm>
#include <iostream>
#include <cmath>
#include <numbers>
#include <string>
#pragma comment(lib,"ole32.lib")
#pragma comment(lib,"uuid.lib")
using Microsoft::WRL::ComPtr;
static void check(HRESULT code){if(FAILED(code))throw code;}
static int readEndpoint(const std::wstring& prefix,bool probe,int ms){
    ComPtr<IMMDeviceEnumerator> en;
    check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&en)));
    ComPtr<IMMDeviceCollection> devices;ComPtr<IMMDevice> target;
    check(en->EnumAudioEndpoints(eCapture,DEVICE_STATE_ACTIVE,&devices));
    UINT cnt=0;check(devices->GetCount(&cnt));
    for(UINT i=0;i<cnt;i++){
        ComPtr<IMMDevice> d;ComPtr<IPropertyStore> props;PROPVARIANT x{};
        check(devices->Item(i,&d));check(d->OpenPropertyStore(STGM_READ,&props));check(props->GetValue(PKEY_Device_FriendlyName,&x));
        if(x.vt==VT_LPWSTR&&x.pwszVal&&std::wstring(x.pwszVal).starts_with(prefix)){
            if(target)return 4;
            target=d;
        }
        PropVariantClear(&x);
    }
    if(!target)return 3;
    ComPtr<IAudioSessionManager2> mgr;ComPtr<IAudioSessionEnumerator> sessions;
    check(target->Activate(__uuidof(IAudioSessionManager2),CLSCTX_INPROC_SERVER,nullptr,&mgr));
    check(mgr->GetSessionEnumerator(&sessions));
    int count=0,active=0;check(sessions->GetCount(&count));
    for(int i=0;i<count;i++){
        ComPtr<IAudioSessionControl> s;check(sessions->GetSession(i,&s));
        AudioSessionState state;check(s->GetState(&state));if(state==AudioSessionStateActive)++active;
    }
    std::cout<<"otherActive "<<active<<std::endl;
    if(probe||active)return active?2:0;
    ComPtr<IAudioClient> client;ComPtr<IAudioCaptureClient> read;
    check(target->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,&client));
    WAVEFORMATEX fmt{WAVE_FORMAT_IEEE_FLOAT,2,48000,384000,8,32,0};
    check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY|AUDCLNT_STREAMFLAGS_NOPERSIST,500000,0,&fmt,nullptr));
    check(client->GetService(IID_PPV_ARGS(&read)));
    check(client->Start());
    std::cout<<"READY"<<std::endl;
    auto t=GetTickCount64();int frames=0,n=0;double re=0,im=0,peak=0;
    while(GetTickCount64()-t<(unsigned)ms){
        UINT32 len=0;check(read->GetNextPacketSize(&len));
        if(!len){Sleep(3);continue;}
        BYTE* buf=nullptr;DWORD flags=0;check(read->GetBuffer(&buf,&len,&flags,nullptr,nullptr));
        const float* samples=reinterpret_cast<float*>(buf);
        for(UINT32 i=0;i<len;i++){
            double v=flags&AUDCLNT_BUFFERFLAGS_SILENT?0:(samples[i*2]+samples[i*2+1])*.5;
            double phase=2*std::numbers::pi*997*(frames++)/48000;
            re+=v*std::cos(phase);im+=v*std::sin(phase);
            if(++n==9600){
                peak=std::max(peak,2*std::hypot(re,im)/n);n=0;re=im=0;
            }
        }
        check(read->ReleaseBuffer(len));
    }
    client->Stop();
    std::cout<<"frames "<<frames<<" markerDb "<<20*std::log10(std::max(peak,.00000001))<<std::endl;
    return frames>=9600?0:6;
}
int wmain(int argc,wchar_t**argv){
    if(argc!=3)return 1;
    HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    if(FAILED(hr))return 8;
    int result=1;
    try{result=readEndpoint(argv[1],!wcscmp(argv[2],L"clients"),std::clamp(_wtoi(argv[2]),400,3000));}
    catch(HRESULT e){std::cerr<<"Audio API failure 0x"<<std::hex<<e<<std::endl;result=9;}
    CoUninitialize();return result;
}
