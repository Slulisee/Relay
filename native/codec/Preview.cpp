#include "Local.h"
#include <opus.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <cwchar>
#include <fcntl.h>
#include <io.h>
#include <memory>

namespace local {
// One pass over stdin. Hold no speech file and no complete take. Each
// 20 ms packet is decoded immediately, including the final padded packet.
int preview(const wchar_t* rate) {
    const int kbps=!wcscmp(rate,L"16")?16:!wcscmp(rate,L"24")?24:!wcscmp(rate,L"48")?48:0;
    if(!kbps)return 2;
    if(_setmode(_fileno(stdin),_O_BINARY)<0||_setmode(_fileno(stdout),_O_BINARY)<0)return 5;
    int err;
    std::unique_ptr<OpusEncoder,decltype(&opus_encoder_destroy)> encoder(
        opus_encoder_create(48000,1,OPUS_APPLICATION_VOIP,&err),opus_encoder_destroy);
    if(!encoder||err!=OPUS_OK)return 6;
    std::unique_ptr<OpusDecoder,decltype(&opus_decoder_destroy)> decoder(
        opus_decoder_create(48000,1,&err),opus_decoder_destroy);
    if(!decoder||err!=OPUS_OK)return 6;
    int skip=0;
    if(opus_encoder_ctl(encoder.get(),OPUS_SET_BITRATE(kbps*1000))!=OPUS_OK||
       opus_encoder_ctl(encoder.get(),OPUS_SET_VBR(1))!=OPUS_OK||
       opus_encoder_ctl(encoder.get(),OPUS_GET_LOOKAHEAD(&skip))!=OPUS_OK||skip<0||skip>4800)return 6;

    constexpr int frames=960;
    std::array<float,frames> in{},out{};
    std::array<unsigned char,1500> packet{};
    uint32_t total=0,produced=0,bytes=0;
    bool eof=false;
    do{
        in.fill(0);
        const size_t n=eof?0:fread(in.data(),1,frames*sizeof(float),stdin);
        if(ferror(stdin)||n%sizeof(float))return 6;
        eof=n<frames*sizeof(float);
        if(n==0&&produced==total)break;
        total+=uint32_t(n/sizeof(float));
        if(total>48000u*600u)return 7;
        for(float x:in)if(!(std::abs(x)<=8))return 6;
        int len=opus_encode_float(encoder.get(),in.data(),frames,packet.data(),int(packet.size()));
        if(len<=0||opus_decode_float(decoder.get(),packet.data(),len,out.data(),frames,0)!=frames)return 6;
        bytes+=uint32_t(len);
        int start=std::min(skip,frames);skip-=start;
        uint32_t count=std::min(total-produced,uint32_t(frames-start));
        if(fwrite(out.data()+start,sizeof(float),count,stdout)!=count)return 5;
        produced+=count;
    }while(!eof||produced<total);
    // Raw mono samples followed by a little-endian count of Opus payload
    // bytes, excluding any transport headers. Exactly one float per input.
    if(!total||!bytes)return 6;
    return fwrite(&bytes,sizeof(bytes),1,stdout)==1&&!fflush(stdout)?0:5;
}
}
