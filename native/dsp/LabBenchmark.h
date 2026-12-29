#pragma once
#include "CudaColor.h"
#include "ProfileFiles.h"
#include <chrono>
#include <cstdio>
#include <array>
namespace relay::neural {
inline int benchmark(int argc,wchar_t**argv) {
    if(argc!=4)return 2;
    const bool gpu=std::wcscmp(argv[2],L"cuda")==0;
    if(!gpu&&std::wcscmp(argv[2],L"cpu")!=0)return 2;
    wchar_t* end=nullptr;
    auto id=std::wcstol(argv[3],&end,10);
    if(*end||id<21||id>24)return 2;
    Profile p;
    if(id==24&&!read(activeLocation(),p)){std::fputs("Train or import My timbre first.\n",stderr);return 4;}
    using Clock=std::chrono::steady_clock;
    const auto start=Clock::now();
    Spectral s;
    s.prepare(48000);
    CudaColor cuda;
    if(gpu&&!cuda.begin(int(id)-21,&p)){std::fprintf(stderr,"%s\n",cuda.why());return 5;}
    std::array<double,512> times{};
    double initMs=0,sum=0;
    unsigned voiced=0;
    for(int i=-24;i<int(times.size());++i) {
        float block[256];
        for(int j=0;j<256;++j) {
            double phase=double((i+24)*256+j)*6.283185307179586*158./48000.;
            block[j]=float(.15*std::sin(phase)+.1*std::sin(4*phase)+.08*std::sin(11*phase)+.07*std::sin(17*phase));
        }
        const auto begin=Clock::now();
        if(!s.run(block,block,int(id)-21,1,.5f,.5f,&p,true,2.f,gpu?&cuda:nullptr)){
            std::fprintf(stderr,"%s\n",cuda.why());return 6;
        }
        if(i<0)continue;
        if(!i)initMs=std::chrono::duration<double,std::milli>(begin-start).count();
        times[i]=std::chrono::duration<double,std::micro>(Clock::now()-begin).count();
        if(s.voicing()>.65f&&std::abs(s.pitchHz()-158.f)<3.f)++voiced;
        for(float x:block)sum+=x*x;
    }
    if(!std::isfinite(sum)||sum<1||voiced<450){std::fputs("The synthetic audio test failed.\n",stderr);return 7;}
    std::sort(times.begin(),times.end());
    for(char& c:cuda.name)if(c&&((unsigned char)c<32||(unsigned char)c>126||c=='"'||c=='\\'))c='_';
    std::printf("{\"backend\":\"%s\",\"device\":\"%s\",\"voice\":%ld,\"rate\":48000,\"hop\":256,"
                "\"frames\":512,\"warmMs\":%.3f,\"p50Us\":%.3f,\"p99Us\":%.3f,\"maxUs\":%.3f,"
                "\"maxErrorDb\":%.8f,\"voiced\":%u,\"rms\":%.6f}\n",
                gpu?"CUDA":"CPU",gpu?cuda.name:"CPU",id,initMs,times[256],times[506],times.back(),
                cuda.deviation,voiced,std::sqrt(sum/(512.*256.)));
    return 0;
}
}
