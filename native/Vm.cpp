#include "Vm.h"
#include <audioclient.h>
#include <mmdeviceapi.h>
#include <functiondiscoverykeys_devpkey.h>
#include <wrl/client.h>
#include <stdexcept>
#include <cstdio>
#include <chrono>
#include <cwctype>
#include <sstream>

namespace relay {
using Microsoft::WRL::ComPtr;
std::string utf8(const std::wstring& s){
    int len=WideCharToMultiByte(CP_UTF8,0,s.data(),int(s.size()),nullptr,0,nullptr,nullptr);
    std::string r(size_t(len),'\0');
    if(len)WideCharToMultiByte(CP_UTF8,0,s.data(),int(s.size()),r.data(),len,nullptr,nullptr);
    return r;
}
std::wstring wide(const std::string& s){
    int len=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,s.data(),int(s.size()),nullptr,0);
    if(!len&&!s.empty())throw std::runtime_error("Invalid UTF-8");
    std::wstring r(size_t(len),L'\0');
    if(len)MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,s.data(),int(s.size()),r.data(),len);
    return r;
}
std::string field(std::string s){
    for(auto& c:s)if(static_cast<unsigned char>(c)<32)c=' ';
    return s;
}
static bool contains(std::wstring text,const wchar_t* match){
    for(auto& c:text)c=wchar_t(std::towlower(c));
    return text.find(match)!=std::wstring::npos;
}
Vm::Vm(Mixer& m,bool fake):mixer(m),simulated(fake){
    LARGE_INTEGER q{};QueryPerformanceFrequency(&q);freq=q.QuadPart;
}
Vm::~Vm(){
    if(fakeThread.joinable()){fakeRun=false;fakeThread.join();}
    if(library&&!logged&&!owned&&!started&&!inFlight.load())FreeLibrary(library);
}
#ifndef RELAY_VM_FIXTURE
bool Vm::load(){
    if(library)return true;
    wchar_t uninstall[32768]{};
    DWORD len=sizeof uninstall;
    constexpr auto path=L"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\VB:Voicemeeter {17359A74-1236-5467}";
    if(RegGetValueW(HKEY_LOCAL_MACHINE,path,L"UninstallString",RRF_RT_REG_SZ|RRF_SUBKEY_WOW6432KEY,nullptr,uninstall,&len)!=ERROR_SUCCESS)
        return false;
    std::wstring root=uninstall;
    if(root.starts_with(L'"'))root.erase(0,1);
    auto slash=root.find_last_of(L'\\');
    if(root.size()<4||root[1]!=L':'||root[2]!=L'\\'||slash==std::wstring::npos)return false;
    std::wstring dll=root.substr(0,slash+1)+L"VoicemeeterRemote64.dll";
    library=LoadLibraryExW(dll.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!library)return false;
    // The local installation provides the actual Remote API implementation.
    // Only getters and callback lifecycle functions are resolved.
    auto symbol=[&]<class F>(F& fn,const char* name){
        auto address=GetProcAddress(library,name);
        static_assert(sizeof(F)==sizeof(address));
        std::memcpy(&fn,&address,sizeof(fn));
        return address!=nullptr;
    };
    if(!symbol(login,"VBVMR_Login")||!symbol(logout,"VBVMR_Logout")||
       !symbol(dirty,"VBVMR_IsParametersDirty")||!symbol(type,"VBVMR_GetVoicemeeterType")||
       !symbol(version,"VBVMR_GetVoicemeeterVersion")||!symbol(number,"VBVMR_GetParameterFloat")||
       !symbol(label,"VBVMR_GetParameterStringW")||!symbol(start,"VBVMR_AudioCallbackStart")||
       !symbol(stop,"VBVMR_AudioCallbackStop")||!symbol(unregister,"VBVMR_AudioCallbackUnregister")||
       !symbol(subscribe,"VBVMR_AudioCallbackRegister")){
        FreeLibrary(library);library=nullptr;
        return false;
    }
    return true;
}
#endif
std::string Vm::inspect(){
    if(simulated)return "OK";
    if(!load())return "ERR\tVoicemeeter Remote x64 installation unavailable";
    if(!logged){
        long result=login();
        if(result<0)return "ERR\tVoicemeeter login failed ("+std::to_string(result)+")";
        logged=true;
        if(result==1){close();return "ERR\tStart Voicemeeter Potato, then retry";}
        // The API populates its parameter and version cache asynchronously.
        Sleep(80);
    }
    long variant=0,ver=0;
    if(dirty()<0||type(&variant)||version(&ver)||variant!=3){
        if(!isOpen())close();
        return "ERR\tVoicemeeter Potato is unavailable. Open Potato, then retry";
    }
    return "OK";
}
std::wstring Vm::readText(const char* parameter){
    wchar_t text[1024]{};
    if(label(parameter,text)!=0)return {};
    text[1023]=0;return text;
}
#ifndef RELAY_VM_FIXTURE
std::string Vm::inspectEndpoints(const std::wstring& source,const std::wstring& headphones,std::wstring& keys){
    ComPtr<IMMDeviceEnumerator> e;
    if(FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&e))))
        return "Cannot enumerate active Windows audio devices";
    std::wstring a1,micId,b1;
    for(EDataFlow flow:{eCapture,eRender}){
        ComPtr<IMMDeviceCollection> devices;
        UINT n=0;
        if(FAILED(e->EnumAudioEndpoints(flow,DEVICE_STATE_ACTIVE,&devices))||FAILED(devices->GetCount(&n)))
            return "Cannot check audio endpoints";
        for(UINT i=0;i<n;++i){
            ComPtr<IMMDevice> dev;ComPtr<IPropertyStore> props;
            if(FAILED(devices->Item(i,&dev))||FAILED(dev->OpenPropertyStore(STGM_READ,&props)))continue;
            PROPVARIANT value{};
            auto hr=props->GetValue(PKEY_Device_FriendlyName,&value);
            std::wstring title=SUCCEEDED(hr)&&value.vt==VT_LPWSTR&&value.pwszVal?value.pwszVal:L"";
            PropVariantClear(&value);
            std::wstring* dest=nullptr;
            if(flow==eCapture){
                if(_wcsicmp(title.c_str(),source.c_str())==0)dest=&micId;
                else {
                    auto shortName=title.substr(0,title.find(L" ("));
                    if(_wcsicmp(shortName.c_str(),L"Voicemeeter Out B1")==0||
                       _wcsicmp(title.c_str(),L"Voicemeeter Output (VB-Audio Voicemeeter VAIO)")==0)dest=&b1;
                }
            }else if(_wcsicmp(title.c_str(),headphones.c_str())==0)dest=&a1;
            if(!dest)continue;
            if(!dest->empty())return "Ambiguous Windows device identity";
            LPWSTR id=nullptr;
            if(SUCCEEDED(dev->GetId(&id))&&id){*dest=id;CoTaskMemFree(id);}
        }
    }
    if(micId.empty())return "Physical strip 1 input missing in Windows";
    if(b1.empty())return "Voicemeeter Out B1 endpoint missing in Windows";
    if(a1.empty())return "A1 headphones missing in Windows";
    captureId=utf8(micId);
    keys=micId+L"|"+b1+L"|"+a1;return {};
}
#endif
RouteCheck Vm::poll(bool force){
    if(simulated)return {!simulatedStrip,true,simulatedStrip?
        "Microphone strip muted. Headphone preview available":
        "SIMULATION - synthetic stereo mic, B1 and A1",L"fake"};
    RouteCheck check;
    if(!logged){check.note="Voicemeeter disconnected";return check;}
    auto changed=dirty();
    auto now=GetTickCount64();
    if(changed<0){check.note="Potato connection lost";return check;}
    if(!force&&!changed&&now-refreshed<250)return last;
    refreshed=now;
    auto input=readText("Strip[0].device.name"),dest=readText("Bus[0].device.name");
    std::string issue;
    auto problem=[&](std::string why){if(issue.empty())issue=why;};
    auto get=[&](const std::string& name,bool* known=nullptr){
        float v=0;
        if(number(name.c_str(),&v)!=0||!std::isfinite(v)||
           (name.find(".Return")==std::string::npos&&v!=0.f&&v!=1.f)){
            if(known)*known=false;
            problem("Cannot verify "+name);
        }
        return v;
    };
    auto virtualDevice=[](const std::wstring& label) {
        for(auto indicator:{L"loopback",L"loop-back",L"loop back",L"voicemeeter",L"virtual",L"cable output",L"cable input",L"stereo mix",L"what u hear",L"voicemod",L"vb-audio"})
            if(contains(label,indicator))return true;
        return false;
    };
    if(input.empty()||virtualDevice(input))problem("Select a physical microphone on strip 1");
    if(dest.empty()||virtualDevice(dest))problem("Select physical headphones on A1");
    std::string assignments;
    bool assignmentsKnown=true;
    for(int i=0;i<8;i++){
        auto strip="Strip["+std::to_string(i)+"].";
        const bool sent=get(strip+"B1",&assignmentsKnown)>.5f;
        if(sent){
            if(!assignments.empty())assignments+=", ";
            assignments+=std::to_string(i+1);
        }
        if(sent!=(i==0))problem(i==0?"Strip 1 is no longer assigned to B1":
            "Strip "+std::to_string(i+1)+" also feeds B1");
        if(get(strip+"Solo")>.5f)problem("A soloed strip can change the B1 mix");
    }
    if(get("Strip[0].A1")>.5f)problem("Direct strip 1 monitoring on A1 can double speech");
    if(get("Strip[0].Mono")>.5f)problem("Strip 1 Mono changed. Check calibration");
    const bool stripMuted=get("Strip[0].Mute")==1.f;
    if(get("Bus[5].Mute")>.5f)problem("Potato B1 master is muted");
    if(get("Bus[0].Mute")>.5f)problem("Potato A1 master is muted");
    if(get("Bus[5].mode.normal")<.5f||get("Bus[5].Mono")>.5f)problem("B1 must be normal stereo");
    if(get("Bus[0].mode.normal")<.5f)problem("A1 must use normal mode");
    // Returns use 0..10, unlike the signed gain fader below. Only zero
    // excludes another source from a pad-only bus. Unknown values fail too.
    for(auto item:{"ReturnReverb","ReturnDelay","ReturnFX1","ReturnFX2"})
        if(get(std::string("Bus[5].")+item)!=0.f)problem("Unexpected B1 effect return");
    // A bus fader and EQ follow our insert. These readings are advisory:
    // an unavailable level must not be presented as a measured zero dB gain.
    float gain=0,eq=0;
    if(number("Bus[5].Gain",&gain)==0&&gain>=-60.f&&gain<=12.f&&
       number("Bus[5].EQ.on",&eq)==0&&(eq==0.f||eq==1.f)){
        check.masterDb=gain;check.equalizer=eq>.5f?1:0;
    }
    if(force||now-devicesChecked>1000||input!=cachedMic||dest!=cachedA1){
        deviceKeys.clear();captureId.clear();
        endpointIssue=inspectEndpoints(input,dest,deviceKeys);
        cachedMic=input;cachedA1=dest;devicesChecked=now;
    }
    if(!endpointIssue.empty())problem(endpointIssue);
    check.identities=deviceKeys+L"|"+input+L"|"+dest;
    // Sole strip mute leaves A1 available. Any other defect wins, even
    // when it is detected after reading the mute switch.
    check.phones=issue.empty();
    check.verified=check.phones&&!stripMuted;
    if(check.phones&&stripMuted)issue="Microphone strip muted. Headphone preview available";
    if(check.verified)check.note=field(utf8(input))+" > B1 | A1 "+field(utf8(dest));
    else {
        check.note=issue+" | B1 strip assignments ";
        check.note+=!assignmentsKnown?"unknown":assignments.empty()?"none":assignments;
        if(!input.empty())check.note+=" | Strip 1 input "+field(utf8(input));
        if(!dest.empty())check.note+=" | A1 "+field(utf8(dest));
    }
    last=check;return check;
}
long __stdcall Vm::callback(void* user,long action,void* data,long)noexcept{
    auto& host=*static_cast<Vm*>(user);
    ++host.inFlight;
    auto& engine=host.mixer;
    if(action==11&&data){
        LARGE_INTEGER begin{},end{};QueryPerformanceCounter(&begin);
        // API buffer has four 32-bit integers followed by two 128-pointer arrays.
        auto& b=*static_cast<Block*>(data);
        engine.process(b);
        QueryPerformanceCounter(&end);
        engine.metrics.duration(uint64_t(end.QuadPart-begin.QuadPart),b.rate,b.frames,uint64_t(host.freq));
    }else if(action==3&&!host.stopping.load())engine.fail(FormatChanged);
    else if(action==2&&!host.stopping.load())engine.fail(Ended);
    --host.inFlight;
    return 0;
}
void Vm::synth(){
    Block b{48000,512,64,64};
    std::vector<float> in(64*512,0),out(in.size());
    for(int p=0;p<64;++p){b.read[p]=in.data()+p*512;b.write[p]=out.data()+p*512;}
    // Only the simulated host owns its clock. A coarse sleep can quantize
    // 10.67 ms blocks to the Windows scheduler tick. Use a private, one-shot
    // timer without changing system timer resolution or looping on the CPU.
    constexpr DWORD highResolution=0x00000002;
    HANDLE tick=CreateWaitableTimerExW(nullptr,nullptr,highResolution,TIMER_MODIFY_STATE|SYNCHRONIZE);
    uint64_t frame=0;
    auto t=std::chrono::steady_clock::now();
    uint64_t step=0;
    while(fakeRun.load()){
        for(int i=0;i<512;i++,frame++){
            double sec=double(frame)/48000;
#ifdef RELAY_TIMBRE_FIXTURE
            // Rich marker for the isolated, generated voice-switching test.
            const double a=6.283185307179586*157*sec;
            b.read[40][i]=float(.2*std::sin(a)+.11*std::sin(4*a)+.06*std::sin(11*a)+.03*std::sin(19*a));
#else
            b.read[40][i]=float(.1*std::sin(sec*1256.6370614)*(.55+.45*std::sin(sec*4)));
#endif
            b.read[41][i]=float(.00005*std::sin(sec*2400));
        }
        callback(this,11,&b,1);
        t+=std::chrono::nanoseconds((++step%3)?10666667:10666666);
        auto now=std::chrono::steady_clock::now();
        if(t<=now){t=now;continue;}
        LARGE_INTEGER due{};
        due.QuadPart=-(std::chrono::duration_cast<std::chrono::nanoseconds>(t-now).count()+99)/100;
        if(!tick||!SetWaitableTimer(tick,&due,0,nullptr,nullptr,FALSE)||
           WaitForSingleObject(tick,100)!=WAIT_OBJECT_0)std::this_thread::sleep_until(t);
    }
    if(tick)CloseHandle(tick);
}
std::string Vm::attach(){
    if(isOpen())return "ERR\tOutput callback already attached";
    auto ok=inspect();
    if(ok!="OK")return ok;
    stopping=false;
    const auto initial=mixer.metrics.callbacks.load();
    if(simulated){fakeRun=true;fakeThread=std::thread([this]{synth();});started=true;}
    else {
        char owner[128]="Relay B1";
        auto code=subscribe(2,&Vm::callback,this,owner);
        owner[127]=0;
        if(code==1){
            wchar_t name[128]{};
            MultiByteToWideChar(CP_ACP,0,owner,-1,name,128);
            return "ERR\tOUT callback in use by "+field(utf8(name));
        }
        if(code)return "ERR\tOUT registration failed ("+std::to_string(code)+")";
        owned=true;
        auto result=start();
        if(result){detach();return "ERR\tOUT start failed ("+std::to_string(result)+")";}
        started=true;
    }
    for(int i=0;i<150&&mixer.metrics.callbacks.load()<=initial+1&&!mixer.fault.load();i++)Sleep(10);
    if(mixer.fault.load()||mixer.metrics.callbacks.load()<=initial+1){
        const bool invalid=mixer.fault.load()==InvalidLayout;
        detach();
        return invalid?"ERR\tUnsupported OUT callback layout, rate or frames":"ERR\tNo stable OUT stream. Check Potato audio engine";
    }
    return "OK";
}
std::string Vm::detach(){
    stopping=true;
    if(simulated){fakeRun=false;if(fakeThread.joinable())fakeThread.join();started=false;return "OK";}
    auto stopResult=started?stop():0;
    if(!stopResult)started=false;
    if(owned){
        auto code=unregister();
        if(code!=0&&code!=1)return "ERR\tOUT unregistration failed. Resources retained";
        owned=false;started=false;
    }
    for(int i=0;i<200&&inFlight.load();++i)Sleep(5);
    if(inFlight.load()||started||owned)return "ERR\tOUT callback has not quiesced";
    return "OK";
}
std::string Vm::close(){
    auto r=detach();
    if(r!="OK")return r;
    if(logged){auto code=logout();logged=false;if(code<0)return "ERR\tLogout failed";}
    return "OK";
}
}
