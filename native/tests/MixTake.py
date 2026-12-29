"""Exercise an isolated synthetic audio engine and two real local pipe connections."""
import argparse, array, os, pathlib, subprocess, sys, tempfile, time, uuid, wave
sys.dont_write_bytecode=True
from Smoke import Pipe, check

def run(exe,sid,root):
    tag=uuid.uuid4().hex
    endpoint=fr'\\.\pipe\RelayB1-{sid}-test-{tag}'
    proc=subprocess.Popen([str(exe),'--fake-test',tag],env={**os.environ,'RELAY_DATA':str(root)},
                          stderr=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        control=Pipe(endpoint,proc)
        export=Pipe(endpoint,proc)
        send=control.send
        target=root/'test-ü.wav'
        def state():
            s=send('MIX','STATUS')
            check(len(s)==5 and s[1] in ('idle','capturing','ready'),s)
            return s[1],int(s[2]),int(s[3]),int(s[4])
        def idle():
            check(state()==('idle',0,0,0),state())
        def wait(predicate,seconds=4):
            stop=time.monotonic()+seconds
            while time.monotonic()<stop:
                s=state()
                if predicate(s):return s
                time.sleep(.025)
            raise AssertionError(state())
        def wav(path):
            with wave.open(str(path),'rb') as file:
                check(file.getnchannels()==2 and file.getframerate()==48000 and file.getsampwidth()==2,file.getparams())
                pcm=array.array('h',file.readframes(file.getnframes()))
                check(len(pcm)==2*file.getnframes(),len(pcm))
                return pcm
        send('MIX','RESET');idle()
        send('MIX','START',1,ok=False)
        send('MIX','END',target,ok=False)
        send('INSPECT');send('ATTACH');control.status()
        send('MIX','START',1,ok=False)
        check(control.status()[5]=='0','diagnostic must never arm')
        send('ARM',1)
        for seconds in (-1,0,11,'1.2','x'):
            send('MIX','START',seconds,ok=False)
        send('MIX','START',1,2,ok=False);send('MIX','STATUS',1,ok=False)
        send('MIX','START',1);send('MIX','START',5,ok=False)
        export.send('MIX','END',target,ok=False)
        check(not target.exists(),'early save produced a file')
        send('MIX','CANCEL');idle();send('MIX','CANCEL')
        print('PASS explicit armed start, bounds, no implicit restart, early refusal and idempotent cancel')
        sound=root/'pad.f32'
        with sound.open('wb') as out:
            array.array('f',[.12,-.2]*24000).tofile(out)
        send('LOAD',1,sound)
        send('OPTIONS',0,1,0,1,1,0,0)
        def play(token,cue=False):
            send('PLAY',1,token,int(cue),1,1,0,0,0,0,0,0,3,1,0,0,0,0)
        play(10);play(11);play(12,True)
        s=control.status()
        check(s[11]=='2' and s[13]=='1' and float(s[10])>.19,s)
        send('CAPTURE','BEGIN')
        send('MIX','START',1)
        check(wait(lambda s:s[0]=='ready')==('ready',48000,48000,48000),'cap')
        send('STOP');time.sleep(.35)
        check(state()==('ready',48000,48000,48000),state())
        send('MIX','START',1,ok=False)
        existing=root/'existing.wav';existing.write_bytes(b'keep')
        export.send('MIX','END',existing,ok=False)
        export.send('MIX','END',root/'wrong.txt',ok=False)
        export.send('MIX','END','relative.wav',ok=False)
        check(state()[0]=='ready' and existing.read_bytes()==b'keep','failed save consumed mix or replaced the target')
        check(export.send('MIX','END',target)==['OK','48000','48000'],'export response')
        idle()
        data=wav(target)
        check(len(data)==96000 and all(abs(x+13107)<=3 for x in data[1::2]),'A1 leaked or overlapping pads missing')
        check(min(data[::2])>4000 and max(data[::2])<11500,'left channel not live')
        export.send('MIX','END',root/'again.wav',ok=False)
        dry=root/'dry.wav';export.send('CAPTURE','END',dry)
        check(max(map(abs,wav(dry)[1::2]))<=2,'mic capture contaminated by pads')
        print('PASS capped WAV after delay, two overlapping live pads, no A1 preview, independent dry CAPTURE and non-overwrite')
        send('REPLAY',5)
        send('MIX','START',10)
        check(wait(lambda s:s[1]>=48000)[2:]==(480000,48000),'early snapshot timing')
        early=root/'partial.wav'
        result=export.send('MIX','END',early)
        check(result[1]=='48000' and 48000<=int(result[2])<480000,result)
        check(len(wav(early))==int(result[2])*2,'partial export length')
        export.send('SAVE',1,root/'replay.wav')
        check(len(wav(root/'replay.wav'))==96000,'independent replay')
        send('REPLAY',0)
        print('PASS early END, accurate frame count and independent replay')
        for action,args in [('MIX',('RESET',)),('MUTE',(1,)),('ARM',(0,)),('LOCK',()),('SUSPEND',()),('DETACH',())]:
            send('MIX','START',1)
            wait(lambda s:s[1]>0 and (action!='MUTE' or s[0]=='ready'))
            send(action,*args);idle()
            rejected=root/f'{action}.wav'
            export.send('MIX','END',rejected,ok=False)
            check(not rejected.exists(),str(rejected))
            if action=='MIX':continue
            send('MIX','START',1,ok=False)
            if action=='MUTE':send('MUTE',0)
            if action=='LOCK':send('UNLOCK')
            if action=='DETACH':send('ATTACH')
            check(control.status()[5]=='0','unexpected rearm')
            send('ARM',1);idle()
        send('MIX','START',1);wait(lambda s:s[1]>0)
        send('QUIT');check(proc.wait(timeout=6)==0,'quit')
        print('PASS invalidation on RESET, ready-state MUTE, disarm, lock, suspend, detach and shutdown')
    finally:
        if proc.poll() is None:
            proc.terminate();proc.wait(timeout=6)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('sid')
    parser.add_argument('--exe',type=pathlib.Path,default=pathlib.Path(__file__).resolve().parents[1]/'out'/'Test'/'RelayEngine.exe')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='relay-mix-test-') as tmp:
        run(args.exe.resolve(),args.sid,pathlib.Path(tmp))
