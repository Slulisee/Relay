// Optional visual test. Use a disposable Chromium context without an existing profile.
'use strict';
const assert=require('node:assert/strict');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright');

(async()=>{
    const browser=await chromium.launch({executablePath:process.env.CHROMIUM || undefined,headless:true,
        args:['--disable-background-networking','--disable-sync','--no-default-browser-check']});
    try{
        const page=await browser.newPage({viewport:{width:330,height:500}});
        await page.addInitScript(()=>{
            window.WebSocket=class {
                static OPEN=1;
                constructor(){this.readyState=1;window.mock=this;window.sent=[];setTimeout(()=>this.onopen(),0);}
                send(m){window.sent.push(JSON.parse(m));}
            };
        });
        await page.goto(pathToFileURL(path.resolve(__dirname,'io.relay.audio.sdPlugin/settings.html')).href);
        await page.evaluate(()=>window.connectElgatoStreamDeckSocket(1234,'inspector','registerPropertyInspector','{}',
            JSON.stringify({action:'io.relay.audio.control',context:'button'})));
        await page.waitForFunction(()=>window.sent.length===2);
        const show=payload=>page.evaluate(payload=>window.mock.onmessage({data:JSON.stringify({
            event:'sendToPropertyInspector',payload:{kind:'data',settings:{mode:'pad',id:'12'},...payload}})}),payload);
        await show({paired:false,status:'Pair Relay'});
        await page.fill('#token','invalid');
        await page.click('#pair');
        assert.match(await page.textContent('#pairHint'),/32-character/);
        await page.fill('#token','01'.repeat(16));await page.click('#pair');
        assert.equal(await page.inputValue('#token'),'');
        assert.equal(await page.evaluate(()=>window.sent.at(-1).payload.kind),'pair');
        await show({paired:true,status:'Live output enabled',voices:[{id:'0',name:'Clean'}],pads:[{id:'12',name:'Bell'}]});
        assert.equal(await page.inputValue('#target'),'12');
        assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth <= window.innerWidth));
        await page.screenshot({path:path.resolve(__dirname,'../build/streamdeck-check.png')});
        await page.selectOption('#mode','voice');
        await page.selectOption('#target','0');
        await page.click('#save');
        const saved=await page.evaluate(()=>window.sent.at(-1));
        assert.deepEqual(saved.payload,{kind:'save',settings:{mode:'voice',id:'0'}});
        assert.equal(saved.context,'button');
        await page.selectOption('#mode','mute');
        assert.ok(await page.isHidden('#items'));
        await page.click('#save');
        assert.deepEqual(await page.evaluate(()=>window.sent.at(-1).payload.settings),{mode:'mute',id:''});
        console.log('PASS inspector registration, pairing, token validation, mapping and narrow layout');
    }finally{await browser.close();}
})().catch(err=>{console.error(err);process.exitCode=1;});
