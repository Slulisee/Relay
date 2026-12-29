#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <numbers>
#include <stdexcept>
#include <vector>

namespace stem {
using Samples=std::vector<float>;
constexpr double pi=std::numbers::pi_v<double>;
struct Complex {
    float x=0,y=0;
    Complex operator+(Complex b)const{return {x+b.x,y+b.y};}
    Complex operator-(Complex b)const{return {x-b.x,y-b.y};}
    Complex operator*(Complex b)const{return {x*b.x-y*b.y,x*b.y+y*b.x};}
    Complex operator*(float k)const{return {x*k,y*k};}
    float power()const{return x*x+y*y;}
    Complex conj()const{return {x,-y};}
};
using Bins=std::vector<Complex>;
inline Complex turn(double a){return {static_cast<float>(std::cos(a)),static_cast<float>(std::sin(a))};}
inline Samples hann(int n){
    Samples v(n);
    for(int i=0;i<n;++i)v[i]=static_cast<float>(.5-.5*std::cos((2*pi*i)/n));
    return v;
}

class FFT {
    int n;
    Bins roots;
    std::vector<int> order;
public:
    explicit FFT(int size):n(size),roots(n/2),order(n){
        if(n<2||(n&(n-1)))throw std::runtime_error("FFT length");
        for(int i=0;i<n/2;++i)roots[i]=turn(-2*pi*i/n);
        for(int i=1;i<n;++i)order[i]=(order[i>>1]>>1)|((i&1)?n/2:0);
    }
    void forward(Complex* p)const{
        for(int i=0;i<n;++i)if(i<order[i])std::swap(p[i],p[order[i]]);
        for(int width=2;width<=n;width*=2){
            int half=width/2;
            for(int i=0;i<n;i+=width){
                for(int j=0;j<half;++j){
                    auto u=p[i+j],v=p[i+j+half]*roots[j*(n/width)];
                    p[i+j]=u+v;p[i+j+half]=u-v;
                }
            }
        }
    }
    void inverse(Complex* p)const{
        for(int i=0;i<n;++i)p[i].y=-p[i].y;
        forward(p);
        float k=1.f/static_cast<float>(n);
        for(int i=0;i<n;++i)p[i]=p[i].conj()*k;
    }
};

// A model-specific 7680-point transform: fifteen decimated 512-point FFTs
// followed by the small cross-radix twiddle matrix.
class VocalFFT {
    static constexpr int N=7680,W=512,P=N/W;
    FFT fft{W};
    Bins roots,work;
public:
    VocalFFT():roots(N*P),work(N){
        for(int k=0;k<N;++k)for(int j=0;j<P;++j)
            roots[k*P+j]=turn(-2*pi*k*j/N);
    }
    void forward(Bins& bins){
        for(int j=0;j<P;++j){
            auto a=work.data()+j*W;
            for(int i=0;i<W;++i)a[i]=bins[i*P+j];
            fft.forward(a);
        }
        for(int k=0;k<N;++k){
            Complex value{};
            for(int j=0;j<P;++j)value=value+work[j*W+k%W]*roots[k*P+j];
            bins[k]=value;
        }
    }
    void inverse(Bins& bins){
        for(auto& bin:bins)bin.y=-bin.y;
        forward(bins);
        for(auto& bin:bins)bin=bin.conj()*(1.f/N);
    }
};

inline Samples resample(const Samples& in,int channels,int rate,int target,int count){
    // Phase-indexed, normalized Blackman-windowed sinc. Keep the time origin fixed.
    constexpr int half=36,taps=half*2,phases=512;
    const int frames=static_cast<int>(in.size())/channels;
    const double cutoff=.95*std::min(1.0,static_cast<double>(target)/rate);
    Samples kernel((phases+1)*taps);
    for(int i=0;i<=phases;++i){
        double sum=0;
        for(int t=0;t<taps;++t){
            double x=t-half+1-static_cast<double>(i)/phases;
            double v=std::abs(x)<1e-10?cutoff:std::sin(pi*cutoff*x)/(pi*x);
            v*=.42+.5*std::cos(pi*x/half)+.08*std::cos(2*pi*x/half);
            kernel[i*taps+t]=static_cast<float>(v);sum+=v;
        }
        for(int t=0;t<taps;++t)kernel[i*taps+t]/=static_cast<float>(sum);
    }
    Samples result(static_cast<size_t>(channels)*count);
    for(int pos=0;pos<count;++pos){
        double at=static_cast<double>(pos)*rate/target;
        int base=static_cast<int>(at),phase=static_cast<int>((at-base)*phases+.5);
        for(int ch=0;ch<channels;++ch){
            float sum=0;
            for(int k=0;k<taps;++k){
                int f=base+k-half+1;
                if(f>=0&&f<frames)sum+=in[f*channels+ch]*kernel[phase*taps+k];
            }
            result[pos*channels+ch]=sum;
        }
    }
    return result;
}

void progress(int pct);
inline float middle(std::array<float,17>& a){
    auto m=a.begin()+8;std::nth_element(a.begin(),m,a.end());return *m;
}
inline Samples spectral(const Samples& input,bool noise,int start=0,int end=0)
{
    constexpr int N=2048,H=512,K=N/2+1;
    const int frames=static_cast<int>(input.size()/2),steps=(frames+N/2-1)/H+1;
    const auto window=hann(N);
    FFT fft(N);
    Samples out(input.size()),norm(frames),profile(K),history(K,1.f);
    std::vector<Samples> neighborhood(17,Samples(K));
    Bins bins[2]={Bins(N),Bins(N)};
    auto analyze=[&](int center,Samples* power){
        for(int ch=0;ch<2;ch++){
            for(int j=0;j<N;++j){
                int pos=center+j-N/2;
                bins[ch][j]={pos>=0&&pos<frames?input[pos*2+ch]*window[j]:0.f,0.f};
            }
            fft.forward(bins[ch].data());
        }
        if(power)for(int k=0;k<K;k++)(*power)[k]=bins[0][k].power()+bins[1][k].power();
    };
    if(noise){
        if(start<0||end>frames||end-start<N||end-start>480000)throw std::runtime_error("noise range");
        Samples p(K);int samples=0;
        for(int i=start+N/2;i<=end-N/2;i+=H){
            analyze(i,&p);
            for(int k=0;k<K;++k)profile[k]+=p[k];
            ++samples;
        }
        if(!samples||*std::max_element(profile.begin(),profile.end())<1.e-10f)throw std::runtime_error("silent noise reference");
        for(auto& value:profile)value/=static_cast<float>(samples);
    }else{
        for(int j=0;j<17;++j)analyze(std::max(0,j-8)*H,&neighborhood[j]);
    }
    for(int t=0;t<steps;++t){
        if(t%12==0)progress(3+94*t/steps);
        int center=t*H;
        if(!noise&&t)analyze(std::min(steps-1,t+8)*H,&neighborhood[(t+16)%17]);
        analyze(center,nullptr);
        for(int k=0;k<K;k++){
            float mask;
            if(noise){
                float p=bins[0][k].power()+bins[1][k].power();
                float retained=std::max(0.f,p-1.6f*profile[k]);
                float gain=retained/(retained+1.6f*profile[k]+1.e-16f);
                mask=history[k]=t==0?gain:history[k]+(gain-history[k])*(gain>history[k]?.87f:.58f);
            }else{
                std::array<float,17> acrossTime,acrossPitch;
                for(int j=0;j<17;++j){
                    acrossTime[j]=neighborhood[j][k];
                    acrossPitch[j]=neighborhood[(t+8)%17][std::clamp(k+j-8,0,K-1)];
                }
                float harmonic=middle(acrossTime),percussive=middle(acrossPitch);
                mask=harmonic/(harmonic+percussive+1.e-16f);
            }
            for(auto& b:bins){
                b[k]=b[k]*mask;
                if(k>0&&k<N/2)b[N-k]=b[k].conj();
            }
        }
        for(auto& b:bins)fft.inverse(b.data());
        for(int j=0;j<N;++j){
            int i=center+j-N/2;if(i<0||i>=frames)continue;
            norm[i]+=window[j]*window[j];
            for(int c=0;c<2;++c)out[2*i+c]+=bins[c][j].x*window[j];
        }
    }
    for(int i=0;i<frames;++i)for(int c=0;c<2;++c)out[2*i+c]/=std::max(1.e-8f,norm[i]);
    return out;
}
}
