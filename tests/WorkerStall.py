"""Pause the live converter in its private synthetic host, never in a running Relay."""
import array
import ctypes
from ctypes.wintypes import BOOL, DWORD, HANDLE, LONG, LPCWSTR
from concurrent.futures import ThreadPoolExecutor
from contextlib import ExitStack
from pathlib import Path
import math
import os
import shutil
import subprocess as sp
import sys
import tempfile
import threading
import time
import uuid
import wave

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'native' / 'tests'))
from Smoke import Pipe, check

kernel = ctypes.WinDLL('kernel32', use_last_error=True)


def function(name, result, *args):
    fn = getattr(kernel, name)
    fn.argtypes = args
    fn.restype = result
    return fn


create_event = function('CreateEventW', HANDLE, HANDLE, BOOL, BOOL, LPCWSTR)
open_event = function('OpenEventW', HANDLE, DWORD, BOOL, LPCWSTR)
create_semaphore = function('CreateSemaphoreW', HANDLE, HANDLE, LONG, LONG, LPCWSTR)
wait = function('WaitForSingleObject', DWORD, HANDLE, DWORD)
signal = function('SetEvent', BOOL, HANDLE)
close = function('CloseHandle', BOOL, HANDLE)


class Events:
    def __init__(self, stack, tag):
        self.prefix = 'Local\\Relay.WorkerStall.' + tag
        for key in ('request', 'held', 'resume', 'continued', 'overlap', 'starts'):
            name = self.prefix + '.' + key
            if key == 'starts':
                handle = create_semaphore(None, 0, 100, name)
            else:
                handle = create_event(None, key in ('held', 'overlap'), False, name)
            check(handle and ctypes.get_last_error() != 183, 'fixture name collision')
            setattr(self, key, handle)
            stack.callback(close, handle)

    def alive(self):
        handle = open_event(0x00100000, False, self.prefix + '.live')  # SYNCHRONIZE
        if handle:
            close(handle)
            return True
        return False

    def unique(self):
        check(self.alive(), 'original worker exited')
        check(wait(self.starts, 0) == 258, 'another worker launched')
        check(wait(self.overlap, 0) == 258, 'two live workers')


def settings(marked):
    # A 125 Hz modulator ahead of the long echo marks pre-failure audio.
    # Bypassing the modulator retains the same rack graph on explicit retry.
    mode = 1 if marked else 2
    rack = (f'1,7,{mode},125,100,100,9,1,430,0,75,0,1,0,0,0,1,0,30,0,0,2,0,-45,-18,120,3,0,-24,3,0,4,0,6000,-30,6,'
            '5,0,300,0,10,6,0,0,1,0,8,0,1,1,1,10,0,15,1000,1,11,0,0,0,0,12,0,60,5,0,13,0,8,1,1,14,0,2000,3,1,15,0,6000,0,0')
    return 21, 1, 0, .5, .5, 1, 0, 0, rack


def band(samples, hz):
    n = len(samples)
    w = math.tau * hz / 48000
    total = sum(x * (.5 - .5 * math.cos(math.tau * i / n)) *
                complex(math.cos(i * w), math.sin(i * w)) for i, x in enumerate(samples))
    return 4 * abs(total) / n


def until(predicate, label, timeout=.5):
    end = time.perf_counter() + timeout
    while not predicate():
        check(time.perf_counter() < end, 'timeout ' + label)
        time.sleep(.005)


def exercise(host, path, events, folder, scenario):
    control, prep = Pipe(path, host), Pipe(path, host)
    send = control.send

    def status():
        return control.status(0)

    def locked():
        s = status()
        # A failed selection masks the active voice ID while holding its serial.
        return (s[5:7] == ['1', '0'] and s[12] == ('0' if s[24] == '1' else '21')
                and s[17] == '2' and float(s[9]) == 0)

    def select(marked):
        prep.send('VCOMMIT', send('VSTAGE', *settings(marked))[1])

    send('INSPECT')
    check('SIMULATION' in status()[2], 'wrong backend')
    send('ATTACH')
    send('OPTIONS', 1, 0, 0, 1, .25, 0, 1)
    send('ARM', 1)
    with (folder / 'pad.f32').open('wb') as output:
        array.array('f', [.125, -.125] * 48000).tofile(output)
    send('LOAD', 1, folder / 'pad.f32')
    select(True)
    check(wait(events.starts, 0) == 0, 'no test worker')
    s = control.status(.65)
    check(s[12] == '21' and s[17] == '1' and float(s[9]) > .001, 'warm audio ' + str(s))
    events.unique()
    check(signal(events.request) and wait(events.held, 1000) == 0, 'worker did not park')
    parked = time.perf_counter()
    until(locked, 'three misses and locked silence')
    if scenario == 'stale':
        while time.perf_counter() - parked < 1.65:
            check(locked(), 'lost silence as heartbeat aged')
            time.sleep(.025)
    else:
        check(time.perf_counter() - parked < .5, 'missed recent-heartbeat window')
    events.unique()
    send('VADJUST', *settings(False))
    check(locked(), 'slider cleared pause')
    send('PLAY', 1, 101, 0, 1, 1, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0)
    until(lambda: float(status()[9]) == .125, 'independent pad')
    ticket = send('VSTAGE', *settings(False))[1]
    age = time.perf_counter() - parked
    check((age > 1.5) == (scenario == 'stale'), 'wrong heartbeat age')
    print(f'{scenario} worker parked {age * 1000:.1f} ms before retry', flush=True)
    with ThreadPoolExecutor(max_workers=1) as pool:
        def retry():
            start = time.perf_counter()
            reply = prep.send('VCOMMIT', ticket, ok=False)
            return time.perf_counter() - start, reply
        pending = pool.submit(retry)
        time.sleep(.008)
        start = time.perf_counter()
        send('STOP')
        # A stopped token may retire in a block that still has its fade tail.
        until(lambda: status()[11] == '0' and float(status()[9]) == 0, 'stop active pad')
        stopped = time.perf_counter() - start
        if scenario == 'clean':
            send('VOICE', 0, 1, 0, .5, .5)
            until(lambda: status()[12] == '0' and float(status()[9]) > .001, 'Clean')
        elapsed, error = pending.result(timeout=.3)
    print(f'{scenario} STOP {stopped * 1000:.1f} ms, VCOMMIT {elapsed * 1000:.1f} ms {error}', flush=True)
    expected = 'Voice request superseded' if scenario == 'clean' else 'Neural worker unavailable'
    check(error[1] == expected, 'wrong rejection ' + str(error))
    check(elapsed < .3 and stopped < .25, 'slow retry or stop')
    check(wait(events.held, 0) == 0, 'worker escaped the stall')
    events.unique()
    if scenario == 'clean':
        check(status()[24] == '0', 'Clean left speech muted')
        check(signal(events.resume) and wait(events.continued, 500) == 0, 'no resumed heartbeat')
        s = control.status(.12)
        check(s[12] == '0' and s[24] == '0' and float(s[9]) > .001, 'late completion displaced Clean')
        print('PASS Clean and Stop available while the worker is stalled')
    else:
        check(locked() and status()[24] == '1', 'failed retry released lock')
        send('MIX', 'START', 2)
        send('VADJUST', *settings(True))
        check(signal(events.resume) and wait(events.continued, 500) == 0, 'no resumed heartbeat')
        # The first timed-out request's reply is now pending. Prevent the
        # worker from answering the next one until after its own deadline.
        check(signal(events.request) and wait(events.held, 500) == 0, 'second stall')
        since = time.perf_counter()
        refused = prep.send('VOICE', *settings(False), ok=False)
        direct = time.perf_counter() - since
        check(refused[1] == 'Neural worker unavailable', 'unexpected response to VOICE')
        check(direct < .3 and locked() and status()[24] == '1', 'stale reply released lock')
        check(wait(events.held, 0) == 0, 'direct retry escaped second stall')
        print(f'PASS {scenario} heartbeat, delayed reply rejected by VOICE in {direct * 1000:.1f} ms')
        check(signal(events.resume) and wait(events.continued, 500) == 0, 'second resumed heartbeat')
        end = time.perf_counter() + .2
        while time.perf_counter() < end:
            check(locked() and status()[24] == '1', 'speech resumed without selection')
            time.sleep(.01)
        events.unique()
        def clock():
            return int(send('MIX', 'STATUS')[2])
        event = clock()
        select(False)
        recovered = clock()
        until(lambda: clock() >= 96000, 'synthetic mix', 3)
        take = folder / 'retry.wav'
        send('MIX', 'END', take)
        with wave.open(str(take), 'rb') as stream:
            check((stream.getnchannels(), stream.getframerate(), stream.getsampwidth()) == (2, 48000, 2), 'mix format')
            pcm = array.array('h', stream.readframes(stream.getnframes()))
        check(len(pcm) == 192000 and event > 4800 and not any(pcm[:2 * event]), 'locked frames audible')
        segment = [x / 32768 for x in pcm[2 * (recovered + 4800):2 * (recovered + 11040):2]]
        check(len(segment) == 6240, 'missing output window')
        lo, voice, hi = [band(segment, hz) for hz in (75, 200, 325)]
        ratio = max(lo, hi) / max(1e-8, voice)
        check(voice > .0005 and ratio < .02 and status()[17] == '1', 'absent or stale recovery')
        print(f'PASS {scenario} silent until explicit retry, {event} locked frames, carrier {voice:.6f}, marker ratio {ratio:.6f}')
    events.unique()
    send('ARM', 0)
    send('DETACH')
    send('QUIT')
    check(host.wait(timeout=4) == 0, 'engine exit')
    until(lambda: not events.alive(), 'worker exit')
    check(wait(events.starts, 0) == 258 and wait(events.overlap, 0) == 258, 'worker relaunched')
    print(f'PASS {scenario} single worker, no replacement, clean shutdown')


def run(sid, engine, worker, scenario):
    tag = uuid.uuid4().hex
    with tempfile.TemporaryDirectory(prefix='stall-', dir=worker.parent) as tmp, ExitStack() as stack:
        folder = Path(tmp)
        events = Events(stack, tag)
        shutil.copyfile(engine, folder / 'RelayEngine.exe')
        shutil.copyfile(worker, folder / 'RelayNeural.exe')
        env = {**os.environ, 'RELAY_DATA': tmp, 'RELAY_STALL_FIXTURE': events.prefix}
        host = sp.Popen([str(folder / 'RelayEngine.exe'), '--fake-test', tag], env=env, cwd=tmp,
                        creationflags=sp.CREATE_NO_WINDOW)
        # Limit the private child even if a buggy server never replies.
        watchdog = threading.Timer(20, host.terminate)
        watchdog.start()
        try:
            exercise(host, r'\\.\pipe\RelayB1-' + sid + '-test-' + tag, events, folder, scenario)
        finally:
            watchdog.cancel()
            signal(events.resume)
            if host.poll() is None:
                host.terminate()
                host.wait(timeout=5)
            until(lambda: not events.alive(), 'fixture release', 2)


if __name__ == '__main__':
    if len(sys.argv) != 4:
        raise SystemExit('WorkerStall.py WINDOWS_SID ENGINE FIXTURE_WORKER')
    failed = []
    for case in ('recent', 'stale', 'clean'):
        try:
            run(sys.argv[1], Path(sys.argv[2]).resolve(), Path(sys.argv[3]).resolve(), case)
        except Exception as exc:
            failed.append(case)
            print('FAIL', case, type(exc).__name__, str(exc), flush=True)
    if failed:
        raise SystemExit('Worker stall cases failed: ' + ', '.join(failed))
