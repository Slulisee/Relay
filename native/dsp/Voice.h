// Relay original voice rack. One owner, one selected microphone, one oscillator clock.
// Constructor allocates the delay stores. All later calls are bounded and non-throwing.
// No Win32 headers, mixer API, IO, thread synchronization, or 3rd party runtime.
#pragma once
#include <array>
#include <cmath>
#include <cstdint>
#include <memory>
#include "Channel.h"

namespace relay {
class Voice final {
    static constexpr float pi = 3.14159265358979323846f;
    static constexpr float tau = 2.0f * pi;
    static float clamp(float x, float lo, float hi) noexcept {
        return x < lo ? lo : x > hi ? hi : x;
    }
    static float clean(float x, float fallback = 0.f) noexcept {
        return std::isfinite(x) ? x : fallback;
    }
    static float flush(float x) noexcept {
        return std::abs(x) < 1.e-25f ? 0.f : x;
    }
    static float lerp(float a, float b, float t) noexcept { return a + t*(b-a); }
    static float smooth(float t) noexcept { return t*t*(3.f-2.f*t); }
    static float bend(float x) noexcept {
        // Odd, bounded and smooth at the origin.
        return x / (1.f + .34f*std::abs(x));
    }

    template<unsigned N>
    struct Ring {
        static_assert((N & (N-1)) == 0);
        std::array<float,N> samples{};
        unsigned at{}, available{};
        void reset() noexcept { at = available = 0; } // Invalidate in O(1).
        void push(float x) noexcept {
            samples[at] = x;
            at = (at+1)&(N-1);
            if (available < N) ++available;
        }
        float get(unsigned d) const noexcept {
            return d < available ? samples[(at-d-1)&(N-1)] : 0.f;
        }
        float frac(float d) const noexcept {
            const unsigned i = unsigned(d);
            return lerp(get(i), get(i+1), d-float(i));
        }
    };
    struct Storage {
        Ring<8192> speech;     // up to 85 ms at 96 kHz
        Ring<8192> reserveVoice;
        Ring<65536> reflections;
        std::array<float,2049> sine{};
        Storage() {
            for (unsigned i=0; i<=2048; ++i) sine[i]=std::sin(float(i)*(tau/2048.f));
        }
    };
    std::unique_ptr<Storage> buffer{std::make_unique<Storage>()};
    // One grain reader plus a short second head during a phase-matched turnaround.
    // Variable splice periods keep a stable pitch on vowels. The bounded search runs
    // only at a wrap, on downsampled windows. The extra history never adds lookahead.
    struct Head {
        float delay{}, next{}, blend{};
        int fadeCount{};
        float shift(const Ring<8192>& src, float ratio, float framesMs) noexcept {
            const float slope = 1.f-ratio;
            if (delay == 0.f) delay=framesMs*15.f;
            const bool rising = slope < 0.f;
            if (!fadeCount && (rising ? delay <= framesMs*8.f : delay >= framesMs*25.f)) {
                const int ref = int(delay+.5f);
                const int step = int(framesMs*.125f+.5f); // approximately 8 kHz
                const int first = int(12.f*framesMs);
                const int last = int(21.f*framesMs);
                float best = 1.e30f;
                int offset = int(17.f*framesMs);
                // A fixed comparison budget also bounds work on complete silence.
                for (int j=first; j<=last; j+=step) {
                    const int trial = ref + (rising?j:-j);
                    float error = 0.f;
                    for (int k=0; k<32; ++k) {
                        const float delta = src.get(unsigned(ref+k*step)) - src.get(unsigned(trial+k*step));
                        error += delta*delta;
                    }
                    if (error < best) { best=error; offset=j; }
                }
                // Refine to a one-sample boundary.
                const int center=offset;
                for (int j=center-step+1; j<center+step; ++j) {
                    const int trial = ref + (rising?j:-j);
                    float error = 0.f;
                    for (int k=0; k<32; ++k) {
                        const float delta = src.get(unsigned(ref+k*step)) - src.get(unsigned(trial+k*step));
                        error += delta*delta;
                    }
                    if (error < best) { best=error; offset=j; }
                }
                next = delay + float(rising ? offset : -offset);
                fadeCount = int(4.f * framesMs);
                blend = 0.f;
            }
            float sample = src.frac(delay);
            delay += slope;
            if (fadeCount) {
                sample = lerp(sample,src.frac(next),smooth(blend));
                next += slope;
                if (--fadeCount==0) delay=next;
                else blend += 1.f/float(int(4.f*framesMs));
            }
            return sample;
        }
    };

    struct Filter {
        float z1{},z2{},b0{1},b1{},b2{},a1{},a2{};
        enum Kind { Low, High, Peak, Notch };
        void configure(float sampleRate,Kind kind,float hz,float q=.7071068f,float peakDb=0) noexcept {
            const float w = tau*clamp(hz,10.f,sampleRate*.42f)/sampleRate;
            const float c = std::cos(w);
            const float a = std::sin(w)/(2.f*q);
            const float g = std::pow(10.f,peakDb/40.f);
            const float inverse = 1.f/(1.f+(kind==Peak?a/g:a));
            a1=-2.f*c*inverse;
            a2=(1.f-(kind==Peak?a/g:a))*inverse;
            if (kind==Peak || kind==Notch) {
                b0=(1.f+(kind==Peak?a*g:0.f))*inverse;
                b2=(1.f-(kind==Peak?a*g:0.f))*inverse;
                b1=a1;
            } else {
                b0=b2=(kind==Low?1.f-c:1.f+c)*.5f*inverse;
                b1=(kind==Low?2.f:-2.f)*b0;
            }
            z1=z2=0.f;
        }
        float tick(float x) noexcept {
            const float y = b0*x+z1;
            z1 = flush(b1*x-a1*y+z2);
            z2 = flush(b2*x-a2*y);
            return y;
        }
    };
    struct Pole {
        float last{};
        float tick(float x,float coeff) noexcept { return last=flush(lerp(last,x,coeff)); }
    };
    struct Settings {
        int id{};
        float amount{1.f}, pitch{}, tone{.5f}, room{.5f};
    };
    struct Rack {
        Filter highpass,lowpass,presence;
        Head main,lowHarmony,highHarmony;
        Pole envelope,bottom,split,ssl,damp,motion,slow,noiseHp;
        float osc{},osc2{},hold{},drop{1.f},squelch{};
        int counter{},blank{},clock{},quiet{},carrierGap{},attack{};
        uint32_t noise{0x9E3779B9u};
        float random() noexcept {
            noise ^= noise<<13;
            noise ^= noise>>17;
            noise ^= noise<<5;
            return float(noise>>8)*(1.f/8388608.f)-1.f;
        }
    } rack;
    Settings active,target;
    neural::Client neuralColor;
    bool lockNeural{true},studio{};
    float formant{};
    float sr{48000.f},framesMs{48.f};
    float ramp{},fast{},release{},snap{},bass{},treble{},dark{},air{};
    float envGate{1.f},fadeStep{},ratio{1.f},ratioGoal{1.f};
    bool pitched{},pitchGoal{},started{};
    enum class Phase { Steady,FadeOut,FadeIn };
    Phase phase{Phase::Steady};
    float coeff(float hz) const noexcept { return 1.f-std::exp(-tau*hz/sr); }
    float oscillate(float& pos,float hz) const noexcept {
        pos += hz*(2048.f/sr);
        if (pos>=2048.f) pos-=2048.f;
        const unsigned p=unsigned(pos);
        return lerp(buffer->sine[p],buffer->sine[p+1],pos-float(p));
    }
    void install(bool keepPause=false) noexcept {
        if(!keepPause)neuralColor.reset();
        rack=Rack{};
        rack.quiet=rack.carrierGap=int(framesMs*40.f);
        buffer->speech.reset();
        buffer->reserveVoice.reset();
        buffer->reflections.reset();
        active=target;
        pitched=pitchGoal;
        ratio=ratioGoal;
        float hp=55.f,lp=16000.f,pk=1400.f,db=0.f,q=.8f;
        switch(active.id) {
        case 1: hp=320; lp=3400; pk=1600; db=3; break;
        case 2: hp=220; lp=5000; pk=900; q=2.8f; db=5; break;
        case 3: hp=75; pk=3400; db=2.6f; break;
        case 4: hp=140; lp=5000; pk=1200; db=2; break;
        case 5: hp=330; lp=3100; pk=2100; db=3; break;
        case 6: hp=80; lp=3000; pk=510; db=3; break;
        case 7: hp=44; lp=8600; pk=240; db=2; break;
        case 8: hp=112; lp=12800; pk=2600; db=2; break;
        case 9: hp=70; lp=11500; break;
        case 10: hp=145; lp=7400; pk=2200; db=4; break;
        case 11: hp=50; lp=9300; pk=330; db=3; break;
        case 12: hp=220; lp=4300; pk=800; db=4; break;
        case 13: hp=90; lp=12500; break;
        case 14: hp=80; lp=11000; pk=2200; db=1.5f; break;
        case 15: hp=80; lp=9200; break;
        case 16: hp=160; lp=1800; pk=590; db=6; q=4; break;
        case 17: hp=85; lp=9100; break;
        case 18: hp=160; lp=4700; pk=380; db=3; break;
        case 19: hp=150; lp=5800; break;
        case 20: hp=70; lp=12400; break;
        case 21: case 22: case 23: case 24:
            hp=320; lp=3400; pk=1600; db=3; break;
        default: break;
        }
        rack.highpass.configure(sr,Filter::High,hp);
        rack.lowpass.configure(sr,Filter::Low,lp);
        rack.presence.configure(sr,Filter::Peak,pk,q,db);
    }
    float tap(float ms) const noexcept {
        return buffer->reflections.frac(framesMs*ms-1.f);
    }
    float quantize(float x,int holdSamples,float levels) noexcept {
        if(rack.clock<=0) {
            rack.clock=holdSamples;
            rack.hold=std::round(x*levels)/levels;
        }
        --rack.clock;
        return rack.hold;
    }
    // A slow carrier can pass near zero exactly as speech returns. Keep
    // 6 ms of the filtered attack, then blend back over 4 ms. Oscillator
    // phase and sustain stay intact. The detector follows the shifted signal.
    float attackGain(float sample,float modulated) noexcept {
        const int quiet=int(framesMs*40.f);
        if(std::abs(sample)<=.001f){
            if(rack.carrierGap<quiet)++rack.carrierGap;
        }else{
            if(rack.carrierGap>=quiet)rack.attack=int(framesMs*10.f);
            rack.carrierGap=0;
        }
        if(!rack.attack)return modulated;
        const float weight=clamp(float(rack.attack)*fadeStep,0.f,1.f);
        --rack.attack;
        return lerp(modulated,1.f,smooth(weight));
    }
    float compress(float x,float level,float threshold,float strength,float makeup) const noexcept {
        if (level <= threshold) return x*makeup;
        return x*makeup*(1.f-strength+strength*threshold/level);
    }
    float render(float mono) noexcept {
        // Zero pitch and zero wet amount share the exact dry pass-through path.
        if ((active.amount==0.f && active.id<21) || (active.id==0 && !pitched)) return mono;
        const auto id=active.id;
        const float tone=active.tone,room=active.room;
        const float dry=clamp(mono,-4.f,4.f);
        auto& m=rack;
        auto& s=buffer->speech;
        s.push(dry);
        // A downward splice skips a short part of the source. When both
        // grain readers have been silent for 40 ms, put the next attack in
        // the middle of a grain instead of skipping a leading consonant.
        // Live neural colors use the same pitch reader as the offline preview.
        // Anchor before enqueuing their source so the model sees the attack.
        if(pitched){
            const int gap=int(framesMs*40.f);
            if(std::abs(dry)<=.0001f){
                if(m.quiet<gap)++m.quiet;
            }else{
                if(m.quiet>=gap&&ratio<1.f){
                    m.main=Head{};
                    // The read cursor advances by ratio samples per sample.
                    m.main.delay=15.f*framesMs*ratio;
                }
                m.quiet=0;
            }
        }
        float base=pitched ? m.main.shift(s,ratio,framesMs) : dry;
        if (id>=21) {
            float fallback=0;
            if(!lockNeural) {
                buffer->reserveVoice.push(base);
                const float aligned=buffer->reserveVoice.get(neuralColor.delayFrames());
                fallback=bend(1.6f*m.presence.tick(m.lowpass.tick(m.highpass.tick(aligned))));
            }
            return neuralColor.tick(base,int(sr),id-21,active.amount,active.tone,active.room,fallback,lockNeural,
                                    studio,formant-active.pitch);
        }
        if (id==0) return base;
        float x=m.presence.tick(m.lowpass.tick(m.highpass.tick(base)));
        const float level=m.envelope.tick(std::abs(x),std::abs(x)>m.envelope.last?fast:release);
        const float low=m.bottom.tick(x,bass);
        const float top=x-m.split.tick(x,treble);
        const float sibilance=m.ssl.tick(std::abs(top),fast);
        const float sDeess=1.f-clamp((sibilance-level*.43f)*8.f,0.f,.85f);
        const float highColor=(tone-.5f)*1.25f;
        x = x + highColor*(top-.65f*low);
        float echo=0.f,feed=0.f;
        switch(id) {
        case 1: { // Dispatch. Squelch is short and only follows transmitted energy.
            m.squelch=lerp(m.squelch,level>.010f?1.f:0.f,snap);
            const float drive=1.5f+tone;
            x=compress(x,level,.10f,.75f,1.30f);
            x=bend(x*drive)*(.82f/drive+.35f)*
                (.82f+.18f*m.squelch);
            echo=.075f*room*tap(13.f);
            break;
        }
        case 2:
            x=bend(1.35f*x)*.78f;
            echo=.252f*room*tap(32.f);
            break;
        case 3:
            x=compress(x-(1.f-sDeess)*top,level,.14f,.5f,1.12f);
            x=bend(1.1f*x)*.94f;
            break;
        case 4: {
            const float carrier=oscillate(m.osc,20.f+44.f*tone);
            x=quantize(x*attackGain(base,.53f+.95f*carrier),1,512.f-360.f*room);
            break;
        }
        case 5: {
            if (--m.counter<=0) {
                m.counter=int(framesMs*(265.f+105.f*m.random()));
                m.blank=int(framesMs*(30.f+15.f*m.random()));
            }
            if(m.blank>0) --m.blank;
            m.drop=lerp(m.drop,m.blank>0 ? .045f : 1.f,snap);
            x=quantize(x,1+int(framesMs*(.28f-.20f*tone)),128.f)*m.drop;
            break;
        }
        case 6: {
            const float wave=oscillate(m.osc,.32f+tone*.55f);
            x=m.motion.tick(x,dark*(.78f+.37f*wave));
            echo=room*(.48f*tap(18.f+3.1f*wave)+.29f*tap(43.f));
            feed=.23f*echo;
            break;
        }
        case 7:
            x=bend(1.15f*(x+.27f*low))*.85f;
            echo=room*(.24f*tap(38.f)+.17f*tap(77.f));
            break;
        case 8:
            x=x+.18f*top-(1.f-sDeess)*top;
            echo=.105f*room*tap(26.f);
            break;
        case 9: {
            const float a=m.lowHarmony.shift(s,.6674199f,framesMs);
            const float b=m.highHarmony.shift(s,1.3348399f,framesMs);
            if (!pitched) {
                base=s.frac(framesMs*15.f);
                // Color the delayed lead itself. Reusing the earlier x here
                // would introduce undelayed dry speech ahead of the harmony.
                const float body=m.motion.tick(base,air);
                x=.86f*base+.14f*body;
                x+=highColor*((base-body)-.65f*m.slow.tick(base,bass));
            }
            x=.86f*(x+(.115f+.125f*room)*(a+b));
            echo=.17f*room*tap(52.f);
            break;
        }
        case 10: {
            const float breath=m.random()*level;
            x=.84f*x+.48f*top+.19f*(breath-m.noiseHp.tick(breath,air));
            const float tail=m.damp.tick(.7f*tap(110.f)+.3f*tap(167.f),dark);
            feed=tail*(.30f+.48f*room);
            echo=tail*room*.92f/(1.f+level*5.f);
            break;
        }
        case 11:
            x=.95f*bend(x+.20f*low-.22f*top);
            echo=.14f*room*tap(20.f);
            break;
        case 12: {
            const float c=oscillate(m.osc,75.f+85.f*tone);
            x=quantize(bend(x*1.35f)*(.75f+.45f*c),int(1.f+sr/11000.f),64.f);
            echo=room*.36f*tap(58.f);
            break;
        }
        case 13:
            x=.84f*x;
            echo=(.20f+.26f*room)*tap(16.f+3.5f*oscillate(m.osc,.85f));
            break;
        case 14: {
            const float swirl=oscillate(m.osc,.11f+tone*.37f);
            echo=.57f*tap(4.5f+3.7f*swirl);
            feed=echo*(.23f+.45f*room);
            x*=.75f;
            break;
        }
        case 15: {
            const float early=.31f*tap(29.f)+.29f*tap(43.f)+.22f*tap(71.f)+.18f*tap(97.f);
            const float late=.47f*tap(139.f)+.31f*tap(191.f)+.22f*tap(267.f);
            feed=m.damp.tick(.38f*early+.62f*late,dark)*(.52f+.37f*room);
            echo=(early*.6f+late*.69f)*room;
            break;
        }
        case 16:
            x=bend(x*attackGain(base,.80f+.28f*oscillate(m.osc,8.f+tone*8.f)));
            echo=.49f*room*tap(184.f);
            feed=.36f*echo;
            break;
        case 17:
            x*=attackGain(base,.68f+(.19f+.47f*room)*oscillate(m.osc,2.f+tone*13.f));
            break;
        case 18:
            echo=room*(.51f*tap(41.f)+.32f*tap(68.f)+.25f*tap(93.f));
            feed=.57f*m.damp.tick(echo,dark);
            break;
        case 19:
            x=quantize(x,int(1.f+framesMs*(.06f+.32f*(1.f-tone))),32.f+224.f*room);
            break;
        case 20: {
            const float delay=110.f+300.f*tone;
            const float repeat=m.damp.tick(tap(delay),air);
            echo=room*.93f*repeat;
            feed=(.28f+.47f*room)*repeat;
            break;
        }
        default: break;
        }
        buffer->reflections.push(flush(clamp(x+feed,-2.f,2.f)));
        // A pitch edit has a single timebase. Never mix in undelayed dry speech.
        const float output=lerp(base,x+echo,active.amount);
        return clamp(flush(clean(output)),-1.f,1.f);
    }
public:
    static constexpr int dspCount = 21;
    static constexpr int presetCount = 25;
    Voice() { prepare(48000); }
    void setStudio(bool enabled,float semitones) noexcept {
        studio=enabled;
        formant=clamp(clean(semitones),-6.f,6.f);
    }
    bool neuralPaused() const noexcept {return neuralColor.stalled();}
    bool neuralResetNeeded() const noexcept {return neuralPaused()||neuralColor.retired();}
    void setNeuralLock(bool lock) noexcept {
        if(lockNeural==lock)return;
        lockNeural=lock;
        // An explicit switch to fallback after loss starts with fresh pitch
        // and filter history. Preserve the pause until a deliberate retry.
        if(neuralPaused())install(true);
        else buffer->reserveVoice.reset();
    }
    void prepare(int sampleRate) noexcept {
        sr=float(sampleRate>=32000 && sampleRate<=96000 ? sampleRate:48000);
        framesMs=sr*.001f;
        ramp=1.f/(framesMs*10.f);
        fast=1.f-std::exp(-1.f/(framesMs*2.f));
        release=1.f-std::exp(-1.f/(framesMs*88.f));
        snap=1.f-std::exp(-1.f/(framesMs*.7f));
        bass=coeff(310.f);
        treble=coeff(4150.f);
        dark=coeff(1500.f);
        air=coeff(2900.f);
        fadeStep=1.f/(framesMs*4.f);
        reset();
    }
    // Clear all speech, oscillator, detector, and feedback history without clearing
    // the entire delay stores. Retain the requested settings for the next block.
    void reset() noexcept {
        started=false;
        phase=Phase::Steady;
        envGate=1.f;
        install();
    }
    void set(int presetId,float amount,float pitchSemitones,float tone,float room,bool select=true) noexcept {
        if (presetId<0 || presetId>=presetCount) presetId=0;
        amount=clamp(clean(amount),0.f,1.f);
        pitchSemitones=clamp(clean(pitchSemitones),-12.f,12.f);
        tone=clamp(clean(tone,.5f),0.f,1.f);
        room=clamp(clean(room,.5f),0.f,1.f);
        const bool reload=select&&(neuralResetNeeded() || (presetId==24&&neuralColor.changed()));
        if (presetId==target.id && amount==target.amount && pitchSemitones==target.pitch &&
            tone==target.tone && room==target.room && !reload) return;
        target={presetId,amount,pitchSemitones,tone,room};
        float shift=pitchSemitones;
        if (presetId==7) shift-=4.f;
        if (presetId==8) shift+=5.f;
        if (presetId==12) shift+=7.f;
        if (presetId==11) shift-=1.5f;
        shift=clamp(shift*amount,-16.f,17.f);
        pitchGoal=std::abs(shift)>.015f;
        ratioGoal=pitchGoal?std::exp2(shift/12.f):1.f;
        if (!started || (presetId>=21 && (active.id!=presetId || reload))) {
            install();
            phase=Phase::Steady; envGate=1.f;
            return;
        }
        if (target.id!=active.id || pitchGoal!=pitched ||
            (target.id==9 && (target.amount==0.f)!=(active.amount==0.f))) {
            phase=Phase::FadeOut;
        }
    }
    float process(float mono) noexcept {
        started=true;
        if (phase==Phase::FadeOut) {
            envGate-=fadeStep;
            if (envGate<=0.f) {
                // A zero/nonzero pitch transition rebuilds DSP history. The
                // worker can have paused during this fade. Only a deliberate
                // selection may clear that latch, including for the same ID.
                install(active.id==target.id&&neuralColor.stalled());
                phase=Phase::FadeIn; envGate=0.f;
            }
        } else if (phase==Phase::FadeIn) {
            envGate+=fadeStep;
            if (envGate>=1.f) { envGate=1.f; phase=Phase::Steady; }
        } else {
            auto follow=[this](float& x,float t) noexcept {
                if (x==t) return;
                const float delta=t-x;
                x=std::abs(delta)<.00001f?t:x+ramp*delta;
            };
            const bool fadingToDry=target.amount==0.f && active.amount>0.f;
            follow(active.amount,target.amount);
            follow(active.pitch,target.pitch);
            // A bypass skips filter and delay updates. Invalidate once at the
            // dry boundary so old speech cannot resume when Amount rises again.
            if(fadingToDry && active.amount==0.f && active.id>0 && active.id<21)
                install();
            follow(active.tone,target.tone);
            follow(active.room,target.room);
            follow(ratio,ratioGoal);
        }
        return envGate*render(clean(mono));
    }
};
} // namespace relay
