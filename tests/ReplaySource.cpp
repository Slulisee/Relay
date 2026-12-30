// Opt-in Windows process isolation test. Each instance renders only a
// generated low-level marker into its own unique, non-persistent session.
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <functiondiscoverykeys_devpkey.h>
#include <wrl/client.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cwchar>
#pragma comment(lib,"ole32.lib")
#pragma comment(lib,"uuid.lib")

using Microsoft::WRL::ComPtr;
static void check(HRESULT h){if(FAILED(h))throw h;}
static int play(const wchar_t* name,unsigned frequency,bool silent){
    ComPtr<IMMDeviceEnumerator> en;
    check(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&en)));
    ComPtr<IMMDeviceCollection> devices;
    check(en->EnumAudioEndpoints(eRender,DEVICE_STATE_ACTIVE,&devices));
    ComPtr<IMMDevice> target;
    UINT n=0;check(devices->GetCount(&n));
    for(UINT i=0;i<n;++i){
        ComPtr<IMMDevice> d;ComPtr<IPropertyStore> props;PROPVARIANT x{};
        check(devices->Item(i,&d));check(d->OpenPropertyStore(STGM_READ,&props));
        check(props->GetValue(PKEY_Device_FriendlyName,&x));
        bool match=x.vt==VT_LPWSTR&&x.pwszVal&&!wcscmp(x.pwszVal,name);
        PropVariantClear(&x);
        if(!match)continue;
        if(target)return 2;
        target=d;
    }
    if(!target)return 2;
    ComPtr<IAudioClient> client;
    check(target->Activate(__uuidof(IAudioClient),CLSCTX_INPROC_SERVER,nullptr,&client));
    GUID session;check(CoCreateGuid(&session));
    WAVEFORMATEX fmt{WAVE_FORMAT_PCM,2,48000,192000,4,16,0};
    check(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_NOPERSIST|
          AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
          1000000,0,&fmt,&session));
    ComPtr<ISimpleAudioVolume> vol;
    check(client->GetService(IID_PPV_ARGS(&vol)));
    if(silent){
        check(vol->SetMute(TRUE,nullptr));BOOL muted=FALSE;
        check(vol->GetMute(&muted));if(!muted)return 3;
    }
    ComPtr<IAudioRenderClient> out;
    check(client->GetService(IID_PPV_ARGS(&out)));
    UINT32 cap=0;check(client->GetBufferSize(&cap));
    unsigned frame=0;
    auto pump=[&]{
        UINT32 used=0;check(client->GetCurrentPadding(&used));if(used>=cap)return;
        UINT32 count=cap-used;
        BYTE* p=nullptr;check(out->GetBuffer(count,&p));
        auto samples=reinterpret_cast<short*>(p);
        for(unsigned i=0;i<count;++i,++frame){
            auto v=short(std::lround(6.0*std::sin(6.28318530718*frequency*(frame%48000)/48000.0)));
            samples[2*i]=v;samples[2*i+1]=v;
        }
        check(out->ReleaseBuffer(count,0));
    };
    pump();check(client->Start());
    puts("READY");fflush(stdout);
    const auto start=GetTickCount64();
    while(GetTickCount64()-start<55000){
        DWORD bytes=0;
        if(!PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE),nullptr,0,nullptr,&bytes,nullptr)||bytes)break;
        pump();Sleep(5);
    }
    check(client->Stop());return 0;
}
int wmain(int argc,wchar_t**argv){
    if(argc!=4||(wcscmp(argv[3],L"muted")&&wcscmp(argv[3],L"quiet")))return 1;
    unsigned hz=wcstoul(argv[2],nullptr,10);if(hz<300||hz>1600)return 1;
    if(FAILED(CoInitializeEx(nullptr,COINIT_MULTITHREADED)))return 4;
    int r=5;
    try{r=play(argv[1],hz,wcscmp(argv[3],L"muted")==0);}
    catch(HRESULT hr){std::fprintf(stderr,"Render error 0x%08lX\n",(unsigned long)hr);}
    CoUninitialize();return r;
}
