#pragma once
#include "Signal.h"
#include <filesystem>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.AI.MachineLearning.h>

namespace stem {
namespace ml=winrt::Windows::AI::MachineLearning;
using Shape=std::vector<int64_t>;
class Model{
    ml::LearningModel model{nullptr};
    ml::LearningModelSession session{nullptr};
    ml::LearningModelBinding binding{nullptr};
    Shape inputDims,stateDims{1,2,128,2};
    winrt::hstring inName,outName,inState,outState;
    Samples state;
    static winrt::hstring feature(const ml::ILearningModelFeatureDescriptor& f,const Shape& shape){
        auto tensor=f.as<ml::TensorFeatureDescriptor>();
        auto dims=tensor.Shape();
        if(tensor.TensorKind()!=ml::TensorKind::Float||dims.Size()!=shape.size())throw std::runtime_error("tensor type");
        for(uint32_t i=0;i<dims.Size();++i)
            if(dims.GetAt(i)!=shape[i]&&!(i==0&&dims.GetAt(i)==-1&&shape[i]==1))throw std::runtime_error("tensor shape");
        return tensor.Name();
    }
public:
    Model(const std::filesystem::path& path,Shape dimensions,bool recurrent):inputDims(std::move(dimensions)){
        if(!path.is_absolute()||path.extension()!=L".onnx"||std::filesystem::file_size(path)>(128u<<20))
            throw std::runtime_error("model path");
        model=ml::LearningModel::LoadFromFilePath(path.native());
        auto in=model.InputFeatures(),out=model.OutputFeatures();
        if(in.Size()!=(recurrent?2u:1u)||in.Size()!=out.Size())throw std::runtime_error("model contract");
        inName=feature(in.GetAt(0),inputDims);outName=feature(out.GetAt(0),inputDims);
        if(recurrent){
            state.resize(512);
            inState=feature(in.GetAt(1),stateDims);outState=feature(out.GetAt(1),stateDims);
        }
        auto device=ml::LearningModelDevice(ml::LearningModelDeviceKind::Cpu);
        session=ml::LearningModelSession(model,device);
        binding=ml::LearningModelBinding(session);
    }
    void run(Samples& values){
        binding.Clear();
        binding.Bind(inName,ml::TensorFloat::CreateFromArray(inputDims,values));
        if(!state.empty())binding.Bind(inState,ml::TensorFloat::CreateFromArray(stateDims,state));
        const auto result=session.Evaluate(binding,L"Relay");
        if(!result.Succeeded())throw std::runtime_error("inference");
        auto read=[&](const winrt::hstring& name,Samples& dst){
            auto view=result.Outputs().Lookup(name).as<ml::TensorFloat>().GetAsVectorView();
            if(view.Size()!=dst.size()||view.GetMany(0,dst)!=dst.size())throw std::runtime_error("output dimensions");
            for(const float s:dst)if(!std::isfinite(s))throw std::runtime_error("invalid estimate");
        };
        read(outName,values);
        if(!state.empty())read(outState,state);
    }
};

inline Samples speech(const Samples& input,const std::filesystem::path& first)
{
    Model mask(first,{1,1,257},true),decoder(first.parent_path()/L"model_2.onnx",{1,1,512},true);
    int frames=static_cast<int>(input.size()/2);
    Samples mono(frames);
    double ll=0,rr=0,lr=0;
    for(int i=0;i<frames;++i){
        double l=input[i*2],r=input[i*2+1];ll+=l*l;rr+=r*r;lr+=l*r;
    }
    // Preserve a usable speech feed for a disconnected or polarity-inverted side.
    bool single=ll+rr+2*lr<.35*(ll+rr)||std::min(ll,rr)<.001*std::max(ll,rr);
    for(int i=0;i<frames;++i)mono[i]=single?input[2*i+(ll<rr?1:0)]:.5f*(input[2*i]+input[2*i+1]);
    int length=(frames+2)/3;
    auto low=resample(mono,1,48000,16000,length);
    Samples estimate(length),magnitudes(257),wave(512);
    FFT fft(512);Bins bins(512);
    // Warm up the external recurrent states and flush 384 samples of algorithmic delay.
    // The overlap/add windows are learned by the second stage.
    for(int start=-384;start<length;start+=128){
        if((start+384)%1024==0)progress(3+92*(start+384)/(length+384));
        for(int i=0;i<512;++i)bins[i]={start+i>=0&&start+i<length?low[start+i]:0.f,0.f};
        fft.forward(bins.data());
        for(int k=0;k<=256;++k)magnitudes[k]=std::sqrt(bins[k].power());
        mask.run(magnitudes);
        for(int k=0;k<512;++k)bins[k]=bins[k]*magnitudes[std::min(k,512-k)];
        fft.inverse(bins.data());
        for(int i=0;i<512;++i)wave[i]=bins[i].x;
        decoder.run(wave);
        for(int i=0;i<512;++i)if(start+i>=0&&start+i<length)estimate[start+i]+=wave[i];
    }
    auto restored=resample(estimate,1,16000,48000,frames);
    Samples result(input.size());
    for(int i=0;i<frames;++i)result[2*i]=result[2*i+1]=restored[i];
    return result;
}

inline Samples vocals(const Samples& input,const std::filesystem::path& path)
{
    constexpr int n=7680,hop=1024,columns=256,keep=3072,plane=columns*keep;
    constexpr int core=(columns-1)*hop-n,border=8192,stride=core-border;
    Model model(path,{1,4,keep,columns},false);
    auto window=hann(n);
    const int frames=static_cast<int>(input.size()/2),length=static_cast<int>((frames*44100LL+47999)/48000);
    auto data=resample(input,2,48000,44100,length);
    Samples result(data.size()),tensor(4*plane),local(core*2),weights(core);
    VocalFFT fft;
    Bins bins(n);
    for(int start=0;;start+=stride){
        progress(3+90*start/length);
        std::fill(tensor.begin(),tensor.end(),0.f);
        for(int ch=0;ch<2;++ch)for(int t=0;t<columns;++t){
            int pos=start+t*hop-n;
            for(int j=0;j<n;++j){
                int f=pos+j;
                bins[j]={f>=0&&f<length?data[2*f+ch]*window[j]:0.f,0.f};
            }
            fft.forward(bins);
            for(int k=3;k<keep;++k){
                int at=ch*(2*plane)+k*columns+t;
                tensor[at]=bins[k].x;tensor[at+plane]=bins[k].y;
            }
        }
        progress(3+90*(start+std::min(core,length-start)/4)/length);
        model.run(tensor);
        progress(3+90*(start+std::min(core,length-start)*3/4)/length);
        std::fill(weights.begin(),weights.end(),0.f);std::fill(local.begin(),local.end(),0.f);
        for(int ch=0;ch<2;++ch)for(int t=0;t<columns;++t){
            std::fill(bins.begin(),bins.end(),Complex{});
            for(int k=0;k<keep;++k){
                int at=ch*(2*plane)+k*columns+t;
                bins[k]={tensor[at],tensor[at+plane]};
                if(k>0)bins[n-k]=bins[k].conj();
            }
            fft.inverse(bins);
            for(int j=0;j<n;++j){
                int at=t*hop-n+j;
                if(at<0||at>=core)continue;
                local[at*2+ch]+=bins[j].x*window[j];
                if(ch==0)weights[at]+=window[j]*window[j];
            }
        }
        for(int i=0;i<core&&start+i<length;++i){
            float blend=start==0?1.f:std::min(1.f,static_cast<float>(i)/border);
            for(int ch=0;ch<2;++ch){
                auto& dest=result[(start+i)*2+ch];
                float value=1.009f*local[i*2+ch]/std::max(1.e-7f,weights[i]);
                dest+=blend*(value-dest);
            }
        }
        if(start+core>=length)break;
    }
    return resample(result,2,44100,48000,frames);
}
}
