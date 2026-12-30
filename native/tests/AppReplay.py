"""Pipe tests for the generated source in AppReplay.cpp. No audio devices."""
import ctypes
import os
import pathlib
import struct
import subprocess
import sys
import time
from contextlib import contextmanager

exe = pathlib.Path(sys.argv[1]).resolve()
if exe.name != 'AppReplayTests.exe':
    raise ValueError('Expected the offline test program')
flags = subprocess.CREATE_NO_WINDOW

def check(ok, label):
    if not ok:
        raise RuntimeError(label)

def creation(handle):
    times = (ctypes.c_ulonglong * 4)()
    ok = ctypes.windll.kernel32.GetProcessTimes(ctypes.c_void_p(handle),
        *(ctypes.byref(times, n * 8) for n in range(4)))
    check(ok, 'Creation timestamp unavailable')
    return times[0]

@contextmanager
def process(args, mode='source'):
    p = subprocess.Popen([str(exe), *map(str, args)], creationflags=flags,
        env=dict(os.environ, APP_REPLAY_FIXTURE=mode),
        stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    try:
        yield p
    finally:
        if p.poll() is None:
            p.kill()
            p.wait(timeout=4)
        for stream in (p.stdin,p.stdout,p.stderr):
            stream.close()

def request(source, seconds=5):
    return ['--replay',source.pid,creation(source._handle),seconds]

def send(p, data):
    p.stdin.write(data)
    p.stdin.flush()

def ready(p):
    check(p.stdout.read(6)==b'READY\n','Expected exact READY line')
    check(p.poll() is None,'Exited before snapshot')

def finish(p, code):
    check(p.wait(timeout=5)==code, f'Expected exit {code}, got {p.returncode}')
    check(not p.stderr.read(),'Unexpected diagnostics')

def reject(args, code):
    with process(args) as p:
        finish(p,code)
        check(not p.stdout.read(),'Invalid request produced output')

def snapshot(source, seconds):
    with process(request(source,seconds)) as p:
        ready(p)
        send(p,b'S')
        data=p.stdout.read()
        finish(p,0)
        size=seconds*48000*4
        expected=struct.pack('<4sI8sIHHIIHH4sI',b'RIFF',size+36,b'WAVEfmt ',16,
            1,2,48000,192000,4,16,b'data',size)
        check(data[:44]==expected and len(data)==44+size,'WAV bounds')
        for i,(l,r) in enumerate(struct.iter_unpack('<HH',memoryview(data)[44:]),start=13):
            check(l==i%30000+1 and r==60000-i%30000,'Unexpected marker')
        print('PASS',seconds,'seconds, exact RIFF and',size//4,'chronological stereo markers')

def run():
    before=set(pathlib.Path.cwd().iterdir())
    with process(['--source']) as target:
        args=request(target)
        for value in (0,-1,'15s',6,'5.0',31,'18446744073709551616'):
            reject(args[:-1]+[value],1)
        reject(args[:-2]+[args[2]+1,5],3)
        reject(args+[1],1)
        reject(['--replay',os.getpid(),creation(ctypes.windll.kernel32.GetCurrentProcess()),5],3)
        print('PASS malformed durations, creation mismatch and parent rejected before READY')
        for seconds in (5,15,30):
            snapshot(target,seconds)
        for kind in ('cancel','close','silent','bad'):
            with process(args,kind) as p:
                ready(p)
                if kind=='close':
                    p.stdin.close()
                else:
                    send(p,{'cancel':b'C','silent':b'S','bad':b'X'}[kind])
                finish(p,{'silent':7,'bad':8}.get(kind,0))
                check(not p.stdout.read(),kind+' wrote a payload')
        with process(args,'blocked') as p:
            time.sleep(.15)
            p.stdin.close()
            finish(p,0)
            check(not p.stdout.read(),'Late activation after parent closed')
        with process(args) as p:
            ready(p)
            send(p,b'S')
            check(p.stdout.read(4)==b'RIFF','Expected transfer')
            p.stdin.close()
            finish(p,8)
        print('PASS cancel, EOF, no signal, invalid command, stalled activation and blocked transfer')
        with process(args) as p:
            ready(p)
            send(target,b'Q')
            finish(target,0)
            finish(p,3)
            check(not p.stdout.read(),'Target exit produced a payload')
        print('PASS target process exit discarded pending history')
    check(set(pathlib.Path.cwd().iterdir())==before,'Unexpected file written')
    print('PASS no files created by the protocol')
if __name__=='__main__':
    run()
