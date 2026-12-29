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
    // One block per inference. Weight matrices are transposed for coalesced
    // loads. The only caller-supplied data reaching the driver are FP32 arrays.
    static constexpr const char* kernel=R"ptx(
.version 7.0
.target sm_75
.address_size 64
.visible .entry relay_color(
    .param .u64 features, .param .u64 weights, .param .u64 projection, .param .u64 result)
{
    .reg .b64 %a<9>;
    .reg .b32 %r<7>;
    .reg .f32 %f<8>;
    .reg .pred %p<3>;
    .shared .align 4 .b8 hidden[192];
    ld.param.u64 %a0, [features];
    ld.param.u64 %a1, [weights];
    ld.param.u64 %a2, [projection];
    ld.param.u64 %a3, [result];
    mov.u32 %r0, %tid.x;
    mul.wide.u32 %a4, %r0, 4;
    add.u64 %a1, %a1, %a4;
    add.u64 %a2, %a2, %a4;
    add.u64 %a3, %a3, %a4;
    ld.global.f32 %f0, [%a1+5760];
    mov.u32 %r1, 0;
enc:
    ld.global.f32 %f1, [%a0];
    ld.global.f32 %f2, [%a1];
    fma.rn.f32 %f0, %f1, %f2, %f0;
    add.u64 %a0, %a0, 4;
    add.u64 %a1, %a1, 192;
    add.u32 %r1, %r1, 1;
    setp.lt.u32 %p0, %r1, 30;
    @%p0 bra enc;
    tanh.approx.f32 %f0, %f0;
    mov.u64 %a5, hidden;
    add.u64 %a6, %a5, %a4;
    st.shared.f32 [%a6], %f0;
    bar.sync 0;
    setp.ge.u32 %p1, %r0, 30;
    @%p1 bra done;
    ld.global.f32 %f3, [%a2+5760];
    mov.u32 %r2, 0;
dec:
    ld.shared.f32 %f4, [%a5];
    ld.global.f32 %f5, [%a2];
    fma.rn.f32 %f3, %f4, %f5, %f3;
    add.u64 %a5, %a5, 4;
    add.u64 %a2, %a2, 120;
    add.u32 %r2, %r2, 1;
    setp.lt.u32 %p2, %r2, 48;
    @%p2 bra dec;
    min.f32 %f3, %f3, 0f41400000;
    max.f32 %f3, %f3, 0fc1400000;
    st.global.f32 [%a3], %f3;
done:
    ret;
}
)ptx";
    using Ptr=std::uint64_t;
    using Obj=void*;
    HMODULE library{};
    Obj context{},module{},function{};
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
        if(current(context)||load(&module,kernel)||getFunction(&function,module,"relay_color"))return false;
        float input[31*48],output[49*30];
        for(int i=0;i<48;++i) {
            for(int j=0;j<30;++j)input[j*48+i]=float(weights::input[i*30+j])/4096.f;
            input[30*48+i]=float(weights::bias[i])/4096.f;
        }
        for(int i=0;i<30;++i) {
            int index=i+color*30;
            for(int j=0;j<48;++j)output[j*30+i]=color==3?profile->projection[i][j]:
                float(weights::output[index*48+j])*(12.f/4096.f);
            output[48*30+i]=color==3?profile->projection[i][48]:float(weights::intercept[index])*(12.f/4096.f);
        }
        error="CUDA could not allocate or upload Relay tensors.";
        if(allocate(&data,sizeof(input)+sizeof(output)+60*sizeof(float)))return false;
        result=data+30*sizeof(float);weightsIn=result+30*sizeof(float);weightsOut=weightsIn+sizeof(input);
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
        void* args[]={&data,&weightsIn,&weightsOut,&result};
        if(write(data,features,30*sizeof(float))||
           launch(function,1,1,1,48,1,1,0,nullptr,args,nullptr)||
           readback(out,result,30*sizeof(float)))return false;
        for(int i=0;i<30;++i)if(!std::isfinite(out[i])||std::abs(out[i])>12.f)return false;
        return true;
    }
};
}
