namespace Relay
{
    // Fixed client assets. Never interpolate a token, local path or user-controlled name.
    internal static class RemotePage
    {
        internal const string Html=@"<!doctype html>
<html lang='en'><head>
<meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1, viewport-fit=cover'>
<meta name='color-scheme' content='light dark'>
<title>Relay · Remote</title><style>
:root{color-scheme:light;--bg:#f4f3ed;--fg:#1a1b18;--sub:#62635b;--panel:#fffef9;--line:#d3d3cc;--good:#157045;--accent:#ff6b35;--error:#94280e;--pad:clamp(12px,4vw,25px)}
:root[data-theme=dark]{color-scheme:dark;--bg:#191a18;--fg:#faf9f2;--sub:#c0c1ba;--panel:#292b27;--line:#484a44;--good:#98ebbf;--error:#ffa88f}
*{box-sizing:border-box} [hidden]{display:none!important}
body{margin:0 auto;padding:env(safe-area-inset-top) max(var(--pad),env(safe-area-inset-right)) 0 max(var(--pad),env(safe-area-inset-left));background:var(--bg);color:var(--fg);font:16px/1.35 -apple-system,BlinkMacSystemFont,'Segoe UI',system-ui,sans-serif;max-width:950px}
header,.row,.logo,.meta,.dock,.name,.actions{display:flex;align-items:center}
header{height:68px;gap:4px}svg{display:block;flex-shrink:0}header svg,.dock svg,.bar svg{width:21px;height:21px;stroke:currentColor;fill:none;stroke-width:1.9;stroke-linecap:round;stroke-linejoin:round}
.logo{margin-right:auto;gap:7px;letter-spacing:-1.25px;font-size:26px;font-weight:850}
.logo svg{color:#ff632d;width:30px;height:30px;fill:currentColor;stroke:none}
#status{display:flex;align-items:center;gap:6px;color:var(--sub);font-size:13px;font-weight:600;line-height:1.15;max-width:42%}
#status:before{content:'';flex:none;width:8px;height:8px;border-radius:100%;background:currentColor}#status[data-live=true]{color:var(--good)}
input,button,select{color:inherit;background:var(--panel);border:0;font:inherit;width:100%;padding:10px 12px;border-radius:10px;min-height:46px;min-width:0}
input{border:1px solid var(--line);font-size:16px}button{cursor:pointer;line-height:1.17;font-weight:600;touch-action:manipulation;user-select:none;-webkit-tap-highlight-color:transparent;-webkit-user-select:none}
button:active{transform:translateY(1px)}button:disabled,select:disabled{opacity:.55;cursor:default}
button:focus-visible,input:focus-visible,select:focus-visible,.voice:focus-within{outline:3px solid #536aea;outline-offset:3px}
.tool{display:grid;place-items:center;flex:none;padding:0;width:44px;min-height:44px;background:transparent}
#disconnect{margin-inline-end:-9px}#theme{color:var(--sub)}
#pair{max-width:384px;margin:6vh auto 24px}#illustration{display:grid;grid-template-columns:repeat(4,1fr);gap:4px}
#illustration span{display:grid;place-items:center;aspect-ratio:1;border-radius:8px}
#illustration svg{width:100%;height:100%;color:#191a17}
h1{font-size:clamp(32px,8.5vw,41px);line-height:1.06;font-weight:700;letter-spacing:-1.45px;margin:26px 0 10px}
p,small{color:var(--sub);line-height:1.45}p{margin:10px 0 22px}small{display:block;font-size:14px}
#pair label{display:block;font-size:14px;margin-bottom:8px;font-weight:600}
#token[inputmode=numeric]{font:700 24px/1.4 ui-monospace,monospace;letter-spacing:5px;text-align:center}
#join{margin:10px 0 16px;min-height:52px;background:var(--fg);color:var(--bg)}
#controls{padding-bottom:calc(106px + env(safe-area-inset-bottom))}
.voice{position:relative;display:flex;align-items:center;gap:14px;background:#232420;color:#fffef9;border-radius:13px;padding:14px 18px;min-height:82px}
[data-theme=dark] .voice{background:#30322e}
.voice>div{flex:1;min-width:0}
#current{font-size:25px;font-weight:600;letter-spacing:-.55px;display:block;text-overflow:ellipsis;overflow:hidden;white-space:nowrap}
#voiceStatus[data-interrupted=true] #current{font-size:clamp(18px,5vw,23px);line-height:1.25;color:#ffb99b;white-space:normal;overflow-wrap:anywhere}
#voiceHint:not(:empty){display:block;font-size:14px;line-height:1.3;margin-top:3px;overflow-wrap:anywhere}
#vlabel{color:#cfcec6;font:600 11px/1.4 ui-monospace,monospace;text-transform:uppercase;letter-spacing:1.4px}
#voice{cursor:pointer;position:absolute;inset:0;height:100%;opacity:0}
#shortcuts{display:flex;gap:7px;margin:10px 0 4px;overflow-x:auto;padding:3px 1px;scrollbar-width:thin}
#shortcuts button{font-size:14px;min-width:max-content;border:1px solid var(--line);padding:8px 13px;background:transparent}
#shortcuts [aria-pressed=true]{background:var(--fg);border-color:var(--fg);color:var(--bg)}
#set{margin-top:11px;border-block:1px solid var(--line);padding:11px 0}
[data-view=choose] #set{display:none}
#cue{display:grid;grid-template-columns:9px auto minmax(0,1fr) auto;align-items:center;gap:3px 9px;font-size:15px;position:relative}
#cue:before,#cue:after{content:'';width:9px;height:9px;border-radius:50%;background:var(--accent);grid-column:1;grid-row:1}
#cue:after{grid-row:2;background:transparent;box-shadow:inset 0 0 0 1.5px var(--sub)}
#cue b{font:600 11px/1.35 ui-monospace,monospace;text-transform:uppercase;letter-spacing:.045em}
#cue span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0}
#cueNext,#upNext,#queued{color:var(--sub)}
#cueNow{font-weight:650}#upNext{grid-area:2/2}#cueNext{grid-area:2/3}#queued{grid-area:2/4;font:600 12px ui-monospace,monospace}
#transport{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:7px;margin-top:10px}
#transport button{display:flex;align-items:center;justify-content:center;gap:6px;min-height:44px;font-size:14px;padding:6px 4px;overflow-wrap:anywhere;border:1px solid var(--line)}
#transport svg{width:16px;height:16px;fill:currentColor}#endSet{color:var(--error)}
@media(max-width:365px){#transport button{font-size:13px}#transport svg{display:none}}
.bar{gap:6px;height:58px}.bar .tool{margin-inline-end:-9px}
h2{font-weight:600;font-size:21px;margin:0 auto 0 0;letter-spacing:-.65px}
#count{font:600 13px ui-monospace,monospace;color:var(--sub)}
#filter{margin-bottom:10px}
#pads{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}
#pads button{padding:10px 13px 12px;border-radius:12px;display:flex;flex-direction:column;justify-content:space-between;align-items:stretch;text-align:left;overflow-wrap:anywhere;line-height:1.22;touch-action:pan-y pinch-zoom;-webkit-touch-callout:none;position:relative;min-height:140px}
#pads button:disabled{opacity:.7}
.meta{justify-content:space-between;gap:6px;font:600 11px/1.3 ui-monospace,'Cascadia Mono',monospace;letter-spacing:.2px}
.meta span:last-child{margin-left:auto}
.name{font-weight:600;font-size:17px;letter-spacing:-.35px;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
.print{width:100%;height:clamp(58px,17vw,80px);margin:7px 0 9px}
#pads button[aria-pressed=true],#pads button:active{box-shadow:inset 0 0 0 4px currentColor}
#pads [aria-pressed=true] .meta:before{content:'';width:8px;height:8px;border-radius:50%;background:currentColor}
#feedback{margin:12px 0 0;color:var(--sub);font-size:14px}
#pages{justify-content:center;gap:16px;margin-top:12px}#pages button{width:auto}#page{white-space:nowrap}
footer{position:fixed;bottom:0;left:0;right:0;background:var(--panel);border-top:1px solid var(--line);padding:11px max(var(--pad),env(safe-area-inset-right)) calc(11px + env(safe-area-inset-bottom)) max(var(--pad),env(safe-area-inset-left))}
.dock{max-width:900px;margin:auto;gap:9px}
.dock button{flex:1;align-self:stretch;min-height:54px;font-size:15px;display:flex;align-items:center;justify-content:center;gap:8px;padding:8px 6px;background:var(--bg);border:1px solid var(--line)}
#stop{flex:1.4;background:#ff794d;color:#181917;border-color:transparent}
#stop:before{content:'';width:13px;height:13px;background:currentColor;border-radius:2px;flex-shrink:0}
#error:not(:empty){display:block;position:sticky;bottom:calc(84px + env(safe-area-inset-bottom));background:var(--panel);color:var(--error);padding:12px;border:1px solid currentColor;border-radius:9px}
@media(max-width:554px){
 header{height:60px}.voice{padding:10px 16px;min-height:74px}
 #shortcuts{margin:6px 0 0}.bar{height:51px}
 #pads button{padding:9px 12px;min-height:108px}
 #pads{gap:9px}.print{margin:5px 0;height:clamp(43px,calc((100svh - 624px - env(safe-area-inset-bottom) - env(safe-area-inset-top))/4),78px)}
 #feedback:empty{margin:0}#controls{padding-bottom:calc(86px + env(safe-area-inset-bottom))}
}
@media(min-width:555px){#pads{grid-template-columns:repeat(3,minmax(0,1fr))}}
@media(min-width:760px){#pads{grid-template-columns:repeat(4,minmax(0,1fr))}#pads button{min-height:171px}.bar{height:66px}}
@media(max-width:365px){#pads{gap:7px}#pads button{padding:10px;min-height:120px}.dock button{font-size:14px;padding-inline:4px}.dock{gap:6px}#stop{flex:1.8;gap:5px}.dock svg{display:none}.logo{font-size:22px}.logo svg{width:24px}#status{font-size:12px}}
@media(max-height:500px) and (orientation:landscape){header{height:50px}#shortcuts{margin-top:0}.voice{min-height:60px;padding:5px 12px}.bar{height:44px}.dock button{min-height:44px}footer{padding-top:6px;padding-bottom:max(6px,env(safe-area-inset-bottom))}}
@media(forced-colors:active){button,.voice{border:1px solid ButtonText!important}button[aria-pressed=true]{outline:3px solid Highlight;outline-offset:-5px}}
/* Quick pads are six fixed positions. The setup list never uses playback buttons. */
.bar{position:relative;min-height:51px;height:auto;flex-wrap:wrap;padding:3px 0}
.bar h2{flex:1 1 auto;min-width:0;overflow-wrap:anywhere}
.bar .tool{margin:0}.bar #find{margin-right:-8px}
#quick,#allSounds,#apply,#cancel{flex:none;padding:6px 10px;width:auto;min-height:44px;font-size:14px;display:flex;align-items:center;gap:6px}
#quick,#allSounds{background:none;color:var(--fg);border:1px solid var(--line);border-radius:24px}
#quick svg,#allSounds svg{width:16px;height:16px}
#cancel{background:none}#apply{color:var(--bg);background:var(--fg)}
[data-view=choose] .voice,[data-view=choose] #shortcuts{display:none}
[data-view=choose] .bar{position:sticky;top:env(safe-area-inset-top);background:var(--bg);z-index:3}
#chooseHelp{margin:0 0 12px;font-size:14px}
#slots{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px;margin-bottom:12px}
#slots button,#options button{display:flex;align-items:center;gap:7px;min-height:48px;text-align:left;background:transparent;font-size:15px}
#slots button{border:1px dashed var(--line);border-radius:9px;padding:8px}
#slots button:disabled{opacity:1;color:var(--sub)}
#slots button:not(:disabled){border:1px solid transparent}
#slots .slotName,#options .slotName{flex:1;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;line-height:1.35}
.slotIndex{font:600 12px/1 ui-monospace,monospace}
#slots .remove{font:500 19px/1 system-ui}
#options{display:grid;gap:0;grid-template-columns:minmax(0,1fr)}
#options button{padding:9px 5px 9px 0;border-radius:0;border-bottom:1px solid var(--line);gap:12px}
#options .tile{display:grid;place-items:center;flex:none;width:43px;height:38px;border-radius:7px}
#options .tile .print{width:32px;height:24px;margin:0}
#options .check{width:26px;height:26px;flex:none;font:500 21px/1 system-ui;display:grid;place-items:center;border:1px solid var(--line);border-radius:50%}
#options [aria-pressed=true] .check{background:var(--fg);color:var(--bg);font-size:14px;font-weight:650}
#selectedCount{display:block;color:var(--sub);font:600 13px/1.35 ui-monospace,monospace;margin:0 0 3px}
#controls[data-view=quick]{padding-bottom:calc(86px + env(safe-area-inset-bottom));min-height:calc(100svh - 68px - env(safe-area-inset-top));display:flex;flex-direction:column}
[data-view=quick] #feedback:empty{margin:0}
[data-view=quick] .bar{margin-top:auto;min-height:58px}
[data-view=quick] #pads{grid-template-columns:repeat(2,minmax(0,1fr));gap:9px}
[data-view=quick] #pads button{padding:12px 14px;min-height:104px;height:clamp(104px,calc((100svh - 362px - env(safe-area-inset-bottom) - env(safe-area-inset-top))/3),169px);border-radius:14px}
[data-view=quick] #pads .print{min-height:0;flex:1;margin:7px 0}
[data-view=quick] #pads .name{font-size:clamp(17px,4.8vw,22px);max-height:2.44em}
[data-view=quick] #pads .free{color:var(--sub);border:1px dashed var(--line);background:transparent}
.free .plus{font:300 35px/1 system-ui;align-self:center;margin:auto}
@media(min-width:650px){#slots{grid-template-columns:repeat(3,minmax(0,1fr))}}
@media(max-width:365px){
 .bar{gap:4px}.bar h2{font-size:19px}#quick,#allSounds,#apply,#cancel{font-size:13px;padding:6px 8px}#quick svg{display:none}
 [data-view=quick] #pads{gap:6px}
 [data-view=quick] #pads button{min-height:92px;height:clamp(92px,calc((100svh - 354px)/3),144px);padding:10px}
 #slots button{gap:4px;font-size:14px;padding:5px}
}
@media(max-width:554px){#controls[data-view=quick]{min-height:calc(100svh - 60px - env(safe-area-inset-top))}}
@media(min-width:555px) and (orientation:portrait){
 [data-view=quick] #pads button{height:clamp(124px,calc((100svh - 405px - env(safe-area-inset-bottom) - env(safe-area-inset-top))/3),260px);padding:16px 19px}
 [data-view=quick] #pads .print{margin:12px 0}
 [data-view=quick] #pads .name{font-size:clamp(20px,3.2vw,29px)}
}
@media(min-width:555px) and (orientation:landscape){
 [data-view=quick] #pads{grid-template-columns:repeat(3,minmax(0,1fr))}
 [data-view=quick] #pads button{height:clamp(86px,calc((100svh - 300px)/2),165px);min-height:86px;padding:9px 12px}
 [data-view=quick] #pads .name{font-size:17px}
 [data-view=quick] #pads .print{margin:3px 0}
}
@media(max-height:650px) and (orientation:portrait){
 [data-view=quick] #shortcuts{display:none}
 [data-view=quick] .voice{min-height:54px;padding:6px 12px}
 [data-view=quick] .bar{min-height:48px;padding:1px 0}
 [data-view=quick] #pads button{height:clamp(84px,calc((100svh - 272px)/3),116px);min-height:84px;padding:9px}
 [data-view=quick] #pads .print{margin:3px 0}
}
@media(max-height:500px) and (orientation:landscape){
 #controls[data-view=quick]{min-height:0;padding-bottom:calc(62px + env(safe-area-inset-bottom))}
 [data-view=quick] #shortcuts{display:none}
 [data-view=quick] .voice{min-height:50px}
 [data-view=quick] .bar{min-height:46px;padding:1px 0}
 [data-view=quick] #pads button{height:clamp(72px,calc((100svh - 240px - env(safe-area-inset-bottom) - env(safe-area-inset-top))/2),130px);min-height:72px;padding:8px 11px}
 [data-view=quick] #pads .print{position:absolute;width:37%;height:28px;right:9px;top:23%;margin:0;opacity:.8}
 [data-view=quick] #pads .name{white-space:nowrap;text-overflow:ellipsis;display:block}
}
</style><script defer src='/controller.js'></script></head><body>
<header><strong class='logo'><svg viewBox='0 0 32 30' aria-hidden='true'><path d='M0 22L5 8h5L5 22zM8 30L19 0h5L13 30zM22 22l5-14h5l-5 14z'/></svg>Relay</strong>
<output id='status' role='status'>Remote</output>
<button id='theme' class='tool' aria-label='Theme'><svg viewBox='0 0 24 24' aria-hidden='true'><circle cx='12' cy='12' r='8.5'/><path d='M12 3.5a8.5 8.5 0 0 1 0 17z' fill='currentColor'/></svg></button>
<button id='disconnect' hidden class='tool' aria-label='Disconnect'><svg viewBox='0 0 24 24' aria-hidden='true'><path d='M10 4H4v16h6M10 12h11m-5-5 5 5-5 5'/></svg></button></header>
<section id='pair'><div id='illustration' aria-hidden='true'></div><h1 id='title'>Pair with Relay</h1>
<p id='help'></p><label id='credential' for='token'>Session token</label>
<input id='token' type='password' autocomplete='off' maxlength='48' spellcheck='false'>
<button id='join'>Connect</button><small id='privacy'></small></section>
<main id='controls' hidden><div class='voice'>
<svg width='42' height='42' viewBox='0 0 42 42' aria-hidden='true' stroke='#ff7542' fill='none' stroke-linecap='round' stroke-width='4'><path d='M3 19v4M10 11v20M17 4v34M24 13v16M31 8v26M38 18v6'/></svg>
<div><label id='vlabel' for='voice'>Mic voice</label><span id='voiceStatus' role='status' aria-atomic='true'><span id='current'></span><span id='voiceHint'></span></span></div>
<svg width='20' height='12' viewBox='0 0 20 12' aria-hidden='true'><path d='M2 2l8 8 8-8' fill='none' stroke='currentColor' stroke-width='2.4'/></svg>
<select id='voice' aria-describedby='voiceStatus'></select></div>
<div id='shortcuts'></div>
<section id='set' hidden>
<div id='cue' role='status' aria-atomic='true'><b id='onNow'></b><span id='cueNow' dir='auto'></span><b id='upNext'></b><span id='cueNext' dir='auto'></span><span id='queued'></span></div>
<div id='transport'>
<button id='skip'><svg aria-hidden='true' viewBox='0 0 16 16'><path d='M2 2l9 6-9 6zM12 2h2v12h-2z'/></svg><span id='skipText'></span></button>
<button id='finish'><svg aria-hidden='true' viewBox='0 0 16 16'><path d='M2 1h1.7v14H2zM5 2h9l-3 3.5L14 9H5z'/></svg><span id='finishText'></span></button>
<button id='endSet'><svg aria-hidden='true' viewBox='0 0 16 16'><rect x='2' y='2' width='12' height='12' rx='2'/></svg><span id='endText'></span></button>
</div></section>
<div class='row bar'><h2 id='board'>Soundboard</h2><span id='count'></span>
<button id='quick'><svg viewBox='0 0 20 20' aria-hidden='true'><rect x='2' y='2' width='6' height='6' rx='1.5'/><rect x='12' y='2' width='6' height='6' rx='1.5'/><rect x='2' y='12' width='6' height='6' rx='1.5'/><rect x='12' y='12' width='6' height='6' rx='1.5'/></svg><span id='quickLabel'></span></button>
<button id='allSounds' hidden><svg viewBox='0 0 20 20' aria-hidden='true'><path d='M8 5h10M8 10h10M8 15h10M2 5h1M2 10h1M2 15h1'/></svg><span id='allLabel'></span></button>
<button id='editQuick' hidden class='tool'><svg viewBox='0 0 24 24' aria-hidden='true'><path d='M4 20l5-1L21 7l-4-4L5 15zM14 6l4 4'/></svg></button>
<button id='cancel' hidden></button><button id='apply' hidden></button>
<button class='tool' id='find' aria-label='Find a sound' aria-controls='filter' aria-expanded='false'><svg viewBox='0 0 24 24' aria-hidden='true'><circle cx='10' cy='10' r='7'/><path d='M15 15l6 6'/></svg></button></div>
<section id='choose' hidden><output id='selectedCount'></output><p id='chooseHelp'></p><div id='slots'></div></section>
<input type='search' id='filter' hidden maxlength='64' placeholder='Find a sound' aria-label='Find a sound'>
<div id='options' hidden></div><div id='pads'></div>
<div id='pages' class='row' hidden><button id='prev'>Previous</button><span id='page'></span><button id='next'>Next</button></div>
<div id='feedback' role='status'></div>
<footer><div class='dock'>
<button id='clean'>Clean</button>
<button id='mute'><svg viewBox='0 0 24 24' aria-hidden='true'><path d='M9 5a3 3 0 0 1 6 0v5M9 9v1a3 3 0 0 0 4 3M5 10a7 7 0 0 0 12 5M19 11v-1M12 17v4M8 21h8M2 2l20 20'/></svg><span id='muteLabel'>Mute</span></button>
<button id='stop'>Stop sounds</button></div></footer></main>
<output id='error' role='alert'></output>
</body></html>";

        internal const string Script=@"'use strict';
const by=id=>document.getElementById(id);
const client='web.'+Array.from(crypto.getRandomValues(new Uint32Array(4))).join('.');
const phone=window.location?.protocol==='https:';
const lang=(window.navigator?.language||'en').slice(0,2);
const index=['en','de','fr','es'].indexOf(lang);
const t=line=>line.split('|')[Math.max(0,index)];
const label=(el,text)=>{el.setAttribute('aria-label',text);el.title=text;};
const remote=t('Remote|Fernsteuerung|Télécommande|Control');
const disconnected=t('Session ended. Start pairing again on your PC.|Sitzung beendet. Kopple am PC erneut.|Session terminée. Relancez le jumelage sur le PC.|Sesión finalizada. Vuelve a vincular desde el PC.');
const colors=['#fe9c68','#a8bafc','#dade75','#ffadd0','#bda6ef','#8dd2c0','#f7c05f','#96c9ec'];
const keys=new Map(), buttons=new Map(), touches=new Map();
let token='',serial=0,generation=0,pending=false,timer=0,live=false,page=0,search='',revision=0,debounce=0,pins='',retry=0,pauseUntil=0;
function art(k,hero=false){
  const n=hero?'0 -18 88 88':'-2 -2 92 56';
  let s='<svg aria-hidden=""true"" class=""'+(hero?'poster':'print')+'"" viewBox=""'+n+'"" preserveAspectRatio=""'+(hero?'xMidYMid':'xMinYMid')+' meet"" fill=""currentColor"">';
  const loop=(m,fn)=>{for(let i=0;i<m;i++)s+=fn(i);};
  const ring=(x,r)=>'<circle cx=""'+x+'"" cy=""26"" r=""'+r+'"" fill=""none"" stroke=""currentColor"" stroke-width=""2.6""/>';
  switch(k){
    case 0:loop(6,i=>ring(24+i*7,22));break;
    case 1:loop(11,i=>{const h=6+17*Math.sin(i*.51+.1)**2;return '<rect x=""'+(3+i*7.5)+'"" y=""'+(26-h)+'"" width=""5.4"" height=""'+2*h+'"" rx=""2.7""/>';});break;
    case 2:loop(14,i=>'<rect x=""26.6"" y=""1"" width=""2.8"" height=""50"" transform=""translate('+(hero?16:0)+' 0) rotate('+i*180/14+' 28 26)""/>');break;
    case 3:loop(22,i=>'<path d=""M'+(1+3.65*i)+' '+(36+13*Math.cos(i*.4))+'l5 -20"" stroke=""currentColor"" stroke-width=""2.2""/>');break;
    case 4:loop(6,i=>ring(26,23-i*4));s+='<circle cx=""62"" cy=""11"" r=""8""/>';break;
    case 5:loop(5,i=>'<path d=""M'+(2+i*13)+' 31l16-30-2 20h7l-17 30 3-20z""/>');break;
    case 6:loop(24,i=>'<circle cx=""'+(7+i%6*13)+'"" cy=""'+(7+Math.floor(i/6)*12.7)+'"" r=""'+(2.2+(i%6+Math.floor(i/6))%3*1.8)+'""/>');break;
    default:loop(9,i=>'<path d=""M1 '+(8+4.4*i)+'c29-19 45 17 77-1"" fill=""none"" stroke=""currentColor"" stroke-width=""2.5""/>');
  }
  return s+'</svg>';
}
// Quick pads belong to the current connection. Empty slots keep the other
// positions stable. Editing uses separate, non-playing list buttons.
const quickLabel=t('Quick pads|Schnellwahl|Raccourcis|Accesos');
const boardLabel=t('Soundboard|Soundboard|Sons|Sonidos');
const editLabel=t('Edit quick pads|Schnellwahl bearbeiten|Modifier les raccourcis|Editar accesos');
const chooseLabel=t('Choose sounds|Auswählen|Choisir|Elegir sonidos');
const absent=t('Missing|Fehlt|Absent|Falta');
const removeLabel=t('Remove|Entfernen|Retirer|Quitar');
const addLabel=t('Add a sound|Sound hinzufügen|Ajouter un son|Añadir sonido');
let view='all',backTo='all',slots=Array(6).fill(null),draft=[],lastRows=[],free=[],targetSlot=-1;
const choices=new Map();
function setupQuick(){
  by('quickLabel').textContent=quickLabel;
  by('allLabel').textContent=t('All sounds|Alle Sounds|Tous les sons|Todos');
  by('cancel').textContent=t('Cancel|Abbrechen|Annuler|Cancelar');
  by('apply').textContent=t('Done|Fertig|Valider|Listo');
  by('chooseHelp').textContent=t('Pick up to six sounds. Taps here are silent. Disconnecting clears the list.|Wähle bis zu sechs Sounds ohne Wiedergabe. Beim Trennen wird die Auswahl gelöscht.|Choisissez jusqu’à six sons sans les jouer. La déconnexion efface la liste.|Elige hasta seis sonidos sin reproducirlos. La lista se borra al desconectar.');
  label(by('editQuick'),editLabel);
  by('quick').onclick=()=>slots.some(Boolean)?changeView('quick'):chooseSounds();
  by('editQuick').onclick=()=>chooseSounds();
  by('allSounds').onclick=()=>changeView('all');
  by('cancel').onclick=()=>changeView(backTo);
  by('apply').onclick=()=>{slots=draft.slice();changeView(slots.some(Boolean)?'quick':'all');};
}
function syncView(){
  const picker=view==='choose',quick=view==='quick';
  by('controls').dataset.view=view;
  by('board').textContent=picker?chooseLabel:quick?quickLabel:boardLabel;
  by('quick').hidden=by('count').hidden=by('find').hidden=view!=='all';
  by('editQuick').hidden=by('allSounds').hidden=!quick;
  by('choose').hidden=by('options').hidden=by('cancel').hidden=by('apply').hidden=!picker;
  by('pads').hidden=picker;
}
function clearRows(){
  releaseAll();buttons.clear();choices.clear();lastRows=[];free=[];
  by('pads').replaceChildren();by('options').replaceChildren();
}
function resetQuick(){
  clearRows();view=backTo='all';slots=Array(6).fill(null);draft=[];
  by('slots').replaceChildren();by('selectedCount').textContent='';by('feedback').textContent='';
  syncView();
}
function changeView(next){
  clearRows();revision++;view=next;
  clearTimeout(debounce);search='';page=0;multiple=false;
  const f=by('filter');f.hidden=view!=='choose';f.value='';
  by('find').setAttribute('aria-expanded','false');
  by('feedback').textContent='';by('pages').hidden=true;
  if(view!=='choose'){draft=[];by('slots').replaceChildren();}
  syncView();window.scrollTo?.(0,0);
  (view==='choose'?by('cancel'):view==='quick'?by('allSounds'):by('quick')).focus?.({preventScroll:true});
  refresh();
}
function chooseSounds(slot=-1){
  targetSlot=slot;backTo=view;draft=slots.slice();changeView('choose');drawChoices();
}
function span(b,kind,text){
  const el=document.createElement('span');el.className=kind;el.textContent=text;b.appendChild(el);return el;
}
function tileColor(b,p){
  const color=/^#[0-9a-f]{6}$/i.test(p.color)?p.color:colors[p.art&7];
  const c=[1,3,5].map(i=>parseInt(color.slice(i,i+2),16)/255).map(v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4);
  b.style.color=.2126*c[0]+.7152*c[1]+.0722*c[2]>.21?'#191a17':'#fff';
  b.style.backgroundColor=color;
}
function drawChoices(){
  const count=draft.filter(Boolean).length;
  by('apply').disabled=!count&&!slots.some(Boolean);
  by('selectedCount').textContent=count+' / 6';
  by('slots').replaceChildren();
  draft.forEach((p,i)=>{
    const b=document.createElement('button');b.disabled=!p;
    span(b,'slotIndex','0'+(i+1));span(b,'slotName',p?p.name:'—');
    if(p){
      tileColor(b,p);span(b,'remove','×');label(b,removeLabel+' '+p.name);
      b.onclick=()=>{
        draft[i]=null;targetSlot=i;drawChoices();
        (choices.get(p.id)||by('cancel')).focus();
      };
    }
    by('slots').appendChild(b);
  });
  updateOptions();
}
function updateOptions(){
  const ids=new Set();
  for(const p of lastRows){
    ids.add(p.id);
    let b=choices.get(p.id);
    if(!b){
      b=document.createElement('button');choices.set(p.id,b);by('options').appendChild(b);
      b.onclick=()=>{
        const at=draft.findIndex(v=>v?.id===p.id);
        const row=lastRows.find(v=>v.id===p.id);
        if(at>=0){draft[at]=null;targetSlot=at;}
        else if(row&&!row.missing&&draft.includes(null)){
          draft[targetSlot>=0&&!draft[targetSlot]?targetSlot:draft.indexOf(null)]=row;
          targetSlot=-1;
        }
        drawChoices();
      };
    }
    const selected=draft.findIndex(v=>v?.id===p.id);
    const stamp=JSON.stringify([selected,p.name,p.missing,p.art,p.color,draft.includes(null)]);
    if(b.stamp===stamp)continue;
    b.stamp=stamp;b.replaceChildren();
    const tile=span(b,'tile','');tileColor(tile,p);tile.innerHTML=art(p.art&7);
    const name=p.missing?p.name+' · '+absent:p.name;
    span(b,'slotName',name);span(b,'check',selected>=0?String(selected+1):'+');
    b.padName=p.name;label(b,name);
    b.setAttribute('aria-pressed',String(selected>=0));
    b.disabled=selected<0&&(!!p.missing||!draft.includes(null));
  }
  for(const [id,b] of choices)if(!ids.has(id)){b.remove();choices.delete(id);}
}
function quickRows(rows){
  const found=new Map(rows.map(p=>[p.id,p]));
  return slots.map((saved,i)=>{
    if(!saved)return null;
    const p=found.get(saved.id)||{...saved,missing:true,playing:false};
    slots[i]=p;return p;
  });
}
function emptySlot(i){
  if(free[i])return;
  const b=document.createElement('button');b.className='free';
  span(b,'slotIndex','0'+(i+1));span(b,'plus','+');label(b,addLabel+' · '+(i+1));
  b.onclick=()=>chooseSounds(i);by('pads').appendChild(b);free[i]=b;
}
function init(){
  setupQuick();setupSet();
  by('status').textContent=remote;
  by('title').textContent=t('Pair with Relay|Mit Relay koppeln|Associer à Relay|Vincula con Relay');
  by('credential').textContent=phone?t('Pairing code|Kopplungscode|Code de jumelage|Código de vinculación'):t('Session token|Sitzungstoken|Jeton de session|Token de sesión');
  by('help').textContent=phone?t('Check the certificate fingerprint on your PC. Then enter the eight digits shown in Relay.|Prüfe den Zertifikatsfingerabdruck am PC. Gib dann die acht Ziffern aus Relay ein.|Vérifiez l’empreinte du certificat sur le PC. Saisissez les huit chiffres affichés dans Relay.|Comprueba la huella del certificado en el PC. Introduce los ocho dígitos que muestra Relay.'):
    t('Open Remote control on the PC and start the bridge. Paste the token here.|Öffne die Fernsteuerung am PC, starte die Brücke und füge das Token ein.|Lancez la passerelle dans Télécommande sur le PC et collez le jeton ici.|Inicia el puente en Control remoto en el PC y pega aquí el token.');
  by('privacy').textContent=phone?t('One phone at a time. Reloading ends this session.|Nur ein Handy gleichzeitig. Neuladen beendet die Sitzung.|Un téléphone à la fois. Actualiser met fin à la session.|Un móvil por sesión. Recargar finaliza la sesión.'):
    t('Disconnect or reload to forget the token.|Zum Löschen trennen oder neu laden.|Déconnectez-vous ou actualisez pour oublier le jeton.|Desconecta o recarga para borrar el token.');
  if(phone){
    by('token').setAttribute('inputmode','numeric');by('token').setAttribute('maxlength','8');
    by('token').setAttribute('autocomplete','one-time-code');
  }
  by('join').textContent=t('Connect|Verbinden|Connecter|Conectar');
  by('vlabel').textContent=t('Mic voice|Mikrofonstimme|Voix du micro|Voz del micro');
  by('board').textContent=t('Soundboard|Soundboard|Sons|Sonidos');
  by('stop').textContent=t('Stop sounds|Stoppen|Tout arrêter|Detener');
  by('muteLabel').textContent=t('Mute|Stumm|Couper|Silenciar');
  by('clean').textContent=t('Clean|Original|Naturel|Natural');
  by('prev').textContent=t('Previous|Zurück|Précédent|Anterior');
  by('next').textContent=t('Next|Weiter|Suivant|Siguiente');
  by('filter').placeholder=t('Find a sound|Sound suchen|Rechercher un son|Buscar sonido');
  for(const id of ['find','filter'])label(by(id),by('filter').placeholder);
  label(by('theme'),t('Switch theme|Design wechseln|Changer de thème|Cambiar tema'));
  label(by('disconnect'),t('Disconnect|Trennen|Déconnecter|Desconectar'));
  if(!document.documentElement)return;
  const root=document.documentElement;
  root.lang=index<0?'en':lang;
  root.dataset.theme=window.matchMedia('(prefers-color-scheme: dark)').matches?'dark':'light';
  by('theme').onclick=()=>root.dataset.theme=root.dataset.theme==='dark'?'light':'dark';
  for(const k of [0,2,7,5]){
    const cell=document.createElement('span');cell.style.background=colors[k];
    cell.innerHTML=art(k,true);by('illustration').appendChild(cell);
  }
}
async function request(path,post=false,auth=token,code=''){
  const headers={'X-Relay-Client':client};
  if(code)headers['X-Relay-Code']=code;
  else headers.Authorization='Bearer '+auth;
  if(!post){
    headers['X-Relay-Held']=Array.from(keys.values(),v=>v.source).join(',');
    if(view==='quick')headers['X-Relay-Pads']=slots.filter(Boolean).map(p=>p.id).join(',');
    headers['X-Relay-Page']=String(page);
    headers['X-Relay-Search']=encodeURIComponent(search);
  }
  const abort=typeof AbortController==='function'?new AbortController():null;
  const timeout=abort&&setTimeout(()=>abort.abort(),3500);
  try{
    const res=await fetch('/v1/'+path,{method:post?'POST':'GET',headers,credentials:'omit',cache:'no-store',redirect:'error',keepalive:post,signal:abort?.signal});
    if(!res.ok){
      const error=Error(res.status===401?(code?t('Check the code or restart pairing.|Code prüfen oder Kopplung neu starten.|Vérifiez le code ou recommencez.|Comprueba el código o vuelve a vincular.'):disconnected):
        res.status===429?t('Too many requests. Try again in a second.|Zu viele Anfragen. Warte eine Sekunde.|Trop de demandes. Réessayez dans une seconde.|Demasiadas solicitudes. Vuelve a intentarlo en un segundo.'):
        res.status===409&&path.startsWith('set/')?t('Setlist changed. Check the current cue.|Setliste geändert. Prüfe den aktuellen Titel.|Programme modifié. Vérifiez le titre en cours.|La lista cambió. Comprueba la pista actual.'):
        res.status===409?t('Check live output and mic selection on the PC.|Prüfe Live-Ausgabe und Mikrofon am PC.|Vérifiez la sortie et le micro sur le PC.|Revisa la salida y el micro en el PC.'):
        t('Relay declined this action.|Relay hat die Aktion abgelehnt.|Action refusée par Relay.|Relay rechazó la acción.'));
      error.status=res.status;throw error;
    }
    return await res.json();
  }finally{if(timeout)clearTimeout(timeout);}
}
function problem(e){
  if(e.status===429&&token){
    // Never replay a tap later. Keep stop, mute, disconnect and releases available.
    pauseUntil=Date.now()+1000;live=false;releaseAll();showSet(null);
    for(const b of buttons.values())b.disabled=true;
    for(const b of by('shortcuts').children)b.disabled=true;
    by('voice').disabled=by('clean').disabled=true;
    soon();
  }
  by('error').textContent=e.status||e.name==='Error'?e.message:t('Connection lost. Check Relay on the PC.|Verbindung verloren. Prüfe Relay am PC.|Connexion perdue. Vérifiez Relay sur le PC.|Conexión perdida. Revisa Relay en el PC.');
}
function action(path){
  by('error').textContent='';const g=generation;
  return request(path,true).then(()=>{if(g===generation)soon();},e=>{if(g===generation)problem(e);});
}
function soon(delay=100){clearTimeout(timer);timer=setTimeout(refresh,Math.max(delay,pauseUntil-Date.now()));}
// A second finger can land on Stop while the first is holding a pad.
// Some touch browsers dispatch pointerup but omit click for that finger.
const secondary=new Map();
function bindAction(b,fn){
  let fallback=-1,last=0;
  b.onclick=e=>{
    if(e&&e.detail>0&&Date.now()-last<550&&
       (e.pointerId===fallback||e.pointerId==null||e.pointerId===-1))return;
    if(!b.disabled)fn();
  };
  if(!document.documentElement)return;
  b.addEventListener('pointerdown',e=>{
    if(e.pointerType!=='touch'||e.isPrimary||e.button!==0||b.disabled)return;
    e.preventDefault();b.setPointerCapture(e.pointerId);
    secondary.set(e.pointerId,{x:e.clientX,y:e.clientY,b});
  });
  b.addEventListener('pointermove',e=>{
    const v=secondary.get(e.pointerId);
    if(v&&Math.hypot(e.clientX-v.x,e.clientY-v.y)>9)secondary.delete(e.pointerId);
  });
  b.addEventListener('pointerup',e=>{
    const v=secondary.get(e.pointerId);secondary.delete(e.pointerId);
    if(v?.b!==b||b.disabled||!b.contains(document.elementFromPoint(e.clientX,e.clientY)))return;
    fallback=e.pointerId;last=Date.now();fn();
  });
  for(const name of ['pointercancel','lostpointercapture'])b.addEventListener(name,e=>secondary.delete(e.pointerId));
}
function forgetPad(id){
  for(const [k,v] of touches)if(v.id===id)finishTouch(k,false);
  for(const [k,v] of keys)if(v.id===id)release(k);
}
function press(id,k){
  const button=buttons.get(id);
  if(keys.has(k)||!live||view==='choose'||!button||button.hidden||button.disabled)return;
  const source='touch.'+(++serial), auth=token;
  const down=action('down?id='+encodeURIComponent(id)+'&source='+source);
  keys.set(k,{id,source,up:()=>down.then(()=>request('up?source='+source,true,auth)).catch(e=>{if(auth===token)problem(e);})});
}
function release(k){const press=keys.get(k);keys.delete(k);if(press)press.up();}
function finishTouch(k,tap){
  const t=touches.get(k);
  if(t){clearTimeout(t.timer);touches.delete(k);if(tap)press(t.id,k);}
  release(k);
}
function releaseAll(){secondary.clear();for(const k of [...touches.keys()])finishTouch(k,false);for(const k of [...keys.keys()])release(k);}
function disconnect(){
  const old=token;generation++;clearTimeout(timer);clearTimeout(debounce);releaseAll();token='';live=false;pending=false;
  if(phone&&old)request('leave',true,old).catch(()=>{});
  by('disconnect').hidden=true;by('filter').hidden=true;by('find').setAttribute('aria-expanded','false');
  page=0;search='';retry=0;pauseUntil=0;revision++;pins='';by('shortcuts').replaceChildren();by('error').textContent='';
  sendingSet=false;showSet(null);
  resetQuick();by('voice').replaceChildren();by('filter').value='';
  by('controls').hidden=true;by('pair').hidden=false;by('status').textContent=remote;by('status').dataset.live='false';
}
function createPad(p){
  const b=document.createElement('button');buttons.set(p.id,b);by('pads').appendChild(b);
  b.addEventListener('pointerdown',e=>{
    if(e.button!==0)return;
    const k=e.pointerId;b.setPointerCapture(k);
    if(e.pointerType!=='touch'){press(p.id,k);return;}
    // One-shots wait for release. A slow swipe must never start a pad.
    const timer=b.hold?setTimeout(()=>{touches.delete(k);press(p.id,k);},150):null;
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
let multiple=false;
function paint(b,p,i){
  const n=String(page*24+i+1).padStart(2,'0');
  if(!document.documentElement){b.textContent=p.name;return;}
  const k=p.art&7;
  const color=/^#[0-9a-f]{6}$/i.test(p.color)?p.color:colors[k];
  const note=p.missing?t('Missing|Fehlt|Absent|Falta'):p.playing&&padActions[p.action]?padActions[p.action]:p.hold?padActions.hold:p.seconds.toFixed(1)+' s';
  const stamp=JSON.stringify([p.name,n,k,color,note]);
  if(b.stamp===stamp)return;
  b.stamp=stamp;
  tileColor(b,p);
  // Only fixed templates and numeric geometry enter markup. Library names are text.
  b.innerHTML='<span class=""meta""><span></span><span></span></span>'+art(k)+'<span class=""name""></span>';
  const meta=b.firstElementChild;
  meta.firstElementChild.textContent=n;meta.lastElementChild.textContent=note;
  b.lastElementChild.textContent=p.name;b.title=p.name;
  label(b,p.name+' · '+note);
}
function filter(){
  const q=by('filter').value.toLowerCase();
  let n=0;
  for(const b of (view==='choose'?choices:buttons).values()){
    const show=b.padName.toLowerCase().includes(q);
    if(!show&&b.padId)forgetPad(b.padId);
    b.hidden=!show;if(show)n++;
  }
  by('count').textContent=String(n);
}
function voiceChange(id){if(id!==''&&!by('voice').disabled)action('voice?id='+encodeURIComponent(id));}
function showVoice(s,voice){
  const region=by('voiceStatus'),current=by('current'),hint=by('voiceHint');
  const waiting=s.voiceState==='waiting',radio=s.voiceState==='fallback';
  const interrupted=waiting||radio||s.voiceState==='paused';
  const name=interrupted?(radio?t('Radio fallback|Funkersatz|Secours radio|Voz de radio'):
    t('Speech muted|Sprache stumm|Micro coupé|Voz silenciada')):s.voices[s.voice]?.name||'—';
  const note=!interrupted?'':waiting?t('Voice lock. Reselect to retry.|Stimmsperre. Erneut auswählen.|Voix verrouillée. Resélectionnez pour réessayer.|Voz bloqueada. Vuelve a seleccionar.'):
    t('Reselect a voice to retry.|Wähle die Stimme erneut.|Resélectionnez la voix pour réessayer.|Vuelve a elegir la voz para reintentar.');
  // Keep the focused native control in place. An empty selection makes the same voice selectable again.
  if(interrupted)voice.value='';
  else if(region.dataset.interrupted==='true'||document.activeElement!==voice)voice.value=String(s.voice);
  region.dataset.interrupted=String(interrupted);
  if(current.textContent!==name)current.textContent=name;
  if(hint.textContent!==note)hint.textContent=note;
  return interrupted;
}
const padActions={
  stop:t('Stop|Stopp|Arrêter|Parar'),pause:t('Pause|Pause|Pause|Pausar'),
  resume:t('Resume|Weiter|Reprendre|Reanudar'),restart:t('Restart|Neustart|Relancer|Reiniciar'),
  layer:t('Layer|Überlagern|Superposer|Superponer'),wait:t('Wait|Warten|Attendre|Esperar'),
  toggle:t('Toggle|Wechseln|Basculer|Alternar'),hold:t('Hold|Halten|Maintenir|Mantener')
};
function outputLabel(s){
  if(s.output==='fault')return t('Route fault|Audiofehler|Erreur audio|Fallo de audio');
  if(s.attached===false||s.output==='disconnected')return t('Disconnected|Getrennt|Déconnecté|Desconectado');
  if(s.muted)return t('Muted|Stumm|Muet|Silenciado');
  if(s.padsOnly&&live)return s.simulated?t('Sim · Pads only|Sim · Nur Pads|Sim · Pads seuls|Sim · Solo pads'):t('B1 · Pads only|B1 · Nur Pads|B1 · Pads seuls|B1 · Solo pads');
  if(s.stripMuted)return t('Mic strip muted|Mikrofon stumm|Micro coupé|Micro silenciado');
  if(!live)return t('Disarmed|Inaktiv|Désactivé|Desactivado');
  if(s.simulated||s.output==='simulation')return t('Simulation|Simulation|Simulation|Simulación');
  if(s.output==='headphones')return t('Headphones only|Nur Kopfhörer|Casque seul|Solo auriculares');
  if(s.output==='b1')return t('B1 active|B1 aktiv|B1 actif|B1 activo');
  if(s.output==='output')return t('Output active|Ausgabe aktiv|Sortie active|Salida activa');
  return t('Enabled|Aktiv|Activé|Activado');
}
let setId='',sendingSet=false;
function setText(id,value){
  const el=by(id);
  if(el.textContent!==value)el.textContent=value;
}
function showSet(cue){
  setId=cue?.id||'';
  by('set').hidden=!setId;
  by('skip').disabled=sendingSet||!cue?.skip;
  by('finish').disabled=sendingSet||!cue?.finish;
  by('endSet').disabled=sendingSet||!setId;
  const waiting=t('Waiting|Warten|En attente|En espera');
  setText('onNow',cue?.stage==='starting'?t('Start|Start|Début|Inicio'):t('Now|Jetzt|Actuel|Ahora'));
  setText('cueNow',cue?(cue.current||waiting):'');
  setText('cueNext',cue?(cue.next||'—'):'');
  setText('queued',cue?.queued?'+'+cue.queued:'');
  label(by('queued'),cue?.queued?cue.queued+' · '+t('Queued|Vorgemerkt|En file|En cola'):'');
}
function setupSet(){
  label(by('set'),t('Setlist|Setliste|Programme|Lista'));
  setText('upNext',t('Next|Danach|Suite|Después'));
  setText('skipText',t('Skip|Weiter|Passer|Saltar'));
  setText('finishText',t('Finish|Ausklang|Finir|Finalizar'));
  setText('endText',t('Stop set|Set stoppen|Arrêter|Parar lista'));
  label(by('endSet'),t('Stop setlist|Setliste stoppen|Arrêter le programme|Parar lista'));
  for(const [id,cmd] of [['skip','skip'],['finish','finish'],['endSet','stop']]){
    const b=by(id);
    let touchId,keyId;
    b.addEventListener('pointerdown',()=>touchId=setId);
    b.addEventListener('keydown',e=>{if(!e.repeat&&(e.key===' '||e.key==='Enter'))keyId=setId;});
    b.addEventListener('blur',()=>keyId=undefined);
    b.onclick=async e=>{
      const stamp=e.detail?touchId:keyId??setId;
      keyId=touchId=undefined;
      if(!setId||sendingSet||b.disabled||!live||stamp!==setId)return;
      const g=generation;
      sendingSet=true;
      by('skip').disabled=by('finish').disabled=by('endSet').disabled=true;
      await action('set/'+cmd+'?id='+encodeURIComponent(stamp));
      if(g===generation){sendingSet=false;soon(20);}
    };
  }
}
function display(s){
  const status=by('status');
  live=s.armed&&!s.muted&&s.attached!==false&&s.output!=='fault'&&s.output!=='disconnected'&&(!s.stripMuted||s.padsOnly);
  if(!live)releaseAll();
  const output=outputLabel(s);
  if(status.textContent!==output)status.textContent=output;
  status.dataset.live=String(live);
  showSet(live&&!s.stripMuted?s.transport:null);
  const voice=by('voice');
  if(!voice.options.length)for(const v of s.voices)voice.add(new Option(v.name,v.id));
  const interrupted=showVoice(s,voice);
  voice.disabled=!live||!!s.stripMuted||s.channel===0;
  by('mute').disabled=s.muted||s.attached===false;by('clean').disabled=voice.disabled;
  by('mute').setAttribute('aria-pressed',String(s.muted));
  const order=(s.pins||[]).slice(0,3);
  if(pins!==order.join(',')){
    pins=order.join(',');by('shortcuts').replaceChildren();
    for(const id of order){
      const b=document.createElement('button');b.textContent=s.voices[id].name;
      bindAction(b,()=>voiceChange(id));by('shortcuts').appendChild(b);
    }
  }
  for(const [i,b] of Array.from(by('shortcuts').children).entries()){
    b.disabled=voice.disabled;b.setAttribute('aria-pressed',String(!interrupted&&order[i]===s.voice));
  }
  const ids=new Set();
  lastRows=view==='quick'?quickRows(s.pads):s.pads;
  if(view==='choose')updateOptions();
  for(const [i,p] of lastRows.entries()){
    if(!p){emptySlot(i);continue;}
    ids.add(p.id);
    if(view==='choose')continue;
    const b=buttons.get(p.id)||createPad(p);
    if(p.missing||b.hold!==undefined&&b.hold!==!!p.hold)forgetPad(p.id);
    b.padId=p.id;b.hold=!!p.hold;b.padName=p.name;paint(b,p,i);
    b.setAttribute('aria-pressed',String(p.playing));b.disabled=!live||!!p.missing;
  }
  for(const [id,b] of buttons)if(!ids.has(id)){forgetPad(id);b.remove();buttons.delete(id);}
  // A filtered result can retain a button across requests even when its rank
  // changes. Keep DOM and slot order together without moving a held key or touch.
  const grid=by('pads');
  if(view!=='choose'&&grid.insertBefore&&!keys.size&&!touches.size&&!grid.contains(document.activeElement)){
    for(const [i,p] of lastRows.entries()){
      const button=p?buttons.get(p.id):free[i];
      if(button&&grid.children[i]!==button)grid.insertBefore(button,grid.children[i]||null);
    }
  }
  multiple=page!==0||!!s.more||!!search;
  by('pages').hidden=page===0&&!s.more;by('prev').disabled=page===0;by('next').disabled=!s.more;
  by('page').textContent=String(page+1);
  by('feedback').textContent=!live&&view!=='choose'?t('Check audio and enable pads on the PC.|Prüfe Audio und aktiviere die Pads am PC.|Vérifiez le son et activez les pads sur le PC.|Comprueba el audio y activa los pads en el PC.'):
    !ids.size?t('No sounds found.|Keine Sounds gefunden.|Aucun son trouvé.|No hay sonidos.'):
    '';
  filter();by('pair').hidden=true;by('controls').hidden=false;by('disconnect').hidden=false;
}
async function refresh(){
  if(!token||pending||document.hidden)return;
  if(Date.now()<pauseUntil){soon();return;}
  clearTimeout(timer);pending=true;const g=generation,r=revision;
  try{
    const state=await request('state');
    if(g===generation&&r===revision&&Date.now()>=pauseUntil){
      if(retry||pauseUntil)by('error').textContent='';
      retry=0;pauseUntil=0;display(state);
    }
  }catch(e){
    if(g!==generation)return;
    if(e.status===429){problem(e);return;}
    live=false;releaseAll();showSet(null);
    if(e.status===401||++retry>=3||by('controls').hidden)disconnect();
    else{
      by('status').textContent=t('Reconnecting|Verbinde erneut|Reconnexion|Reconectando');
      by('status').dataset.live='false';
      for(const b of buttons.values())b.disabled=true;
      by('voice').disabled=true;
    }
    problem(e);
  }finally{
    if(g===generation){
      pending=false;
      soon(r!==revision?20:keys.size?550:850);
    }
  }
}
async function connect(){
  if(by('join').disabled)return;
  const value=by('token').value.replace(/\s+/g,'').toUpperCase();
  by('token').value='';by('error').textContent='';
  if(phone?!/^[0-9]{8}$/.test(value):!/^[A-F0-9]{32}$/.test(value)){
    problem(Error(phone?t('Enter eight digits.|Gib acht Ziffern ein.|Saisissez huit chiffres.|Introduce ocho dígitos.'):t('Enter the 32-character token.|Gib das 32-stellige Token ein.|Saisissez les 32 caractères.|Introduce los 32 caracteres.')));return;
  }
  disconnect();
  const g=generation;
  by('join').disabled=true;
  try{
    const auth=phone?(await request('pair',true,'',value)).token:value;
    if(g!==generation)return;
    token=auth;await refresh();
  }catch(e){if(g===generation)problem(e);}
  finally{by('join').disabled=false;}
}
function navigate(n){
  clearRows();clearTimeout(debounce);search=by('filter').value;page=n;revision++;
  by('board').scrollIntoView?.({block:'start'});refresh();
}
init();
by('join').onclick=connect;by('token').onkeydown=e=>{if(e.key==='Enter')connect();};
by('disconnect').onclick=disconnect;
by('filter').oninput=()=>{
  releaseAll();filter();clearTimeout(debounce);
  if(!multiple)return;
  debounce=setTimeout(()=>{search=by('filter').value;page=0;revision++;refresh();},200);
};
by('find').onclick=()=>{
  const f=by('filter');f.hidden=!f.hidden;
  by('find').setAttribute('aria-expanded',String(!f.hidden));
  if(f.hidden){f.value='';f.oninput();}else f.focus();
};
by('prev').onclick=()=>navigate(page-1);by('next').onclick=()=>navigate(page+1);
bindAction(by('stop'),()=>{releaseAll();action('stop');});
bindAction(by('mute'),()=>{releaseAll();action('mute');});
bindAction(by('clean'),()=>voiceChange(0));
// Pointer capture can disappear when a refreshed element leaves the DOM.
for(const name of ['pointerup','pointercancel'])document.addEventListener(name,e=>{
  secondary.delete(e.pointerId);finishTouch(e.pointerId,false);
});
by('voice').onchange=e=>{
  voiceChange(e.target.value);
  if(by('voiceStatus').dataset.interrupted==='true')e.target.value='';
};
document.addEventListener('visibilitychange',()=>document.hidden?releaseAll():refresh());
window.addEventListener('blur',releaseAll);window.addEventListener('pagehide',disconnect);";
    }
}
