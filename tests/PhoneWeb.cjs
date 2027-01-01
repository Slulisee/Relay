// Optional headless Chromium acceptance. Invoke through PhoneTests.ps1 -BrowserScript tests/PhoneWeb.cjs.
// The test has its own loopback-only certificate and a disposable simulated library.
'use strict';
const fs=require('node:fs');
const path=require('node:path');
const assert=require('node:assert/strict');
const {chromium}=require('playwright');
const code=fs.readFileSync(0,'utf8').trim();
const base='https://127.0.0.1:47633';
async function interruptedVoice(test,muted,radio){
  // Use the served renderer with synthetic state while unpaired. No worker or live commands.
  await test.setViewportSize({width:320,height:568});
  await test.evaluate(()=>document.getElementById('error').textContent='');
  const calls=[];
  await test.route(base+'/v1/**',r=>{
    const request=r.request(),url=new URL(request.url());
    calls.push([request.method(),url.pathname+url.search]);
    return r.fulfill({json:{ok:true}});
  });
  const displayState=(voice,voiceState)=>test.evaluate(state=>display(state),{
    armed:true,muted:false,channel:1,voice,...(voiceState?{voiceState}:{}),
    pins:[0,1],voices:[{id:0,name:'Clean'},{id:1,name:'Giant'}],
    pads:[{id:'7',name:'Bell',seconds:1,art:2,playing:false}]
  });
  const select=test.locator('#voice'),current=test.locator('#current');
  await displayState(0);
  assert.equal(await current.textContent(),'Clean');
  assert.equal(await select.inputValue(),'0');
  await select.focus();
  for(const [state,id,name] of [['waiting',0,muted],['paused',1,muted],['fallback',1,radio]]){
    await displayState(id,state);
    assert.equal(await current.textContent(),name);
    assert.equal(await select.inputValue(),'');
    assert.equal(await select.getAttribute('aria-describedby'),'voiceStatus');
    assert.equal(await test.locator('#voiceStatus').getAttribute('role'),'status');
    assert(await test.locator('#voiceHint').isVisible());
    assert(await test.locator('#pads button').isEnabled());
    assert.equal(await test.locator('#shortcuts [aria-pressed=true]').count(),0);
    assert(await select.evaluate(el=>document.activeElement===el&&!el.disabled));
    assert(await test.evaluate(()=>document.documentElement.scrollWidth<=innerWidth&&
      ['current','voiceHint'].every(id=>{
        const el=document.getElementById(id);
        return el.scrollWidth<=el.clientWidth&&el.scrollHeight<=el.clientHeight;
      })),state+' at 320px');
    const sent=test.waitForRequest(base+'/v1/voice?id='+id);
    await select.selectOption(String(id));
    await sent;
    assert.equal(await select.inputValue(),'');
  }
  await displayState(1,'ready');
  assert.equal(await current.textContent(),'Giant');
  assert.equal(await select.inputValue(),'1');
  assert(await select.evaluate(el=>document.activeElement===el));
  assert(await test.locator('#voiceHint').isHidden());
  assert.equal(await test.locator('#shortcuts [aria-pressed=true]').textContent(),'Giant');
  assert.deepEqual(calls,['0','1','1'].map(id=>['POST','/v1/voice?id='+id]));
}
// Use the same served client in a separate tab. All API traffic in this tab is synthetic.
async function touchLifecycle(authenticated){
  const ctx=authenticated.context(),base=new URL(authenticated.url()).origin;
  assert.equal(base,'https://127.0.0.1:47633');
  const p=await ctx.newPage(),cdp=await ctx.newCDPSession(p);
  const failures=[],posts=[],held=[];
  p.setDefaultTimeout(4000);
  p.on('pageerror',e=>failures.push(e.message));
  const check=(ok,name)=>{if(!ok)failures.push(name);};
  let state;
  await p.route(base+'/v1/**',r=>{
    const req=r.request(),url=new URL(req.url());
    if(url.pathname==='/v1/state'){
      held.push(req.headers()['x-relay-held']||'');
      return r.fulfill({json:state});
    }
    if(url.pathname==='/v1/pair')return r.fulfill({json:{token:'fixture'}});
    posts.push(url.pathname.slice(4)+url.search);
    return r.fulfill({json:{ok:true}});
  });
  const point=async(selector,id)=>{
    const b=await p.locator(selector).first().boundingBox();
    assert(b,'No target '+selector);
    return {x:Math.round(b.x+b.width/2),y:Math.round(b.y+b.height/2),id};
  };
  const send=(type,...touchPoints)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints});
  const down=()=>posts.filter(x=>x.startsWith('down?'));
  const up=()=>posts.filter(x=>x.startsWith('up?'));
  const shortcuts='#shortcuts button:nth-child(2)';
  try{
    await p.setViewportSize({width:393,height:852});
    for(const trial of ['stop','mute','voice','remove','disable','removeEarly','disableEarly','dragEarly','dragHeld','cancel','blur']){
      state={armed:true,muted:false,simulated:true,channel:1,voice:0,pins:[0,1],
        voices:[{id:0,name:'Clean'},{id:1,name:'Giant'}],
        pads:[{id:'7',name:'Bell',seconds:2,art:2,hold:true,playing:false}]};
      await p.goto(base);
      await p.fill('#token','12345678');
      await p.tap('#join');
      await p.waitForSelector('#pads button');
      posts.length=held.length=0;
      const selector=trial==='voice'?shortcuts:'#'+trial;
      const second=['stop','mute','voice'].includes(trial);
      const early=trial.endsWith('Early');
      if(second)await p.evaluate(sel=>{
        window.secondEvents=[];
        for(const name of ['pointerdown','pointerup'])document.addEventListener(name,e=>{
          if(e.isTrusted&&!e.isPrimary&&e.pointerType==='touch'&&e.target.closest(sel))secondEvents.push(name);
        },true);
      },selector);
      const first=await point('#pads button',1);
      const start=early?null:p.waitForRequest(r=>r.url().startsWith(base+'/v1/down?'));
      await send('touchStart',first);
      if(start)await start;
      if(second){
        const other=await point(selector,2);
        await send('touchStart',first,other);
        // CDP touchEnd lists the points being lifted. Leave the pad finger in place.
        await send('touchEnd',other);
        await p.waitForTimeout(100);
        const action=trial==='voice'?'voice?id=1':trial;
        check((await p.evaluate(()=>secondEvents.join()))==='pointerdown,pointerup',trial+' trusted second touch');
        check(posts.filter(x=>x===action).length===1,trial+' fires while first finger stays down');
        check(up().length===(trial==='voice'?0:1),trial+' release policy before first finger lifts');
      }else if(trial.startsWith('remove')||trial.startsWith('disable')){
        if(trial.startsWith('remove'))state.pads=[];else state.pads[0].missing=true;
        await p.evaluate(s=>display(s),state);
        await p.waitForTimeout(175);
        check(early?down().length===0:up().length===1,trial+' clears timer or held source on refresh');
      }else if(trial.startsWith('drag')){
        await send('touchMove',{...first,x:Math.min(390,first.x+220)});
      }else if(trial==='blur'){
        await p.evaluate(()=>window.dispatchEvent(new Event('blur')));
        await p.waitForTimeout(80);
        check(up().length===1,'blur releases before finger lifts');
      }
      await send(trial==='cancel'?'touchCancel':'touchEnd');
      await p.waitForTimeout(180);
      await p.evaluate(()=>request('state'));
      const starts=down(),ends=up();
      check(held.length>0&&held[held.length-1]==='',trial+' heartbeat still renews a released source');
      if(early)check(starts.length===0&&ends.length===0,trial+' stale pad press');
      else{
        const source=starts.length===1&&new URLSearchParams(starts[0].split('?')[1]).get('source');
        check(source&&ends.length===1&&ends[0]==='up?source='+source&&posts.indexOf(starts[0])<posts.indexOf(ends[0]),
          trial+' requires exactly one ordered matched down/up pair');
      }
      if(second)check(posts.filter(x=>x===(trial==='voice'?'voice?id=1':trial)).length===1,trial+' duplicate or missing action');
      await p.evaluate(()=>disconnect());
    }
    assert.deepEqual(failures,[]);
    console.log('PASS Second-finger stop, mute and voice, stale pad retirement, drag, blur, cancellation and held headers');
  }finally{await cdp.detach();await p.close();}
}
async function quickPads(p,capture){
  const issued=[],requests=[];
  function observe(r){
    const u=new URL(r.url());
    if(r.method()==='POST')issued.push(u.pathname);
    if(u.pathname==='/v1/state'&&r.headers()['x-relay-pads'])requests.push(r.headers()['x-relay-pads']);
  }
  p.on('request',observe);
  const names=await p.locator('#pads .name').allTextContents();
  assert.equal(names.length,8);
  const ids=await p.evaluate(()=>Array.from(buttons.keys()));
  const chosen=[4,0,3,7,5,2];
  const order=chosen.map(i=>names[i]);
  await p.tap('#quick');await p.waitForSelector('#options button');
  assert(await p.locator('#apply').isDisabled());
  await p.fill('#filter',order[0]);
  assert.equal(await p.locator('#options button:visible').count(),1);
  await p.tap('#options button:visible');await p.fill('#filter','');
  for(const n of chosen.slice(1))await p.locator('#options button').nth(n).tap();
  assert.equal(await p.textContent('#selectedCount'),'6 / 6');
  assert(await p.locator('#options button').nth(1).isDisabled());
  await p.evaluate(()=>window.scrollTo(0,0));await capture('choose');
  await p.tap('#apply');await p.waitForSelector('#pads .name');
  assert.equal(requests.at(-1),chosen.map(i=>ids[i]).join(','));
  assert.deepEqual(await p.locator('#pads .name').allTextContents(),order);
  await capture('quick');
  await p.tap('#theme');await capture('quick-dark');await p.tap('#theme');
  for(const [width,height] of [[320,568],[844,390],[810,1080]]){
    await p.setViewportSize({width,height});await capture('quick-'+width);
    const stop=await p.locator('#stop').boundingBox();
    assert(stop.y+stop.height<=height,'Stop remains reachable');
    assert(await p.evaluate(()=>document.querySelector('#pads').getBoundingClientRect().bottom<=
      document.querySelector('footer').getBoundingClientRect().top),'Six pads clear the fixed controls at '+width);
    assert(await p.locator('#pads button').evaluateAll(bs=>bs.every(b=>b.getBoundingClientRect().height>=44)));
  }
  await p.setViewportSize({width:393,height:852});
  await p.tap('#editQuick');await p.waitForSelector('#options button');
  await p.locator('#slots button').nth(1).tap();await p.tap('#cancel');
  await p.waitForSelector('#pads .name');
  assert.deepEqual(await p.locator('#pads .name').allTextContents(),order);
  await p.tap('#editQuick');await p.waitForSelector('#options button');
  await p.locator('#slots button').nth(2).tap();await p.tap('#apply');
  await p.waitForSelector('#pads .free');
  assert.equal(await p.locator('#pads button').count(),6);
  assert.equal(await p.locator('#pads button').nth(3).locator('.name').textContent(),order[3]);
  await p.tap('#pads .free');await p.waitForSelector('#options button');
  await p.locator('#options button').nth(1).tap();await p.tap('#apply');
  await p.waitForSelector('#pads .name');order[2]=names[1];
  assert.deepEqual(await p.locator('#pads .name').allTextContents(),order);
  assert.deepEqual(issued,[],'choosing, scrolling and cancelling never play audio');
  const pad=p.locator('#pads button').nth(1),box=await pad.boundingBox();
  const cdp=await p.context().newCDPSession(p);
  await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:box.x+38,y:box.y+55}]});
  await p.waitForSelector('#pads [aria-pressed=true]');
  await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  await p.waitForSelector('#pads [aria-pressed=true]',{state:'detached'});
  await cdp.detach();
  assert.deepEqual(issued,['/v1/down','/v1/up']);
  await p.tap('#allSounds');await p.waitForSelector('#pads .name');
  assert.deepEqual(await p.locator('#pads .name').allTextContents(),names);
  await p.tap('#quick');await p.waitForSelector('#pads .name');
  assert.deepEqual(await p.locator('#pads .name').allTextContents(),order);
  assert(await p.evaluate(()=>!localStorage.length&&!sessionStorage.length));
  p.off('request',observe);
  console.log('PASS Quick pads ordered selection, search, silence while editing, cancel, gap, refill, hold, layout and session memory');
}
// A synthetic library supplies names and removed slots independently of the desktop fixture.
async function quickPages(test,lang){
  const words={en:'Quick pads',de:'Schnellwahl',fr:'Raccourcis',es:'Accesos'};
  const fixture=Array.from({length:42},(_,i)=>({id:String(i+1),name:i===40?'Été / 音':i===39?'<b>Rain</b>':'Kit '+(i+1),art:i%8,seconds:1}));
  const posts=[];
  await test.unroute(base+'/v1/**');
  await test.unroute(base+'/v1/pair');
  await test.route(base+'/v1/**',r=>{
    const url=new URL(r.request().url()),headers=r.request().headers();
    if(url.pathname==='/v1/pair')return r.fulfill({json:{token:'fixture'}});
    if(url.pathname!=='/v1/state'){posts.push(url.pathname);return r.fulfill({json:{ok:true}});}
    const ids=headers['x-relay-pads'],query=decodeURIComponent(headers['x-relay-search']||'');
    const page=Number(headers['x-relay-page']||0);
    const match=ids?ids.split(',').map(id=>fixture.find(p=>p.id===id)).filter(Boolean):
      fixture.filter(p=>p.name.toLowerCase().includes(query.toLowerCase()));
    return r.fulfill({json:{armed:false,muted:false,channel:1,voice:0,pins:[0],voices:[{id:0,name:'Clean'}],
      pads:match.slice(page*24,page*24+24),more:match.length>(page+1)*24}});
  });
  await test.reload();
  await test.fill('#token','12345678');await test.tap('#join');
  await test.waitForSelector('#pads button');
  assert.equal(await test.textContent('#quickLabel'),words[lang]);
  assert(await test.locator('#pads button').first().isDisabled());
  await test.tap('#quick');await test.waitForSelector('#options button');
  await test.locator('#options button').first().tap();
  await test.tap('#next');
  await test.waitForSelector('#options button:has-text("Kit 25")');
  await test.locator('#options button').nth(15).tap();
  await test.fill('#filter','été');
  await test.waitForFunction(()=>document.querySelectorAll('#options button').length===1);
  await test.locator('#options button').first().tap();
  assert.equal(await test.textContent('#selectedCount'),'3 / 6');
  await test.tap('#apply');await test.waitForSelector('#pads .name');
  assert.deepEqual(await test.locator('#pads .name').allTextContents(),['Kit 1','<b>Rain</b>','Été / 音']);
  assert.equal(await test.locator('#pads b').count(),0);
  fixture.splice(39,1);
  await test.evaluate(()=>refresh());
  await test.waitForFunction(()=>document.querySelector('#pads').children[1].title.includes('Rain')&&slots[1].missing);
  assert.equal(await test.locator('#pads button').nth(2).locator('.name').textContent(),'Été / 音');
  await test.locator('#pads button').nth(5).tap();await test.waitForSelector('#options button');
  await test.locator('#options button').nth(1).tap();await test.tap('#apply');
  await test.waitForSelector('#pads .name');
  assert.equal(await test.locator('#pads button').nth(5).locator('.name').textContent(),'Kit 2');
  assert(await test.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  assert.deepEqual(posts,[]);
  console.log('PASS Disarmed Quick pads, cross-page picks, plain text, accent search, removed ID and fixed slot at 320px in '+lang);
}
async function transportPage(test,lang,dir){
  const calls=[];
  await test.route(base+'/v1/**',r=>{
    const url=new URL(r.request().url());
    calls.push(url.pathname+url.search);
    return r.fulfill({json:{ok:true}});
  });
  const state={
    armed:true,attached:true,output:'headphones',muted:false,channel:1,voice:1,
    voices:[{name:'Clean',id:0},{name:'Giant',id:1}],pins:[0,1],
    transport:{id:'4.1.3.0',stage:'playing',current:'Glass ping',next:'Crowd cheer',queued:2,skip:true,finish:true},
    pads:['Airlock','Static','Vinyl stop','Rumble','Applause','Radio click','Raindrops','Flash'].map((name,i)=>({name,id:String(i+1),seconds:2,art:i,
      playing:i<2,action:['resume','stop','play','play'][i]}))
  };
  const show=props=>test.evaluate(s=>display(s),{...state,...props});
  const names={en:'Headphones only',de:'Nur Kopfhörer',fr:'Casque seul',es:'Solo auriculares'};
  const resume={en:'Resume',de:'Weiter',fr:'Reprendre',es:'Reanudar'};
  await show({});
  assert.equal(await test.textContent('#status'),names[lang]);
  // The preceding voice trial left ID 7 as the first button. It is now seventh.
  assert.deepEqual(await test.locator('#pads .name').allTextContents(),state.pads.map(p=>p.name));
  assert.equal(await test.locator('#pads .meta span:last-child').first().textContent(),resume[lang]);
  assert.equal(await test.textContent('#cueNext'),'Crowd cheer');
  assert.equal(await test.textContent('#queued'),'+2');
  await show({transport:{...state.transport,current:'<b>音</b>',next:'Longest'.repeat(30)}});
  assert.equal(await test.textContent('#cueNow'),'<b>音</b>');
  assert.equal(await test.locator('#cueNow b').count(),0);
  assert(await test.evaluate(()=>document.documentElement.scrollWidth<=innerWidth&&
    [...document.querySelectorAll('#transport button')].every(b=>b.offsetHeight>=44&&b.clientWidth>=b.scrollWidth)));
  await test.evaluate(()=>document.activeElement?.blur());
  await show({output:'b1'});
  assert(await test.evaluate(()=>Math.abs(document.getElementById('upNext').getBoundingClientRect().y-
    document.getElementById('cueNext').getBoundingClientRect().y)<6));
  assert((await test.textContent('#status')).includes('B1'));
  if(dir){
    await test.setViewportSize({width:393,height:852});
    await test.screenshot({path:path.join(dir,'set-'+lang+'.png')});
    await test.setViewportSize({width:320,height:568});
  }
  await test.evaluate(()=>document.getElementById('skip').dispatchEvent(new PointerEvent('pointerdown')));
  await show({transport:{...state.transport,id:'4.2.4.0'}});
  await test.evaluate(()=>document.getElementById('skip').dispatchEvent(new MouseEvent('click',{detail:1})));
  assert.deepEqual(calls,[]);
  for(const [id,cmd] of [['skip','skip'],['finish','finish'],['endSet','stop']]){
    await show({});
    const response=test.waitForResponse(r=>r.url().includes('/v1/set/'+cmd+'?'));
    await test.tap('#'+id);await response;
    await test.waitForFunction(()=>!sendingSet);
  }
  assert.deepEqual(calls,['skip','finish','stop'].map(cmd=>'/v1/set/'+cmd+'?id=4.1.3.0'));
  for(const props of [{output:'fault'},{output:'disconnected'},{muted:true},{armed:false},{stripMuted:true}]){
    await show(props);
    assert(await test.isHidden('#set')&&await test.isDisabled('#voice')&&await test.isDisabled('#pads button'));
  }
  await show({transport:null});
  assert(await test.isHidden('#set'));
  assert.equal(await test.textContent('#cueNow'),'');
  console.log('PASS Route feedback, pad action, touch transport, stale tap rejection, long titles at 320px in '+lang);
}
async function run(){
  const browser=await chromium.launch({executablePath:process.env.RELAY_TEST_BROWSER,headless:true,
    args:['--disable-background-networking','--disable-sync','--disable-component-update','--no-default-browser-check']});
  const dir=process.env.RELAY_TEST_FRAMES;
  if(dir)fs.mkdirSync(dir,{recursive:true});
  try{
    const c=await browser.newContext({ignoreHTTPSErrors:true,viewport:{width:393,height:852},hasTouch:true,isMobile:true,locale:'en-US',colorScheme:'light'});
    const p=await c.newPage();p.setDefaultTimeout(5500);
    const errors=[];
    await c.route('**/*',r=>new URL(r.request().url()).origin===base?r.continue():r.abort());
    p.on('pageerror',e=>errors.push(e.message));
    const capture=async (name,fullPage=false)=>{
      if(dir)await p.screenshot({path:path.join(dir,name+'.png'),fullPage});
      const stats=await p.evaluate(()=>({width:document.documentElement.scrollWidth,inner:window.innerWidth,small:
        [...document.querySelectorAll('button,input,select')].filter(el=>el.offsetWidth&&el.offsetHeight<44).map(el=>el.id||el.textContent)}));
      assert(stats.width<=stats.inner,'content overflow '+name);assert.deepEqual(stats.small,[]);
    };
    for(const [lang,prefix,muted,radio] of [
      ['de','Zu viele Anfragen.','Sprache stumm','Funkersatz'],
      ['es','Demasiadas solicitudes.','Voz silenciada','Voz de radio'],
      ['fr','Trop de demandes.','Micro coupé','Secours radio'],
      ['en','Too many requests.','Speech muted','Radio fallback']
    ]){
      const test=await c.newPage();
      test.on('pageerror',e=>errors.push(e.message));
      await test.addInitScript(locale=>Object.defineProperty(navigator,'language',{get:()=>locale}),lang);
      await test.goto(base);assert.equal(await test.locator('html').getAttribute('lang'),lang);
      await test.route(base+'/v1/pair',r=>r.fulfill({status:429,body:'{}'}));
      await test.fill('#token','12345678');await test.tap('#join');
      await test.waitForFunction(text=>document.querySelector('#error').textContent.startsWith(text),prefix);
      await interruptedVoice(test,muted,radio);
      await transportPage(test,lang,dir);
      await quickPages(test,lang);
      await test.close();
    }
    console.log('PASS Four locales at 320px, legacy voice, waiting, paused, radio fallback, focus, retry and recovery');
    await p.goto(base);
    await capture('pair');
    assert.equal(await p.locator('#token').getAttribute('inputmode'),'numeric');
    assert(!p.url().includes(code));
    await p.locator('#token').fill(code);await p.tap('#join');
    await p.waitForSelector('#pads button');assert.equal(await p.locator('#pads button').count(),8);
    assert.equal(await p.locator('#voice option').count(),26);
    assert.equal(await p.locator('#token').inputValue(),'');
    assert(await p.evaluate(()=>localStorage.length===0&&sessionStorage.length===0));
    await capture('phone');await capture('phone-full',true);
    await p.tap('#theme');await capture('dark');
    await p.tap('#theme');
    for(const [width,height] of [[320,568],[844,390],[810,1080]]){
      await p.setViewportSize({width,height});await capture('size-'+width);
      assert(await p.locator('#stop').evaluate(b=>{
        const line=document.createRange();line.selectNodeContents(b);
        return line.getClientRects().length===1&&b.scrollWidth<=b.clientWidth;
      }),'Stop sounds must fit a single line at '+width);
    }
    await p.setViewportSize({width:393,height:852});
    console.log('PASS Four locales, phone pairing, 320px, 393px, tablet, landscape, light and dark, no browser token storage');
    const attempts=[];
    await p.route(base+'/v1/state',r=>{
      attempts.push(Date.now());
      return attempts.length<=3?r.fulfill({status:429,body:'{}'}):r.continue();
    });
    await p.waitForFunction(()=>document.querySelector('#error').textContent.startsWith('Too many requests.'));
    assert(await p.locator('#voice').isDisabled());
    assert(await p.locator('#stop').isEnabled()&&await p.locator('#mute').isEnabled());
    await capture('backoff');
    await p.waitForFunction(()=>!document.querySelector('#voice').disabled&&!document.querySelector('#error').textContent);
    await p.unroute(base+'/v1/state');
    assert(attempts.length>=4&&attempts.slice(1,4).every((time,i)=>time-attempts[i]>=980));
    assert(await p.locator('#pair').isHidden());
    console.log('PASS Localized 429, three bounded retries, no unpair, emergency actions stay enabled');
    await p.tap('#shortcuts button:nth-child(2)');
    await p.waitForFunction(()=>document.querySelector('#current').textContent==='Giant');
    await p.selectOption('#voice','4');
    await p.waitForFunction(()=>document.querySelector('#current').textContent==='Automaton');
    await p.tap('#clean');
    await p.waitForFunction(()=>document.querySelector('#current').textContent==='Clean');
    await p.tap('#find');await p.fill('#filter','airlock');
    assert.equal(await p.locator('#pads button:visible').count(),1);
    await p.tap('#find');
    const pad=p.locator('#pads button').first(),box=await pad.boundingBox();
    const session=await c.newCDPSession(p);
    const touch=(type,y)=>session.send('Input.dispatchTouchEvent',{type,touchPoints:y?[{x:box.x+36,y}]:[]});
    await touch('touchStart',box.y+55);
    await p.waitForSelector('#pads [aria-pressed=true]');
    await capture('held');
    await touch('touchEnd');
    await p.waitForSelector('#pads [aria-pressed=true]',{state:'detached'});
    await p.waitForFunction(()=>document.querySelector('#current').textContent==='Clean');
    await quickPads(p,capture);
    await touchLifecycle(p);
    await p.tap('#stop');
    await p.tap('#mute');
    await p.waitForFunction(()=>document.querySelector('#status').textContent==='Muted');
    assert(await p.locator('#voice').isDisabled());assert(await pad.isDisabled());
    await p.tap('#disconnect');await p.waitForSelector('#pair');
    assert.equal(await p.locator('#pads button').count(),0);
    assert(await p.evaluate(()=>!slots.some(Boolean)&&!draft.length&&!lastRows.length&&
      !localStorage.length&&!sessionStorage.length&&document.querySelector('#slots').childElementCount===0));
    console.log('PASS Pinned and selected voices, clean, search, real touch press and release, stop, mute, disconnect');
    assert.deepEqual(errors,[]);
  }finally{await browser.close();}
}
run().catch(e=>{console.error(e.message.replaceAll(code,'[redacted]'));process.exitCode=1;});
