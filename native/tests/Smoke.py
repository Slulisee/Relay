"""Exercise the actual isolated pipe server with synthetic audio only. No driver is opened."""
import argparse, array, os, pathlib, subprocess, sys, tempfile, time, uuid, wave

def check(condition, description):
    if not condition:
        raise AssertionError(description)

class Pipe:
    def __init__(self,path,process):
        end=time.perf_counter()+6
        while process.poll() is None:
            try:
                self.conn=open(path,'r+b',buffering=0)
                return
            except OSError:
                if time.perf_counter()>end: raise
                time.sleep(.025)
        raise RuntimeError(f"Exited before connect: {process.returncode} {process.stderr.read()}")
    def send(self,*args,ok=True):
        self.conn.write(('\t'.join(map(str,args))+'\n').encode())
        data=self.conn.readline().decode().rstrip('\r\n').split('\t')
        check(data[0]==('OK' if ok else 'ERR'),f"{args}: unexpected {data}")
        return data
    def status(self,after=.065):
        if after: time.sleep(after)
        return self.send('STATUS')

def cue_deadlines(control):
    import ctypes
    counter=ctypes.c_longlong()
    frequency=ctypes.c_longlong()
    check(ctypes.windll.kernel32.QueryPerformanceFrequency(ctypes.byref(frequency)),'QPC frequency')
    def limit(ms=250):
        check(ctypes.windll.kernel32.QueryPerformanceCounter(ctypes.byref(counter)),'QPC timestamp')
        return counter.value+frequency.value*ms//1000
    send=control.send
    def cue(token,preview=0):
        return [1,token,preview,0,1,0,0,48,0,0,0,1,1,1,0,0,0]
    # A one-millisecond pad will be gone before the next status query.
    fresh=send('PLAY',*cue(9101),limit())[1]
    time.sleep(.075)
    check(send('PLAYRESULT',fresh)==['OK','4'],'short press lost its receipt')
    check(control.status(0)[11]=='0','short press still playing')
    loop=cue(9102)
    loop[3]=1
    priority=send('PLAY',*loop,2,1,limit())[1]
    check(priority!=fresh,'new tap inherited a stale order')
    time.sleep(.075)
    check(send('PLAYRESULT',priority)==['OK','1'],'priority receipt')
    send('RELEASE',9102)
    time.sleep(.075)
    check(send('PLAYRESULT',priority)==['OK','4'],'loop not retired')
    for bad in (0,-1,'bad',2**64,limit(-80)):
        send('PLAY',*cue(9103),bad,ok=False)
    send('PLAY',*cue(9104,1),limit(),ok=False)
    send('PLAYRESULT',0,ok=False)
    send('PLAYRESULT',fresh,'trailing',ok=False)
    check(send('PLAYRESULT',int(priority)+2048)==['OK','3'],'different order in the same slot')
    check(send('PLAYRESULT',fresh)==['OK','4'],'invalid request changed valid answer')
    print('PASS deadline wire, short audio, priority, invalid dates, preview exclusion and full receipt identity')

def run(exe,sid,root):
    tag=uuid.uuid4().hex
    name=fr'\\.\pipe\RelayB1-{sid}-test-{tag}'
    cmd=[str(exe),'--fake-test',tag]
    env={**os.environ,'RELAY_DATA':str(root)}
    process=subprocess.Popen(cmd,creationflags=subprocess.CREATE_NO_WINDOW,env=env,stderr=subprocess.PIPE)
    try:
        control=Pipe(name,process)
        library=Pipe(name,process)
        send=control.send
        other=subprocess.run(cmd,creationflags=subprocess.CREATE_NO_WINDOW,env=env,timeout=5)
        check(other.returncode==3,'duplicate host was not refused')
        check(control.status()[1]=='offline','automatic attach')
        send('INSPECT')
        check(control.status()[1]=='ready','inspection')
        send('BACKEND','WASAPI',ok=False)
        send('ATTACH')
        s=control.status()
        check(s[1]=='attached' and s[3:7]==['48000','512','0','0'] and float(s[7])>.001 and float(s[8])<.001,s)
        print('PASS two clients, single instance, inspect, fake attached, dry start, L/R source')
        bad=root/'bad.f32'
        bad.write_bytes(b'123')
        library.send('LOAD',1,bad,ok=False)
        source=root/'test pad ä.f32'
        with source.open('wb') as out:
            array.array('f',[.28,-.35]*48000).tofile(out)
        library.send('LOAD',1,source)
        check(send('CACHED',1)[1]=='1','missing loaded pad')
        def play(token,private=0,ok=True):
            send('PLAY',1,token,private,1,1,0,500,24000,3,6,0,2,ok=ok)
        play(10,ok=False);play(11,1)
        s=control.status()
        check(s[11]=='0' and s[13]=='1' and float(s[10])>.07 and float(s[9])<=.11,s)
        send('ARM',1)
        s=control.status()
        check(s[5]=='1' and s[11]=='0' and s[13]=='1' and s[16]=='11',s)
        send('RELEASE',11)
        check(control.status()[13]=='0','preview release')
        send('VOICE',1,1,0,.5,.5,ok=False)
        send('OPTIONS',1,1,0,1,.25,0,0)
        send('VOICE',1,1,0,.5,.5,1,1,-7,ok=False)
        send('VOICE',1,1,0,.5,.5,1,1,ok=False)
        send('VOICE',1,1,0,.5,.5,1,1,-4)
        check(control.status()[12]=='1','ordinary voice ignores studio controls')
        send('VOICE',0,1,0,.5,.5)
        cue_deadlines(control)
        library.send('LOAD',8,source)
        def modern(clip,token,live,monitor,duck,others,xfade,group=0,preview=0,ok=True):
            send('PLAY',clip,token,preview,1,1,0,500,24000,3,6,group,2,live,monitor,duck,others,xfade,ok=ok)
        for args in [(2.1,1,0,0,0),(1,-1,1,0,0),(1,1,9,0,0),(1,1,0,3,0),(1,1,1,1,201)]:
            modern(8,21,*args,ok=False)
        modern(1,22,0,2,0,0,37,group=9)
        s=control.status();check(float(s[9])<=.11 and float(s[10])>.17,s)
        modern(8,23,1,0,0,1,0)
        s=control.status();check(s[11]=='2' and float(s[9])>.32 and float(s[10])==0,s)
        send('STOPID',8)
        s=control.status();check(s[11]=='1' and float(s[10])>.17,s)
        modern(8,24,0,0,1,2,37,group=9,preview=1)
        send('STOPGROUP',0,ok=False);send('STOPGROUP',9)
        s=control.status();check(s[11]=='0' and s[13]=='1' and float(s[10])>.08,s)
        send('STOP')
        modern(1,25,1,1,1,0,0)
        modern(8,26,1,1,1,2,0)
        s=control.status();check(s[16]=='26',s)
        send('STOP');library.send('UNLOAD',8)
        print('PASS expanded PLAY, send bounds, mute and restore, private loop, stop group, stop others')
        check(send('RAMP',200,1,1,ok=False)[1]=='Playback has ended','missing ramp token')
        play(200)
        send('RAMP',200,0,5)  # Can immediately follow PLAY before the first block.
        s=control.status();check(s[11]=='1' and float(s[9])<=.11 and float(s[10])==0,s)
        for args in [(200,1),(200,-.1,10),(200,2.1,10),(200,'nan',10),(200,'inf',10),
                     (200,1,0),(200,1,-1),(200,1,180001),(200,1,'1.5'),(200,1,5,0)]:
            send('RAMP',*args,ok=False)
        send('RAMP',200,2,180000)
        send('LEVEL',200,1)
        s=control.status();check(float(s[9])>.32 and float(s[10])>.07,s)
        send('RAMP',200,0,1)
        play(201,1);send('RAMP',201,2,5)
        s=control.status();check(float(s[9])<=.11 and float(s[10])>.16,s)
        send('FADE',201,30000)
        s=control.status();check(send('RAMP',201,0,5,ok=False)[1]=='Playback is fading out',s)
        send('STOP')
        s=control.status();check(s[11]=='0' and s[13]=='0',s)
        check(send('RAMP',201,1,1,ok=False)[1]=='Playback has ended','retired ramp token')
        print('PASS immediate RAMP, bounds, LEVEL override, isolated preview, fading and retired tokens')
        send('VOICE',1,1,0,.5,.5)
        play(12);play(13)
        s=control.status()
        check(s[11:14]==['2','1','0'] and set(s[16].split(','))=={'12','13'} and float(s[9])>.4,s)
        send('PAUSE',1);s=control.status();check(float(s[10])==0,s)
        send('PAUSE',1);send('STOPID',1)
        s=control.status()
        check(s[11]=='0' and s[12]=='1',s)
        print('PASS PCM validation, Unicode, A1 preview across arm, channel confirmation, voice, overlap, pause, Stop ID')
        send('REPLAY',5)
        time.sleep(.18)
        wavepath=root/'history.wav'
        send('SAVE',5,wavepath)
        with wave.open(str(wavepath),'r') as stream:
            check(stream.getnframes()>512 and stream.getframerate()==48000 and stream.getnchannels()==2,'invalid replay')
            check(any(stream.readframes(1024)),'silent replay')
        send('SAVE',5,wavepath,ok=False)
        send('CAPTURE','BEGIN')
        time.sleep(.1)
        send('CAPTURE','END',root/'voice.wav')
        send('SAVE',5,root/'no.wav',ok=False)
        play(14);send('MUTE',1)
        s=control.status()
        check(s[5:7]==['0','1'] and float(s[9])==0 and s[11:14]==['0','0','0'],s)
        play(15,1);s=control.status()
        check(float(s[9])==0 and s[13]=='1',s)
        send('MUTE',0);s=control.status()
        check(s[5]=='0' and s[11:14]==['0','0','0'],s)
        print('PASS replay, recording, overwrite refusal, hard mute, isolated preview and disarmed recovery')
        send('ARM',1)
        send('VOICE',24,1,0,.5,.5,1,ok=False)
        s=control.status()
        check(float(s[9])==0 and s[24]=='1',s)
        send('VOICE',0,1,0,.5,.5)
        s=control.status()
        check(float(s[9])>.001 and s[24]=='0',s)
        send('VOICE',21,1,0,.5,.5,1)
        s=control.status(.25)
        check(s[12]=='21' and s[17] in ['1','2'],s)
        send('VOICE',21,1,0,.5,.5,1,1,3)
        s=control.status(.25)
        check(s[12]=='21' and s[17] in ['1','2'],s)
        print('PASS missing profile keeps speech silent, Clean restores, neural worker request. Status',s[17])
        send('VOICE',0,1,0,.5,.5)
        longclip=root/'long.f32'
        start=350*48000
        with longclip.open('wb') as out:
            out.seek(start*8)
            array.array('f',[.28,-.35]*48000).tofile(out)
        library.send('LOAD',2,longclip,start)
        drops=int(control.status()[19])
        for token in range(120,136):
            send('PLAY',2,token,0,1,.04,0,start,start+30000,0,0,0,16,1,1,1,0,200)
        s=control.status(1.37)
        check(s[11]=='16' and int(s[19])==drops and int(s[25])==16 and float(s[9])>.1,s)
        send('STOP')
        s=control.status(.15)
        check(int(s[25])==0 and s[11]=='0',s)
        send('PLAY',2,332,1,1,1,0,start+24000,start+24007,0,0,0,1,1,1,0,0,200,ok=False)
        send('PLAY',2,333,1,1,1,0,start+24000,start+24007,0,0,0,1)
        s=control.status(.35)
        check(s[13]=='1' and float(s[10])>.07 and int(s[19])==drops,s)
        send('STOP')
        send('PLAY',2,340,0,1,1,0,start-96000,start+48000,0,0,0,1,1,0,0,0,0)
        s=control.status()
        check(s[16]=='340' and float(s[9])<.11 and s[27].startswith('340:'),s)
        library.send('UNLOAD',2)
        library.send('LOAD',2,source)
        for op,bad in [('SEEK',144000),('SEEK',-1),('LEVEL',2.2),('FADE',9),('PAUSETOKEN',3),('SOLO',340)]:
            send(op,340,bad,ok=False)
        send('PAUSETOKEN',340,1)
        send('SEEK',340,98001)
        send('LEVEL',340,.5)
        s=control.status()
        check(s[27]=='340:98001:144000:3:500:0' and float(s[9])<.11,s)
        send('SOLO',340,341)
        s=control.status()
        check(s[13]=='1' and float(s[10])>.04 and float(s[9])<.11,s)
        send('SEEK',341,12)
        s=control.status()
        check(float(s[10])<.001 and '340:98001:144000:3:500:0' in s[27],s)
        send('RELEASE',341)
        send('PAUSETOKEN',340,0)
        s=control.status()
        check(s[13]=='0' and float(s[9])>.15 and float(s[10])==0,s)
        send('FADE',340,250)
        s=control.status()
        check(':18:500:' in s[27],s)
        send('SEEK',340,0,ok=False)
        s=control.status(.3)
        check(s[11]=='0' and not s[27] and int(s[25])==0 and int(s[19])==drops,s)
        library.send('UNLOAD',2)
        print('PASS streamed selection after cache replacement, bounds, pause, level, private solo and fade stop')
        print('PASS 351 s source, 16 simultaneous page streams, trim, loop, 7-frame cold seek, no stream drops')
        play(16)
        library.send('UNLOAD',1)
        check(send('CACHED',1)[1]=='0','unload')
        check(control.status()[11]=='1','active clip evicted')
        send('STOP')
        send('LOCK')
        send('ARM',1,ok=False)
        send('UNLOCK')
        check(control.status()[5]=='0','unexpected rearm')
        for _ in range(3):
            send('DETACH');check(control.status()[1]=='offline','detach')
            send('ATTACH');check(control.status()[5]=='0','unexpected rearm on attach')
        send('QUIT')
        check(process.wait(timeout=6)==0,'engine shutdown')
        print('PASS deferred eviction, lock, reconnect and clean shutdown')
    finally:
        if process.poll() is None:
            process.terminate();process.wait(timeout=6)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('sid')
    parser.add_argument('--exe',type=pathlib.Path,default=pathlib.Path(__file__).resolve().parents[1]/'out'/'Release'/'RelayEngine.exe')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='relay-test-') as tmp:
        run(args.exe.resolve(),args.sid,pathlib.Path(tmp))
