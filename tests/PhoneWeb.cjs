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
    await p.tap('#stop');
    await p.tap('#mute');
    await p.waitForFunction(()=>document.querySelector('#status').textContent==='Muted');
    assert(await p.locator('#voice').isDisabled());assert(await pad.isDisabled());
    await p.tap('#disconnect');await p.waitForSelector('#pair');
    assert.equal(await p.locator('#pads button').count(),0);
    console.log('PASS Pinned and selected voices, clean, search, real touch press and release, stop, mute, disconnect');
    assert.deepEqual(errors,[]);
  }finally{await browser.close();}
}
run().catch(e=>{console.error(e.message.replaceAll(code,'[redacted]'));process.exitCode=1;});
