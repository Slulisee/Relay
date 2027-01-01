// Optional offline renderer for the "Listen as caller" panel.
// Interprocess format is 48 kHz mono IEEE float on stdin and stdout.
#pragma once
#include "Voice.h"
#include "Rack.h"
#include "Model.h"
#include "ProfileFiles.h"
#include "CudaColor.h"
#include "StudioPitch.h"
#include <io.h>
#include <fcntl.h>
#include <cstdio>
#include <cstdlib>

namespace relay::neural {
inline int render(int argc,wchar_t**argv,bool detail=false) {
    if(argc!=7&&argc!=10&&argc!=11)return 2;
    wchar_t* end=nullptr;
    auto id=std::wcstol(argv[2],&end,10);
    if(end==argv[2]||*end||id<0||id>25)return 2;
    bool neural=id>=21&&id<=24;
    if(detail&&((id!=0&&!neural)||argc==11))return 2;
    float args[4]{};
    for(int i=0;i<4;++i) {
        args[i]=std::wcstof(argv[i+3],&end);
        if(end==argv[i+3]||*end||!std::isfinite(args[i])||
           (i==1?std::abs(args[i])>12.f:(args[i]<0.f||args[i]>1.f)))return 2;
    }
    const auto amount=args[0],pitch=args[1],tone=args[2],room=args[3];
    bool studio=false,gpu=false;
    float formant=0;
    if(argc>=10){
        studio=std::wcscmp(argv[7],L"1")==0;
        if(!studio&&std::wcscmp(argv[7],L"0")!=0)return 2;
        formant=std::wcstof(argv[8],&end);
        if(end==argv[8]||*end||!std::isfinite(formant)||std::abs(formant)>6.f)return 2;
        gpu=std::wcscmp(argv[9],L"cuda")==0;
        if(!gpu&&std::wcscmp(argv[9],L"cpu")!=0)return 2;
        if(!neural&&(studio||gpu))return 2;
    }
    // Split around the one source marker so the offline spectral renderer can
    // work in hops. Each enabled processor belongs to exactly one side.
    VoiceRack pre,post;
    if(argc==11){
        std::string wire;
        for(auto p=argv[10];*p;++p){
            if(*p>127||wire.size()>=768)return 2;
            wire.push_back(char(*p));
        }
        RackSettings patch,before,after;
        if(id==0||!RackSettings::decode(wire,48000,patch))return 2;
        before.rate=after.rate=48000;
        auto* side=&before;
        for(int i=0;i<patch.count;i++){
            if(patch.steps[i].id==RackSettings::Source)side=&after;
            else side->steps[side->count++]=patch.steps[i];
        }
        pre.set(before,48000,true);post.set(after,48000,true);
    }
    if(_setmode(_fileno(stdin),_O_BINARY)==-1||_setmode(_fileno(stdout),_O_BINARY)==-1)return 3;
    Profile profile;
    if(id==24&&!read(activeLocation(),profile)) {
        std::fputs("Train or import My timbre first.\n",stderr);
        return 4;
    }
    Voice voice;
    voice.prepare(48000);
    std::unique_ptr<StudioPitch> offline;
    if(detail&&std::abs(pitch*amount)>.015f){
        offline=std::make_unique<StudioPitch>();
        offline->prepare(pitch*amount);
    }
    voice.set(neural?0:int(id),amount,offline?0.f:pitch,tone,room);
    Spectral model;
    model.prepare(48000);
    CudaColor cuda;
    if(gpu&&!cuda.begin(int(id)-21,&profile)){std::fprintf(stderr,"%s\n",cuda.why());return 9;}
    constexpr int hop=256;
    int block=0,frames=0,written=0;
    for(;;) {
        float samples[hop]{};
        const auto rd=std::fread(samples,1,sizeof(samples),stdin);
        if(rd%4 || std::ferror(stdin))return 5;
        if(detail){
            for(float x:samples)if(!std::isfinite(x)||std::abs(x)>1.f)return 5;
        }
        frames+=int(rd/4);
        if(frames>(detail?60*48000:16777216))return 6;
        if(!rd && frames<=written)break;
        auto identity=[](float x){return x;};
        for(float& x:samples){
            if(pre.running())x=pre.process(x,identity);
            if(id!=25)x=voice.process(x);
        }
        if(neural){
            if(!model.run(samples,samples,int(id)-21,amount,tone,room,&profile,studio,formant-pitch,gpu?&cuda:nullptr)){
                std::fprintf(stderr,"%s\n",cuda.why());return 9;
            }
            if(++block<=3)continue;
        }
        if(offline){
            if(!offline->write(samples,frames,written))return 7;
            continue;
        }
        if(post.running())for(float& x:samples)x=post.process(x,identity);
        const int n=(std::min)(frames-written,hop);
        if(n<=0)break;
        if(std::fwrite(samples,sizeof(float),std::size_t(n),stdout)!=std::size_t(n))return 7;
        written+=n;
    }
    return frames>0&&written==frames&&std::fflush(stdout)==0 ? 0:8;
}
}
