// Relay's private receiver test. A single explicit WASAPI capture stream,
// an in-memory take, and three parent-owned pipes. No renderer or host API.
#include "WindowsCapture.h"

namespace receiver {
static Format simulatedFormat(std::wstring_view name){
    WAVEFORMATEXTENSIBLE ext{};
    auto& f=ext.Format;
    f.wFormatTag=WAVE_FORMAT_EXTENSIBLE;
    f.nSamplesPerSec=name==L"44k"?44100:name==L"96k"?96000:name==L"format"?8000:48000;
    f.nChannels=name==L"mono"?1:name==L"surround"?8:2;
    f.wBitsPerSample=name==L"s16"?16:name==L"s24"?24:32;
    f.nBlockAlign=WORD(f.nChannels*f.wBitsPerSample/8);
    f.nAvgBytesPerSec=f.nSamplesPerSec*f.nBlockAlign;
    f.cbSize=WORD(sizeof(ext)-sizeof(f));
    ext.Samples.wValidBitsPerSample=f.wBitsPerSample;
    ext.dwChannelMask=f.nChannels==1?4:f.nChannels==8?0x63f:3;
    ext.SubFormat={name==L"s16"||name==L"s24"||name==L"s32"?1UL:3UL,
        0,0x0010,{0x80,0,0,0xaa,0,0x38,0x9b,0x71}};
    return Format::parse(f);
}
static void synthesize(std::vector<BYTE>& raw,Format fmt,unsigned offset,std::wstring_view name){
    const unsigned size=fmt.bits/8;
    for(unsigned i=0;i<fmt.rate/100;i++){
        double t=(i+offset)/double(fmt.rate);
        for(unsigned c=0;c<fmt.channels;c++){
            float value=c==0?float(.18*std::sin(2*std::numbers::pi*(name==L"ultrasonic"?32000:430)*t)):
                        c==1?float(.09*std::sin(2*std::numbers::pi*860*t)):.95f;
            BYTE* dest=raw.data()+(i*fmt.channels+c)*size;
            if(fmt.floating)std::memcpy(dest,&value,4);
            else{
                const int32_t sample=int32_t(double(value)*2147483648.);
                std::memcpy(dest,reinterpret_cast<const BYTE*>(&sample)+4-size,size);
            }
        }
    }
}
static void fixture(unsigned seconds,std::wstring_view name,Channels& pipe){
    // This branch never initializes COM or enumerates devices. It exercises
    // production selection, callback guards, command handling, PCM and WAV code.
    constexpr std::wstring_view allowed[]={L"ok",L"legacy",L"missing",L"ambiguous",L"busy",L"unknown",
        L"unavailable",L"changed",L"format",L"latebusy",L"lateunknown",L"newsession",L"lateambiguous",
        L"gap",L"drift",L"badtime",L"badfloat",L"empty",L"silent",L"surround",L"mono",L"44k",
        L"96k",L"s16",L"s24",L"s32",L"devicechange",L"ultrasonic",L"lateformat",L"discontinuity"};
    require(std::find(std::begin(allowed),std::end(allowed),name)!=std::end(allowed),Error::args);
    Endpoint chosen;
    chosen.consider(L"0",L"Voicemeeter Out B10 (VB-Audio)");
    chosen.consider(L"1",L"Voicemeeter Out A1");
    chosen.consider(L"2",L"Voicemeeter Out B2");
    chosen.consider(L"3",L"External microphone");
    if(name==L"unavailable")chosen.consider(L"4",L"");
    if(name!=L"missing")chosen.consider(L"5",name==L"legacy"?L"Voicemeeter Output (VB-Audio Voicemeeter VAIO)":
        L"VoiceMeeter Out B1 (VB-Audio VoiceMeeter VAIO)");
    if(name==L"ambiguous")chosen.consider(L"6",L"Voicemeeter Out B1");
    chosen.validate();
    unsigned ours=0;
    if(name==L"busy")Watch::activeOwner(false,true,45,46,ours);
    if(name==L"unknown")Watch::activeOwner(false,false,0,46,ours);
    Watch::activeOwner(true,true,46,46,ours);
    const Format fmt=simulatedFormat(name==L"ultrasonic"?L"96k":name);
    Take take(fmt,seconds);
    auto guard=std::make_shared<Guard>();
    auto changes=Make<Changes>(guard);require(changes.Get()!=nullptr);
    changes->OnStateChanged(AudioSessionStateInactive);
    std::vector<BYTE> raw(fmt.rate/100*fmt.stride());
    require(pipe.message("READY\n"),Error::pipe);
    unsigned index=0;
    const auto start=GetTickCount64();
    while(!take.full()){
        if(pipe.poll())break;
        auto elapsed=GetTickCount64()-start;
        if(elapsed<10ULL*(index+1)){Sleep(2);continue;}
        if(name==L"empty"){if(elapsed>=150)break;Sleep(3);continue;}
        DWORD flags=index?0:AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY;
        if(name==L"silent")flags|=AUDCLNT_BUFFERFLAGS_SILENT;
        UINT64 position=take.frames,time=1000000+100000ULL*index;
        synthesize(raw,fmt,take.frames,name);
        if(index==15){
            if(name==L"latebusy")changes->OnStateChanged(AudioSessionStateActive);
            if(name==L"newsession")changes->OnSessionCreated(nullptr);
            if(name==L"lateunknown")Watch::activeOwner(true,false,46,46,ours);
            if(name==L"devicechange")changes->OnDeviceRemoved(L"5");
            if(name==L"changed"){Endpoint other=chosen;other.id=L"7";other.validate(&chosen);}
            if(name==L"lateformat")fmt.verify(simulatedFormat(L"44k"));
            if(name==L"lateambiguous")chosen.consider(L"6",L"Voicemeeter Out B1");
            if(name==L"gap")++position;
            if(name==L"discontinuity")flags|=AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY;
            if(name==L"drift")time+=500000;
            if(name==L"badtime")flags|=AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR;
            if(name==L"badfloat"){float bad=NAN;std::memcpy(raw.data(),&bad,4);}
        }
        guard->verify();
        take.packet(name==L"silent"?nullptr:raw.data(),fmt.rate/100,flags,position,time);
        ++index;
    }
    take.publish(pipe,*guard);
}
}

int wmain(int argc,wchar_t** argv){
    using namespace receiver;
    Channels channels;
    Error error=Error::unavailable;
    try{
        const bool fake=argc==4&&!wcscmp(argv[1],L"--fixture");
        require(fake||(argc==3&&!wcscmp(argv[1],L"--capture")),Error::args);
        const std::wstring_view duration(argv[2]);
        require(duration==L"10"||(duration.size()==1&&duration[0]>=L'1'&&duration[0]<=L'9'),Error::args);
        unsigned seconds=duration==L"10"?10u:unsigned(duration[0]-L'0');
        channels.validate();
        if(fake)fixture(seconds,argv[3],channels);
        else capture(seconds,channels);
        return 0;
    }catch(Error failure){error=failure;}
    catch(...){error=Error::unavailable;}
    char message[64]{};
    sprintf_s(message,"ERR\t%s\n",codes[unsigned(error)]);
    channels.message(message);
    return int(error);
}
