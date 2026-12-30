// The protocol client can target only a disposable process here. No WASAPI
// types, endpoint discovery or activation code are linked into this fixture.
#define RELAY_APP_REPLAY_TEST
#include "../codec/AppReplayHost.h"
#include <iostream>
#include <stdexcept>
#include <string>
using namespace app_replay;

static void check(bool passed,const char* label){if(!passed)throw std::runtime_error(label);}
static std::vector<uint32_t> samples(const Ring& ring){
    std::vector<uint8_t> bytes;
    auto collect=[&](const void* block,size_t count){
        const auto data=static_cast<const uint8_t*>(block);
        bytes.insert(bytes.end(),data,data+count);return true;
    };
    check(!ring.snapshot(collect)&&bytes.size()>44,"missing PCM");
    Wave header;
    std::memcpy(&header,bytes.data(),44);
    check(header.bytes+44==bytes.size()&&header.total+8==bytes.size(),"WAV size");
    std::vector<uint32_t> pcm(header.bytes/4);
    std::memcpy(pcm.data(),bytes.data()+44,header.bytes);
    return pcm;
}
static void silent(const Ring& ring){
    check(ring.snapshot([](const void*,size_t)->bool{throw std::runtime_error("wrote silence");})==7,"silence result");
}
static void test(unsigned seconds){
    const auto n=seconds*rate;
    const uint64_t base=UINT64_C(25769803773);
    Ring ring(seconds);
    ring.reset(base);silent(ring);
    const uint32_t dither[]={0x0001ffffu,0xffff0001u,0,0x00010001u};
    ring.advance(base+4);ring.packet(base,dither,4);silent(ring);
    for(const uint32_t pair:{2u,0xfffeu,0x00020000u,0xfffe0000u}){
        ring.packet(base+3,&pair,1);
        auto exact=samples(ring);
        check(exact[0]==dither[0]&&exact[1]==dither[1]&&exact[3]==pair,"PCM16 silence boundary");
    }
    ring.reset(base);
    std::vector<uint32_t> input(3*n+73);
    for(size_t i=0;i<input.size();++i)input[i]=uint32_t(0x12340000u+i+1);
    // A packet straddles the consent boundary and has two missing frames at
    // the end. Nothing before the start may be copied into the WAV.
    ring.advance(base+9);ring.packet(base-3,input.data(),10);
    auto partial=samples(ring);
    check(partial.size()==9&&std::equal(partial.begin(),partial.begin()+7,input.begin()+3)&&!partial[7]&&!partial[8],"partial");
    ring.reset(base);
    size_t i=0;
    for(uint32_t count:{1u,137u,2103u,n-2241,n-1,2u,n-1,73u}){
        ring.advance(base+i+count);
        ring.packet(base+i,input.data()+i,count);
        i+=count;
        const auto out=samples(ring);
        check(out.size()==std::min<size_t>(n,i)&&std::equal(out.begin(),out.end(),input.begin()+i-out.size()),"wrap");
    }
    check(i==input.size(),"packet accounting");
    ring.advance(base+i+30);ring.packet(base+i-2,nullptr,6);
    auto gap=samples(ring);
    check(gap.size()==n&&gap[n-33]==input[i-3]&&std::all_of(gap.end()-32,gap.end(),[](auto x){return !x;}),"silent gap");
    ring.advance(base+i+n);silent(ring);
    ring.packet(base,input.data(),n);silent(ring);
    ring.reset(base);ring.advance(base+i);ring.packet(base,input.data(),uint32_t(i));
    auto full=samples(ring);
    check(std::equal(full.begin(),full.end(),input.end()-n),"oversized packet");
    ring.reset(base+i);silent(ring);
    std::cout<<"PASS "<<seconds<<" s, "<<n<<" stereo frames, partial, wraps, gaps, stale and oversized packets, erasure\n";
}
static void timestamps(){
    Ring ring(5);
    constexpr uint64_t time=1200000000000;
    const auto origin=framesAt(time,10000000);
    const uint32_t first[]={0x0001ffff,0xc100f000,0x20304050};
    ring.reset(origin);
    ring.ingest(origin+rate,time,first,3);
    ring.ingest(origin+rate+480,time+10000000,first,3);
    ring.seal(origin+rate+2);
    auto out=samples(ring);
    check(out.size()==rate+2&&out[0]==first[0]&&out[2]==first[2]&&out[rate]==first[0]&&out.back()==first[1],"freeze point");
    check(std::all_of(out.begin()+3,out.begin()+rate,[](auto x){return !x;}),"gap between packet timestamps");
    ring.ingest(origin+rate+10,0,first,3);silent(ring);
    ring.ingest(origin+rate+20,time,first,3);silent(ring);
    ring.ingest(origin+7*rate,time+6*10000000,first,3);
    ring.seal(origin+6*rate);silent(ring);
    std::cout<<"PASS absolute packet timing, missing timestamps, snapshot races and no post-request audio\n";
}
static int synthetic(Control& control,DWORD,unsigned seconds){
    wchar_t mode[64]={};
    GetEnvironmentVariableW(L"APP_REPLAY_FIXTURE",mode,64);
    if(!wcscmp(mode,L"blocked")){Sleep(15000);return 5;}
    if(!control.announce())return 8;
    const auto count=rate*seconds;
    const uint64_t start=1000000000;
    Ring ring(seconds);ring.reset(start);
    std::vector<uint32_t> fake(count+13);
    for(uint32_t i=0;i<fake.size();i++)fake[i]=uint32_t((i%30000)+1)|uint32_t((60000-i%30000)<<16);
    ring.advance(start+fake.size());
    if(wcscmp(mode,L"silent"))ring.packet(start,fake.data(),uint32_t(fake.size()));
    while(control.alive()&&!control.snapshot())Sleep(2);
    return control.alive()?control.deliver(ring):3;
}
int wmain(int argc,wchar_t**argv){
    if(argc==2&&!wcscmp(argv[1],L"--source")){std::cin.get();return 0;}
    if(argc>1)return serve(argc,argv,synthetic);
    try{
        for(auto seconds:{5u,15u,30u})test(seconds);
        timestamps();
        for(auto notice:{WTS_SESSION_LOCK,WTS_SESSION_LOGOFF,WTS_REMOTE_DISCONNECT,WTS_CONSOLE_DISCONNECT})
            check(stopSession(WM_WTSSESSION_CHANGE,notice),"session notice");
        check(stopSession(WM_POWERBROADCAST,PBT_APMSUSPEND)&&stopSession(WM_POWERBROADCAST,PBT_APMRESUMEAUTOMATIC)&&
            !stopSession(WM_WTSSESSION_CHANGE,WTS_SESSION_UNLOCK),"power and unlock notices");
        check(framesAt(10000000,10000000)==rate&&framesAt(5000000,10000000)==rate/2,"clock scale");
        check(framesAt(10000000+209,10000000)==rate+1&&framesAt(104,10000000)==0,"clock rounding");
        check(!allowed(L"C:\\Voicemeeter8.exe")&&!allowed(L"RELAY.exe")&&!allowed(L"audiodg.exe")&&allowed(L"Example.exe"),"target filter");
        std::cout<<"PASS QPC conversion, session and power event filters, excluded process names\n";
        return 0;
    }catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 1;}
}
