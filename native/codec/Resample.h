// Stream conversion used exclusively by the disposable import process.
#pragma once
#include "Local.h"
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <vector>

namespace local {
constexpr uint64_t maxFrames=4ull*3600*48000;
struct Stereo {float l,r;};
static_assert(sizeof(Stereo)==sizeof(float)*2);
class Writer {
    FILE* out;
    uint64_t written=0;
public:
    explicit Writer(FILE* f):out(f){}
    void append(const Stereo* p,size_t count){
        if(written+count>maxFrames)throw Limit;
        if(fwrite(p,sizeof(Stereo),count,out)!=count)throw WriteFailure;
        written+=count;
    }
};

// The source is decoded once. Align each output sample to its absolute
// source position so read boundaries cannot add or lose a frame. Keep
// both filter wings until the end of the stream, then zero-pad the tail.
class Converter {
    static constexpr int phases=256;
    Writer& output;
    const unsigned rate;
    int radius=0,width=0;
    std::vector<float> taps;
    std::vector<Stereo> samples;
    uint64_t read=0,next=0;
    int64_t base=0;
    void flush(bool end){
        std::array<Stereo,4096> batch;
        size_t used=0;
        const uint64_t frames=(read*48000+rate/2)/rate;
        while(next<frames){
            const auto time=next*rate;
            auto at=int64_t(time/48000);
            if(!end&&at+radius>=int64_t(read))break;
            const auto phase=int((time%48000)*phases+24000)/48000;
            const auto* kernel=taps.data()+phase*width;
            const auto* src=samples.data()+(at-radius+1-base);
            float l=0,r=0;
            for(int j=0;j<width;j++){
                l+=src[j].l*kernel[j];r+=src[j].r*kernel[j];
            }
            batch[used++]={l,r};next++;
            if(used==batch.size()){output.append(batch.data(),used);used=0;}
        }
        if(used)output.append(batch.data(),used);
        if(!end){
            const int64_t drop=std::min<int64_t>(int64_t(samples.size()),int64_t(next*rate/48000)-radius+1-base);
            if(drop>0){samples.erase(samples.begin(),samples.begin()+drop);base+=drop;}
        }
    }
public:
    Converter(Writer& sink,unsigned hz):output(sink),rate(hz){
        if(rate<8000||rate>384000)throw Unsupported;
        if(rate==48000)return;
        // Polyphase Blackman-windowed sinc. Widen on downsampling so
        // images and out-of-band audio do not fold into the speech range.
        constexpr double pi=3.14159265358979323846;
        const double ratio=std::min(1.0,48000.0/rate);
        const double cutoff=.95*ratio;
        radius=int(std::ceil(32/ratio));width=radius*2;
        taps.resize((phases+1)*width);
        for(int p=0;p<=phases;p++){
            auto* weights=taps.data()+p*width;
            double sum=0;
            for(int j=0;j<width;j++){
                const auto x=j-radius+1-double(p)/phases;
                const auto a=pi*x/radius;
                const auto win=.42+.5*std::cos(a)+.08*std::cos(2*a);
                const auto w=win*(x==0?cutoff:std::sin(pi*cutoff*x)/(pi*x));
                weights[j]=float(w);sum+=w;
            }
            for(int j=0;j<width;j++)weights[j]=float(weights[j]/sum);
        }
        samples.reserve(4096+width*2);samples.resize(radius-1);
        base=1-radius;
    }
    void add(const Stereo* data,size_t n){
        read+=n;
        if(read>4ull*3600*rate)throw Limit;
        for(size_t i=0;i<n;i++)if(!(std::abs(data[i].l)<=32&&std::abs(data[i].r)<=32))throw Incomplete;
        if(rate==48000){output.append(data,n);return;}
        samples.insert(samples.end(),data,data+n);
        flush(false);
    }
    void finish(uint64_t expected=0){
        if(!read||(expected&&read!=expected))throw Incomplete;
        if(rate!=48000){samples.resize(samples.size()+radius);flush(true);}
    }
};
}
