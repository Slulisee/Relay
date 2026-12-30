// Windows per-process loopback. Never substitutes a full-device loopback.
#ifndef NTDDI_VERSION
#define NTDDI_VERSION 0x0A00000A
#endif
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <audioclientactivationparams.h>
#include <wrl.h>
#include <wrl/implements.h>
#include <vector>
#include <cstdio>
#include <cstdint>
#include <cstring>
#include <algorithm>
#include <mutex>
#include "AppReplayHost.h"
#pragma comment(lib,"mmdevapi.lib")
#pragma comment(lib,"ole32.lib")
using namespace Microsoft::WRL;

class Ready final:public RuntimeClass<RuntimeClassFlags<ClassicCom>,IActivateAudioInterfaceCompletionHandler,FtmBase>{
public:
    HANDLE done=CreateEventW(nullptr,TRUE,FALSE,nullptr);
    ~Ready(){if(done)CloseHandle(done);}
    HRESULT result=E_FAIL;
    ComPtr<IAudioClient> client;
    STDMETHOD(ActivateCompleted)(IActivateAudioInterfaceAsyncOperation* op) override{
        ComPtr<IUnknown> obj;
        HRESULT status=E_FAIL;
        HRESULT hr=op->GetActivateResult(&status,&obj);
        result=FAILED(hr)?hr:FAILED(status)?status:obj?obj.As(&client):E_POINTER;
        SetEvent(done);
        return S_OK;
    }
};
static void ok(HRESULT result){if(FAILED(result))throw result;}
static ComPtr<IAudioClient> activate(DWORD pid,const app_replay::Control* replay=nullptr){
    AUDIOCLIENT_ACTIVATION_PARAMS ap{};
    ap.ActivationType=AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
    ap.ProcessLoopbackParams.TargetProcessId=pid;
    ap.ProcessLoopbackParams.ProcessLoopbackMode=PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;
    PROPVARIANT blob{};blob.vt=VT_BLOB;blob.blob.cbSize=sizeof(ap);blob.blob.pBlobData=reinterpret_cast<BYTE*>(&ap);
    auto ready=Make<Ready>();
    ComPtr<IActivateAudioInterfaceAsyncOperation> op;
    ok(ActivateAudioInterfaceAsync(VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK,__uuidof(IAudioClient),&blob,ready.Get(),&op));
    const auto start=GetTickCount64();
    while(WaitForSingleObject(ready->done,25)!=WAIT_OBJECT_0){
        if(GetTickCount64()-start>=5000||(replay&&!replay->alive()))return {};
    }
    ok(ready->result);
    return ready->client;
}
static int capture(DWORD pid,HANDLE proc,const wchar_t* path){
    auto client=activate(pid);
    if(!client)return 5;
    WAVEFORMATEX fmt{WAVE_FORMAT_PCM,2,48000,192000,4,16,0};
    ok(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK,1000000,0,&fmt,nullptr));
    ComPtr<IAudioCaptureClient> source;
    ok(client->GetService(IID_PPV_ARGS(&source)));
    std::vector<uint8_t> audio;audio.reserve(30*192000);
    ok(client->Start());
    puts("READY");fflush(stdout);
    auto start=GetTickCount64();
    const HANDLE input=GetStdHandle(STD_INPUT_HANDLE);
    bool write=false;
    for(;;){
        if(WaitForSingleObject(proc,0)!=WAIT_TIMEOUT)break;
        if(GetTickCount64()-start>=30000){write=true;break;}
        DWORD n=0;if(!PeekNamedPipe(input,nullptr,0,nullptr,&n,nullptr))break;
        if(n){char c=0;DWORD bytes=0;ReadFile(input,&c,1,&bytes,nullptr);write=c=='S';break;}
        UINT32 frames=0;ok(source->GetNextPacketSize(&frames));
        if(!frames){Sleep(5);continue;}
        BYTE* data=nullptr;DWORD flags=0;ok(source->GetBuffer(&data,&frames,&flags,nullptr,nullptr));
        auto old=audio.size();size_t size=std::min<size_t>(frames*4,30*192000-old);
        audio.resize(old+size,0);
        if(data&&size&&!(flags&AUDCLNT_BUFFERFLAGS_SILENT))std::memcpy(audio.data()+old,data,size);
        ok(source->ReleaseBuffer(frames));
    }
    client->Stop();
    if(!write)return 0;
    if(audio.empty()||std::none_of(audio.begin(),audio.end(),[](auto b){return b!=0;}))return 7;
    FILE* file=nullptr;if(_wfopen_s(&file,path,L"wbx")!=0||!file)return 8;
    uint32_t len=uint32_t(audio.size()),total=len+36,chunk=16;
    bool valid=fwrite("RIFF",1,4,file)==4&&fwrite(&total,4,1,file)==1&&fwrite("WAVEfmt ",1,8,file)==8&&
        fwrite(&chunk,4,1,file)==1&&fwrite(&fmt,1,16,file)==16&&fwrite("data",1,4,file)==4&&fwrite(&len,4,1,file)==1&&
        fwrite(audio.data(),1,len,file)==len;
    return fclose(file)==0&&valid?0:8;
}
static int rolling(app_replay::Control& control,DWORD pid,unsigned seconds){
    using namespace app_replay;
    auto client=activate(pid,&control);
    if(!client)return 5;
    WAVEFORMATEX fmt{WAVE_FORMAT_PCM,2,rate,4*rate,4,16,0};
    ok(client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK,1000000,0,&fmt,nullptr));
    ComPtr<IAudioCaptureClient> source;
    ok(client->GetService(IID_PPV_ARGS(&source)));
    Ring ring(seconds);
    if(!control.alive())return 3;
    ring.reset(now());
    ok(client->Start());
    if(!control.announce())return 8;
    uint64_t cutoff=0;
    while(control.alive()){
        if(!cutoff&&control.snapshot())cutoff=control.snapshot();
        UINT32 frames=0;ok(source->GetNextPacketSize(&frames));
        if(!frames){
            ring.advance(cutoff?cutoff:now());
            if(cutoff)break;
            Sleep(5);continue;
        }
        BYTE* data=nullptr;DWORD flags=0;UINT64 time=0;
        ok(source->GetBuffer(&data,&frames,&flags,nullptr,&time));
        if(!frames)continue;
        const auto tick=now();
        if(!cutoff)cutoff=control.snapshot();
        const auto past=ring.ingest(cutoff?cutoff:tick,(flags&AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR)?0:time,
                                    (flags&AUDCLNT_BUFFERFLAGS_SILENT)?nullptr:data,frames);
        ok(source->ReleaseBuffer(frames));
        if(cutoff&&past)break;
    }
    ok(client->Stop());
    if(!cutoff||!control.alive())return 3;
    ring.seal(cutoff);
    return control.deliver(ring);
}
static int replay(app_replay::Control& control,DWORD pid,unsigned seconds){
    if(FAILED(CoInitializeEx(nullptr,COINIT_MULTITHREADED)))return 4;
    int result=4;
    try{result=rolling(control,pid,seconds);}catch(HRESULT){result=4;}catch(...){result=9;}
    CoUninitialize();
    return result;
}
int wmain(int argc,wchar_t**argv){
    if(argc>1&&!wcscmp(argv[1],L"--replay"))return app_replay::serve(argc,argv,replay);
    if(argc!=3)return 1;
    DWORD pid=wcstoul(argv[1],nullptr,10);if(!pid||pid==GetCurrentProcessId())return 2;
    HANDLE p=OpenProcess(SYNCHRONIZE,FALSE,pid);if(!p)return 3;
    int r=4;
    if(SUCCEEDED(CoInitializeEx(nullptr,COINIT_MULTITHREADED))){
        try{r=capture(pid,p,argv[2]);}catch(HRESULT hr){fprintf(stderr,"App capture failed 0x%08lX\n",(unsigned long)hr);}
        catch(...){r=9;}
        CoUninitialize();
    }
    CloseHandle(p);return r;
}
