#pragma once
#include <algorithm>
#include <array>
#include <charconv>
#include <cmath>
#include <cstdint>
#include <memory>
#include <string_view>

namespace relay {
// A patch is a permutation of this list with one mandatory source marker.
// The wire form carries ordinary units. Only prepared coefficients are queued.
struct RackSettings {
    enum Id { Source, HighPass, Expand, Compress, DeEss, Bell, Drive, Modulate,
              Chorus, Echo, Space, Trim, Notch, Crush, Excite, LowPass, Count };
    struct Step {
        uint8_t id=0,mode=0;
        std::array<float,3> c{};
        bool operator==(const Step&) const noexcept=default;
    };
    std::array<Step,Count> steps{};
    int count=0,rate=0;
    bool operator==(const RackSettings&) const noexcept=default;
    static bool decode(std::string_view text,int sr,RackSettings& result) noexcept {
        if(text=="-"){result={};return true;}
        if((sr!=44100&&sr!=48000&&sr!=96000)||text.size()>768||!text.starts_with("1,"))return false;
        text.remove_prefix(2);
        constexpr int limits[Count][6]={
            {0,0,0,0,0,0},{30,420,0,0,0,0},{-70,-20,-36,-3,50,500},
            {-45,-3,2,12,-6,9},{3500,9000,-52,-9,1,16},{90,10000,-12,12,4,70},
            {0,28,1,100,-50,50},{1,150,1,100,0,100},{1,28,1,100,1,100},
            {20,450,0,75,1,75},{5,93,800,7500,1,75},{-18,9,0,0,0,0},
            {40,3800,5,250,0,0},{3,16,1,16,1,100},{1000,8500,0,24,1,100},
            {1200,16000,0,0,0,0}
        };
        auto read=[&](int& value,bool last=false){
            if(text.empty())return false;
            auto end=text.data()+text.size();
            auto [p,ec]=std::from_chars(text.data(),end,value);
            if(ec!=std::errc{})return false;
            if(last)return p==end;
            if(p==end||*p!=',')return false;
            text.remove_prefix(size_t(p-text.data()+1));return true;
        };
        auto gain=[](float dB){return std::pow(10.f,dB*.05f);};
        auto cut=[&](float hz){return std::tan(3.141592654f*hz/sr);};
        auto pole=[&](float hz){return 1.f-std::exp(-6.283185307f*hz/sr);};
        RackSettings patch;patch.rate=sr;
        unsigned seen=0;
        for(int i=0;i<Count;i++){
            int id,mode,v[3];
            if(!read(id)||id<0||id>=Count||(seen&(1u<<id)))return false;
            seen|=1u<<id;
            if(!read(mode)||mode<0||mode>2||(id==Source&&mode!=1))return false;
            for(int j=0;j<3;j++)
                if(!read(v[j],i==Count-1&&j==2)||v[j]<limits[id][2*j]||v[j]>limits[id][2*j+1])return false;
            if(!mode)continue;
            auto& step=patch.steps[patch.count++];
            step.id=uint8_t(id);step.mode=uint8_t(mode);
            float a=float(v[0]),b=float(v[1]),c=float(v[2]);
            switch(id){
            case HighPass:case LowPass: step.c={cut(a),1.41421356f,0};break;
            case Expand:step.c={gain(a),gain(b),1.f-std::exp(-1000.f/(c*sr))};break;
            case Compress:step.c={gain(a),1.f-1.f/b,gain(c)};break;
            case DeEss:step.c={pole(a),gain(b),1.f-gain(-c)};break;
            case Bell:{float A=gain(b*.5f);step.c={cut(a),10.f/(c*A),A*A-1.f};break;}
            case Drive:step.c={gain(a),b*.01f,c*.01f};break;
            case Modulate:step.c={a/sr,b*.01f,c*.01f};break;
            case Chorus:step.c={a*sr*.001f,b*.01f,c*.1f/sr};break;
            case Echo:step.c={a*sr*.001f,b*.01f,c*.01f};break;
            case Space:step.c={a*.01f,pole(b),c*.01f};break;
            case Trim:step.c={gain(a),0,0};break;
            case Notch:step.c={cut(a),10.f/b,0};break;
            case Crush:step.c={std::exp2(a-1.f),b,c*.01f};break;
            case Excite:step.c={pole(a),gain(b),c*.01f};break;
            default:break;
            }
        }
        result=patch;return true;
    }
};

class VoiceRack {
    using R=RackSettings;
    template<unsigned N> struct Line {
        static_assert((N&(N-1))==0);
        float samples[N]{};
        unsigned position=0,valid=0;
        void reset() noexcept {position=valid=0;}
        void push(float x) noexcept {
            samples[position]=std::clamp(x,-8.f,8.f);
            position=(position+1)&(N-1);if(valid<N)++valid;
        }
        float read(unsigned n) const noexcept {
            return n<=valid?samples[(position-n)&(N-1)]:0.f;
        }
        float interp(float n) const noexcept {
            unsigned k=unsigned(n);float x=read(k);return x+(read(k+1)-x)*(n-k);
        }
    };
    struct Delays {
        Line<4096> chorus;
        Line<65536> echo;
        Line<16384> space;
        void reset() noexcept {chorus.reset();echo.reset();space.reset();}
    };
    // Exactly one allocation during mixer construction. No buffer clears on mute.
    std::unique_ptr<Delays> delays=std::make_unique<Delays>();
    struct Memory {
        float z1=0,z2=0,env=0,gain=1,osc=0;
        float before=0,after=0,match=1,goal=1,bypass=0;
        unsigned counter=0;
        float follow(float v,float attack,float release) noexcept {
            env+=(v-env)*(v>env?attack:release);return env;
        }
        float lfo(float inc) noexcept {
            osc+=inc;if(osc>=1.f)osc-=1.f;
            const float p=4.f*std::abs(osc-.5f)-1.f;
            return p*(1.5f-.5f*p*p);
        }
    };
    std::array<Memory,R::Count> memory{};
    R active{},target{};
    float attack=0,release=0,quick=0,average=0,ramp=0,fadeStep=0,level=1;
    int settling=0;
    bool fading=false;
    uint32_t clock=0;
    std::array<unsigned,5> roomTaps{};
    static float guard(float x) noexcept {return std::isfinite(x)?std::clamp(x,-8.f,8.f):0.f;}
    static float saturate(float x) noexcept {return x/(1.f+std::abs(x));}
    void start() noexcept {
        active=target;memory={};delays->reset();clock=0;settling=0;fading=false;
        for(int i=0;i<active.count;i++)memory[i].bypass=active.steps[i].mode==2?1.f:0.f;
    }
    float tick(const R::Step& s,Memory& m,float x) noexcept {
        const auto [a,b,c]=s.c;
        switch(s.id){
        case R::HighPass:case R::LowPass:case R::Bell:case R::Notch:{
            // Topology-preserving state variable filter, stable when swept.
            float band=(m.z1+a*(x-m.z2))/(1.f+a*(a+b));
            float low=m.z2+a*band;
            m.z1=2.f*band-m.z1;m.z2=2.f*low-m.z2;
            if(s.id==R::HighPass)return x-b*band-low;
            if(s.id==R::LowPass)return low;
            return s.id==R::Notch?x-b*band:x+b*c*band;
        }
        case R::Expand:{
            float blend=std::min(1.f,m.follow(std::abs(x),quick,c)/a);
            blend*=blend*(3.f-2.f*blend);
            return x*(b+(1.f-b)*blend);
        }
        case R::Compress:{
            float env=m.follow(std::abs(x),attack,release);
            if(!(clock&7))m.z1=env>a?std::pow(a/env,b):1.f;
            m.gain+=quick*(m.z1-m.gain);
            return x*m.gain*c;
        }
        case R::DeEss:{
            m.z1+=a*(x-m.z1);float high=x-m.z1;
            float env=m.follow(std::abs(high),quick,release);
            m.z2+=quick*(std::abs(x)-m.z2);
            float threshold=std::max(b,m.z2*.22f);
            float amount=env>threshold?1.f-threshold/env:0.f;
            return x-high*c*amount;
        }
        case R::Drive:{
            float y=(saturate(x*a+c)-saturate(c))/std::sqrt(a);
            m.z1+=average*(y-m.z1);
            return x+b*(y-m.z1-x);
        }
        case R::Modulate:{
            float carrier=m.lfo(a);
            float mod=(1.f-c)*.5f+(.5f+c*.5f)*carrier;
            return x*(1.f+b*(mod-1.f));
        }
        case R::Chorus:{
            float delayed=delays->chorus.interp(a*(1.f+.25f*m.lfo(c)));
            delays->chorus.push(x);return x+b*.5f*(delayed-x);
        }
        case R::Echo:{
            float tap=delays->echo.interp(a);
            m.z1+=.35f*(tap-m.z1);delays->echo.push(x+b*m.z1);
            return x+c*tap;
        }
        case R::Space:{
            auto& line=delays->space;
            float early=.5f*line.read(roomTaps[0])+.3f*line.read(roomTaps[1])+.2f*line.read(roomTaps[2]);
            float late=.57f*line.read(roomTaps[3])+.43f*line.read(roomTaps[4]);
            m.z1+=b*(.46f*early+.54f*late-m.z1);
            line.push(x+m.z1*a);return x+c*(.65f*early+.52f*late);
        }
        case R::Trim:return x*a;
        case R::Crush:{
            if(!m.counter){m.z1=std::round(x*a)/a;m.counter=unsigned(b);}
            if(m.counter)--m.counter;
            return x+c*(m.z1-x);
        }
        case R::Excite:{
            m.z1+=a*(x-m.z1);return x+c*.45f*saturate(b*(x-m.z1));
        }
        default:return x;
        }
    }
public:
    void reset() noexcept {target={};start();level=1.f;}
    void set(const R& patch,int rate,bool fresh) noexcept {
        if(!fresh&&target==patch)return;
        if(fresh){
            float sr=float(rate);
            auto lag=[&](float ms){return 1.f-std::exp(-1000.f/(ms*sr));};
            quick=lag(1);attack=lag(6);release=lag(95);average=lag(240);
            ramp=100.f/sr;fadeStep=200.f/sr;
            for(int i=0;i<5;i++){
                constexpr float taps[]={.0137f,.0239f,.0413f,.0731f,.1093f};
                roomTaps[i]=unsigned(sr*taps[i]);
            }
        }
        target=patch.rate==rate?patch:R{};
        if(fresh){start();level=1.f;return;}
        fading=active.count!=target.count;
        for(int i=0;!fading&&i<active.count;i++)fading=active.steps[i].id!=target.steps[i].id;
        settling=fading?0:rate/100;
    }
    bool running()const noexcept {return active.count||fading||level<1.f;}
    template<class Source> float process(float x,Source&& source,bool locked=false) noexcept {
        if(fading){
            level=std::max(0.f,level-fadeStep);
            if(!level)start();
        }else if(level<1.f)level=std::min(1.f,level+fadeStep);
        x=guard(x);
        if(!active.count)return level*guard(source(x));
        bool silent=false;
        for(int i=0;i<active.count;i++){
            auto& s=active.steps[i];
            if(s.id==R::Source){x=guard(source(x));silent=locked&&x==0.f;continue;}
            if(settling){
                auto& dest=target.steps[i];s.mode=dest.mode;
                for(int j=0;j<3;j++)s.c[j]+=(dest.c[j]-s.c[j])/settling;
            }
            auto& m=memory[i];
            float y=guard(tick(s,m,x));
            // Track both paths even while bypassed. Quiet gaps cannot teach gain.
            m.before+=average*(x*x-m.before);m.after+=average*(y*y-m.after);
            if(!(clock&63)&&m.before>1e-5f&&m.after>1e-7f)
                m.goal=std::clamp(std::sqrt(m.after/m.before),.3548134f,2.818383f);
            m.match+=attack*(m.goal-m.match);
            if(s.mode==2)m.bypass=std::min(1.f,m.bypass+ramp);
            else if(m.bypass>0)m.bypass=std::max(0.f,m.bypass-ramp);
            x=m.bypass>0?guard(y+m.bypass*(x*m.match-y)):y;
        }
        if(settling)--settling;
        ++clock;return silent?0.f:x*level;
    }
};
}
