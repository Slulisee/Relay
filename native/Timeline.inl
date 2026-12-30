// Included by Mixer.cpp inside namespace relay. The control thread builds
// a whole plan in an idle record, then publishes one marker in normal FIFO
// order. Payloads are immutable until the callback retires the record.
bool Mixer::schedule(int handle,int durationFrames,const TimedCue* events,int count,uint64_t expectedState)noexcept {
    const auto flags=status.load();
    const int rate=metrics.rate.load();
    if(!session||!enabled.load()||fault.load()!=NoFault||epoch(flags)!=epoch(expectedState)||
       !has(flags,Online|Route|Live)||(flags&Mute)||!supported(rate)||
       handle<=0||!events||count<1||count>cueLimit||durationFrames<=0||durationFrames>180*rate)return false;

    // Reject the whole request before acquiring references. No partial starts
    // and no waiting behind more than one callback of ordinary traffic.
    if(queue.pending()>=commandBudget){++metrics.overflows;return false;}
    int index=-1;
    for(int k=0;k<timelineLimit;k++){
        int i=(nextTimeline+k)%timelineLimit;
        int owner=session->timelines[i].owner.load(std::memory_order_acquire);
        if(owner==handle)return false;
        if(owner==-handle||(owner<=0&&index<0))index=i;
    }
    if(index<0){++metrics.overflows;return false;}
    int previous=-1;
    for(int i=0;i<count;i++){
        const auto& cue=events[i];
        if(cue.frame<previous||cue.frame>=durationFrames||cue.frame<0)return false;
        previous=cue.frame;
        const auto& c=cue.action;
        if(c.op==Op::Trigger){
            const auto& p=c.play;
            if(!p.clip||p.stream||p.preview||p.id<=0||p.token<=0||p.clip->rate!=rate||
               p.start<p.clip->headStart||p.start<0||p.end<=p.start||p.end>p.clip->frames()||
               int64_t(p.end)-p.clip->headStart>int64_t(p.clip->pcm.size()/2)||
               p.crossfade<0||p.crossfade>(p.end-p.start)/2||(p.crossfade&&!p.loop))return false;
            for(int j=0;j<i;j++)if(events[j].action.op==Op::Trigger&&
                events[j].action.play.token==p.token)return false;
        }else if(c.op==Op::SceneRamp){
            if(c.id<=0||!std::isfinite(c.itemLevel)||c.itemLevel<0||c.itemLevel>2||
                c.itemValue<=0||c.itemValue>180*rate)return false;
        }else if(c.op!=Op::StopId||c.id<=0)return false;
    }
    auto& t=session->timelines[index];
    t.count=count;t.duration=durationFrames;t.generation=epoch(flags);t.stop=stopRequest.load();
    t.canceled=false;t.skip=0;t.progress=0;t.started=0;
    t.next=0;t.position=0;t.pending=0;t.accepted=0;
    for(int i=0;i<count;i++){
        const auto& c=events[i].action;
        auto& e=t.events[i];
        e={events[i].frame,c.op,c.play,c.id,c.itemValue,c.itemLevel};
        if(c.op==Op::Trigger){
            e.play.order=++triggerOrder;
            if(e.play.clip->stream)e.play.residentEnd=e.play.end;
            e.play.clip->refs.fetch_add(1,std::memory_order_relaxed);
            t.pending|=uint64_t(1)<<i;
        }
    }
    Command start;
    start.op=Op::BeginSchedule;start.id=index;start.generation=t.generation;start.stop=t.stop;
    t.owner.store(handle,std::memory_order_release);
    if(status.load()!=flags||!queue.push(start)){
        t.discard(t.pending);t.owner=0;return false;
    }
    nextTimeline=(index+1)%timelineLimit;
    return true;
}
void Mixer::cancelSchedule(int handle)noexcept {
    if(handle<=0||!session)return;
    for(auto& t:session->timelines){
        const int owner=t.owner.load(std::memory_order_acquire);
        if(owner==handle||owner==-handle){t.canceled.store(true,std::memory_order_release);return;}
    }
}
bool Mixer::scheduleProgress(int handle,int& frame,uint64_t& started)const noexcept {
    frame=0;started=0;
    if(handle<=0||!session)return false;
    for(const auto& t:session->timelines){
        const int owner=t.owner.load(std::memory_order_acquire);
        if(owner!=handle&&owner!=-handle)continue;
        if(t.canceled.load()||t.generation!=epoch(status.load())||t.stop!=stopRequest.load())return false;
        frame=t.progress.load(std::memory_order_acquire);
        started=t.started.load(std::memory_order_relaxed);
        // The next callback can add bits between these two loads. The mask
        // is monotonic. Keep only starts strictly before the observed cursor.
        for(int i=0;i<t.count;++i)if(t.events[i].frame>=frame){
            started&=(uint64_t(1)<<i)-1;
            break;
        }
        return t.owner.load(std::memory_order_acquire)!=0;
    }
    return false;
}
void Mixer::Timeline::discard(uint64_t mask)noexcept {
    mask&=pending;pending&=~mask;
    while(mask){
        // Release a copy. The producer may still inspect the immutable
        // token, pad ID and group, but never dereferences queued clip pointers.
        auto p=events[std::countr_zero(mask)].play;
        p.releaseClip();
        mask&=mask-1;
    }
}
void Mixer::finishTimeline(Timeline& t,bool completed)noexcept {
    const int handle=t.owner.load(std::memory_order_relaxed);
    t.discard(t.pending);
    for(auto& s:slots)if(s.clip&&s.schedule==handle)fade(s);
    if(completed){
        t.started.store(t.accepted,std::memory_order_relaxed);
        t.progress.store(t.duration,std::memory_order_release);
    }
    t.owner.store(completed?-handle:0,std::memory_order_release);
}
void Mixer::fire(Timeline& t,int frame)noexcept {
    t.discard(t.skip.load(std::memory_order_acquire));
    const auto handle=t.owner.load(std::memory_order_relaxed);
    while(t.next<t.count&&t.events[t.next].frame<=frame){
        const uint64_t bit=uint64_t(1)<<t.next;
        const auto& e=t.events[t.next++];
        if(e.op==Op::Trigger){
            if(t.pending&bit){
                t.pending&=~bit;
                if(trigger(e.play,handle))t.accepted|=bit;
            }
        }else{
            // Resolve in source order: later copies, board presses and
            // other held scenes sharing this pad are independent.
            for(int i=0;i<limit;i++){
                auto& s=slots[i];
                if(!s.clip||s.release||s.schedule!=handle||s.id!=e.id)continue;
                if(e.op==Op::StopId)fade(s);
                else if(!s.fadeLeft)s.setLevel(e.level,e.frames);
            }
        }
    }
}
void Mixer::advanceTimelines(int offset,uint64_t state)noexcept {
    int kept=0;
    for(int i=0;i<runningCount;i++){
        auto& t=*running[i];
        const int now=t.position+offset;
        if(t.canceled.load(std::memory_order_acquire)||t.stop!=lastStop||
           !has(state,Route|Live)||(state&Mute))finishTimeline(t,false);
        else if(now>=t.duration)finishTimeline(t,true);
        else {
            fire(t,now);
            running[kept++]=&t;
        }
    }
    runningCount=kept;
}
int Mixer::nextBoundary(int frames)const noexcept {
    int end=frames;
    for(int i=0;i<runningCount;i++){
        const auto& t=*running[i];
        const int next=t.next<t.count?t.events[t.next].frame:t.duration;
        end=std::min(end,next-t.position);
    }
    return end;
}
void Mixer::publishTimelines(int frames)noexcept {
    int kept=0;
    for(int i=0;i<runningCount;i++){
        auto& t=*running[i];
        t.position+=frames;
        if(t.position>=t.duration)finishTimeline(t,true);
        else{
            t.started.store(t.accepted,std::memory_order_relaxed);
            t.progress.store(t.position,std::memory_order_release);
            running[kept++]=&t;
        }
    }
    runningCount=kept;
}
