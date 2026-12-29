"""Check cache reservations against actual eviction using the fake 48 kHz host."""
from pathlib import Path
import os, subprocess, sys, tempfile, uuid
from Smoke import Pipe,check

def exercise(engine,sid,root,compare):
    tag=uuid.uuid4().hex
    host=subprocess.Popen([str(engine),'--fake-test',tag],cwd=root,creationflags=subprocess.CREATE_NO_WINDOW,
        env={**os.environ,'RELAY_DATA':str(root)},stderr=subprocess.PIPE)
    try:
        p=Pipe(r'\\.\pipe\RelayB1-'+sid+'-test-'+tag,host)
        s=p.send
        s('INSPECT')
        check("SIMULATION" in p.status(0)[2],"wrong backend")
        s('ATTACH')
        source=root/'eight.f32'
        size=48000*8*8
        # Right-only low level marker distinguishes this pad from the
        # simulated left-channel microphone. Nothing leaves the simulator.
        import struct
        source.write_bytes(struct.pack('<ff',0.,.0625)*(size//8))
        s('LOAD',1,source)
        if compare!='baseline':
            check(s('PIN',1)[1]==str(size),'expected exact resident byte count')
            check(s('PIN',1)[1]==str(size),'same pin must be idempotent')
        else:
            s('PIN',1,ok=False)
        # 44 eight-second entries overflow 128 MiB. The oldest unprotected
        # entry must go away even when the oldest overall is reserved.
        for n in range(2,45):s('LOAD',n,source)
        first=int(s('CACHED',1)[1])
        second=int(s('CACHED',2)[1])
        check((first,second)==((0,1) if compare=='baseline' else (1,0)),(first,second))
        print(f'{compare.upper()} 44x8s cached[1]={first} cached[2]={second} PASS',flush=True)
        if compare=='baseline':return
        for n in range(3,23):s('PIN',n)
        check('64 MiB' in s('PIN',23,ok=False)[1],'budget must reject the 22nd full pin')
        check(s('CACHED',23)[1]=='1','pin denial removed playable audio')
        check(s('CACHED',1)[1]=='1','pin denial released a prior pin')
        check(s('PINNED',1)[1]==str(size) and s('PINNED',23)[1]=='0','reservation inspection changed state')
        s('UNPIN',1)
        check(s('PINNED',1)[1]=='0','unpin did not release bytes')
        s('PIN',23)
        s('LOAD',45,source)
        check(s('CACHED',1)[1]=='0','unpin did not permit eviction')
        print('PASS 64 MiB reservation limit, prior pins retained, unpin and eviction')
        s('LOAD',23,source)
        s('PIN',24)
        s('UNLOAD',24)
        check(s('PIN',24)[1]=='0','a missing pad looked ready')
        s('PIN',25)
        s('DETACH')
        s('PIN',3,ok=False)
        s('ATTACH')
        small=root/'tick.f32'
        small.write_bytes(bytes(1024))
        for n in range(100,164):
            s('LOAD',n,small)
            check(s('PIN',n)[1]=='1024','old pins survived reconnect')
        s('LOAD',164,small)
        check('64 sounds' in s('PIN',164,ok=False)[1],'too many pins accepted')
        s('UNPIN',101)
        with small.open('wb') as out:out.truncate(48000*12*8)
        s('LOAD',165,small,48000*9)
        check(s('PIN',165)[1]=='96000','wrong streamed head size')
        s('LOAD',165,small,48000*12-2400)
        check(s('PIN',165)[1]=='19200','tail longer than remaining source')
        s('ARM',1)
        s('PLAY',165,92,0,1,1,0,48000*12-2400,0,0,0,0,1)
        check(p.status()[11]=='1','pinned streamed head failed to play')
        s('UNPIN',165)
        s('UNLOAD',165)
        check(p.status()[11]=='1','unpin or unload interrupted active playback')
        s('STOP')
        s('ARM',0)
        print('PASS active stream survives unpin and unload')
        s('PIN',0,ok=False)
        s('PIN',1,1,ok=False)
        s('UNPIN',-1,ok=False)
        state=p.status()
        check(state[5]=='0' and state[11]=='0' and state[13]=='0','pinning initiated audio')
        print('PASS reload, unload, reconnect, 64 slots, streamed head at trim, short tail and disarmed stop')
    finally:
        if 'p' in locals():
            try:p.send('QUIT')
            finally:p.conn.close()
        if host.poll() is None:host.wait(6)
        check(host.returncode==0,'test engine did not exit cleanly')

if __name__=='__main__':
    mode=sys.argv[3] if len(sys.argv)>3 else 'modified'
    check(mode in ('baseline','modified'),'unknown mode')
    with tempfile.TemporaryDirectory(prefix='relay-pins-') as name:
        exercise(Path(sys.argv[1]).resolve(strict=True),sys.argv[2],Path(name),mode)
