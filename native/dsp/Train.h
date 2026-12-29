// Training process only. Fits a data-only transfer head to two matching spoken phrases.
#pragma once
#include "Model.h"
#include "ProfileFiles.h"
#include <mfapi.h>
#include <mferror.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <algorithm>
#include <array>
#include <cstdio>
#include <cstdlib>
#include <limits>
#include <stdexcept>
#include <vector>
#pragma comment(lib,"mfplat.lib")
#pragma comment(lib,"mfreadwrite.lib")
#pragma comment(lib,"mfuuid.lib")
#pragma comment(lib,"ole32.lib")

namespace relay::neural::training {
using Microsoft::WRL::ComPtr;
static void check(HRESULT hr) {
    if(FAILED(hr))throw std::runtime_error("Can't decode the audio. Try a local 48 kHz mono PCM WAV file.");
}
struct MediaSession {
    MediaSession() {
        check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
        check(MFStartup(MF_VERSION));
    }
    ~MediaSession(){MFShutdown();CoUninitialize();}
};
inline std::vector<float> decode(const wchar_t* path) {
    ComPtr<IMFByteStream> stream;
    check(MFCreateFile(MF_ACCESSMODE_READ,MF_OPENMODE_FAIL_IF_NOT_EXIST,MF_FILEFLAGS_NONE,path,&stream));
    ComPtr<IMFSourceReader> reader;
    check(MFCreateSourceReaderFromByteStream(stream.Get(),nullptr,&reader));
    const auto audio=DWORD(MF_SOURCE_READER_FIRST_AUDIO_STREAM);
    check(reader->SetStreamSelection(DWORD(MF_SOURCE_READER_ALL_STREAMS),FALSE));
    check(reader->SetStreamSelection(audio,TRUE));
    ComPtr<IMFMediaType> out;
    check(MFCreateMediaType(&out));
    check(out->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio));
    check(out->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_Float));
    check(out->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,48000));
    check(out->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS,1));
    check(out->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE,32));
    check(out->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT,4));
    check(out->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND,192000));
    check(out->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT,TRUE));
    check(reader->SetCurrentMediaType(audio,nullptr,out.Get()));
    std::vector<float> data;
    data.reserve(48000*15);
    unsigned clipped=0;
    for(;;) {
        ComPtr<IMFSample> sample;
        DWORD flags=0;
        check(reader->ReadSample(audio,0,nullptr,&flags,nullptr,&sample));
        if(flags&MF_SOURCE_READERF_ERROR)check(E_FAIL);
        if(flags&MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
            ComPtr<IMFMediaType> now;
            check(reader->GetCurrentMediaType(audio,&now));
            GUID format{};
            check(now->GetGUID(MF_MT_SUBTYPE,&format));
            if(format!=MFAudioFormat_Float||MFGetAttributeUINT32(now.Get(),MF_MT_AUDIO_NUM_CHANNELS,0)!=1||
               MFGetAttributeUINT32(now.Get(),MF_MT_AUDIO_SAMPLES_PER_SECOND,0)!=48000)check(E_FAIL);
        }
        if(sample) {
            ComPtr<IMFMediaBuffer> block;
            check(sample->ConvertToContiguousBuffer(&block));
            DWORD length=0;
            check(block->GetCurrentLength(&length));
            if(length%4)check(E_FAIL);
            if(data.size()+length/4>5760000)throw std::runtime_error("Use clips no longer than 120 seconds.");
            const auto prior=data.size();
            data.resize(prior+length/4);
            BYTE* bytes=nullptr;DWORD valid=0;
            check(block->Lock(&bytes,nullptr,&valid));
            if(length!=valid||!bytes){block->Unlock();check(E_FAIL);}
            std::memcpy(data.data()+prior,bytes,length);
            check(block->Unlock());
            for(auto i=prior;i<data.size();++i) {
                if(!std::isfinite(data[i]))throw std::runtime_error("The recording contains invalid samples.");
                if(std::abs(data[i])>.995f)++clipped;
                data[i]=std::clamp(data[i],-1.f,1.f);
            }
        }
        if(flags&MF_SOURCE_READERF_ENDOFSTREAM)break;
    }
    if(data.size()<144000)throw std::runtime_error("Both clips must be 3 to 120 seconds long.");
    if(clipped*50>data.size())throw std::runtime_error("Too much clipping. Record again at a lower level.");
    return data;
}

struct Frame {
    float x[30]{},encoded[48]{},energy{};
};
struct Dataset {
    std::vector<Frame> frames;
    float mean[30]{};
    explicit Dataset(const std::vector<float>& audio) {
        Spectral spec;
        spec.prepare(48000);
        const auto stride=(std::max)(std::size_t(960),audio.size()/2000);
        float peak=0.f;
        for(std::size_t i=0;i+1024<=audio.size();i+=stride) {
            Frame frame;
            frame.energy=spec.featuresFor(audio.data()+i,frame.x);
            peak=(std::max)(peak,frame.energy);
            frames.push_back(frame);
        }
        const float minimum=(std::max)(.25f,peak*.001f);
        std::erase_if(frames,[minimum](auto& f){return f.energy<minimum;});
        if(frames.size()<30 || frames.size()*stride<36000u)
            throw std::runtime_error("Not enough clear speech. Use a stronger, dry voice recording.");
        // Suppress narrow harmonic spikes before matching utterances.
        for(auto& f:frames) {
            auto original=f;
            for(int j=0;j<30;++j) {
                f.x[j]=.5f*original.x[j]+.25f*(original.x[j>0?j-1:0]+original.x[j<29?j+1:29]);
                mean[j]+=f.x[j]/float(frames.size());
            }
            ColorNet::encode(original.x,f.encoded);
        }
    }
};

struct Match {unsigned src{},dst{};};
inline std::vector<Match> align(const Dataset& a,const Dataset& b) {
    const auto rows=unsigned(a.frames.size()),cols=unsigned(b.frames.size());
    if(rows>cols*3 || cols>rows*3)
        throw std::runtime_error("Speech lengths are too different. Record the same phrase in each clip.");
    // Monotone DTW with per-band average timbre removed for content matching.
    // Two score rows and one byte per cell upper-bound scratch even for long clips.
    const float huge=1.e10f;
    std::vector<float> prev(cols+1,huge),cur(cols+1,huge);
    std::vector<std::uint8_t> directions(std::size_t(rows)*cols,0);
    prev[0]=0;
    for(unsigned i=1;i<=rows;++i) {
        std::fill(cur.begin(),cur.end(),huge);
        const int center=int(i*cols/rows),radius=int(cols/5)+2;
        for(int j=(std::max)(1,center-radius); j<=(std::min)(int(cols),center+radius);++j) {
            float cost=0;
            for(int k=1;k<=25;++k) {
                const float d=(a.frames[i-1].x[k]-a.mean[k])-(b.frames[j-1].x[k]-b.mean[k]);
                cost+=d*d;
            }
            auto& step=directions[std::size_t(i-1)*cols+j-1];
            float best=prev[j-1];
            if(prev[j]+.27f<best) {best=prev[j]+.27f;step=1;}
            if(cur[j-1]+.27f<best) {best=cur[j-1]+.27f;step=2;}
            cur[j]=cost+best;
        }
        std::swap(cur,prev);
    }
    if(prev[cols]>=huge*.5f)throw std::runtime_error("The phrases could not be aligned.");
    std::vector<Match> pairs;
    unsigned i=rows,j=cols;
    while(i&&j) {
        pairs.push_back({i-1,j-1});
        const auto step=directions[std::size_t(i-1)*cols+j-1];
        if(step!=1)--i;
        if(step!=2)--j;
    }
    return pairs;
}

inline Profile train(const std::vector<float>& source,const std::vector<float>& target) {
    const Dataset a(source),b(target);
    const auto pairs=align(a,b);
    // Transfer learning. Freeze the original nonlinear encoder and fit 30 separate
    // regularized output neurons in a shared 48-dimensional feature space.
    Profile profile;
    profile.sourceSamples=unsigned(source.size());
    profile.targetSamples=unsigned(target.size());
    profile.pairs=unsigned(pairs.size());
    std::array<double,48> mu{};
    std::array<double,30> center{};
    const auto desired=[&](Match pair) {
        const auto& x=a.frames[pair.src]; const auto& y=b.frames[pair.dst];
        std::array<double,30> d{};
        double avg=0;
        for(int k=0;k<30;++k) {
            const double local=y.x[k]-x.x[k],overall=b.mean[k]-a.mean[k];
            d[k]=21.*(.35*local+.65*overall);
            avg+=d[k]/30.;
        }
        for(int k=0;k<30;++k) {
            // Avoid teaching a narrow-band or bandwidth-mismatched recording to hiss.
            const double reliability=std::clamp((1.+a.mean[k]+1.+b.mean[k])*.85,.15,1.);
            d[k]=std::clamp((d[k]-avg)*reliability,-11.,11.);
        }
        return d;
    };
    for(const auto& p:pairs) {
        const auto& f=a.frames[p.src];
        for(int j=0;j<48;++j)mu[j]+=double(f.encoded[j])/double(pairs.size());
        const auto d=desired(p);
        for(int k=0;k<30;++k)center[k]+=d[k]/double(pairs.size());
    }
    double equation[48][78]{};
    for(int j=0;j<48;++j)equation[j][j]=.035*double(pairs.size());
    for(const auto& p:pairs) {
        const auto& f=a.frames[p.src];
        const auto d=desired(p);
        for(int j=0;j<48;++j) {
            const double z=f.encoded[j]-mu[j];
            for(int k=0;k<48;++k)equation[j][k]+=z*(f.encoded[k]-mu[k]);
            for(int k=0;k<30;++k)equation[j][48+k]+=z*(d[k]-center[k]);
        }
    }
    for(int j=0;j<48;++j) {
        const auto pivot=equation[j][j];
        if(pivot<1.e-9)throw std::runtime_error("The recording has insufficient detail for a stable profile.");
        for(int k=j;k<78;++k)equation[j][k]/=pivot;
        for(int i=0;i<48;++i)if(i!=j) {
            const auto d=equation[i][j];
            for(int k=j;k<78;++k)equation[i][k]-=d*equation[j][k];
        }
    }
    for(int k=0;k<30;++k) {
        auto bias=center[k];
        for(int j=0;j<48;++j) {
            const auto w=std::clamp(equation[j][48+k],-3.,3.);
            profile.projection[k][j]=float(w);
            bias-=w*mu[j];
        }
        profile.projection[k][48]=float(bias);
    }
    double total=0,base=0;
    for(const auto& p:pairs) {
        const auto& f=a.frames[p.src];
        const auto d=desired(p);
        for(int k=0;k<30;++k) {
            double gain=profile.projection[k][48];
            for(int j=0;j<48;++j)gain+=f.encoded[j]*profile.projection[k][j];
            total+=(d[k]-gain)*(d[k]-gain);base+=d[k]*d[k];
        }
    }
    profile.fitError=float(std::sqrt(total/(30.*double(pairs.size()))));
    profile.baselineError=float(std::sqrt(base/(30.*double(pairs.size()))));
    profile.checksum=profile.digest();
    if(!profile.valid())throw std::runtime_error("Could not verify the trained profile.");
    return profile;
}

static int command(int argc,wchar_t**argv) {
    try {
        Profile p;
        bool trained=false,activated=false;
        if(argc==5&&std::wcscmp(argv[1],L"--train")==0) {
            if(fs::equivalent(argv[2],argv[3]))
                throw std::runtime_error("Select two different recordings.");
            if(fs::exists(argv[4])&&(fs::equivalent(argv[2],argv[4])||fs::equivalent(argv[3],argv[4])))
                throw std::runtime_error("Select a different output file.");
            MediaSession session;
            const auto source=decode(argv[2]);
            const auto target=decode(argv[3]);
            p=train(source,target);
            if(!saveAtomic(argv[4],p))throw std::runtime_error("Can't save the .rvcprofile file.");
            trained=true;
        } else if(argc==3&&(std::wcscmp(argv[1],L"--validate")==0||std::wcscmp(argv[1],L"--activate")==0)) {
            if(!read(argv[2],p))throw std::runtime_error("The selected file is not a valid Relay v1 timbre profile.");
            if(std::wcscmp(argv[1],L"--activate")==0) {
                if(!saveAtomic(activeLocation(),p))throw std::runtime_error("Can't save the active timbre profile.");
                activated=true;
            }
        } else {
            std::fputs("Use --train <source> <reference> <output.rvcprofile> or --validate/--activate <file.rvcprofile>.\n",stderr);
            return 2;
        }
        std::printf("%s timbre profile from %.1f s and %.1f s, %u matched frames. Spectral fit error %.2f dB (original %.2f dB).\n",
                    trained?"Trained":activated?"Activated":"Validated",
                    p.sourceSamples/48000.,p.targetSamples/48000.,p.pairs,p.fitError,p.baselineError);
        if(p.baselineError<.6f)std::puts("Very similar clips. Expect a subtle effect.");
        return 0;
    } catch (const std::filesystem::filesystem_error&) {
        std::fputs("Check the input files and profile folder permissions.\n",stderr);
        return 7;
    } catch (const std::exception& e) {
        std::fprintf(stderr,"%s\n",e.what());
        return 8;
    } catch(...) {
        std::fputs("Unexpected error. No voice selected.\n",stderr);
        return 9;
    }
}
}
