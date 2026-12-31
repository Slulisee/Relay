// Decode one local file in an isolated process. Output is stereo, 48 kHz float32.
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include "Local.h"
#include <mfapi.h>
#include <mferror.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cwchar>
#include <cstdint>
#include <filesystem>
#include <algorithm>
#include <cmath>
#pragma comment(lib,"mfplat.lib")
#pragma comment(lib,"mfreadwrite.lib")
#pragma comment(lib,"mfuuid.lib")
#pragma comment(lib,"ole32.lib")
using Microsoft::WRL::ComPtr;
static void check(HRESULT code){if(FAILED(code))throw code;}
static void decode(const wchar_t* path,FILE* f){
    ComPtr<IMFSourceReader> reader;
    ComPtr<IMFByteStream> stream;
    check(MFCreateFile(MF_ACCESSMODE_READ,MF_OPENMODE_FAIL_IF_NOT_EXIST,MF_FILEFLAGS_NONE,path,&stream));
    check(MFCreateSourceReaderFromByteStream(stream.Get(),nullptr,&reader));
    const DWORD audio=static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM);
    check(reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS),FALSE));
    check(reader->SetStreamSelection(audio,TRUE));
    ComPtr<IMFMediaType> mt;
    check(MFCreateMediaType(&mt));
    check(mt->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio));
    check(mt->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_Float));
    check(mt->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS,2));
    check(mt->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,48000));
    check(mt->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,32));
    check(mt->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT,8));
    check(mt->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND,384000));
    check(mt->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT,TRUE));
    check(reader->SetCurrentMediaType(audio,nullptr,mt.Get()));
    uint64_t bytes=0;
    for(;;){
        ComPtr<IMFSample> sample;
        DWORD flags=0;check(reader->ReadSample(audio,0,nullptr,&flags,nullptr,&sample));
        if(flags&MF_SOURCE_READERF_ERROR)throw E_FAIL;
        if(flags&MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED){
            ComPtr<IMFMediaType> current;check(reader->GetCurrentMediaType(audio,&current));
            GUID sub{};check(current->GetGUID(MF_MT_SUBTYPE,&sub));
            if(sub!=MFAudioFormat_Float||MFGetAttributeUINT32(current.Get(),MF_MT_AUDIO_SAMPLES_PER_SECOND,0)!=48000||
               MFGetAttributeUINT32(current.Get(),MF_MT_AUDIO_NUM_CHANNELS,0)!=2) throw MF_E_INVALIDMEDIATYPE;
        }
        if(sample){
            ComPtr<IMFMediaBuffer> buffer;
            check(sample->ConvertToContiguousBuffer(&buffer));
            BYTE* data=nullptr;DWORD len=0;check(buffer->Lock(&data,nullptr,&len));
            if((len%8)!=0 || (bytes+=len)>4ull*3600*48000*8){buffer->Unlock();throw HRESULT_FROM_WIN32(ERROR_FILE_TOO_LARGE);}
            const auto written=fwrite(data,1,len,f);buffer->Unlock();
            if(written!=len)throw HRESULT_FROM_WIN32(ERROR_DISK_FULL);
        }
        if(flags&MF_SOURCE_READERF_ENDOFSTREAM)break;
    }
    if(!bytes)throw MF_E_UNSUPPORTED_BYTESTREAM_TYPE;
}
static int windowsAudio(const wchar_t* path,FILE* out){
    // Delay-load the Windows codecs. Their absence on an N edition must
    // not prevent the independent decoders or caller preview from starting.
    if(!LoadLibraryExW(L"mfplat.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32)||
       !LoadLibraryExW(L"mfreadwrite.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32))return 4;
    HRESULT result=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    if(FAILED(result))return 3;
    result=MFStartup(MF_VERSION);
    if(FAILED(result)){CoUninitialize();return 4;}
    try {decode(path,out);}catch(HRESULT hr){result=hr;}catch(...){result=E_FAIL;}
    MFShutdown();CoUninitialize();
    if(result==HRESULT_FROM_WIN32(ERROR_FILE_TOO_LARGE))return 7;
    if(result==HRESULT_FROM_WIN32(ERROR_DISK_FULL))return 5;
    return FAILED(result)?6:0;
}
int wmain(int argc,wchar_t**argv){
    if(argc==3&&!wcscmp(argv[1],L"--caller-opus"))return local::preview(argv[2]);
    bool prefer=argc==4&&!wcscmp(argv[3],L"--prefer-external");
    if(argc!=3&&!prefer)return 2;
    FILE* out=nullptr;
    if(_wfopen_s(&out,argv[2],L"wbx")!=0||!out)return 5;
    int status=6;
    try{
        switch(local::decode(argv[1],out)){
        case local::Decoded:status=0;break;
        case local::Incomplete:status=8;break;
        case local::Limit:status=7;break;
        case local::WriteFailure:status=5;break;
        case local::ReadFailure:status=10;break;
        case local::PreferExternal:
            if(prefer){status=9;break;}
            [[fallthrough]];
        case local::Unsupported:
            if(_ftelli64(out)==0)status=windowsAudio(argv[1],out);
            break;
        }
    }catch(...){status=6;}
    if(fclose(out)!=0)status=5;
    if(status){
        _wremove(argv[2]);
        return status;
    }
    return 0;
}
