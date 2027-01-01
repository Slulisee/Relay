// Optional offline GPU provider. Only an explicit CUDA command opens the
// System32 driver. The kernel and layer dimensions are part of this source.
#pragma once
#include "Model.h"
#include <windows.h>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <algorithm>
#include <cmath>

namespace relay::neural {
class CudaColor final : public Predictor {
    // Each pass uses a single block. Keep the CPU's separate rounding for
    // products and sums. A tiny gain change can alter the phase decisions
    // in the offline pitch processor at vowel to noise transitions.
    static constexpr const char* kernel=R"ptx(
.version 7.0
.target sm_75
.address_size 64
.visible .entry relay_dense(
    .param .u64 features, .param .u64 weights, .param .u64 result, .param .u32 inputs)
{
    .reg .b64 %a<6>;
    .reg .b32 %r<4>;
    .reg .f32 %f<4>;
    .reg .pred %p;
    ld.param.u64 %a0, [features];
    ld.param.u64 %a1, [weights];
    ld.param.u64 %a2, [result];
    ld.param.u32 %r0, [inputs];
    mov.u32 %r1, %tid.x;
    mov.u32 %r2, %ntid.x;
    mul.wide.u32 %a3, %r1, 4;
    mul.wide.u32 %a4, %r2, 4;
    add.u64 %a1, %a1, %a3;
    add.u64 %a2, %a2, %a3;
    // Both layers have 1440 weights, followed by one bias per output.
    ld.global.f32 %f0, [%a1+5760];
loop:
    ld.global.f32 %f1, [%a0];
    ld.global.f32 %f2, [%a1];
    mul.rn.f32 %f3, %f1, %f2;
    add.rn.f32 %f0, %f0, %f3;
    add.u64 %a0, %a0, 4;
    add.u64 %a1, %a1, %a4;
    sub.u32 %r0, %r0, 1;
    setp.ne.u32 %p, %r0, 0;
    @%p bra loop;
    st.global.f32 [%a2], %f0;
    ret;
}
)ptx";
    using Ptr=std::uint64_t;
    using Obj=void*;
    HMODULE library{};
    Obj context{},module{},function{};
    float scale=1.f;
    Ptr data{},weightsIn{},weightsOut{},result{};
    int device{};
    bool acquired{};
    const char* error="CUDA unavailable. Use CPU or install a compatible NVIDIA driver.";
    using Status=int;
    Status (WINAPI *init)(unsigned){};
    Status (WINAPI *getDevice)(int*,int){};
    Status (WINAPI *deviceName)(char*,int,int){};
    Status (WINAPI *retain)(Obj*,int){};
    Status (WINAPI *release)(int){};
    Status (WINAPI *current)(Obj){};
    Status (WINAPI *load)(Obj*,const void*){};
    Status (WINAPI *unload)(Obj){};
    Status (WINAPI *getFunction)(Obj*,Obj,const char*){};
    Status (WINAPI *allocate)(Ptr*,std::size_t){};
    Status (WINAPI *destroy)(Ptr){};
    Status (WINAPI *write)(Ptr,const void*,std::size_t){};
    Status (WINAPI *readback)(void*,Ptr,std::size_t){};
    Status (WINAPI *launch)(Obj,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,Obj,void**,void**){};

    template<class T> void symbol(T& destination,const char* name) noexcept {
        static_assert(sizeof(T)==sizeof(FARPROC));
        auto address=GetProcAddress(library,name);
        std::memcpy(&destination,&address,sizeof(address));
    }
public:
    char name[128]{};
    float deviation{};
    CudaColor()=default;
    CudaColor(const CudaColor&)=delete;
    CudaColor& operator=(const CudaColor&)=delete;
    ~CudaColor() {
        if(data)destroy(data);
        if(module)unload(module);
        if(acquired){current(nullptr);release(device);}
        if(library)FreeLibrary(library);
    }
    const char* why() const noexcept {return error;}
    bool begin(int color,const Profile* profile) noexcept {
        if(color<0 || color>3 || (color==3&&(!profile||!profile->valid()))||library)return false;
        library=LoadLibraryExW(L"nvcuda.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
        if(!library)return false;
        symbol(init,"cuInit");symbol(getDevice,"cuDeviceGet");symbol(deviceName,"cuDeviceGetName");
        symbol(retain,"cuDevicePrimaryCtxRetain");symbol(release,"cuDevicePrimaryCtxRelease_v2");
        symbol(current,"cuCtxSetCurrent");symbol(load,"cuModuleLoadData");symbol(unload,"cuModuleUnload");
        symbol(getFunction,"cuModuleGetFunction");symbol(allocate,"cuMemAlloc_v2");symbol(destroy,"cuMemFree_v2");
        symbol(write,"cuMemcpyHtoD_v2");symbol(readback,"cuMemcpyDtoH_v2");symbol(launch,"cuLaunchKernel");
        if(!init||!getDevice||!deviceName||!retain||!release||!current||!load||!unload||!getFunction||
           !allocate||!destroy||!write||!readback||!launch)return false;
        if(init(0)||getDevice(&device,0)||deviceName(name,127,device)||retain(&context,device))return false;
        acquired=true;
        error="CUDA could not initialize Relay's fixed network. The device needs PTX 7.0 and SM 7.5 or newer.";
        if(current(context)||load(&module,kernel)||getFunction(&function,module,"relay_dense"))return false;
        scale=color==3?1.f:12.f/4096.f;
        float input[31*48],output[49*30];
        for(int i=0;i<48;++i) {
            for(int j=0;j<30;++j)input[j*48+i]=float(weights::input[i*30+j]);
            input[30*48+i]=float(weights::bias[i]);
        }
        for(int i=0;i<30;++i) {
            int index=i+color*30;
            for(int j=0;j<48;++j)output[j*30+i]=color==3?profile->projection[i][j]:
                float(weights::output[index*48+j]);
            output[48*30+i]=color==3?profile->projection[i][48]:float(weights::intercept[index]);
        }
        error="CUDA could not allocate or upload Relay tensors.";
        if(allocate(&data,sizeof(input)+sizeof(output)+78*sizeof(float)))return false;
        result=data+30*sizeof(float);weightsIn=result+48*sizeof(float);weightsOut=weightsIn+sizeof(input);
        if(write(weightsIn,input,sizeof(input))||write(weightsOut,output,sizeof(output)))return false;
        // Always verify before trusting this provider, including a custom head.
        error="CUDA disagreed with the CPU reference. Select CPU for this model.";
        for(int i=0;i<32;++i) {
            float sample[30],cpu[30],gpu[30];
            for(int j=0;j<30;++j)sample[j]=std::sin(.03f*float((i+1)*(j+4)));
            ColorNet::evaluate(sample,color,cpu,profile);
            if(!infer(sample,gpu))return false;
            for(int j=0;j<30;++j) {
                if(!std::isfinite(gpu[j]))return false;
                deviation=(std::max)(deviation,std::abs(cpu[j]-gpu[j]));
            }
        }
        if(deviation>.012f)return false;
        error="CUDA prediction failed. No partial audio was accepted.";
        return true;
    }
    bool infer(const float* features,float* out) noexcept override {
        unsigned inputs=30,units=48;
        void* encode[]={&data,&weightsIn,&result,&inputs};
        void* project[]={&result,&weightsOut,&data,&units};
        float hidden[48];
        if(write(data,features,30*sizeof(float))||
           launch(function,1,1,1,units,1,1,0,nullptr,encode,nullptr)||
           readback(hidden,result,sizeof(hidden)))return false;
        // The CPU and GPU renderers share the same activation function.
        for(float& h:hidden)h=std::tanh(h*(1.f/4096.f));
        if(write(result,hidden,sizeof(hidden))||
           launch(function,1,1,1,inputs,1,1,0,nullptr,project,nullptr)||
           readback(out,data,30*sizeof(float)))return false;
        for(int i=0;i<30;++i){
            if(!std::isfinite(out[i]))return false;
            out[i]=std::clamp(out[i]*scale,-12.f,12.f);
        }
        return true;
    }
};
}
