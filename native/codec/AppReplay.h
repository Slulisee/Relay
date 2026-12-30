#pragma once
#include <windows.h>
#include <algorithm>
#include <cstdint>
#include <cstring>
#include <vector>

namespace app_replay {
constexpr uint32_t rate=48000;
constexpr bool window(uint64_t seconds)noexcept{return seconds==5||seconds==15||seconds==30;}

// Both QPC and WASAPI packet timestamps refer to the performance counter.
// Round absolute positions to frames, never successive packet durations.
inline uint64_t framesAt(uint64_t ticks,uint64_t frequency)noexcept{
    return (ticks/frequency)*rate+((ticks%frequency)*rate+frequency/2)/frequency;
}
inline uint64_t now()noexcept{
    LARGE_INTEGER ticks{},frequency{};
    QueryPerformanceCounter(&ticks);QueryPerformanceFrequency(&frequency);
    return framesAt(ticks.QuadPart,frequency.QuadPart);
}

struct Wave {
    char riff[4]={'R','I','F','F'};
    uint32_t total=0;
    char wave[8]={'W','A','V','E','f','m','t',' '};
    uint32_t format=16;
    uint16_t pcm=1,channels=2;
    uint32_t hz=rate,bytesPerSecond=4*rate;
    uint16_t stride=4,bits=16;
    char data[4]={'d','a','t','a'};
    uint32_t bytes=0;
};
static_assert(sizeof(Wave)==44);

// One writer. A position is a 48 kHz frame on the absolute QPC timeline.
// Advance also during packet droughts. Late packets may fill only the part
// of their actual time span still inside the consented interval.
class Ring {
    std::vector<uint32_t> audio; // one packed stereo PCM16 frame per cell
    uint64_t begin=0,end=0;
    void put(uint64_t at,const void* data,size_t n)noexcept{
        const size_t index=at%audio.size(),first=std::min(n,audio.size()-index);
        auto copy=[](uint32_t* out,const void* in,size_t count){
            if(in)std::memcpy(out,in,count*4);
            else SecureZeroMemory(out,count*4);
        };
        copy(audio.data()+index,data,first);
        if(first<n)copy(audio.data(),data?static_cast<const uint8_t*>(data)+first*4:nullptr,n-first);
    }
public:
    explicit Ring(unsigned seconds):audio(size_t(seconds)*rate){}
    Ring(const Ring&)=delete;
    Ring& operator=(const Ring&)=delete;
    ~Ring(){reset(0);}
    void reset(uint64_t origin)noexcept{
        SecureZeroMemory(audio.data(),audio.size()*4);
        begin=end=origin;
    }
    void advance(uint64_t tick)noexcept{
        if(tick<=end)return;
        put(end,nullptr,size_t(std::min<uint64_t>(tick-end,audio.size())));
        end=tick;
        if(end-begin>audio.size())begin=end-audio.size();
    }
    void packet(uint64_t stamp,const void* data,uint32_t frames)noexcept{
        if(stamp>=end)return;
        const uint64_t skip=begin>stamp?begin-stamp:0;
        if(skip>=frames)return;
        const auto count=std::min<uint64_t>(frames-skip,end-stamp-skip);
        put(stamp+skip,data?static_cast<const uint8_t*>(data)+skip*4:nullptr,size_t(count));
    }
    // QPC timestamps returned by WASAPI are in 100 ns units. A discontinuity
    // with valid timestamps leaves a silent gap. Never guess where untimed
    // audio belongs or keep samples from before a timing failure.
    bool ingest(uint64_t tick,uint64_t time100ns,const void* data,uint32_t frames)noexcept{
        if(!time100ns){reset(tick);return false;}
        advance(tick);
        const auto first=framesAt(time100ns,10000000);
        packet(first,data,frames);
        return first>=tick;
    }
    void seal(uint64_t at)noexcept{
        // An S can arrive between checking stdin and reading the packet.
        // Exclude any captured tail past the actual request time.
        if(at>=end){advance(at);return;}
        if(at<=begin){reset(at);return;}
        put(at,nullptr,size_t(end-at));
        end=at;
    }
    template<class Write> int snapshot(Write write)const{
        // Windows can dither digital silence to +/-1 in the PCM16 loopback stream.
        // Test the whole window, preserving even the quietest parts of a real take.
        if(end==begin||std::none_of(audio.begin(),audio.end(),[](uint32_t pair){
            const auto audible=[](uint16_t channel){return channel>1&&channel!=0xffff;};
            return audible(uint16_t(pair))||audible(uint16_t(pair>>16));
        }))return 7;
        Wave header;
        header.bytes=uint32_t((end-begin)*4);
        header.total=36+header.bytes;
        const auto index=size_t(begin%audio.size()),n=size_t(end-begin);
        const auto first=std::min(n,audio.size()-index);
        if(!write(&header,sizeof header)||!write(audio.data()+index,first*4)||
            (n>first&&!write(audio.data(),(n-first)*4)))return 8;
        return 0;
    }
};
}
