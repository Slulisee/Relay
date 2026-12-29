#pragma once
#include "Colors.h"
#include "Profile.h"
#include "Guidance.h"
#include <array>
#include <cmath>
#include <complex>
#include <algorithm>
#include <cstddef>

namespace relay::neural {
constexpr int hopFor(int rate) noexcept {return rate>48000 ? 512:256;}
constexpr bool supported(int rate) noexcept {return rate==44100||rate==48000||rate==96000;}
constexpr int maxHop=512;

// A 30→48→90 learned transfer curve, three outputs for each frequency band.
// The parameters are trained in fit_colors.py and stored in fixed-point Q12.
struct ColorNet {
    static void encode(const float* features,float* hidden) noexcept {
        for(int i=0;i<48;++i) {
            float sum=float(weights::bias[i]);
            for(int j=0;j<30;++j)sum+=float(weights::input[i*30+j])*features[j];
            hidden[i]=std::tanh(sum*(1.f/4096.f));
        }
    }
    static void evaluate(const float* features, int color, float* gains, const Profile* learned=nullptr) noexcept {
        float hidden[48];
        encode(features,hidden);
        for(int i=0;i<30;++i) {
            if(color==3) {
                if(!learned){gains[i]=0;continue;}
                float sum=learned->projection[i][48];
                for(int j=0;j<48;++j)sum+=learned->projection[i][j]*hidden[j];
                gains[i]=std::clamp(sum,-12.f,12.f);
                continue;
            }
            const int index=i+color*30;
            float sum=float(weights::intercept[index]);
            for(int j=0;j<48;++j)sum+=float(weights::output[index*48+j])*hidden[j];
            gains[i]=std::clamp(sum*(12.f/4096.f),-12.f,12.f);
        }
    }
};

// Optional fixed-function predictor. Only the offline command instantiates a
// driver-backed implementation. The live worker has no GPU dependency.
struct Predictor {
    virtual bool infer(const float* features,float* out) noexcept=0;
protected:
    ~Predictor()=default;
};

class Spectral {
    using C=std::complex<float>;
    static constexpr int limit=maxHop*4;
    int rate{},n{},hop{};
    std::array<C,limit> data{};
    std::array<C,limit/2> rot{};
    std::array<float,limit> window{},history{},synthesis{};
    std::array<int,limit> reverse{};
    std::array<int,limit/2+1> lower{};
    std::array<float,limit/2+1> frac{};
    float counts[30]{},curve[30]{};
    Guidance guidance;
    bool wasStudio{};
    bool first{true};
    void fft(bool inverse) noexcept {
        for(int i=0;i<n;++i)if(reverse[i]>i)std::swap(data[i],data[reverse[i]]);
        for(int size=2;size<=n;size*=2) {
            const int half=size/2, step=n/size;
            for(int k=0;k<half;++k) {
                const C w=inverse?std::conj(rot[k*step]):rot[k*step];
                for(int start=k;start<n;start+=size) {
                    const C a=data[start],b=w*data[start+half];
                    data[start]=a+b;
                    data[start+half]=a-b;
                }
            }
        }
    }
public:
    void prepare(int sampleRate) noexcept {
        rate=sampleRate;
        hop=hopFor(rate);
        n=4*hop;
        const double pi=3.14159265358979323846;
        for(int k=0;k<n;++k) {
            window[k]=float(std::sin(pi*(k+.5)/n));
            int x=k,r=0;
            for(int i=1;i<n;i<<=1){r=(r<<1)|(x&1); x>>=1;}
            reverse[k]=r;
            if(k<n/2)rot[k]=C(float(std::cos(-2*pi*k/n)),float(std::sin(-2*pi*k/n)));
        }
        for(float& count:counts)count=0;
        for(int k=0;k<=n/2;++k) {
            const float hz=float(k*rate)/float(n);
            int i=0;
            while(i<28&&hz>weights::centers[i+1])++i;
            lower[k]=i;
            frac[k]=std::clamp((hz-weights::centers[i])/float(weights::centers[i+1]-weights::centers[i]),0.f,1.f);
            counts[i]+=1.f-frac[k];
            counts[i+1]+=frac[k];
        }
        reset();
    }
    void reset() noexcept {
        history.fill(0);
        synthesis.fill(0);
        guidance.reset();
        wasStudio=false;
        first=true;
    }
    float pitchHz() const noexcept {return guidance.pitch();}
    float voicing() const noexcept {return guidance.confidence();}
    // Shared feature extractor. Offline profile fitting uses the very same band centers.
    float featuresFor(const float* windowedInput,float* features) noexcept {
        for(int j=0;j<n;++j)data[j]=C(window[j]*windowedInput[j],0);
        fft(false);
        for(int i=0;i<30;++i)features[i]=0;
        float peak=1.e-10f,total=0.f;
        for(int k=0;k<=n/2;++k) {
            const int i=lower[k];
            const float e=std::norm(data[k]),f=frac[k];
            features[i]+=e*(1.f-f);
            features[i+1]+=e*f;
            total+=e;
        }
        for(int i=0;i<30;++i) {
            features[i]/=(counts[i]+1.e-6f);
            peak=(std::max)(peak,features[i]);
        }
        for(int i=0;i<30;++i)features[i]=1.f+std::clamp(10.f*std::log10(features[i]/peak+1.e-7f),-42.f,0.f)*(1.f/21.f);
        return total;
    }
    // Process a hop of mono input. STFT overlap contributes three hops of delay.
    // The energy matching intentionally uses a single bounded gain per window.
    bool run(const float* in,float* out,int color,float amount,float tone,float room,
             const Profile* profile=nullptr,bool studio=false,float formant=0.f,
             Predictor* backend=nullptr) noexcept {
        for(int j=0;j<n-hop;++j)history[j]=history[j+hop];
        for(int j=0;j<hop;++j)history[j+n-hop]=in[j];
        float features[30]{},prediction[30]{},gain[30]{};
        const auto total=featuresFor(history.data(),features);
        if(backend) {
            if(!backend->infer(features,prediction))return false;
        }else ColorNet::evaluate(features,color,prediction,profile);
        if(studio!=wasStudio) {guidance.reset();wasStudio=studio;}
        if(studio)guidance.update(history.data(),data.data(),n,rate,formant*amount);
        for(int i=0;i<30;++i) {
            // Room is the smoothing knob for a more diffuse response.
            const float speech=studio?.25f+.75f*guidance.confidence():1.f;
            const float target=(prediction[i]+(tone-.5f)*(float(i)-13.f)*.54f)*amount*speech;
            curve[i]=first ? target:curve[i]+(.65f-.47f*room)*(target-curve[i]);
            gain[i]=std::exp2(curve[i]*(1.f/6.0205999f));
        }
        first=false;
        float result=0;
        for(int k=0;k<=n/2;++k) {
            const int i=lower[k];
            const float g=gain[i]+(gain[i+1]-gain[i])*frac[k];
            data[k]*=studio?g*guidance.gain(k):g;
            if(k>0 && k<n/2)data[n-k]=std::conj(data[k]);
            result+=std::norm(data[k]);
        }
        const float compensation=std::clamp(std::sqrt((total+1.e-6f)/(result+1.e-6f)),.54f,1.66f);
        fft(true);
        const float scale=compensation/(2.f*float(n));
        for(int i=0;i<n;++i)synthesis[i]+=window[i]*data[i].real()*scale;
        for(int i=0;i<hop;++i)out[i]=std::clamp(synthesis[i],-1.f,1.f);
        for(int i=0;i<n-hop;++i)synthesis[i]=synthesis[i+hop];
        for(int i=n-hop;i<n;++i)synthesis[i]=0.f;
        return true;
    }
};
}
