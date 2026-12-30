"""Verify Stop/Mute over separate real connections to the synthetic engine."""
import argparse
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import uuid

sys.dont_write_bytecode = True
from ClockProtocol import RATE, capture, clock, play, schedule, wait_for
from Smoke import Pipe, check

BLOCKED = 'Playback interrupted. Try again.'


def pad(token, preview=0):
    return ('PLAY', 1, token, preview, 1, 1, 0, 0, 0, 0, 0, 0, 8)


def reject(send, *args):
    answer = send(*args, ok=False)
    check(answer == ['ERR', BLOCKED], (args[0], answer))


def status(send, condition):
    return wait_for(lambda: send('STATUS'), condition)


def quiet(send):
    # Give release tails time to finish. A transient empty published token list
    # between starts is insufficient evidence that the final command took effect.
    before = int(send('STATUS')[21])
    return status(send, lambda s: int(s[21]) >= before + 3 and
                  s[11] == '0' and s[13] == '0' and not s[16])


def pressure(normal, urgent, mute):
    c, e = normal.send, urgent.send
    ticket = 81 + mute
    c(*pad(81))
    c(*pad(82, 1))
    status(c, lambda s: s[11] == '1' and s[13] == '1')
    # Each pipe has a 64 KiB reply buffer. Pipeline enough STATUS requests
    # to fill the regular connection while withholding its reads. The stale
    # commands are already in the pipe before CUT arrives on another one.
    stale = [pad(1000 + i, i % 2) for i in range(512)]
    stale += [('CLOCK', 55, 1500, RATE, play(0, 1, 2000)), ('SOLO', 81, 2001),
              ('ARM', 1), ('MUTE', 0)]
    polls = 1024
    batch = b'STATUS\n' * polls + b''.join(
        ('\t'.join(map(str, a)) + '\n').encode() for a in stale)
    check(len(batch) < 65536 and normal.conn.write(batch) == len(batch), 'pipeline size')
    before = int(e('STATUS')[21])
    status(e, lambda s: int(s[21]) >= before + 4)
    e('CUT', ticket, mute)
    s = quiet(e)
    expected = [str(1 - mute), str(mute)]
    check(s[5:7] == expected, s)
    if mute:
        check(float(s[9]) == 0, s)
    replies = bytearray()
    while replies.count(b'\n') < polls + len(stale):
        data = normal.conn.read(65536)
        check(data, 'regular pipe closed')
        replies.extend(data)
    lines = replies.decode().splitlines()
    check(all(line.startswith('OK\tattached\t') for line in lines[:polls]), 'STATUS failed')
    check(lines[polls:] == ['ERR\t' + BLOCKED] * len(stale), 'late command reached mixer')
    check(clock(c, 55) == (-1, 0), 'stale scene started')
    c('CUTEND', ticket)
    s = quiet(c)
    check(s[5:7] == expected, s)
    if mute:
        c('MUTE', 0)
        check(c('STATUS')[5:7] == ['0', '0'], 'unmute armed playback')
        c('ARM', 1)
    c(*pad(2002))
    status(c, lambda s: s[16] == '2002')
    c('STOP')
    quiet(c)
    print('PASS', 'Mute' if mute else 'Stop', 'with blocked regular pipe,',
          polls, 'status replies,', len(stale), 'stale commands rejected, fresh play accepted')


def phrase(c, e):
    c('ARM', 0)
    key = c('PHRASE', 'BEGIN', 1)[1]
    wait_for(lambda: c('PHRASE', 'TAKE', key)[1], lambda state: state == 'ready')
    e('CUT', 42, 0)
    reject(c, 'PHRASE', 'PLAY', key, 500, RATE * 3)
    check(c('PHRASE', 'CHECK', key)[1] == 'idle', 'unexpected private playback')
    c('CUTEND', 42)
    c('PHRASE', 'PLAY', key, 501, RATE * 3)
    status(c, lambda s: s[13] == '1')
    e('CUT', 43, 0)
    quiet(c)
    c('PHRASE', 'END', key)
    c('CUTEND', 43)
    c('ARM', 1)
    print('PASS ready phrase blocked, fresh private play confirmed, second Stop and END cleared it')


def exercise(normal, urgent, loader, root):
    c, e = normal.send, urgent.send
    c('VOICE', 1, 1, 0, .5, .5)
    c(*pad(11))
    c(*pad(12, 1))
    schedule(c, 60, 4000, play(0, 1, 13), play(350, 1, 14))
    status(c, lambda s: s[11:14] == ['2', '1', '1'])
    invalid = [('CUT', *a) for a in [(), (2,), (1, 0, 0), (0, 1), (-1, 0),
                                     (2147483648, 0), (1, -1), (1, 2), (1, 'x')]]
    invalid += [('CUTEND', *a) for a in [(), (1, 0), (0,), (-10,), (2147483648,)]]
    for fields in invalid:
        e(*fields, ok=False)
    check(c('STATUS')[5:7] == ['1', '0'] and clock(c, 60)[1] == 1, 'invalid cut changed playback')
    e('CUT', 1, 0)
    s = quiet(c)
    check(s[5:7] == ['1', '0'] and s[12] == '1' and clock(c, 60) == (-1, 0), s)
    for fields in invalid:
        e(*fields, ok=False)
    reject(c, *pad(15))
    reject(c, *pad(16, 1))
    reject(c, 'CLOCK', 61, 1000, RATE, play(0, 1, 15))
    reject(c, 'SOLO', 11, 17)
    reject(c, 'MUTE', 0)
    reject(c, 'ARM', 1)
    loader.send('LOAD', 1, root / 'pad.f32')
    c('STOP')
    c('RELEASE', 11)
    c('UNCLOCK', 60)
    c('CUTEND', 99)
    reject(c, *pad(18))
    e('CUT', 2147483647, 0)
    c('CUTEND', 1)
    reject(c, *pad(19))
    c('CUTEND', 2147483647)
    c('CUTEND', 2147483647)
    check(c('STATUS')[12] == '1', 'Stop cleared Dispatch')
    c('VOICE', 0, 1, 0, .5, .5)
    c('OPTIONS', 0, 1, 0, 1, 1, 0, 0)
    status(c, lambda s: s[12] == '0')
    c('MIX', 'START', 2)
    samples = capture(c, root / 'after.wav')
    check(max(map(abs, samples)) <= 2, 'old scene reappeared')
    c('OPTIONS', 1, 1, 0, 1, 1, 0, 0)
    print('PASS', len(invalid), 'malformed inputs, supersession, stale ends, cleanup, Dispatch retained, no revived cue')
    pressure(normal, urgent, 0)
    pressure(normal, urgent, 1)
    phrase(c, e)
    e('CUT', 50, 1)
    c('LOCK')
    c('ARM', 0)
    c('MUTE', 1)
    c('UNLOCK')
    e('CUT', 51, 0)
    c('CUTEND', 50)
    reject(c, 'MUTE', 0)
    check(c('STATUS')[5:7] == ['0', '1'], 'Stop unmuted')
    c('CUTEND', 51)
    c('ARM', 1, ok=False)
    c('MUTE', 0)
    check(c('STATUS')[5:7] == ['0', '0'], 'release unmuted or armed')
    print('PASS Stop replacing Mute preserves mute across lock, manual unmute leaves disarmed')


def run(exe, sid, root):
    tag = uuid.uuid4().hex
    endpoint = fr'\\.\pipe\RelayB1-{sid}-test-{tag}'
    pipes = []
    with subprocess.Popen([sys.executable, '-c', 'import sys; sys.stdin.buffer.read(1)'],
                          stdin=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW) as owner:
        engine = subprocess.Popen([str(exe), '--fake-test', tag, '--owner', str(owner.pid)],
                                  cwd=root, env={**os.environ, 'RELAY_DATA': str(root)},
                                  creationflags=subprocess.CREATE_NO_WINDOW, stderr=subprocess.PIPE)
        try:
            normal, urgent, loader = (Pipe(endpoint, engine) for _ in range(3))
            pipes.extend([normal, urgent, loader])
            c = normal.send
            c('INSPECT')
            check('SIMULATION' in c('STATUS')[2], 'wrong engine')
            urgent.send('CUT', 7, 1, ok=False)
            c('ATTACH')
            path = root / 'pad.f32'
            path.write_bytes(struct.pack('<ff', 0., .125) * 4800)
            loader.send('LOAD', 1, path)
            c('OPTIONS', 1, 1, 0, 1, 1, 0, 0)
            c('ARM', 1)
            exercise(normal, urgent, loader, root)
            urgent.send('CUT', 52, 0)
            urgent.conn.close()
            c('DETACH')
            replacement = Pipe(endpoint, engine)
            pipes.append(replacement)
            replacement.send('CUT', 53, 1, ok=False)
            c('ATTACH')
            reject(c, 'ARM', 1)
            replacement.send('CUT', 54, 0)
            c('CUTEND', 52)
            reject(c, 'ARM', 1)
            c('CUTEND', 54)
            c('ARM', 1)
            loader.send('LOAD', 1, path)
            c(*pad(60))
            status(c, lambda s: s[16] == '60')
            print('PASS disconnect, failed detached mute, replacement emergency client, reconnect and restart')
            replacement.send('CUT', 55, 1)
            owner.stdin.close()
            check(owner.wait(timeout=5) == 0, 'test owner did not exit')
            s = status(c, lambda row: len(row) > 31 and row[31] == '1')
            check(s[1] == 'fault' and s[5:7] == ['0', '1'], s)
            for fields in [('CUT', 56, 0), ('CUTEND', 55), ('MUTE', 0), ('ARM', 1)]:
                c(*fields, ok=False)
            check(c('STATUS')[6] == '1', 'lost mute after owner exit')
            c('QUIT')
            check(engine.wait(timeout=6) == 0, 'engine did not exit')
            print('PASS lost owner keeps muted insert until explicit shutdown')
        finally:
            for pipe in pipes:
                pipe.conn.close()
            if engine.poll() is None:
                engine.terminate()
                engine.wait(timeout=6)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('engine', type=Path)
    parser.add_argument('sid')
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='relay-cut-') as name:
        run(args.engine.resolve(strict=True), args.sid, Path(name))
