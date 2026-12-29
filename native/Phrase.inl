// Included in Commands.cpp. Only the serialized control owner touches this
// session. The callback sees an independent three-second tap and preview Clip.
namespace {
constexpr int phraseSeconds=3,phraseFrames=48000*phraseSeconds;
constexpr DWORD phraseBytes=sizeof(float)*96000*phraseSeconds;
struct PhraseLocal {
    void* data=nullptr;
    ~PhraseLocal(){if(data)LocalFree(data);}
};
HANDLE newPhraseMapping(std::string& key){
    File token;
    require(OpenProcessToken(GetCurrentProcess(),TOKEN_QUERY,&token.value)!=0,"User token unavailable");
    DWORD size=0;
    GetTokenInformation(token.value,TokenUser,nullptr,0,&size);
    std::vector<unsigned char> data(size);
    require(size&&GetTokenInformation(token.value,TokenUser,data.data(),size,&size),"User identity unavailable");
    LPWSTR text=nullptr;
    require(ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER*>(data.data())->User.Sid,&text)!=0,"User SID unavailable");
    PhraseLocal sid{text},descriptor;
    auto acl=std::wstring(L"D:P(A;;GA;;;")+text+L")";
    require(ConvertStringSecurityDescriptorToSecurityDescriptorW(acl.c_str(),SDDL_REVISION_1,&descriptor.data,nullptr)!=0,
            "Private buffer permissions unavailable");
    SECURITY_ATTRIBUTES security{sizeof(SECURITY_ATTRIBUTES),descriptor.data,FALSE};
    UCHAR nonce[16]{};
    require(BCryptGenRandom(nullptr,nonce,sizeof nonce,BCRYPT_USE_SYSTEM_PREFERRED_RNG)>=0,"Private buffer unavailable");
    constexpr char hex[]="0123456789abcdef";
    for(auto byte:nonce){key+=hex[byte>>4];key+=hex[byte&15];}
    auto name=L"Local\\RelayPhrase-"+std::wstring(key.begin(),key.end());
    HANDLE mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,&security,PAGE_READWRITE,0,phraseBytes,name.c_str());
    if(mapping&&GetLastError()==ERROR_ALREADY_EXISTS){CloseHandle(mapping);mapping=nullptr;}
    require(mapping!=nullptr,"Private buffer unavailable");
    return mapping;
}
void clearPlayback(Clip& clip)noexcept{
    if(clip.pcm.empty()||clip.refs.load())return;
    SecureZeroMemory(clip.pcm.data(),clip.pcm.size()*sizeof(float));
    std::vector<float>().swap(clip.pcm);
}
}
void Controller::finishPhrase() noexcept{
    mixer.phrase.cancel();
    if(phrase.playback.refs.load())mixer.stopSounds();
    if(phrase.memory){
        SecureZeroMemory(phrase.memory,phraseBytes);
        UnmapViewOfFile(phrase.memory);
        phrase.memory=nullptr;
    }
    if(phrase.mapping){CloseHandle(phrase.mapping);phrase.mapping=nullptr;}
    phrase.key.clear();
    phrase.ready=false;
    clearPlayback(phrase.playback);
}
void Controller::servicePhrase() noexcept{
    if(phrase.active()&&(!attached||phase!="attached"||locked||mixer.fault.load()!=NoFault||
       phrase.state!=mixer.status.load()||phrase.channel!=selectedChannel.load()||
       phrase.rate!=mixer.metrics.rate.load()||GetTickCount64()>=phrase.deadline||
       (!phrase.ready&&mixer.phrase.ticket()!=phrase.ticket)))finishPhrase();
    mixer.phrase.scrub();
    clearPlayback(phrase.playback);
}
std::string Controller::tryPhrase(const Args& a){
    require(a.size()>=3,"Expected a phrase action and channel or session");
    servicePhrase();
    if(a[1]=="BEGIN"){
        require(a.size()==3&&!phrase.busy(),"Finish the current recording or preview first.");
        int channel=num(a[2],1,3);
        poll(true);
        const auto flags=mixer.status.load();
        int rate=mixer.metrics.rate.load();
        require(attached&&phase=="attached"&&!locked&&has(flags,Online|Route|Headphones)&&!(flags&(Live|Mute))&&
                !mixer.fault.load()&&supported(rate)&&channel==selectedChannel.load(),
                "Check the selected microphone and disarm output first.");
        require(!mixer.history.mode()&&!mixer.mix.view().ticket&&!mixer.metrics.preview.load(),
                "Finish the current recording or preview first.");
        try{
            phrase.state=flags;phrase.channel=channel;phrase.rate=rate;
            phrase.mapping=newPhraseMapping(phrase.key);
            phrase.memory=static_cast<float*>(MapViewOfFile(phrase.mapping,FILE_MAP_READ|FILE_MAP_WRITE,0,0,phraseBytes));
            require(phrase.memory!=nullptr,"Private buffer unavailable");
            mixer.phraseChannel=channel;
            require(mixer.phrase.start(phraseSeconds,rate),"Private capture unavailable");
            phrase.ticket=mixer.phrase.ticket();phrase.deadline=GetTickCount64()+8000;
            require(uint32_t(phrase.ticket)&&flags==mixer.status.load()&&!mixer.fault.load(),"Audio route changed");
            return "OK\t"+phrase.key;
        }catch(...){finishPhrase();throw;}
    }
    require(phrase.active()&&phrase.key==a[2],"This recording has ended.");
    if(a[1]=="END"&&a.size()==3){finishPhrase();return "OK";}
    if(a[1]=="CHECK"&&a.size()==3){
        phrase.deadline=GetTickCount64()+8000;
        return phrase.playback.refs.load()?"OK\tplaying":"OK\tidle";
    }
    if(a[1]=="TAKE"&&a.size()==3&&!phrase.ready){
        auto take=mixer.phrase.view();
        require(take.ticket==phrase.ticket&&take.rate==phrase.rate,"This recording has ended.");
        if(take.frames<take.target)return "OK\twaiting";
        try{
            auto pcm=mixer.phrase.snapshot(take);
            WipeOnExit<float> clear{pcm};
            const int count=phraseSeconds*phrase.rate;
            require(pcm.size()==size_t(count)*2&&mixer.phrase.finish(take.ticket),"This recording has ended.");
            for(int i=0;i<count;i++)phrase.memory[i]=pcm[2*i];
            require(phrase.state==mixer.status.load()&&!mixer.fault.load(),"Audio route changed");
            phrase.ready=true;
            return "OK\tready\t"+std::to_string(phrase.rate);
        }catch(...){finishPhrase();throw;}
    }
    require(a[1]=="PLAY"&&a.size()==5&&phrase.ready,"Expected a ready phrase");
    auto& clip=phrase.playback;
    require(!clip.refs.load(),"Stop the current preview first.");
    try{
        Command command;
        auto& p=command.play;
        p.token=id(a[3]);
        num(a[4],phraseFrames,phraseFrames);
        // The user mapping never becomes a callback buffer or a cached pad.
        // Validate the private copy, even if a writer changes the mapping.
        std::vector<float> mono(phraseFrames);
        WipeOnExit<float> clear{mono};
        std::memcpy(mono.data(),phrase.memory,phraseFrames*sizeof(float));
        SecureZeroMemory(phrase.memory,phraseBytes);
        for(float v:mono)require(std::abs(v)<=1.f,"Invalid phrase samples");
        clip.rate=phrase.rate;
        p.end=phraseSeconds*phrase.rate;
        clip.pcm.resize(2*size_t(p.end));
        if(phrase.rate==48000){
            for(int i=0;i<p.end;i++)clip.pcm[2*i]=clip.pcm[2*i+1]=mono[i];
        }else{
            const Kernel kernel(phrase.rate);
            for(int i=0;i<p.end;i++){
                int64_t phaseIndex=(int64_t(i)*48000*Kernel::phases+phrase.rate/2)/phrase.rate;
                int first=int(phaseIndex/Kernel::phases)-15;
                const auto& taps=kernel.table[size_t(phaseIndex%Kernel::phases)];
                float v=0;
                for(int k=0;k<Kernel::taps;k++)v+=taps[k]*mono[std::clamp(first+k,0,phraseFrames-1)];
                clip.pcm[2*i]=clip.pcm[2*i+1]=std::clamp(v,-1.f,1.f);
            }
        }
        p.clip=&clip;p.id=INT_MAX;p.preview=true;p.liveSend=0;p.duck=false;p.copies=1;
        p.fadeIn=p.fadeOut=phrase.rate/200;
        require(phrase.state==mixer.status.load()&&!mixer.fault.load()&&mixer.send(command,phrase.state),
                "Private monitor unavailable");
        return "OK";
    }catch(...){finishPhrase();throw;}
}
