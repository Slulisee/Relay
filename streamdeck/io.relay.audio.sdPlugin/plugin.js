// Relay's opt-in Stream Deck bridge. Requires the Node runtime bundled with Stream Deck.
'use strict';
const {randomUUID} = require('node:crypto');
const target = 'http://127.0.0.1:47632/v1/';
const action = 'io.relay.audio.control';
const modes = new Set(['pad','voice','stop','mute']);
const notices={
    en:{muted:'Speech muted',radio:'Radio fallback',lock:'Voice lock',retry:'Reselect to retry'},
    de:{muted:'Sprache stumm',radio:'Funkersatz',lock:'Stimmsperre',retry:'Erneut auswählen'},
    fr:{muted:'Micro coupé',radio:'Secours radio',lock:'Voix verrouillée',retry:'Resélectionnez pour réessayer'},
    es:{muted:'Voz silenciada',radio:'Voz de radio',lock:'Voz bloqueada',retry:'Vuelve a seleccionar'}
};

function binding(input = {}) {
    const mode = modes.has(input.mode) ? input.mode : 'pad';
    const id = typeof input.id === 'number' || typeof input.id === 'string' ? String(input.id).slice(0,128) : '';
    return {mode, id};
}
function title(value){
    const text=String(value).replace(/\s+/g,' ').trim();
    return text.length<=10?text:text.slice(0,9)+'…';
}
class Bridge {
    constructor(uuid,emit,language='en'){
        this.uuid=uuid;
        this.notices=notices[String(language).slice(0,2).toLowerCase()]||notices.en;
        this.client='deck.'+randomUUID();
        this.emit=emit;
        this.keys=new Map();
        this.pressed=new Map();
        this.releasing=new Set();
        this.token='';
        this.session=0;
        this.state=null;
        this.issue='Pair Relay';
        this.refreshing=false;
        this.stopped=false;
    }
    send(event,context,payload){
        this.emit(payload===undefined ? {event,context}:{event,context,payload});
    }
    async call(path,method='GET',token=this.token,client=this.client){
        if(!token) throw new Error('Pair Relay');
        const headers={Authorization:'Bearer '+token,'X-Relay-Client':client};
        if(path==='state')headers['X-Relay-Held']=[...this.pressed.values()]
            .filter(p=>p.mode==='pad'&&p.client===client).slice(0,32).map(p=>p.source).join(',');
        const res=await fetch(target+path, {
            method,headers,
            signal:AbortSignal.timeout(1400),redirect:'error',cache:'no-store'
        });
        if(res.status===401||res.status===403) throw new Error('Pair Relay');
        if(!res.ok) throw new Error('Relay rejected the request');
        const result=await res.json();
        if(method==='POST' && result?.ok!==true)throw new Error('Action refused');
        return result;
    }
    updateToken(next){
        if(typeof next!=='string'||next&&!/^[A-F0-9]{32}$/.test(next))return;
        if(next===this.token)return;
        for(const ctx of [...this.pressed.keys()])this.up(ctx);
        this.client='deck.'+randomUUID();
        this.token=next;
        this.session++;
        this.state=null;
        this.issue=next?'Checking':'Pair Relay';
        this.refreshing=false;
        this.redraw();
        this.refresh();
    }
    async refresh(){
        if(this.stopped||this.refreshing||!this.token||!this.keys.size)return;
        const id=this.session;
        this.refreshing=true;
        try{
            const info=await this.call('state');
            if(id!==this.session)return;
            if(!Array.isArray(info?.pads)||!Array.isArray(info?.voices))throw new Error('Bad response');
            this.state=info;this.issue='';
        }catch(e){
            if(id!==this.session)return;
            this.state=null;
            this.issue=e.message==='Pair Relay'?'Pair Relay':'Offline';
        }finally{
            if(id===this.session){this.refreshing=false;this.redraw();}
        }
    }
    details(settings){
        const {id,mode}=settings;
        const data=this.state;
        if(mode==='pad')return data?.pads.find(p=>String(p.id)===id);
        if(mode==='voice')return data?.voices.find(p=>String(p.id)===id);
        return {name:mode==='stop'?'Stop':'Mute'};
    }
    interruption(){
        const status=this.state?.voiceState;
        if(status==='fallback')return this.notices.radio;
        if(status==='waiting')return this.notices.muted+' · '+this.notices.lock;
        if(status==='paused')return this.notices.muted;
        return '';
    }
    draw(ctx){
        const key=this.keys.get(ctx);
        if(!key)return;
        const cfg=key.settings,mode=cfg.mode,item=this.details(cfg);
        const state=this.state,down=this.pressed.has(ctx);
        let lit=false;
        let label=this.issue||'Assign';
        if(state){
            label=item?title(item.name):cfg.id?'Missing':'Assign';
            if(mode==='pad')lit=!!item?.playing||down;
            // The key still selects its assigned voice, including Clean. Only suppress the active light.
            if(mode==='voice')lit=!!item&&String(state.voice)===cfg.id&&!this.interruption();
            if(mode==='mute'){lit=!!state.muted;label=lit?'Muted':'Mute';}
            if(mode==='stop')lit=down;
        }
        if(key.lit!==lit){
            this.send('setState',ctx,{state:lit?1:0});
            key.lit=lit;
        }
        if(key.label!==label){
            this.send('setTitle',ctx,{title:label,target:0});
            key.label=label;
        }
    }
    inspector(ctx,force=false){
        const key=this.keys.get(ctx);
        if(!key?.inspecting)return;
        const summarize=rows=>(rows||[]).filter(row=>String(row.name).toLowerCase().includes(key.search))
            .slice(0,180).map(row=>({id:String(row.id),name:String(row.name).slice(0,100)}));
        const notice=this.interruption();
        const status=this.issue||(this.state?.muted?'Muted':!this.state?.armed?'Output disarmed':notice?
            notice+' · '+this.notices.retry:'Live output enabled');
        const payload={kind:'data',status,
            paired:Boolean(this.token),settings:key.settings,pads:summarize(this.state?.pads),
            voices:summarize(this.state?.voices)};
        const serialized=JSON.stringify(payload);
        if(force||key.sent!==serialized){
            this.emit({event:'sendToPropertyInspector',context:ctx,action,payload});
            key.sent=serialized;
        }
    }
    redraw(){
        for(const ctx of this.keys.keys()){this.draw(ctx);this.inspector(ctx);}
    }
    down(ctx){
        const key=this.keys.get(ctx);
        if(!key||this.pressed.has(ctx))return;
        const {mode,id}=key.settings;
        const data=this.state;
        if(!data||!this.details(key.settings)||((mode==='pad'||mode==='voice')&&(!data.armed||data.muted))){
            this.send('showAlert',ctx);this.refresh();return;
        }
        const source='deck.'+randomUUID();
        const path=mode==='pad'?'down?'+new URLSearchParams({id,source}):
            mode==='voice'?'voice?'+new URLSearchParams({id}):mode;
        const token=this.token;
        const request=this.call(path,'POST',token).catch(()=>{
            this.send('showAlert',ctx);
        }).finally(()=>this.refresh());
        this.pressed.set(ctx,{mode,source,request,token,client:this.client});
        this.draw(ctx);
    }
    up(ctx){
        const held=this.pressed.get(ctx);
        if(!held)return;
        this.pressed.delete(ctx);
        this.draw(ctx);
        if(held.mode!=='pad')return;
        // A quick key release must not reach Relay before the corresponding press.
        // Never replay a failed down command. Still send up if the reply was lost.
        const release=held.request.then(()=>this.call('up?source='+encodeURIComponent(held.source),'POST',held.token,held.client))
            .catch(()=>{
                this.send('showAlert',ctx);
                // Retire this heartbeat so an orphaned hold expires in Relay.
                if(this.client===held.client){
                    this.client='deck.'+randomUUID();
                    for(const id of [...this.pressed.keys()])this.up(id);
                }
            }).finally(()=>{this.releasing.delete(release);this.refresh();});
        this.releasing.add(release);
    }
    forget(ctx){
        this.up(ctx);this.keys.delete(ctx);
    }
    onMessage(message){
        const {event,context:ctx,payload={},device}=message;
        if(event==='deviceDidDisconnect'){
            for(const [id,key] of this.keys)if(key.device===device)this.forget(id);
            return;
        }
        if(!ctx||message.action&&message.action!==action)return;
        if(event==='willAppear'){
            this.forget(ctx);
            this.keys.set(ctx,{device,settings:binding(payload.settings),search:'',inspecting:false});
            this.draw(ctx);this.refresh();return;
        }
        const key=this.keys.get(ctx);
        if(!key)return;
        switch(event){
        case 'willDisappear':this.forget(ctx);break;
        case 'didReceiveSettings':
            this.up(ctx);key.settings=binding(payload.settings);this.draw(ctx);this.inspector(ctx);break;
        case 'keyDown':this.down(ctx);break;
        case 'keyUp':this.up(ctx);break;
        case 'propertyInspectorDidDisappear':key.inspecting=false;break;
        case 'sendToPlugin':
            key.inspecting=true;
            switch(payload.kind){
            case 'pair':{
                const token=String(payload.token||'').trim();
                if(!/^[A-F0-9]{32}$/.test(token))return;
                this.updateToken(token);break;
            }
            case 'forget':
                this.updateToken('');break;
            case 'save':
                this.up(ctx);
                key.settings=binding(payload.settings);
                this.send('setSettings',ctx,key.settings);
                this.draw(ctx);break;
            case 'search':
                key.search=String(payload.value||'').toLowerCase().slice(0,80);break;
            case 'refresh':key.search='';this.refresh();break;
            default:return;
            }
            this.inspector(ctx,true);break;
        }
    }
    async stop(){
        this.stopped=true;
        for(const ctx of [...this.keys.keys()])this.forget(ctx);
        await Promise.allSettled([...this.releasing]);
    }
}
function start(argv){
    const arg=name=>{const i=argv.indexOf('-'+name);return i<0?'':argv[i+1];};
    const port=Number(arg('port')),uuid=arg('pluginUUID'),event=arg('registerEvent');
    if(!Number.isInteger(port)||port<1||port>65535||!uuid||!event)throw new Error('Start through Stream Deck');
    const ws=new WebSocket('ws://127.0.0.1:'+port);
    let language;
    try{language=JSON.parse(arg('info')||'{}').application?.language;}catch{/* Older hosts may omit locale information. */}
    const bridge=new Bridge(uuid,msg=>{if(ws.readyState===WebSocket.OPEN)ws.send(JSON.stringify(msg));},language);
    let timer;
    function tick(){
        if(bridge.stopped)return;
        bridge.refresh();
        const many=bridge.state?.pads?.length>500;
        timer=setTimeout(tick,!bridge.pressed.size&&(!bridge.state||many)?2000:550);
    }
    ws.onopen=()=>{
        ws.send(JSON.stringify({event,uuid}));
        tick();
    };
    ws.onmessage=e=>{
        try {bridge.onMessage(JSON.parse(e.data));} catch { /* malformed host message */ }
    };
    ws.onclose=async()=>{clearTimeout(timer);await bridge.stop();process.exit(0);};
    ws.onerror=()=>ws.close();
}
if(require.main===module)start(process.argv.slice(2));
module.exports={Bridge};
