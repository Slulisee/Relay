#include <windows.h>
#include <cstdio>
#include <string>
#include <fstream>
#include "Inference.h"
#pragma comment(lib,"windowsapp.lib")

namespace stem{
static std::wstring hold;
static ULONGLONG launched;
void progress(int pct){
    static int printed=-1;
    while(GetFileAttributesW(hold.c_str())!=INVALID_FILE_ATTRIBUTES){
        if(GetTickCount64()-launched>3600000ULL)throw std::runtime_error("timeout");
        Sleep(120);
    }
    if(pct!=printed){std::printf("%d\n",pct);std::fflush(stdout);printed=pct;}
}
static int frame(const wchar_t* text){
    wchar_t* end=nullptr;
    auto value=std::wcstol(text,&end,10);
    if(!end||*end||value<0||value>120L*48000)throw std::runtime_error("range");
    return static_cast<int>(value);
}
static Samples read(const std::filesystem::path& path){
    std::ifstream in(path,std::ios::binary|std::ios::ate);
    auto bytes=static_cast<int64_t>(in.tellg());
    if(!in||bytes<8||bytes>120*48000*8||bytes%8!=0)throw std::runtime_error("source length");
    Samples data(static_cast<size_t>(bytes/4));
    in.seekg(0);
    if(!in.read(reinterpret_cast<char*>(data.data()),bytes))throw std::runtime_error("read failed");
    for(float sample:data)if(!(std::abs(sample)<=32))throw std::runtime_error("bad sample");
    return data;
}
static void write(const wchar_t* path,const Samples& out){
    for(auto sample:out)if(!(std::abs(sample)<=32))throw std::runtime_error("bad output");
    HANDLE f=CreateFileW(path,GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)throw std::runtime_error("output creation");
    DWORD expected=static_cast<DWORD>(out.size()*sizeof(float)),written=0;
    bool ok=WriteFile(f,out.data(),expected,&written,nullptr)&&written==expected;
    CloseHandle(f);
    if(!ok){DeleteFileW(path);throw std::runtime_error("output write");}
}
}
int wmain(int argc,wchar_t**argv){
    using namespace stem;
    if(argc<5||argc>7||std::wstring(argv[1])!=L"--separate")return 2;
    try{
        launched=GetTickCount64();hold=std::wstring(argv[4])+L".hold";
        SetPriorityClass(GetCurrentProcess(),BELOW_NORMAL_PRIORITY_CLASS);
        progress(0);
        std::wstring kind=argv[2];
        auto input=read(argv[3]);
        Samples result;
        if(kind==L"tonal"&&argc==5)result=spectral(input,false);
        else if(kind==L"noise"&&argc==7)result=spectral(input,true,frame(argv[5]),frame(argv[6]));
        else if((kind==L"speech"||kind==L"vocal")&&argc==6){
            winrt::init_apartment();
            result=kind==L"speech"?speech(input,argv[5]):vocals(input,argv[5]);
        }else return 2;
        progress(98);
        if(result.size()!=input.size())return 3;
        write(argv[4],result);
        progress(100);
        return 0;
    }catch(const winrt::hresult_error& e){
        std::fprintf(stderr,"Windows ML error %08x\n",static_cast<unsigned>(e.code().value));
        return 4;
    }catch(const std::exception& e){std::fprintf(stderr,"Stem job failed: %s\n",e.what());return 3;}
    catch(...){return 5;}
}
