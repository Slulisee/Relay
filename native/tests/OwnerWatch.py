"""Exercise two handoffs with real Windows pipes and only a tagged fake engine."""
import argparse
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import tempfile
import time
import uuid

sys.dont_write_bytecode = True
from Smoke import Pipe, check
from ClockProtocol import wait_for


def peer(endpoint):
    # A separate PID running this very same executable. Pass requests over
    # stdin so the parent can race two candidates and then exit just the winner.
    check(re.fullmatch(r'\\\\\.\\pipe\\RelayB1-S-[\d-]+-test-[a-f0-9]{32}', endpoint), 'expected a tagged pipe')
    deadline = time.monotonic() + 5
    while True:
        try:
            handle = open(endpoint, 'r+b', buffering=0)
            break
        except OSError:
            if time.monotonic() >= deadline:
                raise
            time.sleep(.02)
    with handle:
        print('READY', flush=True)
        for line in sys.stdin.buffer:
            handle.write(line)
            reply = handle.readline()
            check(reply, 'lost synthetic engine')
            sys.stdout.buffer.write(reply)
            sys.stdout.buffer.flush()


def request(proc, line):
    proc.stdin.write(line.encode() + b'\r\n')
    proc.stdin.flush()


def result(proc):
    row = proc.stdout.readline().decode().rstrip('\r\n').split('\t')
    check(row[0] in ('OK', 'ERR'), row)
    return row


def command(proc, line, expected='OK'):
    request(proc, line)
    row = result(proc)
    check(row[0] == expected, (line, row))
    return row


def wait_hold(link):
    row = wait_for(lambda: link.send('STATUS'), lambda s: len(s) >= 32 and s[31] == '1')
    check(row[1] == 'fault' and row[5:7] == ['0', '1'], row)


def run(exe, sid, root, mode):
    tag = uuid.uuid4().hex
    endpoint = fr'\\.\pipe\RelayB1-{sid}-test-{tag}'
    children, pipes = [], []

    def spawn(args, **kw):
        p = subprocess.Popen(args, creationflags=subprocess.CREATE_NO_WINDOW,
                             cwd=root, env={**os.environ, 'RELAY_DATA': str(root)}, **kw)
        children.append(p)
        return p

    def client():
        pipe = Pipe(endpoint, engine)
        pipes.append(pipe.conn)
        return pipe

    def candidate():
        p = spawn([sys.executable, str(Path(__file__).resolve()), '--peer', endpoint],
                  stdin=subprocess.PIPE, stdout=subprocess.PIPE)
        check(p.stdout.readline().strip() == b'READY', 'candidate connection')
        return p

    try:
        interpreter = Path(sys.executable)
        if mode == 'wrong-image':
            interpreter = interpreter.with_name('pythonw.exe')
        sentinel = [str(interpreter), '-c', 'import sys; sys.stdin.buffer.read(1)']
        owner = spawn(sentinel, stdin=subprocess.PIPE, stdout=subprocess.DEVNULL)
        engine = spawn([str(exe), '--fake-test', tag, '--owner', str(owner.pid)], stderr=subprocess.PIPE)
        old = client()
        old.send('INSPECT')
        check('SIMULATION' in old.send('STATUS')[2], 'not synthetic')
        old.send('ATTACH')
        old.send('RECOVER', 'VM', ok=False)
        pad = root / 'marker.f32'
        pad.write_bytes(struct.pack('<ff', .01, -.01) * 4800)
        old.send('LOAD', 41, pad)
        old.send('PIN', 41)
        old.send('ARM', 1)
        if mode == 'quit-held':
            old.send('REPLAY', 5)
            old.send('PLAY', 41, 101, 0, 1, 1, 0, 0, 0, 0, 0, 0, 8)
            wait_for(lambda: old.send('STATUS'), lambda row: row[11] == '1')
        else:
            old.send('CUT', 97, 1)
        backlog = client()
        # Fill the output buffer. A blocked writer must not delay the loss
        # watcher or recovery. Old queued requests must not change the new run.
        n = 1024
        data = b'STATUS\n' * n + b'MUTE\t0\nQUIT\n'
        check(backlog.conn.write(data) == len(data), 'pipeline size')
        owner.stdin.close()
        owner.wait(timeout=5)
        wait_hold(old)
        old.send('RECOVER', 'VM', ok=False)
        if mode == 'wrong-image':
            wrong = client()
            wrong.send('RECOVER', 'VM', ok=False)
            wrong.send('QUIT', ok=False)
            wait_hold(old)
            print('PASS different executable may neither claim nor release the muted insert')
            return
        if mode == 'quit-held':
            replacement = client()
            check(replacement.send('STATUS')[23] == '0', 'replay retained after active crash')
            replacement.send('MUTE', 0, ok=False)
            replacement.send('QUIT\r\r', ok=False)
            wait_hold(old)
            replacement.send('QUIT')
            check(engine.wait(timeout=6) == 0, 'held shutdown failed')
            print('PASS active crash, replay cleared, authenticated explicit exit from held state')
            return

        one, two = candidate(), candidate()
        for bad in ['RECOVER', 'RECOVER\tVM\t', 'RECOVER\tWASAPI\t-\t-', 'RECOVER\tWASAPI\t-\t-\t-']:
            command(one, bad, 'ERR')
        request(one, 'RECOVER\tVM')
        request(two, 'RECOVER\tVM')
        results = [result(one), result(two)]
        check(sorted(row[0] for row in results) == ['ERR', 'OK'], results)
        winner, loser = (one, two) if results[0][0] == 'OK' else (two, one)
        row = command(winner, 'STATUS')
        check(row[1] == 'attached' and row[5:7] == ['0', '1'], row)
        for _ in range(n):
            check(backlog.conn.readline().startswith(b'OK\t'), 'lost status')
        for _ in range(2):
            check(backlog.conn.readline().startswith(b'ERR\t'), 'stale mutation accepted')
        backlog.conn.close()
        for line in ['MUTE\t0', 'LOAD\t41\t' + str(pad), 'DETACH', 'RECOVER\tVM', 'QUIT']:
            command(loser, line, 'ERR')
            old.send(*line.split('\t'), ok=False)
        check(command(winner, 'CACHED\t41')[1] == '0', 'stale cache')
        command(winner, 'MUTE\t0')
        command(winner, 'ARM\t1')
        command(winner, 'MUTE\t1')
        print('PASS one claimant, old and losing clients rejected, no blocked writer delay')
        winner.stdin.close()
        check(winner.wait(timeout=5) == 0, 'replacement exit')
        wait_hold(old)
        command(loser, 'RECOVER\tVM', 'ERR')
        command(loser, 'QUIT', 'ERR')
        # These new connections have the same PID and creation time as old.
        # Only the fresh pair may enter this generation, including the second
        # connection that was already open when the claim succeeded.
        fresh, emergency = client(), client()
        emergency.send('STATUS')
        fresh.send('RECOVER', 'VM')
        old.send('QUIT', ok=False)
        old.send('MUTE', 0, ok=False)
        emergency.send('MUTE', 0)
        check(fresh.send('STATUS')[5:7] == ['0', '0'], 'fresh unmute armed the route')
        fresh.send('QUIT')
        check(engine.wait(timeout=6) == 0, 'shutdown failed')
        print('PASS replacement loss, same-PID stale socket rejected, fresh companion link accepted')
    finally:
        for conn in pipes:
            conn.close()
        for p in reversed(children):
            if p.poll() is None:
                p.terminate()
                p.wait(timeout=6)


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == '--peer':
        peer(sys.argv[2])
    else:
        parser = argparse.ArgumentParser()
        parser.add_argument('engine', type=Path)
        parser.add_argument('sid')
        args = parser.parse_args()
        with tempfile.TemporaryDirectory(prefix='relay-owner-') as name:
            for case in ('claim', 'wrong-image', 'quit-held'):
                run(args.engine.resolve(strict=True), args.sid, Path(name), case)
