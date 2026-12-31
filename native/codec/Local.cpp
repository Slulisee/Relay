#define _CRT_SECURE_NO_WARNINGS
#include "Resample.h"
#include <cstring>
#include <memory>
#include <limits>
#include <share.h>
#include <opusfile.h>
#define OV_EXCLUDE_STATIC_CALLBACKS
#include <vorbis/vorbisfile.h>
#define DR_FLAC_NO_OGG
#include "dr_flac.h"
#include "dr_mp3.h"
#include "dr_wav.h"

namespace local {
namespace {
using File=std::unique_ptr<FILE,decltype(&fclose)>;
constexpr size_t chunk=4096;
uint32_t u32(const unsigned char* b,bool big){
    if(big)return uint32_t(b[0])<<24|uint32_t(b[1])<<16|uint32_t(b[2])<<8|b[3];
    return uint32_t(b[3])<<24|uint32_t(b[2])<<16|uint32_t(b[1])<<8|b[0];
}

template<class Read>
void interleaved(Writer& sink,unsigned rate,unsigned channels,uint64_t total,Read get){
    if(channels<1||channels>2)throw Unsupported;
    Converter convert(sink,rate);
    if(total>4ull*3600*rate)throw Limit;
    std::array<float,chunk*2> raw;
    std::array<Stereo,chunk> pairs;
    for(;;){
        size_t n=size_t(get(raw.data(),chunk));
        if(n==0)break;
        if(n>chunk)throw Incomplete;
        for(size_t i=0;i<n;i++)pairs[i]={raw[i*channels],raw[i*channels+channels-1]};
        convert.add(pairs.data(),n);
    }
    convert.finish(total);
}

void pcm(Writer& sink,const wchar_t* path){
    drwav file{};
    if(!drwav_init_file_w(&file,path,nullptr))throw Unsupported;
    std::unique_ptr<drwav,decltype(&drwav_uninit)> guard(&file,drwav_uninit);
    interleaved(sink,file.sampleRate,file.channels,file.totalPCMFrameCount,
        [&](float* p,size_t n){return drwav_read_pcm_frames_f32(&file,n,p);});
}
void flac(Writer& sink,const wchar_t* path){
    std::unique_ptr<drflac,decltype(&drflac_close)> file(drflac_open_file_w(path,nullptr),drflac_close);
    if(!file)throw Unsupported;
    interleaved(sink,file->sampleRate,file->channels,file->totalPCMFrameCount,
        [&](float* p,size_t n){return drflac_read_pcm_frames_f32(file.get(),n,p);});
}
void mp3(Writer& sink,const wchar_t* path){
    drmp3 file{};
    if(!drmp3_init_file_w(&file,path,nullptr))throw Unsupported;
    std::unique_ptr<drmp3,decltype(&drmp3_uninit)> guard(&file,drmp3_uninit);
    // dr_mp3 applies encoder delay and padding when a Xing/Info header
    // describes them. Never remove a guessed number of samples.
    uint64_t count=file.totalPCMFrameCount==UINT64_MAX?0:drmp3_get_pcm_frame_count(&file);
    interleaved(sink,file.sampleRate,file.channels,count,
        [&](float* p,size_t n){return drmp3_read_pcm_frames_f32(&file,n,p);});
}

enum class Container { Opus,Vorbis };
// Check packet continuity and the final page. A decoder alone may report
// clean EOF for a cut-off download. libogg also checks page checksums.
Container pages(FILE* file){
    ogg_sync_state sync{};
    if(ogg_sync_init(&sync))throw Incomplete;
    std::unique_ptr<ogg_sync_state,decltype(&ogg_sync_clear)> guard(&sync,ogg_sync_clear);
    Container type{};
    int serial=0;
    uint32_t seq=0,links=0;
    bool ended=true;
    uint64_t bytes=0,seen=0;
    for(;;){
        char* buf=ogg_sync_buffer(&sync,32768);
        if(!buf)throw Limit;
        size_t n=fread(buf,1,32768,file);
        if(!n)break;
        bytes+=n;
        if(ogg_sync_wrote(&sync,long(n)))throw Incomplete;
        ogg_page page{};
        for(;;){
            int ok=ogg_sync_pageout(&sync,&page);
            if(!ok)break;
            if(ok<0||ogg_page_version(&page)!=0)throw Incomplete;
            seen+=uint64_t(page.header_len)+page.body_len;
            if(ogg_page_bos(&page)){
                if(!ended)throw Unsupported; // multiplexed Ogg
                Container here;
                if(page.body_len>=8&&!memcmp(page.body,"OpusHead",8))here=Container::Opus;
                else if(page.body_len>=7&&!memcmp(page.body,"\001vorbis",7))here=Container::Vorbis;
                else throw Unsupported;
                if(links&&here!=type)throw Unsupported;
                if(++links>1024)throw Limit;
                type=here;ended=false;seq=0;serial=ogg_page_serialno(&page);
            }
            if(ended||ogg_page_serialno(&page)!=serial||uint32_t(ogg_page_pageno(&page))!=seq++)throw Incomplete;
            ended=ogg_page_eos(&page)!=0;
        }
    }
    if(!links||!ended||bytes!=seen||ferror(file)||_fseeki64(file,0,SEEK_SET))throw Incomplete;
    return type;
}

void opus(Writer& sink,FILE* file){
    const OpusFileCallbacks io={
        [](void* s,unsigned char* p,int n)->int{
            auto* in=static_cast<FILE*>(s);
            int got=int(fread(p,1,n,in));
            return ferror(in)?-1:got;
        },
        [](void* s,opus_int64 o,int w){return _fseeki64(static_cast<FILE*>(s),o,w);},
        [](void* s)->opus_int64{return _ftelli64(static_cast<FILE*>(s));},nullptr};
    int err;
    std::unique_ptr<OggOpusFile,decltype(&op_free)> decoder(
        op_open_callbacks(file,&io,nullptr,0,&err),op_free);
    if(!decoder)throw Incomplete;
    auto frames=op_pcm_total(decoder.get(),-1);
    if(frames<=0)throw Incomplete;
    interleaved(sink,48000,2,uint64_t(frames),[&](float* p,size_t n){
        int got=op_read_float_stereo(decoder.get(),p,int(n*2));
        if(got<0)throw Incomplete;
        return got;
    });
}

void vorbis(Writer& sink,FILE* file){
    // Use non-seekable callbacks. Vorbisfile's stdio tell is a Windows
    // long. Decoding forward also supports files larger than 2 GiB.
    const ov_callbacks io={
        [](void* p,size_t s,size_t n,void* f){return fread(p,s,n,static_cast<FILE*>(f));},
        nullptr,nullptr,nullptr};
    OggVorbis_File vf{};
    if(ov_open_callbacks(file,&vf,nullptr,0,io))throw Incomplete;
    std::unique_ptr<OggVorbis_File,decltype(&ov_clear)> guard(&vf,ov_clear);
    std::unique_ptr<Converter> convert;
    int previous=-1,channels=0;
    std::array<Stereo,chunk> pairs;
    for(;;){
        int link;
        float** pcm=nullptr;
        long n=ov_read_float(&vf,&pcm,int(chunk),&link);
        if(n<0||n>long(chunk))throw Incomplete;
        if(!n)break;
        if(!convert||previous!=link){
            if(convert)convert->finish();
            auto* info=ov_info(&vf,-1);
            if(!info)throw Incomplete;
            channels=info->channels;
            if(channels<1||channels>2)throw Unsupported;
            convert=std::make_unique<Converter>(sink,unsigned(info->rate));
            previous=link;
        }
        for(long i=0;i<n;i++)pairs[i]={pcm[0][i],pcm[channels-1][i]};
        convert->add(pairs.data(),size_t(n));
    }
    if(!convert||ferror(file))throw Incomplete;
    convert->finish();
}
}

Result decode(const wchar_t* path,FILE* out){
    File in(_wfsopen(path,L"rb",_SH_DENYWR),fclose);
    if(!in) return ReadFailure;
    unsigned char h[12]{};
    if(fread(h,1,sizeof(h),in.get())!=sizeof(h))return Incomplete;
    auto is=[&](const char* sig){return !memcmp(h,sig,4);};
    Writer sink(out);
    try{
        if(is("OggS")){
            rewind(in.get());
            if(pages(in.get())==Container::Opus)opus(sink,in.get());
            else vorbis(sink,in.get());
        }else if((is("RIFF")||is("RIFX")||is("RF64"))&&!memcmp(h+8,"WAVE",4) ||
                 is("FORM")&&(!memcmp(h+8,"AIFF",4)||!memcmp(h+8,"AIFC",4))){
            const auto declared=u32(h+4,is("RIFX")||is("FORM"));
            if(_fseeki64(in.get(),0,SEEK_END))return Incomplete;
            const auto length=_ftelli64(in.get());
            if(length<0||(declared!=UINT32_MAX&&uint64_t(declared)+8>uint64_t(length)))return Incomplete;
            pcm(sink,path);
        }else if(is("fLaC"))flac(sink,path);
        else if(!memcmp(h,"ID3",3)||(h[0]==0xff&&(h[1]&0xe6)==0xe2))mp3(sink,path);
        else if(!memcmp(h+4,"ftyp",4)||is("\x1a\x45\xdf\xa3"))return PreferExternal;
        else return Unsupported;
        return Decoded;
    }catch(Result result){return result;}
}
}
