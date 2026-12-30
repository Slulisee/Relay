"""Opt-in test. Only targets the short-lived generated sources started here."""
import array, ctypes, io, math, pathlib, subprocess as sp, sys, time, wave
from contextlib import contextmanager, ExitStack
from concurrent.futures import ThreadPoolExecutor

def require(ok, label):
    if not ok:
        raise RuntimeError(label)

@contextmanager
def process(args):
    with sp.Popen(args,stdin=sp.PIPE,stdout=sp.PIPE,creationflags=sp.CREATE_NO_WINDOW) as p:
        try:
            yield p
        finally:
            if p.poll() is None:
                p.stdin.close()
                try:
                    p.wait(timeout=2)
                except sp.TimeoutExpired:
                    p.kill()
                    p.wait(timeout=3)

def ready(p):
    with ThreadPoolExecutor(1) as pool:
        future=pool.submit(p.stdout.readline,16)
        try:
            line=future.result(timeout=9)
        except TimeoutError:
            p.kill()
            raise
        if line.strip()!=b'READY':
            raise RuntimeError(f"No READY, process exit {p.wait(timeout=3)}")

def capture(exe,target,seconds=5):
    stamp=(ctypes.c_ulonglong*4)()
    require(ctypes.windll.kernel32.GetProcessTimes(ctypes.c_void_p(target._handle),
        *(ctypes.byref(stamp,n*8) for n in range(4))),"Missing process creation time")
    return process([exe,'--replay',str(target.pid),str(stamp[0]),str(seconds)])

def command(p,data):
    p.stdin.write(data)
    p.stdin.flush()

def take(p,expected):
    command(p,b'S')
    with ThreadPoolExecutor(1) as pool:
        future=pool.submit(p.stdout.read,30*192000+45)
        try:
            raw=future.result(timeout=10)
        except TimeoutError:
            p.kill()
            raise
    code=p.wait(timeout=5)
    if not expected:
        if raw:
            print('Silent target maximum absolute PCM value',max(map(abs,array.array('h',raw[44:]))))
        require(code==7 and not raw,f"Expected empty snapshot, exit {code}, bytes {len(raw)}")
        print("PASS empty snapshot discarded")
        return
    require(code==0,f"Snapshot exit {code}")
    with wave.open(io.BytesIO(raw)) as f:
        n=f.getnframes()
        require(f.getnchannels()==2 and f.getsampwidth()==2 and f.getframerate()==48000 and
                30000<n<=240000 and len(raw)==44+4*n,"Unexpected PCM window")
        samples=array.array('h',f.readframes(n))
    def power(hz,channel):
        # A central half second excludes startup transients and trailing silence.
        start=n//2-12000
        a=b=0
        for i,sample in enumerate(samples[2*start+channel:2*(start+24000):2]):
            phi=math.tau*i*hz/48000
            a+=sample*math.cos(phi)
            b+=sample*math.sin(phi)
        return math.hypot(a,b)/12000
    for ch in [0,1]:
        levels=[power(hz,ch) for hz in [600,940,1380]]
        print('Frames',n,'channel',ch,'marker amplitudes',*(round(x,3) for x in levels))
        require(all(levels[i]>.7 if i in expected else levels[i]<.15 for i in range(3)),"Source isolation failed")
    print("PASS isolated markers",expected)
    return n

def child():
    # Build a genuine parent/child tree, plus an unrelated process in the main test.
    with ExitStack() as stack:
        sources=[stack.enter_context(process([sys.argv[2],sys.argv[3],hz,sys.argv[4]])) for hz in ('600','940')]
        for p in sources:ready(p)
        print('READY',flush=True)
        if sys.stdin.buffer.read(1)==b'X':
            for p in sources:
                p.stdin.close()
                require(p.wait(timeout=3)==0,'Source failed')
            print('STOPPED',flush=True)
            sys.stdin.buffer.read(1)

def run(exe,tone,endpoint,mode,length):
    require(mode in ('muted','quiet') and endpoint,"Specify one exact playback device")
    require(pathlib.Path(tone).name=='ReplaySource.exe' and pathlib.Path(exe).name=='RelayCapture.exe','Unexpected executable')
    with process([sys.executable,__file__,'--child',tone,endpoint,mode]) as a,process([tone,endpoint,'1380',mode]) as b:
        ready(a);ready(b)
        print('Test sources ready in',mode,'mode',flush=True)
        with capture(exe,a) as ca,capture(exe,b) as cb:
            ready(ca);ready(cb)
            time.sleep(1.45)
            take(ca,{0,1} if mode=='quiet' else set())
            take(cb,{2} if mode=='quiet' else set())
        with capture(exe,a) as ca:
            ready(ca)
            if length=='long':
                time.sleep(1.1)
            command(a,b'X')
            require(a.stdout.readline().strip()==b'STOPPED','Test source did not stop')
            time.sleep(5.5 if length=='long' else .45)
            if length=='short':
                # Restart the silent-target check after the last buffers have drained.
                command(ca,b'C')
                require(ca.wait(timeout=2)==0 and not ca.stdout.read(1),'Discard leaked bytes')
            else:
                take(ca,set())
        with capture(exe,a) as ca:
            ready(ca);time.sleep(.65);take(ca,set())
        with capture(exe,b) as cb:
            ready(cb)
            b.stdin.close()
            require(b.wait(timeout=3)==0 and cb.wait(timeout=3)!=0 and not cb.stdout.read(1),'Source loss did not discard')
        print('PASS target exit, no user application or input device selected')

if __name__=='__main__':
    if sys.argv[1]=='--child':
        child()
    else:
        run(*sys.argv[1:])
