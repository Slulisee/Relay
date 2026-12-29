'use strict';
const byId=id=>document.getElementById(id);
const mode=byId('mode'),target=byId('target'),query=byId('query');
let data={},cfg={},initial=true,send=()=>{},timer;
function draw(){
    const list=mode.value==='voice'?data.voices:data.pads;
    const items=['pad','voice'].includes(mode.value);
    byId('items').hidden=!items;
    byId('targetLabel').textContent=mode.value==='voice'?'Voice':'Sound';
    byId('help').textContent={
        pad:'Follows your pad mode. Hold pads stop on release. Live output must be enabled in Relay.',
        voice:'The selected voice stays active. Choose Clean for a dedicated reset key.',
        stop:'Stops all sounds and keeps your selected voice.',
        mute:'Latches output mute. Clear mute manually in Relay.'
    }[mode.value];
    const current=target.value||((cfg.mode===mode.value)&&cfg.id)||'';
    target.replaceChildren(new Option('Choose…',''));
    for(const entry of list||[])target.add(new Option(entry.name,String(entry.id)));
    target.value=Array.from(target.options).some(o=>o.value===current)?current:'';
    byId('save').disabled=!data.paired||items&&!target.value;
    byId('forget').disabled=!data.paired;
    byId('pairHint').textContent=data.paired?'Paired for this session.':'Pair again after restarting Relay or Stream Deck.';
    byId('status').textContent=data.status||'Connecting';
}
mode.onchange=()=>{target.value='';query.value='';send({kind:'search',value:''});draw();};
target.onchange=draw;
query.oninput=()=>{clearTimeout(timer);timer=setTimeout(()=>send({kind:'search',value:query.value}),130);};
byId('save').onclick=()=>{
    const items=['voice','pad'].includes(mode.value);
    if(items&&!target.value)return;
    cfg={mode:mode.value,id:items?target.value:''};
    send({kind:'save',settings:cfg});
    byId('save').textContent='Assigned';
    setTimeout(()=>{byId('save').textContent='Assign key';},1200);
};
byId('refresh').onclick=()=>{query.value='';send({kind:'refresh'});};
byId('pair').onclick=()=>{
    const token=byId('token').value.trim();
    if(!/^[A-F0-9]{32}$/.test(token)){
        byId('pairHint').textContent='Paste the 32-character token from Relay.';
        return;
    }
    send({kind:'pair',token});
    byId('token').value='';
};
byId('forget').onclick=()=>{send({kind:'forget'});byId('settings').open=true;};
window.connectElgatoStreamDeckSocket=(port,uuid,event,info,actionInfo)=>{
    const {action,context}=JSON.parse(actionInfo);
    const socket=new WebSocket('ws://127.0.0.1:'+Number(port));
    send=payload=>{if(socket.readyState===WebSocket.OPEN)socket.send(JSON.stringify({event:'sendToPlugin',action,context,payload}));};
    socket.onopen=()=>{socket.send(JSON.stringify({event,uuid}));send({kind:'refresh'});};
    socket.onmessage=message=>{
        let packet;
        try{packet=JSON.parse(message.data);}catch{return;}
        if(packet.event!=='sendToPropertyInspector'||packet.payload?.kind!=='data')return;
        data=packet.payload;
        if(initial){
            cfg=data.settings||{};
            mode.value=cfg.mode||'pad';
            initial=false;
        }
        if(data.status==='Pair Relay')byId('settings').open=true;
        else if(data.paired&&!['Checking','Offline'].includes(data.status))byId('settings').open=false;
        draw();
    };
    socket.onclose=()=>{byId('status').textContent='Disconnected';byId('save').disabled=true;};
};
