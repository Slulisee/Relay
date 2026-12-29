"""Opt-in real equipment test. By default exercises just device discovery.
--standalone-monitor NAME opens playback and no mic unless --mic NAME is provided.
--private-preview explicitly requests a quiet A1 cue with B1 disarmed.
--isolated-b1 is a separate opt-in test, guarded by a Windows client check.
Use only when all recording, streaming and calling applications are closed.
"""
import wave, argparse, array, math, sys, pathlib, os, subprocess, tempfile, time
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[1]/'native'/'tests'))
from Smoke import Pipe, check
root=pathlib.Path(__file__).resolve().parents[1]
def marker(where):
    pcm=array.array('f')
    for i in range(48000):
        x=math.sin(2*math.pi*i*997/48000)*0.00056
        pcm.extend((x,x))
    with where.open('wb') as f: pcm.tofile(f)

def endpoint(devices, direction, prefix):
    items=[k for d,k,s in devices if d==direction and s.lower().startswith(prefix.lower())]
    check(len(items)==1,'Specify one unambiguous active device')
    return items[0]

def meter(name,mode):
    return subprocess.Popen([str(root/'build'/'Test'/'EndpointMeter.exe'),'Voicemeeter Out '+name,str(mode)],stdout=subprocess.PIPE,text=True,creationflags=subprocess.CREATE_NO_WINDOW)

def exercise(p,a,tmp):
    info=p.send("WASAPI","DEVICES")[1:]
    devices=list(zip(*[iter(info)]*3))
    check(devices and len(devices)*3==len(info),'Bad device list')
    print("PASS Windows enumeration",len([d for d in devices if d[0]=='in']),"capture",len([d for d in devices if d[0]=='out']),"render")
    if a.list:
        for d,k,n in devices: print(d,n)
    path=tmp/'quiet.f32';marker(path)
    if a.standalone_monitor:
        monitor=endpoint(devices,'out',a.standalone_monitor)
        mic=endpoint(devices,'in',a.mic) if a.mic else 'none'
        p.send('BACKEND','WASAPI')
        p.send('WASAPI','CONFIG',mic,monitor,monitor)
        p.send("ATTACH",ok=False)
        p.send("DETACH")
        print("PASS identical monitor and send rejected")
        p.send('WASAPI','CONFIG',mic,monitor,'-')
        p.send('ATTACH');s=p.status()
        check(s[1]=='attached' and s[5]=='0' and int(s[3])==48000,s[:7])
        p.send("OPTIONS",0,1,0,1,1,0,0)
        p.send("LOAD",1,path)
        if a.capture_test:
            sample=tmp/"app.wav"
            capture=subprocess.Popen([str(a.exe.with_name("RelayCapture.exe")),str(process.pid),str(sample)],
                stdin=subprocess.PIPE,stdout=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
            check(capture.stdout.readline().strip()==b"READY","Selected-process capture unavailable")
            time.sleep(.15)
        p.send("PLAY",1,2,1,0,1,0,0,0,4,8,0,1)
        time.sleep(.15)
        s=p.status();check(s[5]=='0' and s[13]=='1' and float(s[10])>.0004,s[:15])
        t=p.status(1.0);check(t[13]=='0' and t[1]=='attached' and t[5]=='0' and t[14]=='0',t)
        if a.capture_test:
            capture.communicate(b'S',timeout=6)
            check(capture.returncode==0,"Capture failed "+str(capture.returncode))
            with wave.open(str(sample),'rb') as f:
                check(f.getframerate()==48000 and f.getnchannels()==2,"Invalid format")
                data=array.array("h",f.readframes(f.getnframes()))[::2]
            sample.unlink()
            check(len(data)>35000 and max(data)>3,"Capture silence")
            def power(hz):
                return abs(sum(x*complex(math.cos(i*hz*math.pi/24000),math.sin(i*hz*math.pi/24000)) for i,x in enumerate(data)))
            check(power(997)>power(1234)*10,"Wrong test signal")
            print("PASS Windows selected app capture, private 997 Hz cue recovered and removed",len(data),"frames")
        p.send("OPTIONS",1,1,0,1,.25,0,0)
        p.send("ARM",1);p.send("VOICE",1,1,0,.5,.5,1)
        local=p.status(.12)
        check(local[5]=="1" and local[12]=="1","No-output voice rack")
        p.send("ARM",0)
        print("PASS local only voice rack, no broadcast device or mic listening enabled")
        print("PASS Windows audio, local audition only, mic",bool(a.mic),"rate",s[3],"frames",s[4],"callbacks",t[21],"misses",t[14])
        p.send("DETACH")
    if a.private_preview:
        p.send('BACKEND','VM')
        p.send("INSPECT");p.send("ATTACH")
        check(p.status()[5]=='0','Unexpected arm')
        p.send("OPTIONS",0,1,0,1,1,0,0)
        p.send("LOAD",1,path)
        p.send("PLAY",1,3,1,0,1,0,0,0,4,8,0,1)
        s=p.status(.18)
        check(s[13]=='1' and s[5]=='0' and s[11]=='0' and s[16]=='3',s[:7])
        t=p.status(1.0);check(t[13]=='0' and t[5]=='0' and t[14]=='0',t[:7])
        print("PASS Potato A1 private playback lifecycle, B1 disarmed throughout, callbacks",t[21],"misses",t[14])
        p.send("DETACH")
    if a.isolated_b1:
        if meter('B1','clients').wait(timeout=4)!=0:
            print("SKIP B1 is in use, no signal sent")
            return
        p.send('BACKEND','VM')
        p.send('INSPECT');p.send('ATTACH');p.send("OPTIONS",0,0,0,1,.25,0,0);p.send("LOAD",1,path)
        measure=meter('B1',1700)
        try:
            check(measure.stdout.readline().strip()=='otherActive 0' and measure.stdout.readline().strip()=='READY','B1 measurement unavailable')
            p.send('ARM',1)
            p.send('PLAY',1,4,0,0,1,0,0,0,4,8,0,1)
            s=p.status(.22);check(s[11]=='1','missing live playback')
            time.sleep(.86)
        finally:
            p.send('ARM',0);p.send('DETACH')
        out=measure.communicate(timeout=4)[0]
        check(measure.returncode==0 and 'markerDb' in out,out)
        db=float(out.split('markerDb ')[1])
        check(-68<db<-60,'Marker outside expected level '+out)
        print("PASS isolated B1 endpoint marker",db,"dBFS")
if __name__=="__main__":
    cli=argparse.ArgumentParser()
    cli.add_argument('sid')
    cli.add_argument('--exe',type=pathlib.Path,default=root/'build'/'Relay'/'RelayEngine.exe')
    cli.add_argument('--list',action='store_true')
    cli.add_argument('--standalone-monitor')
    cli.add_argument('--mic')
    cli.add_argument('--capture-test',action='store_true')
    cli.add_argument('--private-preview',action='store_true')
    cli.add_argument('--isolated-b1',action='store_true')
    a=cli.parse_args()
    with tempfile.TemporaryDirectory(prefix='RelayDeviceTest-') as scratch:
        process=subprocess.Popen([str(a.exe)],stderr=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW,env={**os.environ,'RELAY_DATA':scratch})
        try:
            time.sleep(.4)
            check(process.poll() is None,'Close your other Relay instance first')
            p=Pipe(r'\\.\pipe\RelayB1-'+a.sid,process)
            try: exercise(p,a,pathlib.Path(scratch))
            finally:
                p.send("QUIT");check(process.wait(timeout=6)==0,'engine shutdown')
        finally:
            if process.poll() is None: process.terminate();process.wait(timeout=5)
