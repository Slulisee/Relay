// Voice lab only. The live microphone, caller simulation, short rehearsal
// and timing probes all keep using Voice's bounded real-time pitch reader.
#pragma once
#include <algorithm>
#include <cmath>
#include <cstdio>
#ifdef _MSC_VER
#pragma warning(push,0)
#endif
#include "stretch/signalsmith-stretch.h"
#ifdef _MSC_VER
#pragma warning(pop)
#endif

namespace relay::neural {
class StudioPitch final {
    // A fixed seed keeps comparisons repeatable, including the final flush.
    signalsmith::stretch::SignalsmithStretch<float> pitch{142105L};
    int skip=0;
public:
    void prepare(float semitones){
        pitch.presetDefault(1,48000);
        const float factor=std::exp2(semitones/12.f);
        // Keep the intended pitch in the lower harmonics. Bring the
        // frequency map back to unity for high fricatives. Even at +12 st
        // both segments ascend, with no folding at the crossover.
        pitch.setFreqMap([factor](float freq){
            constexpr float low=1300.f/48000,high=4600.f/48000;
            if(freq<=low)return freq*factor;
            if(freq>=high)return freq;
            return high+(freq-high)*((high-low*factor)/(high-low));
        });

        skip=pitch.inputLatency()+pitch.outputLatency();
    }
    bool write(const float* block,int target,int& written){
        float rendered[256]{};
        const float* in[]={block};float* out[]={rendered};
        pitch.process(in,256,out,256);
        int start=(std::min)(skip,256);
        skip-=start;
        int n=(std::min)(target-written,256-start);
        for(int i=start;i<start+n;i++){
            if(!std::isfinite(rendered[i]))return false;
            rendered[i]=std::clamp(rendered[i],-1.f,1.f);
        }
        if(n>0&&std::fwrite(rendered+start,sizeof(float),std::size_t(n),stdout)!=std::size_t(n))return false;
        written+=n;
        return true;
    }
};
}
