// Deliberately tiny combined-controller VST3. Built only for tests into build/vst.
#include <windows.h>
#include "pluginterfaces/vst/ivstaudioprocessor.h"
#include "pluginterfaces/vst/ivsteditcontroller.h"
#include "pluginterfaces/vst/ivstparameterchanges.h"
#include <limits>
#include <cstring>

using namespace Steinberg;
using namespace Steinberg::Vst;
static constexpr TUID cid=INLINE_UID(0x9c35949a,0x23154d80,0x8233b4cc,0xf5eb75f2);
static bool same(const char* a,const char* b){return memcmp(a,b,16)==0;}
static bool mode(const char* s){
    char flag[64]{};
    return GetEnvironmentVariableA("RELAY_VST_FIXTURE",flag,64)>0&&!strcmp(s,flag);
}
struct Effect final:IComponent,IAudioProcessor,IEditController {
    float history[2][17]{};
    int pos=0;
    float gain=.5f;
    bool running=false,active=false;
    tresult PLUGIN_API queryInterface(const TUID id,void** out) override {
        if(same(id,IComponent_iid)||same(id,FUnknown_iid))*out=static_cast<IComponent*>(this);
        else if(same(id,IAudioProcessor_iid))*out=static_cast<IAudioProcessor*>(this);
        else if(same(id,IEditController_iid))*out=static_cast<IEditController*>(this);
        else{*out=nullptr;return kNoInterface;}
        addRef();return kResultOk;
    }
    uint32 PLUGIN_API addRef() override{return 1;}
    uint32 PLUGIN_API release() override{return 1;}
    tresult PLUGIN_API initialize(FUnknown* host) override{return host?kResultOk:kResultFalse;}
    tresult PLUGIN_API terminate() override{return kResultOk;}
    tresult PLUGIN_API getControllerClassId(TUID) override{return kResultFalse;}
    tresult PLUGIN_API setIoMode(IoMode) override{return kResultOk;}
    int32 PLUGIN_API getBusCount(MediaType type,BusDirection) override{return type==kAudio?1:0;}
    tresult PLUGIN_API getBusInfo(MediaType,BusDirection,int32,BusInfo& b) override{b.channelCount=mode("mono")?1:2;return kResultOk;}
    tresult PLUGIN_API getRoutingInfo(RoutingInfo&,RoutingInfo&) override{return kNotImplemented;}
    tresult PLUGIN_API activateBus(MediaType,BusDirection,int32,TBool) override{return kResultOk;}
    tresult PLUGIN_API setActive(TBool value) override{active=!!value;return kResultOk;}
    tresult PLUGIN_API setState(IBStream*) override{return kNotImplemented;}
    tresult PLUGIN_API getState(IBStream*) override{return kNotImplemented;}
    tresult PLUGIN_API setBusArrangements(SpeakerArrangement*,int32,SpeakerArrangement*,int32) override{return kResultOk;}
    tresult PLUGIN_API getBusArrangement(BusDirection,int32,SpeakerArrangement& a) override{a=SpeakerArr::kStereo;return kResultOk;}
    tresult PLUGIN_API canProcessSampleSize(int32 s) override{return s==kSample32?kResultOk:kResultFalse;}
    uint32 PLUGIN_API getLatencySamples() override{return running&&mode("latency")?22:17;}
    tresult PLUGIN_API setupProcessing(ProcessSetup& s) override{
        return s.processMode==kOffline&&s.sampleRate==48000&&s.symbolicSampleSize==kSample32?kResultOk:kResultFalse;
    }
    tresult PLUGIN_API setProcessing(TBool b) override{running=!!b;return kResultOk;}
    uint32 PLUGIN_API getTailSamples() override{return 0;}
    tresult PLUGIN_API process(ProcessData& d) override{
        if(!active||!running||d.processMode!=kOffline||d.numInputs!=1||d.numOutputs!=1)return kResultFalse;
        if(mode("crash"))RaiseException(0xe00100a1,EXCEPTION_NONCONTINUABLE,0,nullptr);
        if(mode("hang"))Sleep(30000);
        if(d.inputParameterChanges&&d.inputParameterChanges->getParameterCount()){
            auto q=d.inputParameterChanges->getParameterData(0);
            int32 offset=-1;ParamValue v=0;
            if(!q||q->getParameterId()!=101||q->getPoint(0,offset,v)!=kResultOk||offset!=0)return kResultFalse;
            gain=float(v);
        }
        for(int i=0;i<d.numSamples;i++){
            for(int c=0;c<2;c++){
                d.outputs[0].channelBuffers32[c][i]=history[c][pos]*gain;
                history[c][pos]=d.inputs[0].channelBuffers32[c][i];
            }
            pos=(pos+1)%17;
        }
        if(mode("nan"))d.outputs[0].channelBuffers32[0][d.numSamples-1]=std::numeric_limits<float>::quiet_NaN();
        return kResultOk;
    }
    tresult PLUGIN_API setComponentState(IBStream*) override{return kNotImplemented;}
    int32 PLUGIN_API getParameterCount() override{return 1;}
    tresult PLUGIN_API getParameterInfo(int32 i,ParameterInfo& p) override{
        if(i)return kResultFalse;
        p.id=101;p.flags=ParameterInfo::kCanAutomate;p.defaultNormalizedValue=.5;
        memcpy(p.title,u"Level",sizeof(u"Level"));
        return kResultOk;
    }
    tresult PLUGIN_API getParamStringByValue(ParamID,ParamValue,String128) override{return kNotImplemented;}
    tresult PLUGIN_API getParamValueByString(ParamID,TChar*,ParamValue&) override{return kNotImplemented;}
    ParamValue PLUGIN_API normalizedParamToPlain(ParamID,ParamValue v) override{return v;}
    ParamValue PLUGIN_API plainParamToNormalized(ParamID,ParamValue v) override{return v;}
    ParamValue PLUGIN_API getParamNormalized(ParamID) override{return .5;}
    tresult PLUGIN_API setParamNormalized(ParamID,ParamValue) override{return kResultOk;}
    tresult PLUGIN_API setComponentHandler(IComponentHandler*) override{return kResultOk;}
    IPlugView* PLUGIN_API createView(FIDString) override{return nullptr;}
};
struct Factory final:IPluginFactory {
    Effect effect;
    tresult PLUGIN_API queryInterface(const TUID id,void** out) override{
        if(!same(id,IPluginFactory_iid)&&!same(id,FUnknown_iid)){*out=nullptr;return kNoInterface;}
        *out=this;return kResultOk;
    }
    uint32 PLUGIN_API addRef() override{return 1;}
    uint32 PLUGIN_API release() override{return 1;}
    tresult PLUGIN_API getFactoryInfo(PFactoryInfo*) override{return kNotImplemented;}
    int32 PLUGIN_API countClasses() override{return 1;}
    tresult PLUGIN_API getClassInfo(int32 n,PClassInfo* info) override{
        if(n)return kInvalidArgument;
        *info=PClassInfo(cid,1,kVstAudioEffectClass,"Relay Test Gain");
        return kResultOk;
    }
    tresult PLUGIN_API createInstance(FIDString c,FIDString id,void** obj) override{
        return same(c,cid)?effect.queryInterface(id,obj):kNoInterface;
    }
};
extern "C" __declspec(dllexport) bool PLUGIN_API InitDll(){return true;}
extern "C" __declspec(dllexport) bool PLUGIN_API ExitDll(){return true;}
extern "C" __declspec(dllexport) IPluginFactory* PLUGIN_API GetPluginFactory(){static Factory f;return &f;}
