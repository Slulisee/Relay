"""Exercise the sealed offline mixer stream. No live service or audio devices."""
from array import array
from pathlib import Path
import math
import struct
import subprocess
import sys

N = 144000
exe = str(Path(sys.argv[1]).resolve(strict=True))
assert sys.byteorder == "little" and __debug__
pack = lambda *items: struct.pack("<" + "i"*len(items), *items)
zeros = array("f",[0])*N
flat = lambda sample: array("f",[sample])*N
def sound(level=.01, frames=960, loop=False, link=-1, fade=0, group=0, send=1., duck=False, cross=0, right=None, protected=False, copies=1):
    pair = array("f",[level,level if right is None else right])
    return (pack(frames)+struct.pack("<ff",1,send)+pack(int(duck),int(loop),0,fade,cross,group,copies,1,int(protected),0,link)
            +(pair*min(frames, N+9600)).tobytes())

def packet(events, pads=(), lanes=None, gain=1., duck=6):
    if lanes is None:lanes={0:zeros}
    b=struct.pack("<iffii",0x314d5352,gain,duck,0,len(lanes))
    for k,track in lanes.items():
        b+=pack(k)+track.tobytes()
    return b+pack(len(pads))+b"".join(pads)+pack(len(events))+b"".join(pack(*cue) for cue in events)

def result(blob, fail=False):
    r=subprocess.run([exe,"--scene-audition"],input=blob,capture_output=True,timeout=8)
    if fail:
        assert r.returncode!=0 and not r.stdout,(r.returncode,len(r.stdout))
        return
    assert r.returncode==0 and len(r.stdout)==N*4,(r.stderr,r.returncode,len(r.stdout))
    x=array("f")
    x.frombytes(r.stdout)
    assert all(abs(v)<=1 for v in x)
    return x

def near(x, level):return abs(x-level)<0.000002
def ramps():
    pads=[sound(.125,loop=True,copies=4),sound(.03125,loop=True)]
    x=result(packet([(0,0,0),(0,6,0,0,100),(111,6,0,2000,1)],pads))
    for i in range(4800):
        assert near(x[i],.125*(1-(i+1)/4800)),(i,x[i])
    assert not any(x[4799:112*48])
    for i in range(48):
        assert near(x[112*48+i],.25*(i+1)/48)
    assert all(v==.25 for v in x[113*48:])
    print("PASS same-tick start, 4800-sample ramp, held zero, odd cue and one-ms rise")
    # A ramp applies only to its own copies that exist at the cue. A later
    # start is independent, a later ramp must retarget each from its own gain.
    cues=[(0,6,0,0,100),(0,0,0),(0,0,1),(10,0,0),(20,6,0,0,100),
          (30,0,0),(70,6,0,1500,50),(140,1,0),(146,6,0,0,100)]
    x=result(packet(cues,pads))
    assert x[0]==.15625 and x[10*48]==.28125
    for i in range(2400):
        expected=.03125+.125*(2*(1-(i+1)/4800)+(i>=480))
        assert near(x[20*48+i],expected),(i,x[20*48+i])
        expected=.03125+.125*(2+2.5*(i+1)/2400)
        assert near(x[70*48+i],expected),(i,x[70*48+i])
    assert x[120*48-1]==.59375 and x[-1]==.03125
    x=result(packet([(0,0,0),(0,6,0,2000,180000)],pads))
    assert near(x[-1],.125*(1+3/180))
    print("PASS absent target, overlapping copies, later start, retarget, unrelated sound and long ramp")
    invalid=[[(0,6,0,0)],[(0,6,0,0,-1)],[(0,6,0,0,0)],[(0,6,0,0,180001)],
             [(0,6,0,-1,1)],[(0,6,0,2001,1)],[(0,6,2,1000,1)],[(0,6,-1,1000,1)],
             [(-1,6,0,0,1)],[(3000,6,0,0,1)],[(100,0,0),(90,6,0,0,1)],
             [(0,4,0),(0,6,0,0,1)],[(0,7,0,0,1)]]
    for cues in invalid:result(packet(cues,pads),True)
    print("PASS 13 invalid ramp streams rejected without output")

def test():
    clean=flat(.02)
    a=packet([],lanes={0:clean})
    assert result(a)==clean
    print("PASS 144000 clean samples unchanged")
    labels={0:clean,1:flat(.04),2:flat(.06)}
    events=[(0,0,0),(111,0,1),(200,2,1),(298,0,2),(375,1,2),(499,3,0),(1700,4,0),(1700,5,3)]
    p=[sound(loop=True),sound(.03),sound(.02,loop=True,link=2),sound(.12,loop=True,link=2)]
    x=result(packet(events,p,labels))
    for ms,sample in [(0,.03),(111,.03),(112,.06),(148,.03),(204,.05),(300,.09),(385,.05),
                      (498,.05),(500,.03),(1699,.03),(1708,.14),(1722,.02),(2999,.02)]:
        assert near(x[48*ms],sample),(ms,x[48*ms],sample)
    assert result(packet(events,p,labels))==x
    print("PASS loop, overlapping clips, odd cue, voice stack, Stop, Restore, held ending once, deterministic render")
    assert result(packet([(0,0,0)],[sound(loop=True,send=0.)]))==zeros
    assert result(packet([(0,0,0)],[sound(loop=True,right=-.01)]))==zeros
    print("PASS live send isolation and anti-phase cancellation in mono")
    x=result(packet([(0,0,0),(300,0,1)],[sound(loop=True,group=1),sound(.03,loop=True,group=1)],gain=.5))
    assert near(x[500],.005) and near(x[48000],.015)
    x=result(packet([(0,0,0)],[sound(.02,frames=192000,fade=192000)]))
    assert near(x[N-1],.005)
    x=result(packet([(0,0,0)],[sound(.02,loop=True,cross=120)]))
    assert all(near(v,.02) for v in x)
    print("PASS live level, exclusive group, real long-file fade and loop seam")
    # The same long looping pad, released as a one-shot, must keep its out fade.
    x=result(packet([(0,0,0),(100,4,0),(100,5,0)],[sound(.04,158400,True,fade=96000,cross=480)]))
    assert near(x[48000],.04) and near(x[120000],.018)
    full=packet([(0,0,i) for i in range(16)]+[(300,0,16)],[sound(loop=True,protected=True)]*17)
    r=subprocess.run([exe,"--scene-audition"],input=full,capture_output=True,timeout=8)
    assert r.returncode==1 and not r.stdout and b"Scene capacity exceeded" in r.stderr
    print("PASS long crossfaded loop release preserves fade and protected capacity fails explicitly")
    x=result(packet([(0,0,0)],[sound(.1,loop=True,duck=True)],{0:flat(.08)},duck=12))
    assert .103<x[N-1]<.108
    x=result(packet([(0,0,0)],[sound(.85,loop=True)],{0:flat(.85)}))
    assert max(map(abs,x))<.9
    print("PASS speech ducking and peak protection")
    for blob in [b"",a[:-1],pack(0),packet([(1,0,0)]),packet([(0,2,1)]),packet([(0,5,0)],[sound()]),
                 packet([(2,3,0),(1,3,0)]),packet([(0,4,0),(10,0,0)],[sound()]),
                 packet([(0,0,0)],[sound(cross=9601)]),packet([],lanes={0:flat(math.nan)}),
                 packet([(0,0,0)],[sound(level=math.inf)]),packet([(0,3,0)]*66),
                 packet([(0,0,0)],[sound(frames=0)]),packet([],gain=9)]:
        result(blob,True)
    print("PASS 14 invalid streams rejected without output")
    ramps()

if __name__=="__main__":test()
