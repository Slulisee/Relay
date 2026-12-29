// No DLL, device, endpoint, registry or actual mixer calls. Link-time fakes
// replace only VM binding and endpoint identity. Controller, adapter, polling,
// callback, command queue, recording state and mixer are production code.
#ifndef RELAY_VM_FIXTURE
#error Compile with tests/PotatoTests.ps1
#endif
#include "Commands.h"
#include <iostream>
#include <sstream>
#include <cmath>
#include <stdexcept>
using namespace relay;
using namespace std;
namespace fixture{
#define REQUIRE(x) do{if(!(x))throw runtime_error("line "+to_string(__LINE__)+" " #x);}while(false)
enum Case {Normal,Extra,StripLost,Solo,Direct,StripMono,StripMute,B1Mute,A1Mute,Mode,Return,Unreadable,BadFlag,
    Virtual,Missing,Identity,Disconnected,CallbackBusy,StartFailed,Format,End,ClockStopped,StopFailed,Boost,EQ,SwappedA1};
atomic<int> state{Normal},registrations{0},starts{0},stops{0},releases{0},logouts{0},actions{0};
atomic<bool> running{false},silenced{false},identityOK{true},dry{false};
using Fn=long(__stdcall*)(void*,long,void*,long);
Fn fn=nullptr;void* target=nullptr;
thread audio;
void fakeAudio(){
    Block b{48000,512,64,64};
    vector<float> in(64*512),out(in.size());
    for(int i=0;i<64;i++){
        b.read[i]=in.data()+i*512;b.write[i]=out.data()+i*512;
        fill_n(b.read[i],512,.001f*(i+1));
    }
    fn(target,1,nullptr,0);
    int last=-1;
    while(running){
        const int condition=state.load();
        if(condition!=last&&(condition==Format||condition==End))fn(target,condition==Format?3:2,nullptr,0);
        last=condition;
        if(condition!=ClockStopped){
            fn(target,11,&b,1);
            bool muted=true;
            for(int p=0;p<64;p++){
                if(p>=40&&p<48)muted&=all_of(b.write[p],b.write[p]+512,[](float x){return x==0;});
                else if(p>1&&memcmp(b.read[p],b.write[p],512*sizeof(float)))identityOK=false;
            }
            silenced=muted;dry=in==out;++actions;
        }
        Sleep(5);
    }
    fn(target,2,nullptr,0);
}
long __stdcall fakeLogin(){return 0;}
long __stdcall fakeLogout(){++logouts;return 0;}
long __stdcall fakeDirty(){return state==Disconnected?-1:1;}
long __stdcall fakeType(long* p){*p=3;return 0;}
long __stdcall fakeVersion(long* p){*p=0x0301;return 0;}
long __stdcall fakeRead(const char* parameter,float* data){
    const int c=state.load();const string key=parameter;
    *data=(key=="Strip[0].B1"||key=="Bus[5].mode.normal"||key=="Bus[0].mode.normal")?1.f:0.f;
    if(key=="Strip[6].B1"&&c==Extra)*data=1;
    if(key=="Strip[0].B1"&&c==StripLost)*data=0;
    if(key=="Strip[7].Solo"&&c==Solo)*data=1;
    if(key=="Strip[0].A1"&&c==Direct)*data=1;
    if(key=="Strip[0].Mono"&&c==StripMono)*data=1;
    if(key=="Strip[0].Mute"&&c==StripMute)*data=1;
    if(key=="Bus[5].Mute"&&c==B1Mute)*data=1;
    if(key=="Bus[0].Mute"&&c==A1Mute)*data=1;
    if(key=="Bus[5].mode.normal"&&c==Mode)*data=0;
    if(key=="Bus[5].ReturnFX2"&&c==Return)*data=.1f;
    if(key=="Strip[3].B1"&&c==Unreadable)return -1;
    if(key=="Strip[2].B1"&&c==BadFlag)*data=-1;
    if(key=="Bus[5].Gain"&&c==Boost)*data=6;
    if(key=="Bus[5].EQ.on"&&c==EQ)*data=1;
    return 0;
}
long __stdcall fakeText(const char* p,wchar_t* out){
    bool microphone=string(p)=="Strip[0].device.name";
    wcscpy_s(out,1024,microphone?(state==Virtual?L"Virtual Loopback":L"Test microphone"):(state==SwappedA1?L"Second headset":L"Test headset"));
    return 0;
}
long __stdcall fakeRegister(long mode,Fn f,void* arg,char* owner){
    ++registrations;if(mode!=2)return -1;
    if(state==CallbackBusy){strcpy_s(owner,128,"Fixture owner");return 1;}
    fn=f;target=arg;return 0;
}
long __stdcall fakeStart(){
    ++starts;if(state==StartFailed)return -1;
    if(audio.joinable())return -1;
    running=true;audio=thread(fakeAudio);return 0;
}
long __stdcall fakeStop(){
    ++stops;if(state==StopFailed)return -1;
    running=false;if(audio.joinable())audio.join();return 0;
}
long __stdcall fakeRelease(){
    ++releases;if(state==StopFailed)return -1;
    if(audio.joinable())fakeStop();
    target=nullptr;fn=nullptr;return 0;
}
}
namespace relay{
bool Vm::load(){
    using namespace fixture;
    login=fakeLogin;logout=fakeLogout;dirty=fakeDirty;type=fakeType;version=fakeVersion;
    label=fakeText;number=fakeRead;subscribe=fakeRegister;start=fakeStart;stop=fakeStop;unregister=fakeRelease;
    return true;
}
std::string Vm::inspectEndpoints(const std::wstring&,const std::wstring&,std::wstring& keys){
    if(fixture::state==fixture::Missing)return "Physical strip 1 input missing in Windows";
    keys=fixture::state==fixture::Identity?L"new-id|b|a":L"old-id|b|a";return {};
}
}
namespace fixture{
template<typename F> int until(F f,int limit=1000){
    const auto start=GetTickCount64();
    while(!f()){if(GetTickCount64()-start>uint64_t(limit))throw runtime_error("timeout");Sleep(2);}
    return int(GetTickCount64()-start);
}
vector<string> fields(const string& s){
    istringstream stream(s);string item;vector<string> result;
    while(getline(stream,item,'\t'))result.push_back(item);
    return result;
}
void tests(){
    CallbackStats h;
    for(unsigned i=0;i<=107520;i++)REQUIRE(CallbackStats::ceiling(CallbackStats::bucket(i))>=i);
    for(int i=0;i<1000;i++)h.observe(i<500?52:i<990?134:i<999?1150:260000);
    auto q=h.summarize();REQUIRE(q.total==1000&&q.median==52&&q.p99==136&&q.p999==1152);
    h.clear();REQUIRE(h.summarize().total==0);
    cout<<"PASS histogram boundaries, overflow, nearest-rank p50, p99 and p99.9"<<endl;
    auto c=make_unique<Controller>(false);
    auto send=[&](string line,bool expect=true){auto r=c->execute(line);if(r.starts_with("OK")!=expect)throw runtime_error(line+" returned "+r);return r;};
    auto status=[&]{return fields(send("STATUS"));};
    state=CallbackBusy;
    REQUIRE(send("ATTACH",false).find("Fixture owner")!=string::npos);
    send("DETACH");REQUIRE(!starts&&!releases&&!stops);
    state=StartFailed;send("ATTACH",false);REQUIRE(releases==1&&!running);
    send("DETACH");
    cout<<"PASS occupied callback and failed start never unregister someone else's slot"<<endl;
    for(auto condition:{Virtual,Unreadable,Missing,StripLost,Direct,Solo,StripMono,Return,BadFlag}){
        int n=registrations;state=condition;
        auto rejected=send("ATTACH",false);
        if(condition==BadFlag)REQUIRE(rejected.find("Cannot verify Strip[2].B1")!=string::npos);
        REQUIRE(n==registrations);
    }
    cout<<"PASS nine invalid, ambiguous or unreadable inputs rejected before subscription"<<endl;
    state=Normal;send("ATTACH");until([]{return dry.load();});send("OPTIONS\t1\t1\t0\t1\t.2\t0\t0");
    auto stats=fields(send("HEALTH"));REQUIRE(stats.size()==15&&stoi(stats[2])>=2&&stats[13]=="48000");
    for(auto condition:{Boost,EQ}){
        state=condition;until([&]{auto r=fields(send("HEALTH"));return condition==Boost?r[10]=="6":r[11]=="1";});
    }
    state=Normal;send("ARM\t1");send("VOICE\t3\t1\t0\t.5\t.5");send("REPLAY\t5");send("LOCK");
    auto row=status();REQUIRE(row[5]=="0"&&row[23]=="0"&&row[30]=="1");send("ARM\t1",false);
    send("UNLOCK");REQUIRE(status()[5]=="0");send("CAPTURE\tBEGIN");send("SUSPEND");
    row=status();REQUIRE(row[5]=="0"&&row[23]=="0"&&row[29]=="2"&&row[30]=="0");
    send("DETACH");
    cout<<"PASS B1 boost and EQ telemetry, lock, suspend, recording cleanup, no automatic rearm"<<endl;
    for(auto condition:{Extra,StripMute,B1Mute,A1Mute,Mode,SwappedA1,Missing,Identity,Disconnected,Format,End,ClockStopped}){
        state=Normal;send("ATTACH");send("ARM\t1");send("REPLAY\t5");
        state=condition;
        int ms=until([&]{return status()[1]=="fault";},2200);
        row=status();
        REQUIRE(row[5]=="0"&&row[23]=="0");
        cout<<"PASS "<<row[2]<<" in "<<ms<<" ms"<<endl;
        state=Normal;send("ARM\t1",false);REQUIRE(status()[1]=="fault");send("DETACH");REQUIRE(!running);
    }
    state=Normal;send("ATTACH");send("ARM\t1");send("MUTE\t1");until([]{return silenced.load();});
    state=Extra;until([&]{return status()[1]=="fault";});Sleep(30);
    REQUIRE(silenced.load()&&status()[6]=="1");send("ARM\t1",false);
    state=Normal;send("MUTE\t0");until([]{return dry.load();});REQUIRE(status()[5]=="0");send("DETACH");
    cout<<"PASS eight-plane mute held through topology drift, dry recovery disarmed"<<endl;
    send("ATTACH");state=StopFailed;
    auto failure=c->execute("DETACH");state=Normal;
    REQUIRE(failure.starts_with("ERR")&&running);
    send("DETACH");REQUIRE(!running&&identityOK&&actions>40);
    cout<<"PASS retained callback resources through failed unregister, successful retry, unrelated planes exact"<<endl;
}
}
int main(){
    try{fixture::tests();return 0;}catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<std::endl;return 1;}
}
