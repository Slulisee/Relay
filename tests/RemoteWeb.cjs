// Exercise the exact served controller script against the real loopback bridge
// with an in-memory DOM fixture. No browser, audio device or external network.
'use strict';
const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const {setTimeout: sleep} = require('node:timers/promises');
const base = 'http://127.0.0.1:47632';
const token = fs.readFileSync(0,'utf8').trim();
class Element {
  constructor() {
    this.value=''; this.textContent=''; this.dataset={}; this.events={}; this.children=[];
  }
  get options(){return this.children;}
  add(x){this.children.push(x);}
  appendChild(x){this.add(x);}
  replaceChildren(){this.children=[];}
  setAttribute(name,val){this[name]=val;}
  addEventListener(name,fn){this.events[name]=fn;}
  setPointerCapture(){}
}
const doc=new Element(),win=new Element(),nodes=new Map();
doc.getElementById=id=>nodes.get(id);
doc.createElement=()=>new Element();
async function wait(test) {
  for(let i=0;i<60;i++){if(await test())return;await sleep(50);}
  throw Error('Timed out at '+String(test)+' / '+nodes.get('error').textContent+' / '+nodes.get('status').textContent);
}
async function state() {
  const response=await fetch(base+'/v1/state',{headers:{authorization:'Bearer '+token,'X-Relay-Client':'node.fixture'}});
  return response.json();
}
async function run(){
  const raw=await fetch(base+'/').then(r=>r.text());
  for(const [,id] of raw.matchAll(/ id='([^']+)'/g))nodes.set(id,new Element());
  const script=await fetch(base+'/controller.js').then(r=>r.text());
  const sandbox={document:doc,window:win,crypto,Option:class{},setTimeout,clearTimeout,
    fetch:async(path,opts)=>{
      if(!path.startsWith('/v1/'))throw Error('Unexpected non-controller URL');
      const response=await fetch(base+path,{...opts,headers:{...opts.headers,Origin:base}});
      if(!response.ok)console.error('Request rejected',path,response.status);
      return response;
    }};
  vm.runInNewContext(script,sandbox,{filename:'controller.js'});
  nodes.get('token').value=token.toLowerCase();
  nodes.get('join').onclick();
  await wait(()=>nodes.get('pads').children.length===8);
  assert.equal(nodes.get('voice').options.length,26);
  const initial=await state();
  assert.equal(initial.stripMuted,false);
  assert.equal(initial.padsOnly,false);
  sandbox.display({...initial,stripMuted:true,armed:false});
  assert.equal(nodes.get('status').textContent,'Mic strip muted');
  assert(nodes.get('voice').disabled&&nodes.get('pads').children[0].disabled);
  sandbox.display({...initial,stripMuted:true,padsOnly:true,armed:true});
  assert.equal(nodes.get('status').textContent,'Sim · Pads only');
  sandbox.display({...initial,simulated:false,output:'b1',stripMuted:true,padsOnly:true,armed:true});
  assert.equal(nodes.get('status').textContent,'B1 · Pads only');
  assert(nodes.get('voice').disabled&&!nodes.get('pads').children[0].disabled);
  sandbox.display(initial);
  assert.equal(nodes.get('voice').disabled,false);
  assert.equal(nodes.get('token').value,'');
  const pad=nodes.get('pads').children.at(-1);
  assert.equal(pad.textContent,'<b>über 音</b>');
  nodes.get('filter').value='音';nodes.get('filter').oninput();
  assert(nodes.get('pads').children[0].hidden&&!pad.hidden);
  pad.events.pointerdown({button:0,pointerId:4,pointerType:'touch',clientX:0,clientY:100});
  pad.events.pointermove({pointerId:4,clientX:0,clientY:140});
  await sleep(220);
  assert(!(await state()).pads.at(-1).playing);
  pad.events.pointerdown({button:0,pointerId:5,pointerType:'touch',clientX:0,clientY:100});
  await wait(async()=>(await state()).pads.at(-1).playing);
  pad.events.pointerup({pointerId:5});
  await wait(async()=>!(await state()).pads.at(-1).playing);
  pad.events.pointerdown({button:0,pointerId:6});
  await wait(async()=>(await state()).pads.at(-1).playing);
  pad.events.pointercancel({pointerId:6});
  await wait(async()=>!(await state()).pads.at(-1).playing);
  pad.events.keydown({key:' ',preventDefault(){}});
  await wait(async()=>(await state()).pads.at(-1).playing);
  win.events.blur();
  await wait(async()=>!(await state()).pads.at(-1).playing);
  nodes.get('disconnect').onclick();
  assert.equal(nodes.get('pads').children.length,0);
  assert(nodes.get('controls').hidden);
  console.log('PASS Served JS controller, token input, Unicode names as text, search, pointer cancel, keyboard, blur and disconnect');
  const {Bridge}=require('./plugin.js');
  const deck=new Bridge('fixture',()=>{});
  const id=(await state()).pads.at(-1).id;
  deck.onMessage({event:'willAppear',device:'test',context:'pad',payload:{settings:{mode:'pad',id}}});
  deck.onMessage({event:'sendToPlugin',context:'pad',payload:{kind:'pair',token}});
  await wait(()=>deck.state?.armed);
  deck.onMessage({event:'keyDown',context:'pad'});
  await wait(async()=>(await state()).pads.at(-1).playing);
  deck.onMessage({event:'deviceDidDisconnect',device:'test'});
  await wait(async()=>!(await state()).pads.at(-1).playing);
  await deck.stop();
  console.log('PASS Stream Deck plugin against the live bridge, simulated keyDown and device disconnect');
}
run().catch(e=>{console.error(e.message);process.exit(1);});
