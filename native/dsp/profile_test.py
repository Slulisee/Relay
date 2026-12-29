"""Synthetic pair generation, decoder, profile and corruption checks.
No recordings or hardware. Explicit destination folder, never the active user library.
"""
from pathlib import Path
import math
import os
import subprocess
import sys
import time
import wave
import array
import tempfile

def fixture(path, rate, count, color=0, silence=False):
    with wave.open(str(path),'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        data=array.array('h')
        for i in range(count):
            t=i/rate
            phase=2*math.pi*(144*t+1.7*math.sin(5.1*t))
            v=.65+.22*math.sin(8.7*t)
            a=.21 if color else .36
            b=.38 if color else .17
            sample=v*(a*math.sin(phase)+.14*math.sin(phase*3)
                +b*math.sin(phase*12)+.09*math.sin(phase*18)
                +.05*math.sin(phase*29))
            data.append(0 if silence else int(sample*32767))
        f.writeframes(data.tobytes())

def run(exe):
    exe=Path(exe).resolve()
    assert exe.is_file()
    with tempfile.TemporaryDirectory(prefix='relay-profile-') as tmp:
        base=Path(tmp)
        src=base/'Quelle 01 ää.wav'
        ref=base/'Référence voix.wav'
        silent=base/'quiet.wav'
        brief=base/'short.wav'
        profile=base/'märchen.rvcprofile'
        active=base/'Profiles'/'Active.rvcprofile'
        fixture(src,48000,48000*6)
        fixture(ref,44100,44100*6,1)
        fixture(silent,48000,48000*4,silence=True)
        fixture(brief,48000,48000)
        env=dict(os.environ,RELAY_DATA=str(base))
        def expect(ok,*args):
            start=time.perf_counter()
            result=subprocess.run([exe,*args],capture_output=True,env=env,text=True,timeout=20)
            elapsed=time.perf_counter()-start
            print(f'{args[0]} code={result.returncode} ms={elapsed*1000:.1f}',(result.stdout+result.stderr).strip())
            assert (result.returncode==0)==ok,(args,result)
        expect(True,'--train',src,ref,profile)
        assert profile.stat().st_size==5912
        expected=profile.read_bytes()
        expect(True,'--validate',profile)
        expect(True,'--activate',profile)
        assert active.read_bytes()==expected
        expect(False,'--train',src,silent,profile)
        expect(False,'--train',src,brief,profile)
        expect(False,'--train',src,src,profile)
        assert profile.read_bytes()==expected
        profile.write_bytes(expected[:300]+bytes([expected[300]^0x80])+expected[301:])
        expect(False,'--validate',profile)
        expect(False,'--activate',profile)
        profile.write_bytes(bytes(1))
        expect(False,'--activate',profile)
        assert active.read_bytes()==expected
        expect(True,'--train',ref,src,profile)
        assert profile.read_bytes()!=expected
        expect(True,'--activate',profile)
        assert active.read_bytes()==profile.read_bytes()
        runner=exe.with_name('neural_test.exe')
        if runner.exists():
            subprocess.run([runner,'--profile'],check=True,env=env,timeout=30)
        print('PASS local profile training, cross-rate decode, Unicode, active round-trip, bad-file rejection and atomic replacement')
if __name__=='__main__':run(sys.argv[1])
