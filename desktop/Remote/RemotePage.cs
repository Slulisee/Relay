namespace Relay
{
    // Fixed client assets. Never interpolate a token, local path or user-controlled name.
    internal static class RemotePage
    {
        internal const string Html=@"<!doctype html>
<html lang='en'><head>
<meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'>
<title>Relay · Remote</title><style>
*{box-sizing:border-box}body{margin:0 auto;background:#11141a;color:#f4f4f8;font:16px/1.5 system-ui,sans-serif;max-width:860px;padding:0 18px 36px}
header,.row{display:flex;align-items:center;justify-content:space-between;gap:12px}
header{height:74px;border-bottom:1px solid #32363d}header strong{letter-spacing:-.8px;font-size:23px}
svg{vertical-align:middle;margin-right:8px;color:#90f0c5}
h1{font-size:26px;letter-spacing:-.7px;margin:28px 0 6px}
p,small,output{color:#bdc6d4}output{font-size:14px}
label,h2{display:block;margin:22px 0 9px;font-size:14px;font-weight:650}
input,button,select{background:#242933;color:inherit;font:inherit;border:1px solid #393e49;border-radius:11px;width:100%;padding:12px 14px;min-height:50px}
button{cursor:pointer;font-weight:600;touch-action:manipulation;user-select:none;-webkit-user-select:none}
button:disabled,select:disabled{opacity:.52;cursor:default}
button:focus-visible,input:focus-visible,select:focus-visible{outline:3px solid #aebafa;outline-offset:3px}
#pair{max-width:420px;margin:8vh auto}#pair button,#pads button[aria-pressed=true],#pads button:active{background:#90f0c5;color:#14251e;border-color:transparent}
#pair button{margin:14px 0}#stop,#mute{color:#ffb1b8;background:#3d242d;border-color:#603741}
#status[data-live=true]{color:#90f0c5}#error{color:#ffbd95;display:block;margin-top:8px}
#pads{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(136px,100%),1fr));gap:10px}
#pads button{min-height:86px;text-align:left;overflow-wrap:anywhere;line-height:1.28;touch-action:pan-y;-webkit-touch-callout:none}
#disconnect{width:auto;min-height:34px;padding:6px 12px;font-size:14px;color:#c5ccda}
#sticky{position:sticky;top:0;padding:14px 0 8px;background:#11141a}
#filter{margin-bottom:12px}#pads:empty:after{content:'No matching pads';color:#bdc6d4}
</style><script defer src='/controller.js'></script></head><body>
<header><strong><svg width='27' height='26' viewBox='0 0 27 26' fill='none' stroke='currentColor' stroke-width='3' stroke-linecap='round' aria-hidden='true'><path d='M2 11v4m6-10v16M14 2v22m6-16v10m5-7v4'/></svg>Relay</strong><output id='status' role='status'>Remote</output></header>
<section id='pair'><h1>Pair with this session</h1>
<p>In Relay, open Remote control and start the bridge. Enter your session token here.</p>
<label for='token'>Session token</label><input id='token' type='password' autocomplete='off' maxlength='48' spellcheck='false'>
<button id='join'>Connect</button><small>Your browser keeps the token in memory until you disconnect or reload.</small></section>
<main id='controls' hidden><div id='sticky'><div class='row'><button id='stop'>Stop sounds</button><button id='mute'>Mute only</button></div></div>
<label for='voice'>Microphone voice</label><select id='voice'></select>
<div class='row'><h2>Soundboard</h2><button id='disconnect'>Disconnect</button></div>
<input type='search' id='filter' placeholder='Find a sound' aria-label='Find a sound'><div id='pads'></div></main>
<output id='error' role='alert'></output>
</body></html>";

        internal const string Script=@"'use strict';
const by=id=>document.getElementById(id);
const client='web.'+Array.from(crypto.getRandomValues(new Uint32Array(4))).join('.');
let token='', serial=0, generation=0, pending=false, timer=0, live=false;
const keys=new Map(), buttons=new Map(), touches=new Map();
async function request(path,post=false,auth=token){
  const headers={Authorization:'Bearer '+auth,'X-Relay-Client':client};
  if(!post)headers['X-Relay-Held']=Array.from(keys.values(),v=>v.source).join(',');
  const res=await fetch('/v1/'+path,{method:post?'POST':'GET',headers,credentials:'omit',cache:'no-store',redirect:'error',keepalive:post});
  if(!res.ok)throw Error(res.status===401?'Enter the current session token.':res.status===409?'Check live output and mic selection on the PC.':'Relay did not accept this action.');
  return await res.json();
}
function problem(e){by('error').textContent=e.message||'Connection lost.';}
function action(path){by('error').textContent='';return request(path,true).catch(problem);}
function press(id,k){
  if(keys.has(k)||!live)return;
  const source='touch.'+(++serial), auth=token;
  const down=action('down?id='+encodeURIComponent(id)+'&source='+source);
  keys.set(k,{source,up:()=>down.then(()=>request('up?source='+source,true,auth)).catch(problem)});
}
function release(k){const press=keys.get(k);keys.delete(k);if(press)press.up();}
function finishTouch(k,tap){
  const t=touches.get(k);
  if(t){clearTimeout(t.timer);touches.delete(k);if(tap)press(t.id,k);}
  release(k);
}
function releaseAll(){for(const k of [...touches.keys()])finishTouch(k,false);for(const k of [...keys.keys()])release(k);}
function disconnect(){
  generation++;clearTimeout(timer);releaseAll();token='';live=false;pending=false;
  buttons.clear();by('pads').replaceChildren();by('voice').replaceChildren();by('filter').value='';
  by('controls').hidden=true;by('pair').hidden=false;by('status').textContent='Remote';by('status').dataset.live='false';
}
function createPad(p){
  const b=document.createElement('button');buttons.set(p.id,b);by('pads').appendChild(b);
  b.addEventListener('pointerdown',e=>{
    if(e.button!==0)return;
    const k=e.pointerId;b.setPointerCapture(k);
    if(e.pointerType!=='touch'){press(p.id,k);return;}
    const timer=setTimeout(()=>{touches.delete(k);press(p.id,k);},150);
    touches.set(k,{timer,id:p.id,x:e.clientX,y:e.clientY});
  });
  b.addEventListener('pointermove',e=>{
    const t=touches.get(e.pointerId);
    if(t&&Math.hypot(e.clientX-t.x,e.clientY-t.y)>9)finishTouch(e.pointerId,false);
  });
  for(const name of ['pointerup','pointercancel','lostpointercapture'])b.addEventListener(name,e=>finishTouch(e.pointerId,name==='pointerup'));
  b.addEventListener('contextmenu',e=>e.preventDefault());
  b.addEventListener('keydown',e=>{if(e.key===' '||e.key==='Enter'){e.preventDefault();if(!e.repeat)press(p.id,'key.'+p.id);}});
  b.addEventListener('keyup',e=>{if(e.key===' '||e.key==='Enter'){e.preventDefault();release('key.'+p.id);}});
  b.addEventListener('blur',()=>release('key.'+p.id));
  b.addEventListener('click',e=>{if(e.detail===0&&!keys.has('key.'+p.id)){const k='click.'+p.id;press(p.id,k);release(k);}});
  return b;
}
function filter(){
  const q=by('filter').value.toLowerCase();
  for(const b of buttons.values())b.hidden=!b.textContent.toLowerCase().includes(q);
}
function display(s){
  const status=by('status');
  live=s.armed&&!s.muted;
  if(!live)releaseAll();
  status.textContent=s.muted?'Muted':s.padsOnly&&live?'B1 · Pads only':s.stripMuted?'Mic strip muted':live?'Live output':'Disarmed';
  status.dataset.live=String(live);
  const voice=by('voice');
  if(!voice.options.length)for(const v of s.voices)voice.add(new Option(v.name,v.id));
  if(document.activeElement!==voice)voice.value=String(s.voice);
  voice.disabled=!live||!!s.stripMuted;by('mute').disabled=s.muted;
  const ids=new Set();
  for(const p of s.pads){
    ids.add(p.id);const b=buttons.get(p.id)||createPad(p);
    if(b.textContent!==p.name)b.textContent=p.name;
    b.setAttribute('aria-pressed',String(p.playing));b.disabled=!live;
  }
  for(const [id,b] of buttons)if(!ids.has(id)){b.remove();buttons.delete(id);}
  filter();by('pair').hidden=true;by('controls').hidden=false;
}
async function refresh(){
  if(!token||pending||document.hidden)return;
  clearTimeout(timer);pending=true;const g=generation;
  try{const state=await request('state');if(g===generation)display(state);}
  catch(e){if(g===generation){disconnect();problem(e);}}
  finally{if(g===generation){pending=false;timer=setTimeout(refresh,600);}}
}
function connect(){
  const value=by('token').value.replace(/\s+/g,'').toUpperCase();
  by('token').value='';by('error').textContent='';
  if(!/^[A-F0-9]{32}$/.test(value)){problem(Error('Enter the 32-character token shown in Relay.'));return;}
  disconnect();token=value;refresh();
}
by('join').onclick=connect;by('token').onkeydown=e=>{if(e.key==='Enter')connect();};
by('disconnect').onclick=disconnect;by('filter').oninput=filter;
by('stop').onclick=()=>{releaseAll();action('stop');};by('mute').onclick=()=>{releaseAll();action('mute');};
by('voice').onchange=e=>action('voice?id='+encodeURIComponent(e.target.value));
document.addEventListener('visibilitychange',()=>document.hidden?releaseAll():refresh());
window.addEventListener('blur',releaseAll);window.addEventListener('pagehide',disconnect);";
    }
}
