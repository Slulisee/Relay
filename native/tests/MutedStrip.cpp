// Production controller, binding logic and OUT callback with deterministic
// Remote API and endpoint doubles. This executable has no physical backend.
#if !defined(RELAY_VM_FIXTURE) || defined(RELAY_STANDALONE)
#error Build with MutedStrip.ps1 to isolate all device access
#endif
#include "Commands.h"
#include <bit>
#include <charconv>
#include <deque>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <limits>
#include <sstream>

using namespace std;
using namespace relay;
namespace test {
void check(bool pass,const string& label){if(!pass)throw runtime_error(label);}
enum Identity { Same,NewMic,NewA1,NewB1,NewMicLabel,NewA1Label,Missing,VirtualMic,VirtualA1 };
struct State {
    int b1=1,solo=0,mutes=0,modes=0,direct=0;
    Identity device=Same;
    string bad;
    float value=0;
    long result=0,dirty=1;
};
const State normal,strip{.mutes=1};
atomic<const State*> state{&normal};
void publish(State s){
    // Polls run on the control thread. Published objects remain immutable.
    static deque<State> snapshots;
    snapshots.push_back(move(s));state.store(&snapshots.back());
}
long __stdcall ok(){return 0;}
long __stdcall dirty(){return state.load()->dirty;}
long __stdcall type(long* n){*n=3;return 0;}
long __stdcall text(const char* parameter,wchar_t* out){
    const auto device=state.load()->device;
    const bool inputLabel=string_view(parameter)=="Strip[0].device.name";
    const auto name=inputLabel?(device==VirtualMic?L"Loopback input":device==NewMicLabel?L"Test mic B":L"Test mic A"):
                        (device==VirtualA1?L"Virtual cable":device==NewA1Label?L"Test phones B":L"Test phones A");
    wcscpy_s(out,1024,name);
    return 0;
}
long __stdcall read(const char* raw,float* value){
    const auto& s=*state.load();
    string_view key=raw;
    if(key==s.bad){*value=s.value;return s.result;}
    if(key.starts_with("Strip[")&&key.ends_with(".B1"))*value=float((s.b1>>(key[6]-'0'))&1);
    else if(key.starts_with("Strip[")&&key.ends_with(".Solo"))*value=float((s.solo>>(key[6]-'0'))&1);
    else if(key=="Strip[0].A1")*value=float(s.direct);
    else if(key=="Strip[0].Mute")*value=float(s.mutes&1);
    else if(key=="Bus[5].Mute")*value=float((s.mutes>>1)&1);
    else if(key=="Bus[0].Mute")*value=float((s.mutes>>2)&1);
    else if(key=="Bus[5].mode.normal")*value=float(1-(s.modes&1));
    else if(key=="Bus[5].Mono")*value=float((s.modes>>1)&1);
    else if(key=="Bus[0].mode.normal")*value=float(1-((s.modes>>2)&1));
    else if(key=="Strip[0].Mono")*value=float((s.modes>>3)&1);
    else if(key=="Bus[5].Gain"||key=="Bus[5].EQ.on"||key.starts_with("Bus[5].Return"))*value=0;
    else return -1;
    return 0;
}
using Callback=long(__stdcall*)(void*,long,void*,long);
atomic<Callback> audio{nullptr};
atomic<void*> host{nullptr};
constexpr int frames=512;
constexpr float marker[2]={.125f,-.0625f};
vector<float> input(64*frames),output(input.size()),copyIn(input.size());
uint64_t sampleChecks=0,callbacks=0;
int opens=0,closes=0;
void block(){
    const auto fn=audio.load();
    check(fn!=nullptr,"OUT callback unavailable");
    Block b{48000,frames,64,64};
    for(int i=0;i<64;i++){
        b.read[i]=input.data()+frames*i;b.write[i]=output.data()+frames*i;
        for(int j=0;j<frames;j++){
            const int tag=(i+1)*2048+int((callbacks*73+17*j)&2047);
            b.read[i][j]=(i&1?-1.f:1.f)*float(tag)/8388608.f;
        }
        fill_n(b.write[i],frames,-1.f);
    }
    copyIn=input;
    fn(host.load(),11,&b,0);
    ++callbacks;
    check(input==copyIn,"read plane changed");
}
long __stdcall bindOut(long mode,Callback fn,void* app,char*){
    if(mode!=2||audio.load())return -1;
    host=app;audio=fn;++opens;return 0;
}
long __stdcall start(){block();block();return 0;}
long __stdcall release(){audio=nullptr;++closes;return 0;}
}
namespace relay{
bool Vm::load(){
    login=test::ok;logout=test::ok;dirty=test::dirty;type=test::type;version=test::type;
    label=test::text;number=test::read;subscribe=test::bindOut;start=test::start;stop=test::ok;unregister=test::release;
    return true;
}
string Vm::inspectEndpoints(const wstring&,const wstring&,wstring& keys){
    const auto device=test::state.load()->device;
    if(device==test::Missing)return "Missing test endpoint";
    captureId=device==test::NewMic?"replacement":"test mic";
    keys=wide(captureId)+(device==test::NewA1?L"|B1|new A1":device==test::NewB1?L"|new B1|A1":L"|B1|A1");
    return {};
}
}
namespace test {
void matrix(){
    auto mixer=make_unique<Mixer>(16,true,Mixer::Preparation::OnAttach);
    Vm adapter(*mixer);
    check(adapter.inspect()=="OK","inspect failed");
    State t;
    state=&t; // No control thread until this function returns.
    int count=0;
    auto expect=[&](bool valid){
        const auto route=adapter.poll(true);
        check(route.verified==(valid&&!t.mutes)&&route.phones==valid,
              "route mismatch at row "+to_string(count)+" expected B1="+to_string(valid&&!t.mutes)+
              " A1="+to_string(valid)+" "+t.bad+" "+to_string(t.value)+" "+route.note);
        ++count;
        return route;
    };
    for(t.b1=0;t.b1<256;t.b1++)for(t.mutes=0;t.mutes<8;t.mutes++)
        for(t.direct=0;t.direct<2;t.direct++)for(t.modes=0;t.modes<16;t.modes++)
            expect(t.b1==1&&t.mutes<=1&&!t.direct&&!t.modes);
    t=strip;
    for(t.b1=0;t.b1<256;t.b1++)for(t.solo=0;t.solo<256;t.solo++)expect(t.b1==1&&!t.solo);
    const auto nan=numeric_limits<float>::quiet_NaN(),inf=numeric_limits<float>::infinity();
    vector<string> flags={"Strip[0].A1","Strip[0].Mono","Strip[0].Mute","Bus[5].Mute","Bus[0].Mute",
                          "Bus[5].mode.normal","Bus[5].Mono","Bus[0].mode.normal"};
    for(int i=0;i<8;i++)for(auto key:{"B1","Solo"})flags.push_back("Strip["+to_string(i)+"]."+key);
    for(const State& base:{normal,strip}){
        for(const auto& key:flags){
            t=base;t.bad=key;
            for(float v:{-1.f,.5f,2.f,nan,inf}){t.value=v;expect(false);}
            for(long error:{-1L,1L}){t.value=0;t.result=error;expect(false);}
        }
        for(const auto key:{"ReturnReverb","ReturnDelay","ReturnFX1","ReturnFX2"}){
            t=base;t.bad=string("Bus[5].")+key;
            for(float v:{-1.f,-.01f,-.0001f,0.f,.0001f,.001f,.01f,10.f,11.f,nan,inf}){
                t.value=v;expect(v==0);
            }
            for(long error:{-1L,1L}){t.value=0;t.result=error;expect(false);}
        }
        t=base;t.bad="Bus[5].Gain";t.value=-1.f;
        check(expect(true).masterDb==-1.f,"signed master gain rejected");
        for(string key:{"Bus[5].Gain","Bus[5].EQ.on"}){
            t=base;t.bad=key;t.result=-1;
            check(expect(true).equalizer==-1,"unavailable gain or EQ shown as measured");
        }
        for(auto device:{Missing,VirtualMic,VirtualA1}){t=base;t.device=device;expect(false);}
        t=base;t.dirty=-1;expect(false);
    }
    state=&normal;
    check(adapter.close()=="OK","close failed");
    cout<<"PASS "<<count<<" routes including assignment, mute, solo, monitors, modes, invalid reads and FX returns"<<endl;
}
// Nonzero speech is deliberately injected into every B1 plane even during
// simulated strip mute. Check the insert, including all untouched channels.
enum class Bus { Dry,Silent,Pads,Normal,Stopping };
void exact(Bus bus=Bus::Dry,bool audition=false){
    block();
    for(int p=0;p<64;p++)for(int j=0;j<frames;j++){
        const auto i=p*frames+j;
        float expected=input[i];
        if((bus==Bus::Silent||bus==Bus::Pads||bus==Bus::Stopping)&&p>=40&&p<=47)expected=0;
        if((bus==Bus::Pads||bus==Bus::Normal)&&(p==40||p==41))expected+=marker[p-40];
        constexpr int releaseFrames=48000*3/1000;
        if(bus==Bus::Stopping&&(p==40||p==41)&&j<releaseFrames)
            expected=marker[p-40]*(float(releaseFrames-j)/releaseFrames);
        if(audition&&p<2)expected+=marker[p]*.25f;
        if(bit_cast<uint32_t>(output[i])!=bit_cast<uint32_t>(expected)){
            cerr<<"mismatch at block="<<callbacks<<" plane="<<p<<" frame="<<j<<" expected="
                <<hexfloat<<expected<<" got="<<output[i]<<endl;
            throw runtime_error("callback mismatch");
        }
        ++sampleChecks;
    }
}
const string loop="PLAY\t1\t101\t0\t1\t1\t0\t0\t0\t0\t0\t0\t8\t1\t1\t0\t0\t0";
const string preview="PLAY\t1\t102\t1\t1\t1\t0\t0\t0\t0\t0\t0\t8";
const string clockPlay="CLOCK\t45\t1200\t48000\t120,PLAY,1,122,0,1,1,0,0,0,0,0,0,8,1,1,0,0,0,1,0";
const string echo="VOICE\t20\t1\t0\t.5\t1";
const string listen="OPTIONS\t1\t0\t1\t1\t.25\t0\t0";
string play(const string& ticket,int token=101){
    return "PLAYPADS\t"+ticket+"\t1\t"+to_string(token)+"\t0\t1\t1\t0\t0\t0\t0\t0\t0\t8\t1\t1\t0\t0\t0";
}
vector<string> split(const string& line){
    istringstream stream(line);string part;vector<string> fields;
    while(getline(stream,part,'\t'))fields.push_back(part);
    return fields;
}
struct Session {
    unique_ptr<Controller> app=make_unique<Controller>(false);
    const filesystem::path path=filesystem::absolute("marker.f32");
    Session(){
        check(!filesystem::exists(path),"Run in a fresh directory with MutedStrip.ps1");
        ofstream f(path,ios::binary);
        for(int i=0;i<4800;i++)f.write(reinterpret_cast<const char*>(marker),sizeof marker);
        f.close();check(bool(f),"marker write");
    }
    string send(const string& line,bool ok=true){
        auto reply=app->execute(line);
        check(reply.starts_with(ok?"OK":"ERR"),line+" unexpected reply "+reply);return reply;
    }
    vector<string> status(){
        auto a=split(send("STATUS"));
        check(a.size()>=31,"unexpected status length");
        const auto count=a.size();
        if(count<34)a.resize(34,"0");
        check(count!=33&&a[30]=="0"&&a[31]=="0","invalid status extensions or stale owner");
        return a;
    }
    void idle(bool stripMute=false,bool muted=false){
        auto a=status();
        check(a[1]=="attached"&&a[5]=="0"&&a[6]==(muted?"1":"0")&&a[11]=="0"&&
            a[12]=="0"&&a[13]=="0"&&a[16].empty()&&a[23]=="0"&&a[24]=="0"&&a[27].empty()&&
            a[32]==(stripMute?"1":"0")&&a[33]=="0","expected disarmed and cleared: "+a[2]);
    }
    string attach(bool stripMute=false){
        state=stripMute?&strip:&normal;
        send("INSPECT");send("ATTACH");exact();idle(stripMute);
        const auto identity=send("INPUTID");
        check(identity.size()==67,"expected verified INPUTID");
        send("OPTIONS\t1\t0\t0\t1\t.25\t0\t0");
        send("LOAD\t1\t"+utf8(path.wstring()));exact();idle(stripMute);
        return identity;
    }
    void detach(){
        send("DETACH");check(!audio.load(),"callback leak on detach");
        state=&normal;
    }
    void blocked(){
        for(const auto& line:{string("ARM\t1"),string("CAPTURE\tBEGIN"),string("REPLAY\t5"),string("PHRASE\tBEGIN\t1"),
                   string("MIX\tSTART\t1"),string("SOLO\t101\t204"),loop,clockPlay,echo,
                   string("VSTAGE\t21\t1\t0\t.5\t.5\t1"),listen})
            send(line,false);
    }
    void audition(Bus bus=Bus::Dry){
        send(preview);
        for(int n=0;n<12;n++){
            send("INSPECT");exact(bus,true);
            const auto v=status();
            check(v[13]=="1"&&v[16].find("102")!=string::npos&&stof(v[10])>.03f,
                "private preview missing from telemetry");
        }
    }
    string armPads(){
        send("ARM\tPADS");exact(Bus::Silent);
        const auto a=status();
        const auto& ticket=a[33];
        uint64_t value=0;
        const auto end=ticket.data()+ticket.size();
        const auto parsed=from_chars(ticket.data(),end,value);
        check(a[1]=="attached"&&a[5]=="1"&&a[6]=="0"&&a[32]=="1"&&a[16].empty()&&
              parsed.ec==errc{}&&parsed.ptr==end&&value>0,"invalid armed pads-only state or session token");
        return ticket;
    }
    void active(const string& ticket){
        const auto a=status();
        check(a[1]=="attached"&&a[5]=="1"&&a[6]=="0"&&a[32]=="1"&&a[33]==ticket&&
              a[11]=="1"&&a[12]=="0"&&a[13]=="0"&&a[16]=="101"&&a[23]=="0"&&
              stof(a[7])==0&&stof(a[8])==0&&stof(a[18])==0&&
              a[24]=="0"&&a[27].starts_with("101:")&&stof(a[9])==.125f,"incorrect pad transport or STATUS");
        const auto h=split(send("HEALTH\tSIGNAL"));
        check(h.size()>=23&&h[22]=="1"&&stof(h[18])==0&&stof(h[19])==.125f&&stof(h[20])==.125f,
              "expected pads and mix, no speech in HEALTH");
    }
    void transitions(){
        const auto id=attach();
        send("ARM\tPADS",false);send(play("1"),false);
        send(preview);exact(Bus::Dry,true);send("ARM\t1");exact(Bus::Dry,true);
        send(loop);send(listen);send(echo);send(clockPlay);
        send("REPLAY\t5");send("MIX\tSTART\t1");
        for(int i=0;i<5;i++)block();
        const auto a=status();
        check(a[5]=="1"&&a[11]=="1"&&a[12]=="20"&&a[13]=="1"&&a[23]=="5"&&a[32]=="0"&&a[33]=="0",
              "expected live loop, Echo, private preview and replay");
        check(send("MIX\tSTATUS").starts_with("OK\tcapturing"),"mix not capturing");
        send(loop);send(preview); // queued but no further callback before the mute
        send("VSTAGE\t21\t1\t0\t.5\t.5\t1"); // never commit or launch a worker
        check(status()[24]=="1","voice lock did not stage");
        state=&strip;
        send("INSPECT");exact();idle(true);
        check(send("INPUTID")==id,"strip mute changed physical identity");
        check(send("MIX\tSTATUS").starts_with("OK\tidle"),"mix survived mute");
        blocked();audition();
        check(stoull(status()[29])==stoull(a[29])+1,"unexpected interruption count");
        state=&normal;send("INSPECT");
        for(int i=0;i<16;i++)exact();
        idle();send(loop,false);send("ARM\t1");
        for(int i=0;i<30;i++)exact();
        send(loop);exact(Bus::Normal);
        send("ARM\t0");exact();idle();detach();
        check(attach(true)==id,"cold strip mute identity changed");blocked();audition();
        send("MUTE\t1");exact(Bus::Silent);idle(true,true);audition(Bus::Silent);
        state=&normal;send("INSPECT");exact(Bus::Silent);idle(false,true);
        send("ARM\t1",false);send("MUTE\t0");exact();idle();detach();
        cout<<"PASS strip changes cleared voices, capture, clock, active and queued sounds, kept A1 preview and preserved app mute"<<endl;
    }
    void pads(){
        attach(true);
        send(play("1"),false);send(preview);
        const auto token=armPads();
        for(int i=0;i<8;i++)exact(Bus::Silent);
        send("ARM\tPADS",false);send("MUTE\t0",false);
        for(const string& wrong:{string("0"),string("-1"),"0"+token,token+"0"})send(play(wrong),false);
        send("PLAYPADS\t"+token+preview.substr(4),false);
        send(play(token));
        for(int i=0;i<12;i++){send("INSPECT");exact(Bus::Pads);active(token);}
        blocked();exact(Bus::Pads);
        audition(Bus::Pads);
        send(play(token,103));send(preview);send("ARM\t0");
        exact(Bus::Silent);idle(true,true);send("ARM\tPADS",false);send(play(token),false);
        audition(Bus::Silent);
        send("MUTE\t0");exact();idle(true);
        const auto next=armPads();
        check(next!=token,"pads-only session token reused");
        send(play(token),false);exact(Bus::Silent);
        send(play(next));exact(Bus::Pads);active(next);
        send(play(next,103));send(preview);
        state=&normal;send("INSPECT");exact(Bus::Silent);idle(false,true);
        send(play(next),false);send("ARM\t1",false);send("ARM\tPADS",false);
        audition(Bus::Silent);
        send("MUTE\t0");exact();idle();
        send(loop,false);send(play(next),false);send("ARM\t1");send(play(next),false);
        for(int i=0;i<16;i++)exact();
        send(loop);exact(Bus::Normal);detach();
        cout<<"PASS fresh pads only, silent idle, stereo B1 with simultaneous A1 preview, exact recovery and disarm latch, stale tokens rejected"<<endl;
    }
    void emergency(){
        attach(true);
        const auto token=armPads();
        send(play(token));exact(Bus::Pads);
        send(play(token,103));send("CUT\t71\t0");send(play(token),false);send(preview,false);
        // Check the 3 ms release ramp too. It must keep the mic isolated.
        exact(Bus::Stopping);exact(Bus::Silent);
        const auto a=status();
        check(a[5]=="1"&&a[6]=="0"&&a[33]==token&&a[16].empty(),"Stop changed the pad session");
        send("CUTEND\t71");send(play(token));exact(Bus::Pads);
        int admitted=0;
        for(;admitted<2048;admitted++){
            auto result=app->execute(play(token,3000+admitted));
            if(result.starts_with("ERR\tCommand queue busy"))break;
            check(result=="OK","unexpected queue saturation reply "+result);
        }
        check(admitted>=256&&admitted<2048,"queue failed to saturate");
        send("CUT\t72\t1");send("MUTE\t0",false);send(play(token),false);
        for(int i=0;i<24;i++)exact(Bus::Silent);
        idle(true,true);send("CUTEND\t72");audition(Bus::Silent);
        send("MUTE\t0");exact();idle(true);
        const auto next=armPads();send(play(token),false);
        for(int i=0;i<12;i++)exact(Bus::Silent);
        send(play(next));exact(Bus::Pads);send("MUTE\t1");exact(Bus::Silent);idle(true,true);detach();
        cout<<"PASS Stop kept pad isolation, Mute blocked "<<admitted<<" queued triggers, fresh arm required"<<endl;
    }
    void faults(){
        int tested=0;
        auto fault=[&](State value,const string& name,long action=0){
            attach(true);
            const auto token=armPads();
            send(play(token));exact(Bus::Pads);send(preview);send(play(token,103));
            if(action)audio.load()(host.load(),action,nullptr,0);
            else publish(value);
            send("INSPECT",false);exact(Bus::Silent);
            const auto a=status();
            check(a[1]=="fault"&&a[5]=="0"&&a[6]=="1"&&a[32]=="0"&&a[33]=="0"&&
                a[11]=="0"&&a[13]=="0"&&a[16].empty()&&a[27].empty(),"fault not latched: "+name);
            const auto h=split(send("HEALTH\tSIGNAL"));
            check(h.size()>=23&&h[22]=="0","stale signal data: "+name);
            state=&normal;
            send("INSPECT",false);send("ARM\t1",false);send("ARM\tPADS",false);
            send(preview,false);send(play(token),false);send("INPUTID",false);send("MUTE\t0",false);
            exact(Bus::Silent);detach();++tested;
        };
        for(int mask:{2,3,4,5,6,7}){
            State t;t.mutes=mask;
            publish(t);send("INSPECT",false);send("ATTACH",false);
            check(!audio.load(),"master mute registered OUT");detach();
            fault(t,"master mask "+to_string(mask));
        }
        for(auto device:{NewMic,NewA1,NewB1,NewMicLabel,NewA1Label,Missing}){
            auto t=strip;t.device=device;
            fault(t,"identity "+to_string(device));
        }
        auto t=strip;t.b1=3;fault(t,"duplicate B1");
        t=strip;t.bad="Bus[0].Mute";t.result=-1;fault(t,"unreadable A1 master");
        t=strip;t.dirty=-1;fault(t,"lost host");
        fault(strip,"callback ended",2);
        fault(strip,"callback format changed",3);
        cout<<"PASS "<<tested<<" latched faults including masters, changed IDs, failed reads, connection loss and host callback events"<<endl;
    }
    void owner(){
        attach(true);
        const auto token=armPads();send(play(token));exact(Bus::Pads);
        check(!app->ownerExited(),"lost owner dropped the muted callback");
        exact(Bus::Silent);
        const auto a=split(send("STATUS"));
        check(a.size()>=32&&a[1]=="fault"&&a[5]=="0"&&a[6]=="1"&&a[31]=="1","ownerGone moved or mute was cleared");
        send("MUTE\t0",false);send("ARM\tPADS",false);send(play(token),false);send(preview,false);
        exact(Bus::Silent);send("QUIT");
        cout<<"PASS ownerGone at STATUS[31] retained silence through explicit shutdown"<<endl;
    }
};
}
int main(){
    using namespace test;
    try{
        matrix();
        Session run;
        run.transitions();
        run.pads();
        run.emergency();
        run.faults();
        run.owner();
        check(opens==closes&&!audio.load(),"callback registration mismatch");
        cout<<"PASS opens="<<opens<<" closes="<<closes<<" callbacks="<<callbacks
            <<" samples_verified="<<sampleChecks<<" sample_mismatches=0"<<endl;
        return 0;
    } catch(const exception& error){cerr<<"FAIL "<<error.what()<<endl;return 1;}
}
