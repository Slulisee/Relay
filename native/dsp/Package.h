// Relay voice package v1. The reader decodes a bounded fixed-layout record and
// compares the following manifest with a locally generated canonical copy.
// No general JSON graph parser, decompression, links or external model operations.
#pragma once
#include "Model.h"
#include "ProfileFiles.h"
#include <bcrypt.h>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <array>
#include <cstdint>
#include <stdexcept>
#pragma comment(lib,"bcrypt.lib")

namespace relay::neural::package {
struct Record {
    char magic[8]={'R','V','P','K','G','0','1','\n'};
    std::uint32_t origin{},studio{},medianNs{},p99Ns{};
    float amount{},pitch{},tone{},room{},formant{};
    Profile profile;
    bool valid() const noexcept {
        return !std::memcmp(magic,"RVPKG01\n",8) && (origin==1||origin==2) && studio<=1 &&
            medianNs>0 && medianNs<=p99Ns && p99Ns<1000000000u && profile.valid() &&
            amount>=0&&amount<=1&&std::abs(pitch)<=12&&tone>=0&&tone<=1&&room>=0&&room<=1&&std::abs(formant)<=6;
    }
};
static_assert(sizeof(Record)==5956 && offsetof(Record,profile)==44);
constexpr unsigned limit=12288;
template<class T> inline std::string digest(T& record) {
    unsigned char hash[32]{};
    if(BCryptHash(BCRYPT_SHA256_ALG_HANDLE,nullptr,0,reinterpret_cast<unsigned char*>(&record),
                  ULONG(sizeof(T)),hash,32)<0)throw std::runtime_error("Can't verify the voice digest.");
    std::string text;
    constexpr char hex[]="0123456789abcdef";
    for(unsigned char c:hash){text.push_back(hex[c>>4]);text.push_back(hex[c&15]);}
    return text;
}
inline std::string manifest(Record& r) {
    if(!r.valid())throw std::runtime_error("Invalid model, permission or parameter data.");
    char text[3072];
    const int size=std::snprintf(text,sizeof(text),
        "{\"family\":\"relay-color\",\"version\":1,\"runtime\":\"relay-0.2\",\"voice\":24,"
        "\"digest\":\"%s\",\"profileSha\":\"%s\",\"origin\":\"%s\",\"usage\":\"personal\","
        "\"permission\":\"declared by exporter\",\"operators\":[\"dense\",\"tanh\",\"dense\",\"clip\"],"
        "\"schema\":\"30x48x30-fp32\",\"rates\":[44100,48000,96000],\"hops\":[256,256,512],"
        "\"contextHops\":3,\"lookaheadHops\":0,\"pitchBackend\":\"%s\",\"speakerIds\":[0],"
        "\"modelWorkingBytes\":%zu,\"cpuTestRate\":48000,\"medianNs\":%u,\"p99Ns\":%u,"
        "\"sourceSamples\":%u,\"targetSamples\":%u,\"fitDb\":%.9g,"
        "\"studio\":%s,\"amount\":%.9g,\"pitch\":%.9g,\"tone\":%.9g,\"room\":%.9g,\"formant\":%.9g}",
        digest(r).c_str(),digest(r.profile).c_str(),r.origin==1?"own recordings":"licensed reference",
        r.studio?"normalized autocorrelation":"none",sizeof(Spectral)+sizeof(Profile),r.medianNs,r.p99Ns,
        r.profile.sourceSamples,r.profile.targetSamples,r.profile.fitError,r.studio?"true":"false",
        r.amount,r.pitch,r.tone,r.room,r.formant);
    if(size<1||size>=int(sizeof(text)))throw std::runtime_error("Unexpected voice manifest size.");
    return {text,std::size_t(size)};
}
inline void measure(Record& r,bool exporting) {
    Spectral s;s.prepare(48000);
    using Clock=std::chrono::steady_clock;
    std::array<unsigned,128> times{};
    double sum=0;
    for(int i=-8;i<int(times.size());++i) {
        float block[256];
        for(int j=0;j<256;++j){
            double t=double((i+8)*256+j)*6.283185307179586*145./48000.;
            block[j]=float(.14*std::sin(t)+.10*std::sin(t*3)+.09*std::sin(t*9)+.06*std::sin(t*19));
        }
        auto begin=Clock::now();
        s.run(block,block,3,r.amount,r.tone,r.room,&r.profile,r.studio!=0,r.formant-r.pitch);
        if(i<0)continue;
        times[i]=unsigned(std::chrono::duration_cast<std::chrono::nanoseconds>(Clock::now()-begin).count());
        for(float x:block)sum+=x*x;
    }
    if(!std::isfinite(sum)||sum<.25)throw std::runtime_error("This voice failed its test render.");
    if(exporting) {
        std::sort(times.begin(),times.end());r.medianNs=times[64];r.p99Ns=times[126];
    }
}
inline void save(const fs::path& path,Record& r,const std::string& generated) {
    if(_wcsicmp(path.extension().c_str(),L".relayvoice")!=0)
        throw std::runtime_error("Choose a .relayvoice destination.");
    if(path.has_parent_path())fs::create_directories(path.parent_path());
    const auto temp=path.wstring()+L".part-"+std::to_wstring(GetCurrentProcessId());
    HANDLE h=CreateFileW(temp.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(h==INVALID_HANDLE_VALUE)throw std::runtime_error("Cannot create the package.");
    DWORD count=0;
    bool ok=WriteFile(h,&r,sizeof(r),&count,nullptr)&&count==sizeof(r)&&
        WriteFile(h,generated.data(),DWORD(generated.size()),&count,nullptr)&&count==generated.size()&&FlushFileBuffers(h);
    CloseHandle(h);
    if(ok&&MoveFileExW(temp.c_str(),path.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH))return;
    DeleteFileW(temp.c_str());throw std::runtime_error("Cannot save the package.");
}
inline std::string verify(const fs::path& path,Record& r) {
    if(_wcsicmp(path.extension().c_str(),L".relayvoice")!=0)throw std::runtime_error("Choose a Relay voice package.");
    HANDLE h=CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,
                         FILE_ATTRIBUTE_NORMAL|FILE_FLAG_OPEN_REPARSE_POINT,nullptr);
    if(h==INVALID_HANDLE_VALUE)throw std::runtime_error("Cannot read the package.");
    DWORD count=0;LARGE_INTEGER size{};BY_HANDLE_FILE_INFORMATION info{};
    unsigned char bytes[limit]{};
    const bool success=GetFileType(h)==FILE_TYPE_DISK&&GetFileInformationByHandle(h,&info)&&
        !(info.dwFileAttributes&FILE_ATTRIBUTE_REPARSE_POINT)&&GetFileSizeEx(h,&size)&&
        size.QuadPart>LONGLONG(sizeof(r))&&size.QuadPart<=limit&&
        ReadFile(h,bytes,DWORD(size.QuadPart),&count,nullptr)&&count==size.QuadPart;
    CloseHandle(h);
    if(!success)throw std::runtime_error("Expected a regular local voice file of at most 12 KiB.");
    std::memcpy(&r,bytes,sizeof(r));
    auto generated=manifest(r);
    if(count!=sizeof(r)+generated.size()||std::memcmp(bytes+sizeof(r),generated.data(),generated.size())!=0)
        throw std::runtime_error("The package digest or manifest is invalid.");
    measure(r,false);
    return generated;
}
inline float number(wchar_t* raw,float lo,float hi) {
    wchar_t* end=nullptr;
    auto value=std::wcstof(raw,&end);
    if(end==raw||*end||!std::isfinite(value)||value<lo||value>hi)throw std::runtime_error("Invalid voice controls.");
    return value;
}
inline int command(int argc,wchar_t**argv) {
    try {
        Record r;
        if(argc==3&&std::wcscmp(argv[1],L"--profile-id")==0){
            if(!read(argv[2],r.profile))throw std::runtime_error("The active profile is missing or damaged.");
            std::puts(digest(r.profile).c_str());return 0;
        }
        if(argc==11&&std::wcscmp(argv[1],L"--pack")==0) {
            if(!read(argv[2],r.profile))throw std::runtime_error("Choose a valid V1 timbre profile.");
            if(fs::exists(argv[3])&&fs::equivalent(argv[2],argv[3]))throw std::runtime_error("Choose another destination.");
            if(std::wcscmp(argv[4],L"own")==0)r.origin=1;
            else if(std::wcscmp(argv[4],L"licensed")==0)r.origin=2;
            else throw std::runtime_error("Declare the recording permissions.");
            if(std::wcscmp(argv[5],L"1")==0)r.studio=1;
            else if(std::wcscmp(argv[5],L"0")!=0)throw std::runtime_error("Choose an available quality setting.");
            r.amount=number(argv[6],0,1);r.pitch=number(argv[7],-12,12);
            r.tone=number(argv[8],0,1);r.room=number(argv[9],0,1);r.formant=number(argv[10],-6,6);
            measure(r,true);
            auto text=manifest(r);save(argv[3],r,text);std::puts(text.c_str());return 0;
        }
        bool install=argc==4&&std::wcscmp(argv[1],L"--activate-pack")==0;
        if(install||(argc==3&&std::wcscmp(argv[1],L"--inspect-pack")==0)){
            auto text=verify(argv[2],r);
            if(install){
                const auto hash=digest(r);
                if(std::wstring(hash.begin(),hash.end())!=argv[3])
                    throw std::runtime_error("The package changed since review. Inspect it again.");
                if(!saveAtomic(activeLocation(),r.profile))throw std::runtime_error("Cannot replace the active timbre profile.");
            }
            std::puts(text.c_str());return 0;
        }
        return 2;
    } catch (const fs::filesystem_error&) {
        std::fputs("Check the selected voice files and folder permissions.\n",stderr);return 7;
    } catch(const std::exception& e){std::fprintf(stderr,"%s\n",e.what());return 8;}
}
}
