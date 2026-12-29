"""Interrupt only a private simulated worker from the exact selected package.
The simulator uses a 200 Hz input. Add 125 Hz ring modulation only while
the worker is down. Check its two sidebands after selecting the same voice.
"""
from pathlib import Path
import array,hashlib,math,os,subprocess as sp,sys,tempfile,time,uuid,wave,zipfile
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'native'/'tests'))
from Smoke import Pipe,check
if len(sys.argv)!=4:
    raise SystemExit("PackageRetry.py WINDOWS_SID RELAY_ZIP EXPECTED_SHA256")
(root/'build').mkdir(exist_ok=True)
sid=sys.argv[1]
package=Path(sys.argv[2]).resolve()
sha=hashlib.sha256(package.read_bytes()).hexdigest()
check(sha==sys.argv[3].lower(),"Package hash mismatch")
print("SHA256",sha)
def rack(mark):
    # A bypassed modulator keeps graph order constant. Echo is before source.
    return ("1,7,%s,125,100,100,9,1,430,0,75,0,1,0,0,0,1,0,30,0,0,2,0,-45,-18,120,3,0,-24,3,0,4,0,6000,-30,6,"
        "5,0,300,0,10,6,0,0,1,0,8,0,1,1,1,10,0,15,1000,1,11,0,0,0,0,12,0,60,5,0,13,0,8,1,1,14,0,2000,3,1,15,0,6000,0,0")%('1' if mark else '2')
def band(samples,hz):
    n=len(samples)
    w=math.tau*hz/48000
    r=i=0.
    for j,x in enumerate(samples):
        v=x*(.5-.5*math.cos(math.tau*j/n))
        r+=v*math.cos(j*w)
        i+=v*math.sin(j*w)
    return 4*math.hypot(r,i)/n
with tempfile.TemporaryDirectory(prefix='synthetic-retry-',dir=root/'build') as name:
    d=Path(name)
    with zipfile.ZipFile(package) as z:
        for f in ('RelayEngine.exe','RelayNeural.exe'):
            check(z.namelist().count(f)==1,f)
            z.extract(f,d)
    tag=uuid.uuid4().hex
    env={**os.environ,'RELAY_DATA':str(d)}
    host=sp.Popen([str(d/'RelayEngine.exe'),'--fake-test',tag],env=env,cwd=d,stderr=sp.PIPE,creationflags=sp.CREATE_NO_WINDOW)
    try:
        p=Pipe(r'\\.\pipe\RelayB1-'+sid+'-test-'+tag,host)
        send=p.send
        send('INSPECT')
        check("SIMULATION" in p.status(0)[2],"wrong backend")
        send('ATTACH');send('OPTIONS',1,0,0,1,.25,0,1);send('ARM',1)
        def select(): send('VCOMMIT',send('VSTAGE',21,1,0,.5,.5,1,0,0,rack(False))[1])
        def edit(mark):send('VADJUST',21,1,0,.5,.5,1,0,0,rack(mark))
        select()
        s=p.status(.20)
        check(s[12]=='21' and s[17]=='1' and float(s[9])>.001,s)
        env['RELAY_FIXTURE_EXE']=str(d/'RelayNeural.exe')
        script="""$ErrorActionPreference='Stop'
$own=@(Get-Process -Name RelayNeural | Where-Object { $_.Path -eq $env:RELAY_FIXTURE_EXE })
if($own.Count -ne 1 -or $own[0].Path -ne $env:RELAY_FIXTURE_EXE){throw 'ambiguous private test worker'}
$own[0].Kill()
if(!$own[0].WaitForExit(3000)){throw 'test worker did not exit'}"""
        sp.run(['powershell.exe','-NoProfile','-NonInteractive','-Command',script],env=env,creationflags=sp.CREATE_NO_WINDOW,check=True,timeout=12)
        for i in range(10):
            s=p.status(.06)
            if s[17]=='2':break
        check(s[17]=='2' and s[12]=='21' and s[5]=='1' and float(s[9])==0,s)
        send('MIX','START',2)
        def clock():return int(send('MIX','STATUS')[2])
        def until(t):
            end=time.monotonic()+2.3
            while clock()<t:
                check(time.monotonic()<end,'clock stopped')
                time.sleep(.002)
        edit(True)
        until(48000*.62)
        edit(False)
        until(48000*.72)
        s=p.status(0)
        check(s[17]=='2' and float(s[9])==0,'lock did not hold')
        event=clock()
        select()
        recover=clock()
        check(recover-event<48000*.10,'worker cold start outside measurement window')
        until(48000*2)
        take=d/'probe.wav'
        send('MIX','END',take)
        with wave.open(str(take),'rb') as f:
            check(f.getframerate()==48000 and f.getnchannels()==2 and f.getsampwidth()==2,'format')
            pcm=array.array('h',f.readframes(f.getnframes()))
        samples=[x/32768 for x in pcm[::2]]
        check(len(samples)==96000 and not any(pcm[:2*event]),'locked frames audible')
        segment=samples[recover+4800:recover+11040]
        lo,voice,hi=[band(segment,hz) for hz in (75,200,325)]
        ratio=max(lo,hi)/max(1e-8,voice)
        print("locked frames",event,"retry frames",recover-event,"carrier %.7f lower %.7f upper %.7f ratio %.6f"%(voice,lo,hi,ratio))
        check(voice>.0005 and p.status(0)[17]=='1','missing fresh output')
        send('ARM',0);send('DETACH');send('QUIT')
        check(host.wait(timeout=5)==0,'engine failed to exit')
        check(ratio<.02,'During-lock marker escaped after retry')
        print('PASS locked silence, successful same-voice retry, sideband below 2% of fresh carrier')
    finally:
        if host.poll() is None:host.terminate();host.wait(timeout=5)
        time.sleep(.12)
