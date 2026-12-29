#pragma once
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <audioclient.h>
#include <mmreg.h>
#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <numbers>
#include <string>
#include <string_view>
#include <vector>

namespace receiver {
enum class Error { none, args, cancelled, pipe, missing, ambiguous, unavailable, busy, changed, format, gap, empty };
constexpr const char* codes[]={"ok","args","cancelled","pipe","missing","ambiguous","unavailable","busy","changed","format","gap","empty"};
inline void require(bool valid,Error error=Error::unavailable){if(!valid)throw error;}
inline void check(HRESULT hr,Error error=Error::unavailable){require(SUCCEEDED(hr),error);}

struct Guard {
    std::atomic<Error> reason{Error::none};
    void invalidate(Error why) noexcept {
        Error initial=Error::none;
        reason.compare_exchange_strong(initial,why);
    }
    void verify() const {
        auto failure=reason.load();
        if(failure!=Error::none)throw failure;
    }
};

inline bool b1(const std::wstring& name){
    // Same exact current and legacy device names accepted by RelayRouteCheck.
    const auto main=name.substr(0,name.find(L" ("));
    return !_wcsicmp(main.c_str(),L"Voicemeeter Out B1")||
        !_wcsicmp(name.c_str(),L"Voicemeeter Output (VB-Audio Voicemeeter VAIO)");
}
struct Endpoint {
    std::wstring id,name;
    bool operator==(const Endpoint&) const=default;
    bool consider(const std::wstring& key,const std::wstring& label){
        require(!key.empty()&&!label.empty());
        if(!b1(label))return false;
        require(id.empty(),Error::ambiguous);
        id=key;name=label;return true;
    }
    void validate(const Endpoint* previous=nullptr) const {
        require(!id.empty(),previous?Error::changed:Error::missing);
        require(!previous||*previous==*this,Error::changed);
    }
};

struct Channels {
    const HANDLE input=GetStdHandle(STD_INPUT_HANDLE),output=GetStdHandle(STD_OUTPUT_HANDLE),status=GetStdHandle(STD_ERROR_HANDLE);
    bool stop=false;
    std::string partial;
    void validate() const {
        require(GetFileType(input)==FILE_TYPE_PIPE&&GetFileType(output)==FILE_TYPE_PIPE&&
                GetFileType(status)==FILE_TYPE_PIPE&&output!=status,Error::pipe);
    }
    static bool write(HANDLE pipe,const void* data,DWORD count) noexcept {
        DWORD written=0;
        return WriteFile(pipe,data,count,&written,nullptr)&&written==count;
    }
    bool message(const char* line)const noexcept {return write(status,line,DWORD(std::strlen(line)));}
    bool poll(){
        // Never block waiting for a partially typed command. EOF is cancellation,
        // including after STOP until the completed response is committed.
        DWORD available=0;
        for(int batch=0;batch<4;batch++){
            require(PeekNamedPipe(input,nullptr,0,nullptr,&available,nullptr)!=FALSE,Error::pipe);
            if(!available)return stop;
            char bytes[64]{};DWORD received=0;
            require(available<=sizeof(bytes),Error::args);
            require(ReadFile(input,bytes,available,&received,nullptr)&&received,Error::pipe);
            for(DWORD j=0;j<received;j++){
                if(bytes[j]=='\n'){
                    if(!partial.empty()&&partial.back()=='\r')partial.pop_back();
                    if(partial=="CANCEL")throw Error::cancelled;
                    require(partial=="STOP"&&!stop,Error::args);
                    partial.clear();stop=true;
                }else{
                    require(partial.size()<7,Error::args);
                    partial.push_back(bytes[j]);
                }
            }
        }
        throw Error::args;
    }
    void finalCheck(){
        poll();require(partial.empty(),Error::args);
    }
};

// Keep native frames in memory until the stream has stopped. No temp files.
struct Format {
    unsigned rate=48000,channels=2,bits=32,validBits=32,mask=0;
    bool floating=true;
    bool operator==(const Format&) const=default;
    unsigned stride() const noexcept {return channels*(bits/8);}
    void verify(const Format& current) const {
        require(current==*this,Error::changed);
    }
    static Format parse(const WAVEFORMATEX& f){
        Format result{f.nSamplesPerSec,f.nChannels,f.wBitsPerSample,f.wBitsPerSample,0,false};
        unsigned kind=f.wFormatTag;
        if(kind==WAVE_FORMAT_EXTENSIBLE){
            require(f.cbSize>=sizeof(WAVEFORMATEXTENSIBLE)-sizeof(f),Error::format);
            const auto& ext=reinterpret_cast<const WAVEFORMATEXTENSIBLE&>(f);
            kind=ext.SubFormat.Data1;
            const GUID standard={kind,0,0x0010,{0x80,0,0,0xaa,0,0x38,0x9b,0x71}};
            require(IsEqualGUID(ext.SubFormat,standard),Error::format);
            result.mask=ext.dwChannelMask;
            if(ext.Samples.wValidBitsPerSample)result.validBits=ext.Samples.wValidBitsPerSample;
        }
        result.floating=kind==WAVE_FORMAT_IEEE_FLOAT;
        require((result.rate==44100||result.rate==48000||result.rate==96000)&&
            result.channels>=1&&result.channels<=8&&
            (result.channels==1||!result.mask||(result.mask&3)==3)&&
            (result.floating?(result.bits==32&&result.validBits==32):
             kind==WAVE_FORMAT_PCM&&(result.bits==16||result.bits==24||result.bits==32)&&
             result.validBits>=16&&result.validBits<=result.bits)&&
            f.nBlockAlign==result.stride()&&f.nAvgBytesPerSec==result.rate*result.stride(),Error::format);
        return result;
    }
    float read(const BYTE* data)const {
        if(floating){
            float value=0;std::memcpy(&value,data,4);
            require(std::isfinite(value)&&std::abs(value)<=32.f,Error::format);
            return value;
        }
        // PCM data are little-endian. Valid bits in extensible PCM are left aligned.
        int32_t value=0;
        std::memcpy(reinterpret_cast<BYTE*>(&value)+(4-bits/8),data,bits/8);
        return float(value)*(1.f/2147483648.f);
    }
};
template<class T> struct Scratch {
    std::vector<T> data;
    explicit Scratch(size_t size):data(size){}
    Scratch(const Scratch&)=delete;
    ~Scratch(){if(!data.empty())SecureZeroMemory(data.data(),data.size()*sizeof(T));}
};
struct Take {
    Format format;
    uint32_t wanted,frames=0;
    uint64_t nextPosition=0,firstTime=0;
    Scratch<float> pcm;
    Take(Format source,unsigned seconds):format(source),wanted(source.rate*seconds),pcm(2ULL*wanted){}
    bool full() const noexcept {return frames==wanted;}
    void packet(const BYTE* data,unsigned n,DWORD flags,uint64_t position,uint64_t time){
        require(n&&n<=format.rate/4&&!(flags&AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR),Error::gap);
        if(frames){
            require(!(flags&AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY)&&position==nextPosition,Error::gap);
            const uint64_t expected=firstTime+uint64_t(frames)*10000000/format.rate;
            // Device positions are exact. Some virtual devices have coarse QPC timestamps.
            require((time>expected?time-expected:expected-time)<=400000ULL,Error::gap);
        }else firstTime=time;
        require(position<=UINT64_MAX-n,Error::gap);
        nextPosition=position+n;
        n=std::min(n,wanted-frames);
        if(!(flags&AUDCLNT_BUFFERFLAGS_SILENT)){
            require(data!=nullptr,Error::gap);
            const unsigned right=format.channels>1?format.bits/8:0;
            for(unsigned i=0;i<n;++i,data+=format.stride()){
                pcm.data[2*(frames+i)]=format.read(data);
                pcm.data[2*(frames+i)+1]=format.read(data+right);
            }
        }
        frames+=n;
    }
    // 48 kHz is a direct conversion. The other rates use a normalized windowed
    // sinc filter at fixed rational phases, including anti-alias filtering at 96k.
    void publish(Channels& pipe,const Guard& guard) const {
        require(frames!=0,Error::empty);
        pipe.finalCheck();guard.verify();
        const uint32_t count=uint32_t((uint64_t(frames)*48000+format.rate/2)/format.rate);
        require(count&&count<=480000,Error::gap);
        Scratch<BYTE> wave(44+count*4);auto& bytes=wave.data;
        uint32_t length=count*4,total=length+36,chunk=16;
        WAVEFORMATEX out{WAVE_FORMAT_PCM,2,48000,192000,4,16,0};
        std::memcpy(bytes.data(),"RIFF",4);std::memcpy(bytes.data()+4,&total,4);
        std::memcpy(bytes.data()+8,"WAVEfmt ",8);std::memcpy(bytes.data()+16,&chunk,4);
        std::memcpy(bytes.data()+20,&out,16);std::memcpy(bytes.data()+36,"data",4);
        std::memcpy(bytes.data()+40,&length,4);
        constexpr int taps=48;
        std::array<std::array<float,taps>,160> kernels{};
        if(format.rate!=48000){
            for(int phase=0;phase<(format.rate==96000?1:160);phase++){
                double norm=0,cutoff=format.rate==96000?.46:.96;
                for(int k=0;k<taps;k++){
                    double t=k-23-phase/160.;
                    double rad=std::numbers::pi*t;
                    double h=(t==0?cutoff:std::sin(cutoff*rad)/rad)*(.5+.5*std::cos(rad/24));
                    kernels[phase][k]=float(h);norm+=h;
                }
                for(float& tap:kernels[phase])tap/=float(norm);
            }
        }
        for(uint32_t i=0;i<count;i++){
            if(!(i&8191)){guard.verify();pipe.finalCheck();}
            float l=0,r=0;
            if(format.rate==48000){l=pcm.data[2*i];r=pcm.data[2*i+1];}
            else{
                const uint32_t t=i*(format.rate==44100?147u:320u);
                const auto& h=kernels[t%160];int start=int(t/160)-23;
                for(int k=0;k<taps;k++){
                    size_t j=2*size_t(std::clamp(start+k,0,int(frames)-1));
                    l+=pcm.data[j]*h[k];r+=pcm.data[j+1]*h[k];
                }
            }
            auto encode=[](float x){return int16_t(std::clamp(std::lround(32768.f*x),-32768L,32767L));};
            const int16_t pair[]={encode(l),encode(r)};
            std::memcpy(bytes.data()+44+i*4,pair,4);
        }
        pipe.finalCheck();guard.verify();
        require(Channels::write(pipe.output,bytes.data(),DWORD(bytes.size())),Error::pipe);
        // A parent can still cancel while draining the binary pipe. It must
        // reject all bytes unless the final status and exit code both agree.
        pipe.finalCheck();guard.verify();
        require(pipe.message("DONE\n"),Error::pipe);
    }
};
}
