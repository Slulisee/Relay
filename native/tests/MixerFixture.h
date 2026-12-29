#pragma once
// Include in one test translation unit per executable. The heap probes replace
// ordinary and aligned allocation functions in the test process only.
#include "Mixer.h"
#include <iostream>
#include <random>
#include <chrono>
#include <stdexcept>
using namespace relay;
#define CHECK(test) do {if(!(test))throw std::runtime_error(std::string("line ")+std::to_string(__LINE__)+" " #test);}while(false)

struct Fixture {
    std::vector<float> in, out;
    Block b;
    explicit Fixture(int rate=48000,int frames=512):
        in(64*frames),out(64*frames),b{rate,frames,64,64}{
        for(int p=0;p<64;++p){
            b.read[p]=in.data()+p*frames;b.write[p]=out.data()+p*frames;
            for(int i=0;i<frames;++i)b.read[p][i]=0.002f*(p+1)+0.01f*std::sin(.1f*i);
        }
    }
    void preserved(bool micChange=false,bool local=false,bool mute=false){
        for(int p=0;p<64;p++){
            if(micChange&&p>=40&&p<=41)continue;
            if(local&&p<2)continue;
            if(mute&&p>=40&&p<48){for(int i=0;i<b.frames;i++)CHECK(b.write[p][i]==0);continue;}
            CHECK(std::memcmp(b.read[p],b.write[p],b.frames*sizeof(float))==0);
        }
    }
};
Command pad(Clip& clip,int token=1,bool preview=false){
    Command c;c.play.clip=&clip;c.play.preview=preview;c.play.id=1;c.play.token=token;
    c.play.loop=true;c.play.end=clip.frames();c.play.copies=32;return c;
}
void arm(Mixer& m){
    m.fault=0;m.enabled=true;m.changeFlags(Online|Route|Live|Headphones,Mute,true);
}

// Test-only heap instrumentation. The audio thread may neither create nor
// destroy C++ objects with ordinary or aligned operator new/delete.
#include <cstdlib>
#include <new>
#ifdef _WIN32
#include <windows.h>
#include <psapi.h>
#include <malloc.h>
#undef near
#pragma comment(lib,"psapi.lib")
#endif
static thread_local bool trackHeap=false;
static thread_local unsigned heapCalls=0;
void* operator new(std::size_t n){
    if(trackHeap)++heapCalls;
    if(auto p=std::malloc(n?n:1))return p;
    throw std::bad_alloc{};
}
void* operator new[](std::size_t n){return ::operator new(n);}
void operator delete(void* p)noexcept{if(trackHeap&&p)++heapCalls;std::free(p);}
void operator delete(void* p,std::size_t)noexcept{::operator delete(p);}
void operator delete[](void* p)noexcept{::operator delete(p);}
void operator delete[](void* p,std::size_t)noexcept{::operator delete(p);}
#ifdef _WIN32
void* operator new(std::size_t n,std::align_val_t align){
    if(trackHeap)++heapCalls;
    if(auto p=_aligned_malloc(n?n:1,std::size_t(align)))return p;
    throw std::bad_alloc{};
}
void* operator new[](std::size_t n,std::align_val_t align){return ::operator new(n,align);}
void operator delete(void* p,std::align_val_t)noexcept{if(trackHeap&&p)++heapCalls;_aligned_free(p);}
void operator delete(void* p,std::size_t,std::align_val_t a)noexcept{::operator delete(p,a);}
void operator delete[](void* p,std::align_val_t a)noexcept{::operator delete(p,a);}
void operator delete[](void* p,std::size_t,std::align_val_t a)noexcept{::operator delete(p,a);}
#endif
