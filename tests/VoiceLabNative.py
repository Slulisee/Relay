"""Relay 0.2 native CPU, optional GPU, profile package and pitch-guided tests."""
import array
import hashlib
import json
import math
import os
from pathlib import Path
import random
import subprocess
import sys
import tempfile
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'native'/'dsp'))
from profile_test import fixture

def check(ok,label):
    if not ok: raise RuntimeError(label)
    print("PASS",label)

def rms(x):
    return math.sqrt(sum(v*v for v in x)/len(x))

def difference(x,y):
    return rms([a-b for a,b in zip(x,y)])

def centroid(pcm):
    # The source contains integer multiples of 120 Hz. Skip startup.
    energy=[]
    for h in range(3,12):
        c=s=0
        for i in range(4800,16800):
            w=i*2*math.pi*h*120/48000
            c+=pcm[i]*math.cos(w)
            s+=pcm[i]*math.sin(w)
        energy.append(math.sqrt(c*c+s*s))
    return sum((i+3)*120*e for i,e in enumerate(energy))/sum(energy)

def run(exe,cuda):
    with tempfile.TemporaryDirectory(prefix='relay-lab-') as tmp:
        base=Path(tmp)
        env=dict(os.environ,RELAY_DATA=tmp)
        def command(*args,data=b'',ok=True):
            result=subprocess.run([exe,*map(str,args)],env=env,input=data,capture_output=True,timeout=30)
            if (result.returncode==0)!=ok:
                raise RuntimeError((str(args[0]),result.returncode,result.stderr[:300]))
            return result.stdout
        src=base/'own.wav';ref=base/'ü_ref.wav'
        fixture(src,48000,220000);fixture(ref,44100,205000,1)
        profile=base/'test.rvcprofile';pkg=base/'export.relayvoice'
        command('--train',src,ref,profile)
        digest=command('--profile-id',profile).decode().strip()
        check(hashlib.sha256(profile.read_bytes()).hexdigest()==digest,'Profile SHA-256 matches independent digest')
        summary=json.loads(command('--pack',profile,pkg,'own',1,.87,-3,.43,.63,2.5))
        unpacked=json.loads(command('--inspect-pack',pkg))
        binary=pkg.read_bytes()
        check(summary==unpacked and len(binary)<=12288 and summary['profileSha']==digest
              and summary['digest']==hashlib.sha256(binary[:5956]).hexdigest()
              and summary['formant']==2.5 and summary['pitch']==-3,'Bounded package and independently checked record digest')
        active=base/'Profiles'/'Active.rvcprofile'
        command('--activate-pack',pkg,'0'*64,ok=False)
        check(not active.exists(),'A changed package cannot activate on an old approval')
        command('--activate-pack',pkg,summary['digest'])
        check(active.read_bytes()==profile.read_bytes(),'Verified package activates the exact profile')
        invalid=base/'invalid.relayvoice'
        for data in [b'',binary[:1024],binary[:-1],binary+b'!',binary+b'x'*12288]:
            invalid.write_bytes(data)
            command('--inspect-pack',invalid,ok=False)
        for offset in [0,8,24,44,260,5955,5970,len(binary)-5]:
            buf=bytearray(binary);buf[offset]^=1
            invalid.write_bytes(buf)
            command('--activate-pack',invalid,summary['digest'],ok=False)
        for origin,amount,formant in [('unknown',1,0),('own','nan',0),('own',1,8)]:
            command('--pack',profile,pkg,origin,0,amount,0,.5,.5,formant,ok=False)
        check(active.read_bytes()==profile.read_bytes() and pkg.read_bytes()==binary,
              'Malformed records, manifest tampering, unsupported permissions and invalid controls preserve existing files')
        # Generate vowel-like harmonics and deterministic unvoiced noise.
        audio=array.array('f')
        for i in range(25019):
            v=0
            for h in range(1,32):
                amp=.08*math.exp(-((h*120-780)/270)**2)+.04*math.exp(-((h*120-1810)/290)**2)+(.09 if h==1 else .0002)
                v+=amp*math.sin(2*math.pi*i*h*120/48000)
            audio.append(v)
        def render(sound=audio,voice=21,studio=1,formant=0,device='cpu',pitch=0,amount=1):
            data=command('--render',voice,amount,pitch,.5,.5,studio,formant,device,data=sound.tobytes())
            out=array.array('f',data)
            assert len(out)==len(sound) and all(math.isfinite(x) and abs(x)<=1 for x in out)
            return out
        formants=[centroid(render(formant=x)) for x in [-5,0,5]]
        print('Measured low-band centroid Hz',*[round(x,2) for x in formants])
        check(formants[0]<formants[1]-25 and formants[2]>formants[1]+25,'Independent resonance control moves the generated vowel envelope')
        rng=random.Random(144)
        noise=array.array('f',(rng.uniform(-.1,.1) for _ in range(25019)))
        a=difference(render(sound=noise,studio=0),noise)
        b=difference(render(sound=noise,studio=1,formant=5),noise)
        check(b<a*.65,f'Unvoiced guidance reduces noise coloration, RMS residual {a:.6f} to {b:.6f}')
        check(difference(render(amount=0,formant=6,pitch=5),audio)<1e-6,'Zero blend preserves the generated phrase')
        command('--render',21,1,0,.5,.5,1,7,'cpu',ok=False)
        command('--render',21,1,0,.5,.5,1,0,'cpu',data=b'bad',ok=False)
        for id in range(21,25):
            cpu=render(voice=id,formant=-2.5,pitch=3)
            bench=json.loads(command('--benchmark','cpu',id))
            print(json.dumps(bench))
            check(bench['voiced']>=450 and bench['p99Us']<5333 and .01<rms(cpu)<.9,'Studio CPU timing and guided conversion ID '+str(id))
            if cuda:
                gpu=render(voice=id,formant=-2.5,pitch=3,device='cuda')
                test=json.loads(command('--benchmark','cuda',id))
                print(json.dumps(test))
                delta=difference(cpu,gpu)
                check(test['backend']=='CUDA' and test['maxErrorDb']<.012 and delta<.0002,
                      f'Actual GPU rendered ID {id}, RMS deviation from CPU {delta:.8f}')

if __name__=='__main__':
    run(str(Path(sys.argv[1]).resolve()),'--cuda' in sys.argv)
