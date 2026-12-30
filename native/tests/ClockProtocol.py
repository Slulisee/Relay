"""Black-box checks for live sample-clock scenes on Relay's isolated 48 kHz host."""
import argparse
import array
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import time
import uuid
import wave

sys.dont_write_bytecode = True
from Smoke import Pipe, check

RATE = 48000
MS = RATE // 1000


def play(at, pad, token, *, group=0, preview=0):
    # Same complete layout as the desktop PLAY request, no ducking or monitor.
    return f'{at},PLAY,{pad},{token},{preview},1,1,0,0,0,0,0,{group},8,1,0,0,0,0,1,0'


def schedule(send, handle, duration, *events, ok=True):
    return send('CLOCK', handle, duration, RATE, ';'.join(events), ok=ok)


def clock(send, handle):
    result = send('CLOCKINFO', handle)
    check(len(result) == 3, result)
    return int(result[1]), int(result[2])


def wait_for(read, accept):
    deadline = time.monotonic() + 4
    while True:
        value = read()
        if accept(value):
            return value
        check(time.monotonic() < deadline, f'Timed out at {value}')
        time.sleep(.007)


def completed(send, handle, duration, mask):
    last = -1
    while True:
        elapsed, started = wait_for(lambda: clock(send, handle),
                                    lambda x: x[0] != last or x[0] == -1)
        check(last < elapsed <= duration * MS, (handle, last, elapsed))
        check(started & ~mask == 0, (handle, started, mask))
        if elapsed == duration * MS:
            check(started == mask, (handle, started, mask))
            return
        last = elapsed


def capture(send, path):
    # MIX END requires at least one full second. Wait on the simulated clock.
    wait_for(lambda: int(send('MIX', 'STATUS')[2]), lambda x: x >= RATE)
    answer = send('MIX', 'END', path)
    with wave.open(str(path), 'rb') as f:
        check((f.getframerate(), f.getsampwidth(), f.getnchannels()) == (RATE, 2, 2), f.getparams())
        check(answer[1:] == [str(RATE), str(f.getnframes())], answer)
        return array.array('h', f.readframes(f.getnframes()))[1::2]


def exact_output(send, root):
    # The first pad anchors the clock to the audio itself. All other changes lie
    # inside a 512-frame callback, including onsets after both orders of Stop/Play.
    send('MIX', 'START', 2)
    schedule(send, 1, 301,
             play(0, 1, 10), play(101, 2, 11), '137,RAMP,2,0,13',
             '163,STOPID,2', play(169, 2, 12), '169,STOPID,2',
             '201,STOPID,2', play(201, 2, 13), '235,STOPID,2')
    completed(send, 1, 301, 1 | 2 | 16 | 128)
    right = capture(send, root / 'timed.wav')
    start = next((i for i, x in enumerate(right) if abs(x) > 3), None)
    check(start is not None and start + 304 * MS < len(right), ('missing scene', start, len(right)))
    for i, actual in enumerate(right[start:]):
        # A released slot fades out over 3 ms. A ramp changes its first sample
        # on the cue itself and reaches the target exactly on the Nth sample.
        expected = .125 * min(1, max(0, (304 * MS - i) / (3 * MS)))
        if 101 * MS <= i < 150 * MS:
            expected += .25 * min(1, (150 * MS - i - 1) / (13 * MS))
        if 201 * MS <= i < 238 * MS:
            expected += .25 * min(1, (238 * MS - i) / (3 * MS))
        # The synthetic right channel contains a 0.00005 sine (at most two
        # PCM counts). Three counts allow for that sine and integer rounding.
        check(abs(actual - expected * 32767) <= 3, ('wrong sample', i, actual, expected))
    check(send('STATUS')[11] == '0', 'loop survived duration')
    print('PASS 48 kHz waveform, onset 4848, 624-frame ramp, same-tick order, scoped stop, 144-frame release')


def invalid_batches(send, root):
    stream = root / 'long.f32'
    with stream.open('wb') as f:
        f.truncate(12 * RATE * 8)
    send('LOAD', 4, stream)
    valid = play(0, 1, 20)
    trial = play(1, 2, 21)
    # A valid prefix must never play if any later field is rejected.
    invalid = [
        '', '1,', '1,VOICE,0', '1,PLAY,2,21', trial + ',0', play(1, 2, 20),
        play(1, 2, 21, preview=1), play(1, 999, 21), play(1, 4, 21),
        play(-1, 2, 21), play(2000, 2, 21), play('1.5', 2, 21),
        '1,STOPID,0', '1,STOPID,1,1', '1,STOPID,1;0,STOPID,1',
        '1,RAMP,1,nan,10', '1,RAMP,1,inf,10', '1,RAMP,1,-1,10',
        '1,RAMP,1,2.1,10', '1,RAMP,1,1,0', '1,RAMP,1,1,180001',
        '1,RAMP,1,1,1.5', '1,RAMP,1,1', '1,RAMP,1,1,1,0',
        ';'.join(['1,STOPID,1'] * 64)]
    for index, value in [(2, 0), (3, 0), (5, 2), (6, 'nan'), (7, 1.01),
                         (8, 100000), (13, 33), (14, -1), (15, 3), (16, 2),
                         (17, 3), (18, 201), (19, 3), (20, 2)]:
        fields = trial.split(',')
        fields[index] = str(value)
        invalid.append(','.join(fields))
    send('MIX', 'START', 2)
    for event in invalid:
        schedule(send, 2, 2000, valid, event, ok=False)
    for args in [(0, 2000, RATE, valid), (-1, 100, RATE, valid),
                 (2, 99, RATE, valid), (2, 180001, RATE, valid),
                 (2, 100, 44100, valid), (2, 100, RATE, ''),
                 (2, 100, RATE, '0,STOPID,1'), (2, 100, RATE, ';' + valid),
                 (2, 100, RATE), (2, 100, RATE, valid, 0)]:
        send('CLOCK', *args, ok=False)
    for command in ('CLOCKINFO', 'UNCLOCK'):
        for args in [(), (0,), (-1,), (1, 2)]:
            send(command, *args, ok=False)
    check(clock(send, 2) == (-1, 0), 'invalid plan was published')
    samples = capture(send, root / 'rejected.wav')
    check(max(map(abs, samples)) <= 2 and send('STATUS')[11] == '0', 'rejected prefix was audible')
    print(f'PASS {len(invalid)} bad suffixes including a streamed pad, malformed commands, no partial play')


def ownership(send):
    # The last trigger exercises the unsigned bit that does not fit Int64.
    middle = [f'{i},RAMP,1,1,1' for i in range(1, 63)]
    schedule(send, 3, 201, play(0, 1, 30), *middle, play(101, 2, 31))
    completed(send, 3, 201, (1 << 63) | 1)
    print('PASS 64 events, bit 63 and exact end frame retained after completion')

    def tokens():
        active = send('STATUS')[16]
        return set(map(int, active.split(','))) if active else set()

    send(*play(0, 1, 40).split(',')[1:])
    schedule(send, 4, 3000, play(0, 1, 41), '70,RAMP,1,0,10', '100,STOPID,1')
    schedule(send, 5, 3000, play(0, 1, 42))
    schedule(send, 5, 3000, play(0, 2, 43), ok=False)
    wait_for(lambda: clock(send, 4), lambda x: x[0] > 120 * MS and x[1] == 1)
    check(tokens() == {40, 42}, 'scene stop affected a different owner')
    send('UNCLOCK', 4)
    send('UNCLOCK', 4)
    wait_for(lambda: clock(send, 4), lambda x: x == (-1, 0))
    check(tokens() == {40, 42}, 'stale cancel affected a different owner')
    send('UNCLOCK', 5)
    wait_for(tokens, lambda x: x == {40})
    send('STOP')
    wait_for(tokens, lambda x: not x)
    print('PASS overlapping schedules plus board press, duplicate handle refusal and idempotent cancellation')

    schedule(send, 6, 301, play(160, 1, 51), play(160, 2, 52),
             play(160, 1, 53, group=7), play(160, 1, 54))
    send('RELEASE', 51)
    send('STOPID', 2)
    send('STOPGROUP', 7)
    completed(send, 6, 301, 8)
    print('PASS token, pad and group cancellation skip matching future starts only')


def cache_replacement(send, root):
    # Keep both the accepted clip and a newly loaded clip with the same ID.
    send('MIX', 'START', 2)
    schedule(send, 7, 450, play(350, 2, 70))
    send('UNLOAD', 2)
    send('LOAD', 2, root / '1.f32')
    check(clock(send, 7)[1] == 0, 'replacement must precede the scheduled onset')
    completed(send, 7, 450, 1)
    schedule(send, 8, 100, play(0, 2, 71))
    completed(send, 8, 100, 1)
    samples = capture(send, root / 'replace.wav')
    old = [i for i, n in enumerate(samples) if abs(n - .25 * 32767) <= 3]
    new = [i for i, n in enumerate(samples) if abs(n - .125 * 32767) <= 3]
    check(len(old) >= 100 * MS and len(new) >= 100 * MS and old[-1] < new[0],
          ('wrong clip after cache replacement', len(old), len(new)))
    send('LOAD', 2, root / '2.f32')
    print('PASS unloading and replacing after admission preserves the accepted clip and the next trigger uses the new clip')


def capacity(send):
    # Reserve the longest legal plans, then cancel without waiting for onset.
    # An admission failure must leave all eight handles independently valid.
    for handle in range(20, 28):
        schedule(send, handle, 180000, play(179999, 1, 200 + handle))
    schedule(send, 28, 100, play(0, 1, 228), ok=False)
    check(clock(send, 28) == (-1, 0), 'rejected plan occupied a handle')
    for handle in range(20, 28):
        wait_for(lambda: clock(send, handle), lambda x: x[0] > 0 and x[1] == 0)
        send('UNCLOCK', handle)
    for handle in range(20, 28):
        wait_for(lambda: clock(send, handle), lambda x: x == (-1, 0))
    # UNCLOCK revokes ownership at once. The callback retires each slot.
    before = int(send('STATUS')[21])
    wait_for(lambda: int(send('STATUS')[21]), lambda x: x >= before + 2)
    schedule(send, 28, 100, play(0, 1, 228))
    completed(send, 28, 100, 1)
    print('PASS eight slots, ninth refused, cancellation returns capacity, 100 and 180000 ms accepted')

    # A queued trigger can still lose at playback time. It must not be reported
    # as a successful start if all sixteen live slots are protected.
    for token in range(300, 316):
        send('PLAY', 1, token, 0, 1, .01, 0, 0, 0, 0, 0, 0, 32, 1, 0, 0, 0, 0, 1, 1)
    wait_for(lambda: send('STATUS')[11], lambda x: x == '16')
    schedule(send, 29, 100, play(0, 2, 316))
    completed(send, 29, 100, 0)
    check(set(map(int, send('STATUS')[16].split(','))) == set(range(300, 316)),
          'protected pad was stolen')
    send('STOP')
    wait_for(lambda: send('STATUS')[11], lambda x: x == '0')
    print('PASS protected polyphony refusal leaves 16 tokens intact and the cue start bit clear')


def interruptions(send, root):
    for handle, action in enumerate(['UNCLOCK', 'STOP', 'ARM', 'MUTE', 'LOCK', 'SUSPEND', 'DETACH'], 10):
        schedule(send, handle, 3000, play(0, 1, handle * 10), play(200, 2, handle * 10 + 1))
        wait_for(lambda: clock(send, handle), lambda x: x[1] == 1)
        args = {'UNCLOCK': (handle,), 'ARM': (0,), 'MUTE': (1,)}
        send(action, *args.get(action, ()))
        if action not in ('UNCLOCK', 'STOP'):
            schedule(send, 100, 100, play(0, 1, 1000), ok=False)
            if action == 'MUTE':
                send('MUTE', 0)
            if action == 'LOCK':
                send('UNLOCK')
            if action == 'DETACH':
                send('ATTACH')
                for i in (1, 2):
                    send('LOAD', i, root / f'{i}.f32')
            check(send('STATUS')[5] == '0', f'{action} rearmed implicitly')
            send('ARM', 1)
        wait_for(lambda: clock(send, handle), lambda x: x == (-1, 0))
        wait_for(lambda: send('STATUS')[11], lambda x: x == '0')
        send('MIX', 'START', 1)
        samples = capture(send, root / f'{action}.wav')
        check(max(map(abs, samples)) <= 2 and send('STATUS')[11] == '0', f'{action} revived a cue')
        print(f'PASS {action} cleared live and pending starts through next simulated second')


def run(exe, sid, root):
    tag = uuid.uuid4().hex
    endpoint = fr'\\.\pipe\RelayB1-{sid}-test-{tag}'
    proc = subprocess.Popen([str(exe), '--fake-test', tag], cwd=root,
                            env={**os.environ, 'RELAY_DATA': str(root)},
                            creationflags=subprocess.CREATE_NO_WINDOW, stderr=subprocess.PIPE)
    try:
        control = Pipe(endpoint, proc)
        send = control.send
        send('INSPECT')
        check('SIMULATION' in send('STATUS')[2], 'wrong backend')
        schedule(send, 1, 301, play(0, 1, 10), ok=False)
        send('ATTACH')
        for pad, gain in [(1, .125), (2, .25)]:
            source = root / f'{pad}.f32'
            source.write_bytes(struct.pack('<ff', 0., gain) * 4800)
            send('LOAD', pad, source)
        send('OPTIONS', 0, 1, 0, 1, 1, 0, 0)
        schedule(send, 1, 301, play(0, 1, 10), ok=False)
        send('ARM', 1)
        exact_output(send, root)
        invalid_batches(send, root)
        ownership(send)
        cache_replacement(send, root)
        capacity(send)
        interruptions(send, root)
        send('QUIT')
        check(proc.wait(timeout=6) == 0, 'test engine failed on shutdown')
        print('PASS clock protocol on isolated synthetic engine')
    finally:
        if 'control' in locals():
            control.conn.close()
        if proc.poll() is None:
            proc.terminate()
            proc.wait(timeout=6)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('engine', type=Path)
    parser.add_argument('sid')
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='relay-clock-') as name:
        run(args.engine.resolve(strict=True), args.sid, Path(name))
