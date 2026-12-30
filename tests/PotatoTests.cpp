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
    Virtual,Missing,Identity,Disconnected,CallbackBusy,StartFailed,PendingCallback,Format,End,ClockStopped,StopFailed,Boost,EQ,SwappedA1,Moved};
atomic<unsigned>* callbacksInFlight=nullptr;
Mixer* attachedMixer=nullptr;
atomic<int> state{Normal},registrations{0},starts{0},stops{0},releases{0},logouts{0},actions{0};
atomic<bool> running{false},silenced{false},identityOK{true},dry{false};
atomic<bool> betweenBlocks{false};
atomic<int> selected{0};
atomic<int> nonzeroBlocks{0};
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
        betweenBlocks=condition==ClockStopped;
        if(condition!=ClockStopped){
            fn(target,11,&b,1);
            bool muted=true;
            for(int p=0;p<64;p++){
                if(p>=40&&p<48)muted&=all_of(b.write[p],b.write[p]+512,[](float x){return x==0;});
                else if(p>1&&memcmp(b.read[p],b.write[p],512*sizeof(float)))identityOK=false;
            }
            selected=b.write[40][0]==b.write[41][0]?
                (b.write[40][0]==b.read[40][0]?1:b.write[40][0]==b.read[41][0]?2:0):0;
            if(!muted)++nonzeroBlocks;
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
    if(key=="Strip[6].B1"&&(c==Extra||c==Moved))*data=1;
    if(key=="Strip[0].B1"&&(c==StripLost||c==Moved))*data=0;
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
    if(state==PendingCallback){++*callbacksInFlight;return -1;}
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
    callbacksInFlight=&inFlight;attachedMixer=&mixer;
    login=fakeLogin;logout=fakeLogout;dirty=fakeDirty;type=fakeType;version=fakeVersion;
    label=fakeText;number=fakeRead;subscribe=fakeRegister;start=fakeStart;stop=fakeStop;unregister=fakeRelease;
    return true;
}
std::string Vm::inspectEndpoints(const std::wstring&,const std::wstring&,std::wstring& keys){
    if(fixture::state==fixture::Missing)return "Physical strip 1 input missing in Windows";
    captureId=fixture::state==fixture::Identity?"new-id":"old-id";
    keys=wide(captureId)+L"|b|"+(fixture::state==fixture::SwappedA1?L"other":L"a");return {};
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
    for(bool smallFirst:{true,false}){
        Metrics samples;
        for(int i=0;i<1000;++i)samples.duration(400,48000,(i<999)==smallFirst?64:512);
        auto ratios=samples.timing.summarizePeriods();
        REQUIRE(samples.timing.summarize().p99==400&&ratios.total==1000);
        REQUIRE(ratios.p99==(smallFirst?300u:38u)&&ratios.p999==ratios.p99);
        samples.timing.clear();REQUIRE(samples.timing.summarizePeriods().total==0);
    }
    Metrics edges;
    for(int i=0;i<1000;++i)edges.duration(i<990?2000:3500,48000,480);
    auto periods=edges.timing.summarizePeriods();
    REQUIRE(periods.p99==200&&periods.p999==350);
    edges.duration(10666666,48000,512,1000000000);
    REQUIRE(edges.misses==0&&edges.lastUs==10667);
    edges.duration(10666667,48000,512,1000000000);
    REQUIRE(edges.misses==1);
    edges.duration(10000000,48000,480,1000000000);
    REQUIRE(edges.misses==2);
    cout<<"PASS changing periods in both directions, exact budget edges and sub-microsecond deadline checks"<<endl;
    auto c=make_unique<Controller>(false);
    auto send=[&](string line,bool expect=true){auto r=c->execute(line);if(r.starts_with("OK")!=expect)throw runtime_error(line+" returned "+r);return r;};
    auto status=[&]{return fields(send("STATUS"));};
    state=CallbackBusy;
    REQUIRE(send("ATTACH",false).find("Fixture owner")!=string::npos);
    send("DETACH");REQUIRE(!starts&&!releases&&!stops);
    state=StartFailed;send("ATTACH",false);REQUIRE(releases==1&&!running);
    send("DETACH");
    cout<<"PASS occupied callback and failed start never unregister someone else's slot"<<endl;
    // A failed startup unregisters the slot but a previously entered
    // callback may still have the mixer's working buffers on its stack.
    state=PendingCallback;send("ATTACH",false);
    const bool retained=attachedMixer->prepared();
    --*callbacksInFlight;
    send("DETACH");REQUIRE(retained&&!attachedMixer->prepared());
    cout<<"PASS failed startup retains prepared storage until the final callback leaves"<<endl;
    for(auto condition:{Virtual,Unreadable,Missing,StripLost,Direct,Solo,StripMono,Return,BadFlag,Moved,Extra}){
        int n=registrations;state=condition;
        auto rejected=send("ATTACH",false);
        REQUIRE(rejected.find(" > B1")==string::npos);
        if(condition==StripLost)REQUIRE(rejected.find("B1 strip assignments none")!=string::npos);
        if(condition==Moved)REQUIRE(rejected.find("B1 strip assignments 7")!=string::npos);
        if(condition==Extra)REQUIRE(rejected.find("B1 strip assignments 1, 7")!=string::npos);
        if(condition==BadFlag||condition==Unreadable)REQUIRE(rejected.find("B1 strip assignments unknown")!=string::npos);
        if(condition==BadFlag)REQUIRE(rejected.find("Cannot verify Strip[2].B1")!=string::npos);
        REQUIRE(n==registrations);
    }
    cout<<"PASS eleven invalid or ambiguous routes rejected before subscription, with actual B1 assignments"<<endl;
    state=Normal;send("INPUTID",false);send("ATTACH");
    auto key=fields(send("INPUTID"));
    REQUIRE(key.size()==2&&key[1].size()==64&&key[1].find_first_not_of("0123456789abcdef")==string::npos);
    REQUIRE(status().size()==31);
    state=Identity;send("INPUTID",false);REQUIRE(status()[1]=="fault");send("DETACH");
    send("ATTACH");REQUIRE(fields(send("INPUTID"))[1]!=key[1]);send("DETACH");
    state=SwappedA1;send("ATTACH");REQUIRE(fields(send("INPUTID"))[1]==key[1]);send("DETACH");
    cout<<"PASS opaque input binding changes only for the selected capture endpoint and rejects stale routes"<<endl;
    state=Normal;send("ATTACH");until([]{return dry.load();});send("OPTIONS\t1\t1\t0\t1\t.2\t0\t0");
    REQUIRE(status()[2].find("Test microphone > B1")!=string::npos);
    auto pauseClock=[](){state=ClockStopped;until([]{return betweenBlocks.load();},500);};
    send("OPTIONS\t1\t1\t0\t1\t.2\t0\t1");send("ARM\t1");
    until([]{return selected==1;});
    pauseClock();
    send("OPTIONS\t2\t1\t0\t1\t.2\t0\t1");send("MUTE\t1");send("MUTE\t0");send("ARM\t1");
    state=Normal;until([]{return selected==2;});
    pauseClock();
    send("OPTIONS\t1\t1\t0\t1\t.2\t0\t1");send("ARM\t0");send("ARM\t1");
    state=Normal;until([]{return selected==1;});
    pauseClock();
    for(int i=0;i<64;i++)send("OPTIONS\t2\t1\t0\t1\t.2\t0\t1");
    send("ARM\t0");send("ARM\t1",false);REQUIRE(status()[5]=="0");
    state=Normal;until([]{return !betweenBlocks&&dry;});send("ARM\t1");until([]{return selected==2;});
    send("ARM\t0");send("OPTIONS\t1\t1\t0\t1\t.2\t0\t0");
    cout<<"PASS latest mic channel retained across rapid mute/disarm and re-arm, busy first block rejected"<<endl;
    auto stats=fields(send("HEALTH"));REQUIRE(stats.size()==15&&stoi(stats[2])>=2&&stats[13]=="48000");
    auto usage=fields(send("HEALTH\tPERIOD"));
    REQUIRE(usage.size()==18&&usage[1]=="2"&&stoi(usage[15])>=2&&stoi(usage[16])<=stoi(usage[17]));
    auto signal=[&]{return fields(send("HEALTH\tSIGNAL"));};
    until([&]{return signal().at(22)=="1";});
    auto dryPeaks=signal();
    REQUIRE(dryPeaks.size()==29&&dryPeaks[1]=="3"&&stof(dryPeaks[18])>.04f&&dryPeaks[19]=="0"&&dryPeaks[18]==dryPeaks[20]&&stof(dryPeaks[21])>0);
    for(int i=23;i<29;++i)REQUIRE(dryPeaks[i]=="0");
    send("HEALTH\tUNKNOWN",false);
    for(auto condition:{Boost,EQ}){
        state=condition;until([&]{auto r=fields(send("HEALTH"));return condition==Boost?r[10]=="6":r[11]=="1";});
    }
    state=Normal;send("ARM\t1");send("VOICE\t3\t1\t0\t.5\t.5");send("REPLAY\t5");send("LOCK");
    auto row=status();REQUIRE(row[5]=="0"&&row[23]=="0"&&row[30]=="1");send("ARM\t1",false);
    send("UNLOCK");REQUIRE(status()[5]=="0");send("CAPTURE\tBEGIN");send("SUSPEND");
    row=status();REQUIRE(row[5]=="0"&&row[23]=="0"&&row[29]=="2"&&row[30]=="0");
    send("DETACH");
    cout<<"PASS B1 boost and EQ telemetry, lock, suspend, recording cleanup, no automatic rearm"<<endl;
    auto inactiveMeters=[&]{
        const auto r=status(),health=fields(send("HEALTH"));
        for(int i:{7,8,9,10,11,12,13,18})REQUIRE(r.at(i)=="0");
        REQUIRE(r.at(16).empty()&&r.at(26)=="1"&&r.at(27).empty());
        REQUIRE(health.at(9)=="1"&&health.at(12)=="0");
        auto off=signal();for(int i=18;i<=22;++i)REQUIRE(off.at(i)=="0");
    };
    for(auto condition:{Extra,StripMute,B1Mute,A1Mute,Mode,SwappedA1,Missing,Identity,Disconnected,Format,End,ClockStopped}){
        state=Normal;send("ATTACH");send("ARM\t1");send("REPLAY\t5");
        if(condition==ClockStopped){
            // No subsequent callback is available to publish a cleared snapshot.
            send("VOICE\t3\t1\t0\t.5\t.5");
            until([&]{return status()[12]=="3";});
        }
        state=condition;
        if(condition==StripMute){
            int ms=until([&]{return status().size()==34;},2200);
            row=status();
            REQUIRE(row[1]=="attached"&&row[5]=="0"&&row[6]=="0"&&row[23]=="0");
            REQUIRE(row[31]=="0"&&row[32]=="1"&&row[33]=="0");
            send("ARM\t1",false);send("REPLAY\t5",false);
            REQUIRE(fields(send("INPUTID"))[1]==key[1]);
            state=Normal;
            until([&]{return status().size()==31;});
            REQUIRE(status()[5]=="0"&&status()[23]=="0");
            send("DETACH");REQUIRE(!running);
            cout<<"PASS sole muted strip disarms, retains A1 and input identity, rejects ordinary arm and clears replay in "<<ms<<" ms"<<endl;
            continue;
        }
        int ms=until([&]{return status()[1]=="fault";},2200);
        row=status();
        REQUIRE(row[5]=="0"&&row[23]=="0");
        inactiveMeters();
        cout<<"PASS "<<row[2]<<" in "<<ms<<" ms"<<endl;
        state=Normal;send("ARM\t1",false);REQUIRE(status()[1]=="fault");send("DETACH");REQUIRE(!running);
    }
    inactiveMeters();
    state=Normal;send("ATTACH");
    until([&]{return stof(status()[9])>.04f;});
    send("ARM\t1");send("MUTE\t1");until([]{return silenced.load();});
    row=status();
    REQUIRE(row[6]=="1"&&row[9]=="0"&&stof(row[7])>.04f&&stof(row[8])>.04f&&stof(row[10])>.001f);
    REQUIRE(stof(row[18])>.99f&&stof(fields(send("HEALTH"))[12])>.99f);
    auto mutedPeaks=signal();
    REQUIRE(mutedPeaks[18]=="0"&&mutedPeaks[19]=="0"&&mutedPeaks[20]=="0"&&stof(mutedPeaks[21])>.001f&&mutedPeaks[22]=="1");
    state=Extra;until([&]{return status()[1]=="fault";});Sleep(30);
    inactiveMeters();
    REQUIRE(silenced.load()&&status()[6]=="1");send("ARM\t1",false);
    state=Normal;send("MUTE\t0",false);REQUIRE(status()[6]=="1");send("DETACH");
    send("ATTACH");until([]{return dry.load();});REQUIRE(status()[5]=="0");send("DETACH");
    cout<<"PASS stale meters cleared on invalidation and clock loss, restored on reconnect, valid input and A1 retained on explicit mute"<<endl;
    cout<<"PASS eight-plane mute held through topology drift, dry recovery disarmed"<<endl;
    send("ATTACH");state=StopFailed;
    auto failure=c->execute("DETACH");state=Normal;
    REQUIRE(failure.starts_with("ERR")&&running);
    send("DETACH");REQUIRE(!running&&identityOK&&actions>40);
    cout<<"PASS retained callback resources through failed unregister, successful retry, unrelated planes exact"<<endl;
    c=make_unique<Controller>(false);
    send("ATTACH");until([]{return dry.load();});REQUIRE(c->ownerExited()&&!running);
    cout<<"PASS unarmed dry session tears down after client loss"<<endl;
    for(bool latch:{false,true}){
        c=make_unique<Controller>(false);
        send("ATTACH");send("ARM\t1");send("REPLAY\t5");
        REQUIRE(c->recoverMuted("RECOVER\tVM").starts_with("ERR"));
        if(latch){send("MUTE\t1");until([]{return silenced.load();});}
        const auto before=nonzeroBlocks.load();
        atomic<int> active{0};
        vector<future<void>> clients;
        for(const auto op:{"STATUS","HEALTH","OPTIONS\t2\t1\t0\t1\t.2\t0\t1"}){
            clients.emplace_back(async(launch::async,[&c,&active,op]{
                for(int i=0;i<800;i++){
                    c->execute(op);
                    if(i==3)++active;
                }
            }));
        }
        until([&]{return active==3;});
        auto ended=async(launch::async,[&]{return c->ownerExited();});
        REQUIRE(ended.wait_for(chrono::seconds(3))==future_status::ready&&!ended.get());
        for(auto& task:clients)task.get();
        auto n=actions.load();
        until([&]{return actions>=n+12;});
        const auto quiet=nonzeroBlocks.load();
        const int opened=starts,closed=stops,freed=releases;
        auto held=status();
        REQUIRE(held[1]=="fault"&&held[5]=="0"&&held[6]=="1"&&held[23]=="0"&&held.at(31)=="1");
        REQUIRE(silenced&&running&&identityOK&&(!latch||quiet==before));
        send("ARM\t1",false);send("MUTE\t0",false);send("DETACH",false);send("RECOVER\tVM",false);
        REQUIRE(c->recoverMuted("RECOVER\tWASAPI\tm\ta\tb").starts_with("ERR"));
        auto claim=[&](bool ok){const auto r=c->recoverMuted("RECOVER\tVM");REQUIRE(ok?r=="OK":r.starts_with("ERR"));};
        send("LOCK");claim(false);send("UNLOCK");
        pauseClock();claim(false);
        for(auto condition:{Extra,Moved,SwappedA1,Identity}){
            state=condition;until([]{return !betweenBlocks;});claim(false);
            REQUIRE(status().at(31)=="1");
        }
        state=latch?StripMute:Normal;
        claim(true);claim(false);
        auto fresh=status();
        REQUIRE(fresh[1]=="attached"&&fresh[5]=="0"&&fresh[6]=="1"&&fresh[23]=="0"&&
                (latch?(fresh.size()==34&&fresh[31]=="0"&&fresh[32]=="1"):fresh.size()==31));
        REQUIRE(!c->ownerExited());state=Normal;claim(true);
        n=actions.load();until([&]{return actions>=n+18;});
        REQUIRE(silenced&&running&&identityOK&&nonzeroBlocks==quiet);
        REQUIRE(opened==starts&&closed==stops&&freed==releases);
        send("MUTE\t0");until([]{return dry.load();});
        REQUIRE(status().at(5)=="0");
        send("ARM\t1");REQUIRE(status().at(5)=="1");
        send("QUIT");
        REQUIRE(!running);
    }
    cout<<"PASS three racing clients, armed and muted loss, two recoveries each, all eight B1 planes silent without unregistering"<<endl;
    cout<<"PASS rejects invalid owner state, backend, lock, stopped clock, changed B1/A1 or identity and duplicate claims"<<endl;
}
}
int main(){
    try{fixture::tests();return 0;}catch(const std::exception& e){std::cerr<<"FAIL "<<e.what()<<std::endl;return 1;}
}
