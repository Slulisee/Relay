// Optional voiced/unvoiced guidance for the spectral converter.
// This runs once per hop in RelayNeural, never on the audio thread.
#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <complex>

namespace relay::neural {
class Guidance {
    static constexpr int bins=1025;
    float previousF0{150.f},voiced{};
    std::array<float,bins> warp{},envelope{};
    std::array<double,bins+1> power{};
    void track(const float* history,int n,int rate) noexcept {
        // Average to about 8 kHz, remove DC, and select the first strong
        // normalized autocorrelation maximum. No lookahead past this frame.
        const int stride=rate/8000,count=n/stride;
        const float fs=float(rate)/stride;
        float trace[224]{},mean=0.f;
        for(int i=0;i<count;++i) {
            for(int j=0;j<stride;++j)trace[i]+=history[i*stride+j];
            trace[i]/=float(stride);mean+=trace[i];
        }
        mean/=float(count);
        float energy=0.f;
        for(int i=0;i<count;++i){trace[i]-=mean;energy+=trace[i]*trace[i];}
        if(energy<1.e-6f){voiced*=.5f;return;}
        const int first=int(fs/490.f),last=(std::min)(count*2/3,int(fs/76.f));
        float corr[160]{},best=0.f;
        for(int lag=first-1;lag<=last+1;++lag) {
            float xy=0,xx=0,yy=0;
            for(int i=lag;i<count;++i) {
                const float a=trace[i],b=trace[i-lag];
                xy+=a*b;xx+=a*a;yy+=b*b;
            }
            corr[lag]=xy/std::sqrt(xx*yy+1.e-16f);
            if(lag>=first && lag<=last)best=(std::max)(best,corr[lag]);
        }
        float confidence=0.f;
        for(int i=first;i<=last;++i) {
            if(corr[i]<.50f||corr[i]<best-.085f||corr[i]<corr[i-1]||corr[i]<=corr[i+1])continue;
            const float denom=2.f*(2.f*corr[i]-corr[i+1]-corr[i-1]);
            const float delta=denom>1.e-6f?(corr[i+1]-corr[i-1])/denom:0.f;
            float period=i+std::clamp(delta,-.5f,.5f);
            // A strong upper harmonic can put an autocorrelation peak
            // halfway between lags. Its second or third period then wins
            // the integer search. Verify shorter periods against the actual
            // full-rate waveform before accepting an octave correction.
            if(corr[i]>.88f&&period>=2.f*first){
                for(int multiple=int(period/first);multiple>=2;--multiple){
                    const float candidate=period/multiple;
                    const int nearest=int(candidate+.5f);
                    if(corr[nearest]<.4f)continue;
                    const float lag=candidate*stride;
                    const int whole=int(lag);
                    const float part=lag-whole;
                    float xy=0,xx=0,yy=0;
                    for(int t=whole+1;t<n;t+=stride){
                        const float x=history[t]-mean;
                        const float y=history[t-whole]+(history[t-whole-1]-history[t-whole])*part-mean;
                        xy+=x*y;xx+=x*x;yy+=y*y;
                    }
                    if(xy>.965f*std::sqrt(xx*yy+1.e-16f)){
                        period=candidate;break;
                    }
                }
            }
            const float hz=fs/period;
            previousF0=voiced<.25f?hz:previousF0+.46f*(hz-previousF0);
            confidence=std::clamp((corr[i]-.50f)*2.5f,0.f,1.f);
            break;
        }
        voiced+=(confidence-voiced)*(confidence>voiced?.58f:.64f);
    }
public:
    float pitch() const noexcept {return previousF0;}
    float confidence() const noexcept {return voiced;}
    float gain(int bin) const noexcept {return warp[bin];}
    void reset() noexcept {voiced=0;previousF0=150;warp.fill(1);}
    void update(const float* history,const std::complex<float>* data,int n,int rate,float semitones) noexcept {
        track(history,n,rate);
        const int half=n/2;
        const float hz=float(rate)/n;
        if(std::abs(semitones)<.01f || voiced<.03f) {
            for(int i=0;i<=half;++i)warp[i]+=.65f*(1.f-warp[i]);
            return;
        }
        // F0-dependent envelope smoothing reduces the risk of following each
        // individual harmonic as if it were a vocal-tract resonance.
        const int radius=std::clamp(int(previousF0*.74f/hz+.5f),2,11);
        power[0]=0;
        for(int i=0;i<=half;++i)power[i+1]=power[i]+std::norm(data[i]);
        for(int i=0;i<=half;++i) {
            const int a=(std::max)(0,i-radius),b=(std::min)(half+1,i+radius+1);
            envelope[i]=float((power[b]-power[a])/(b-a));
        }
        const float ratio=std::exp2(-std::clamp(semitones,-18.f,18.f)/12.f);
        const float bias=float(power[half+1])*1.e-7f+1.e-10f;
        for(int i=0;i<=half;++i) {
            const float freq=hz*i;
            const float protect=std::clamp((freq-120.f)/350.f,0.f,1.f)*std::clamp((7900.f-freq)/2400.f,0.f,1.f);
            float adjustment=0;
            if(protect>0) {
                const float k=std::clamp(i*ratio,0.f,float(half-1));
                const int lo=int(k);
                const float ref=envelope[lo]+(k-lo)*(envelope[lo+1]-envelope[lo]);
                float change=std::sqrt((ref+bias)/(envelope[i]+bias));
                adjustment=(std::clamp(change,.291f,3.43f)-1.f)*voiced*protect;
            }
            warp[i]+=.42f*(1.f+adjustment-warp[i]);
        }
    }
};
}
