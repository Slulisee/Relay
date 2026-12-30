'use strict';
const assert=require('node:assert/strict');
const {test}=require('node:test');
const {Bridge}=require('./io.relay.audio.sdPlugin/plugin.js');

const token='9A'.repeat(16);
const pause=()=>new Promise(resolve=>setImmediate(resolve));

function setup(t,locale){
    const events=[], requests=[];
    const b=new Bridge('mock',event=>events.push(event),locale);
    const state={armed:true,muted:false,voice:0,pads:[{id:'12',name:'Bell',playing:false}],
        voices:[{id:0,name:'Clean'},{id:5,name:'Broken link'}]};
    const cfg={mode:'pad',id:'12'};
    const reply=async(url,opt)=>{
        const u=new URL(url);
        assert.equal(u.origin,'http://127.0.0.1:47632');
        assert.equal(opt.headers.Authorization,'Bearer '+token);
        assert.match(opt.headers['X-Relay-Client'],/^[\w.-]{1,64}$/);
        assert.ok(!url.includes(token));
        assert.equal(opt.redirect,'error');
        assert.equal(opt.method,u.pathname==='/v1/state'?'GET':'POST');
        requests.push({path:u.pathname.slice(4),query:Object.fromEntries(u.searchParams),client:opt.headers['X-Relay-Client']});
        return {ok:true,json:async()=>opt.method==='GET'?structuredClone(state):{ok:true}};
    };
    const previous=global.fetch;
    global.fetch=reply;
    t.after(async()=>{try{await b.stop();}finally{global.fetch=previous;}});
    const send=(event,payload={},context='ctx',device='one')=>b.onMessage({event,payload,context,device});
    const open=()=>send('willAppear',{settings:cfg});
    const pair=()=>send('sendToPlugin',{kind:'pair',token});
    const posts=()=>requests.filter(e=>e.path!=='state');
    const last=event=>events.filter(e=>e.event===event).at(-1)?.payload;
    return {b,events,requests,posts,last,state,send,open,pair,reply};
}

test('token entry, user settings, large library and missing pads',async t=>{
    const {open,pair,events,requests,last,send,state,b}=setup(t);
    open();
    assert.equal(last('setTitle').title,'Pair Relay');
    send('sendToPlugin',{kind:'pair',token:'not-a-token'});
    assert.equal(events.some(e=>e.event==='setGlobalSettings'),false);
    assert.deepEqual(requests,[]);
    state.pads.push(...Array.from({length:300},(_,i)=>({id:String(1000+i),name:'Bell '+i})));
    pair();await pause();
    assert.equal(last('setTitle').title,'Bell');
    assert.equal(last('sendToPropertyInspector').pads.length,180);
    assert.equal(b.token,token);
    send('sendToPlugin',{kind:'search',value:'bell 299'});
    assert.deepEqual(last('sendToPropertyInspector').pads,[{id:'1299',name:'Bell 299'}]);
    send('sendToPlugin',{kind:'save',settings:{mode:'pad',id:'1299',label:'Bell 299',token}});
    assert.deepEqual(last('setSettings'),{mode:'pad',id:'1299'});
    state.pads.pop();await b.refresh();
    assert.equal(last('setTitle').title,'Missing');
    assert.ok(!JSON.stringify(events).includes(token));
    send('keyDown');
    assert.equal(events.at(-1).event,'showAlert');
    send('sendToPlugin',{kind:'forget'});
    assert.equal(b.token,'');
    assert.equal(last('setTitle').title,'Pair Relay');
});

test('rapid tap, host repeats and delayed acknowledgement keep one ordered press/release pair',async t=>{
    const {open,pair,send,posts,b,reply}=setup(t);
    open();pair();await pause();
    let finish;
    const pending=new Promise(resolve=>{finish=resolve;});
    global.fetch=async(url,opt)=>{
        const result=await reply(url,opt);
        if(url.includes('/down?'))await pending;
        return result;
    };
    send('keyDown');send('keyDown');send('keyUp');
    await pause();
    assert.deepEqual(posts().map(e=>e.path),['down']);
    finish();
    await Promise.all([...b.releasing]);
    assert.deepEqual(posts().map(e=>e.path),['down','up']);
    const [down,up]=posts();
    assert.equal(down.query.id,'12');
    assert.match(down.query.source,/^[\w.-]{1,64}$/);
    assert.equal(down.query.source,up.query.source);
    assert.equal(down.client,up.client);
});

test('device loss, profile switch and shutdown release every pad',async t=>{
    const {open,pair,send,posts,b}=setup(t);
    open();pair();await pause();
    for(const event of ['deviceDidDisconnect','willDisappear','stop']){
        open();send('keyDown');
        if(event==='stop')await b.stop();else send(event);
        await pause();
    }
    assert.deepEqual(posts().map(p=>p.path),['down','up','down','up','down','up']);
    assert.equal(new Set(posts().map(p=>p.query.source)).size,3);
    assert.equal(b.pressed.size,0);
});

test('lost release retires orphaned heartbeat',async t=>{
    const {open,pair,send,b,reply,requests}=setup(t);
    open();pair();await pause();
    const before=b.client;
    global.fetch=(url,opt)=>url.includes('/up?')?Promise.reject(new Error('timeout')):reply(url,opt);
    send('keyDown');send('keyUp');
    await pause();await b.refresh();
    assert.notEqual(b.client,before);
    assert.equal(requests.at(-1).client,b.client);
    assert.equal(b.pressed.size,0);
});

test('voice, safety keys, LED updates and output disarm',async t=>{
    const {open,pair,send,posts,state,b,last}=setup(t);
    open();pair();await pause();
    state.pads[0].playing=true;await b.refresh();
    assert.equal(last('setState').state,1);
    state.armed=false;await b.refresh();send('keyDown');send('keyUp');
    const bind=(mode,id='')=>send('didReceiveSettings',{settings:{mode,id}});
    bind('voice','5');send('keyDown');send('keyUp');
    assert.deepEqual(posts(),[]);
    await pause();
    state.armed=true;await b.refresh();
    send('keyDown');send('keyUp');await pause();
    state.voice=5;await b.refresh();
    assert.equal(last('setState').state,1);
    bind('stop');send('keyDown');send('keyUp');
    bind('mute');send('keyDown');send('keyUp');await pause();
    state.muted=true;await b.refresh();
    assert.equal(last('setTitle').title,'Muted');
    assert.deepEqual(posts().map(p=>p.path),['voice','stop','mute']);
    assert.equal(posts()[0].query.id,'5');
    global.fetch=async()=>({ok:false,status:401});
    await b.refresh();
    assert.equal(last('setTitle').title,'Pair Relay');
});

test('interrupted voice keeps its assigned key name, stays unlit and remains retryable',async t=>{
    const {open,pair,send,posts,state,b,last}=setup(t);
    open();pair();await pause();
    const bind=id=>send('didReceiveSettings',{settings:{mode:'voice',id}});
    bind(0);
    assert.equal(last('setTitle').title,'Clean');
    assert.equal(last('setState').state,1); // Older bridges omit voiceState.
    for(const [status,id,notice] of [
        ['waiting',0,'Speech muted · Voice lock'],
        ['paused',5,'Speech muted'],
        ['fallback',5,'Radio fallback']
    ]){
        state.voice=id;state.voiceState=status;
        await b.refresh();bind(id);
        assert.equal(last('setTitle').title,id===0?'Clean':'Broken li…');
        assert.equal(last('setState').state,0);
        assert.equal(last('sendToPropertyInspector').status,notice+' · Reselect to retry');
        send('keyDown');send('keyUp');await pause();
        assert.equal(last('setState').state,0);
        bind(id===0?5:0);
        assert.equal(last('setState').state,0);
        assert.equal(last('setTitle').title,id===0?'Broken li…':'Clean');
        bind(id);
    }
    assert.deepEqual(posts().map(p=>[p.path,p.query]),['0','5','5'].map(id=>['voice',{id}]));
    state.voiceState='ready';await b.refresh();
    assert.equal(last('setState').state,1);
    assert.equal(last('setTitle').title,'Broken li…');
});

for(const [locale,muted,radio,retry] of [
    ['de-DE','Sprache stumm','Funkersatz','Erneut auswählen'],
    ['fr','Micro coupé','Secours radio','Resélectionnez pour réessayer'],
    ['es-MX','Voz silenciada','Voz de radio','Vuelve a seleccionar'],
    ['unknown','Speech muted','Radio fallback','Reselect to retry']
])test('localized interruption status in the inspector for '+locale,async t=>{
    const {open,pair,state,b,last}=setup(t,locale);
    state.voiceState='paused';open();pair();await pause();
    assert.equal(last('sendToPropertyInspector').status,muted+' · '+retry);
    state.voiceState='fallback';await b.refresh();
    assert.equal(last('sendToPropertyInspector').status,radio+' · '+retry);
    state.muted=true;await b.refresh();
    assert.equal(last('sendToPropertyInspector').status,'Muted');
});
