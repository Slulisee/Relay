#pragma once
#include "Mixer.h"
#include <string>
#include <thread>
#include <windows.h>
namespace relay {
std::string utf8(const std::wstring& s);
std::wstring wide(const std::string& s);
std::string field(std::string s);
struct RouteCheck {
    bool verified=false,phones=false;
    std::string note;
    std::wstring identities;
    float masterDb=0;
    int equalizer=-1;
};
class Vm {
    Mixer& mixer;
    bool simulated=false,simulatedStrip=false,logged=false,owned=false,started=false;
    std::atomic<bool> fakeRun{false}, stopping{false};
    std::atomic<unsigned> inFlight{0};
    std::thread fakeThread;
    HMODULE library=nullptr;
    using Callback=long (__stdcall*)(void*,long,void*,long);
    using Plain=long (__stdcall*)();
    Plain login=nullptr,logout=nullptr,dirty=nullptr,start=nullptr,stop=nullptr,unregister=nullptr;
    long (__stdcall* type)(long*)=nullptr;
    long (__stdcall* version)(long*)=nullptr;
    long (__stdcall* number)(const char*,float*)=nullptr;
    long (__stdcall* label)(const char*,wchar_t*)=nullptr;
    long (__stdcall* subscribe)(long,Callback,void*,char*)=nullptr;
    static long __stdcall callback(void*, long, void*, long) noexcept;
    int64_t freq=0;
    bool load();
    void synth();
    std::wstring readText(const char* parameter);
    std::string inspectEndpoints(const std::wstring&,const std::wstring&,std::wstring&);
    RouteCheck last;
    ULONGLONG refreshed=0,devicesChecked=0;
    std::wstring deviceKeys, cachedMic, cachedA1;
    std::string captureId;
    std::string endpointIssue;
public:
    explicit Vm(Mixer&,bool simulated=false);
    ~Vm();
    // Unregister can return before the last callback leaves the host.
    bool isOpen()const {return owned||started||inFlight.load()!=0;}
    // Control owner only. Never write parameters to the actual mixer.
    void simulateStrip(bool muted){if(simulated)simulatedStrip=muted;}
    std::string inputId() const {return simulated?"synthetic-mic-v1":captureId;}
    std::string inspect();
    RouteCheck poll(bool force=false);
    std::string attach();
    std::string detach();
    std::string close();
};
}
