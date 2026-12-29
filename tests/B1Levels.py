"""Verify an isolated B1 path. Only run through WindowsAudio.py with explicit opt-in.

Use the shipping receiver's event and session guards. No captured PCM leaves RAM.
Run this file by itself for synthetic detector tests without opening any device.
"""
import array
import concurrent.futures
import io
import math
import subprocess
import time
import wave


LIVE = 997
PRIVATE = 1997
AMPLITUDE = .00056
RATE = 48000
BIN = RATE // 5
SOURCE_DB = 20 * math.log10(AMPLITUDE)


def require(ok, message):
    if not ok:
        raise AssertionError(message)


def parse_report(text):
    f = text.strip().split('\t')
    require(len(f) == 8 and f[:5] == ['RelayRoute2', 'ok', '0', '0', '0'] and float(f[5]) == -1,
            'Cannot confirm an idle, unique B1 endpoint')
    require(f[6] == '0', 'B1 is muted or Windows input gain is unavailable')
    db = float(f[7])
    require(-16 <= db <= 0, 'Windows level outside the calibrated range. No automatic adjustment.')
    return db


def windows_gain(engine):
    r = subprocess.run([str(engine.with_name("RelayRouteCheck.exe")), "--levels"],
                       capture_output=True, text=True, timeout=4, check=True,
                       creationflags=subprocess.CREATE_NO_WINDOW)
    return parse_report(r.stdout)


def verify_bins(samples, gain, preview):
    """Matched projections on fixed 200 ms intervals, each stereo channel separately."""
    require(len(samples) == RATE * 3 * 2, 'Expected exactly three seconds')
    results = []
    for hz in [LIVE, PRIVATE] if preview else [LIVE]:
        wavelet = [complex(math.cos(i * math.tau * hz / RATE), math.sin(i * math.tau * hz / RATE))
                   for i in range(BIN)]
        for side in range(2):
            data = samples[side::2]
            bins = []
            for start in range(0, len(data), BIN):
                amp = abs(sum(x * w for x, w in zip(data[start:start + BIN], wavelet))) * 2 / (BIN * 32768)
                bins.append(20 * math.log10(max(amp, 1e-8)))
            level = max(bins)
            expected = SOURCE_DB + gain
            if hz == LIVE:
                # Require the known duration, quiet start and quiet tail. A stuck tone,
                # a single noise burst or a missing channel cannot pass by peak alone.
                sustained = sum(abs(x - expected) < 1.5 for x in bins)
                require(abs(level - expected) < 1.5 and 3 <= sustained <= 6,
                        f'Unexpected live level {level:.2f} dBFS, expected {expected:.2f}, bins {sustained}')
                require(max(bins[0], bins[-1]) < expected - 12, 'Missing quiet bookends')
            else:
                require(level < expected - 12, f'Private cue or interference on B1 at {level:.2f} dBFS')
            results.append(level)
    return results


def checked_tone(p, engine, path, preview_path):
    gain = windows_gain(engine)
    p.send('BACKEND', 'VM')
    p.send('INSPECT')
    p.send('ATTACH')
    try:
        p.send('OPTIONS', 0, 0, 0, 1, 1, 0, 0)
        p.send('LOAD', 1, path)
        if preview_path:
            p.send('LOAD', 2, preview_path)
        s = p.status(.15)
        require(s[1] == 'attached' and s[5] == '0', 'Expected disarmed insert')
        before = p.send('HEALTH')
        require(float(before[10]) == 0 and before[11] == '0', 'Test needs a flat B1 master')
        require(windows_gain(engine) == gain, 'Input level changed')
        print(f'B1 Windows gain {gain:.4f} dB, Potato 0 dB EQ off, expected {SOURCE_DB + gain:.4f} dBFS')
        with concurrent.futures.ThreadPoolExecutor(2) as pool:
            rec = subprocess.Popen([str(engine.with_name("RelayReceiver.exe")), '--capture', '3'],
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   creationflags=subprocess.CREATE_NO_WINDOW)
            try:
                data = pool.submit(rec.stdout.read)
                ready = pool.submit(rec.stderr.readline).result(timeout=5)
                require(ready == b'READY\n', 'Receiver declined to start: ' + repr(ready))
                def guard(seconds):
                    end = time.monotonic() + seconds
                    while True:
                        require(rec.poll() is None, 'Receiver ended during test')
                        remaining = end - time.monotonic()
                        if remaining <= 0:
                            return
                        time.sleep(min(.012, remaining))
                guard(.32)
                if preview_path:
                    p.send('PLAY', 2, 3, 1, 0, 1, 0, 0, 0, 4, 8, 0, 1)
                    guard(.25)
                    s = p.status(0)
                    require(s[5] == '0' and s[13] == '1' and s[11] == '0' and float(s[10]) > .0004,
                            'Missing disarmed headphone preview')
                guard(.04)
                p.send('ARM', 1)
                try:
                    guard(.06)
                    p.send('PLAY', 1, 4, 0, 0, 1, 0, 0, 0, 4, 8, 0, 1)
                    guard(.2)
                    s = p.status(0)
                    require(s[5] == '1' and s[11] == '1' and (not preview_path or s[13] == '1'),
                            'Missing live pad or lost preview')
                    guard(.87)
                finally:
                    p.send('ARM', 0)
                after = p.send('HEALTH')
                require(after[10:12] == before[10:12] and after[6:9] == ['0','0','0'],
                        'Master settings or timing changed')
                require(rec.wait(timeout=6) == 0 and rec.stderr.read() == b'DONE\n', 'Receiver rejected take')
                take = data.result(timeout=3)
            finally:
                if rec.poll() is None:
                    rec.terminate()
                    rec.wait(timeout=3)
                for stream in (rec.stdin, rec.stdout, rec.stderr):
                    stream.close()
    finally:
        p.send('DETACH')
    require(windows_gain(engine) == gain, 'B1 capture settings or sessions changed')
    with wave.open(io.BytesIO(take), 'rb') as wav:
        require((wav.getnchannels(), wav.getframerate(), wav.getsampwidth()) == (2, RATE, 2), 'Receiver format')
        samples = array.array('h', wav.readframes(wav.getnframes()))
    levels = verify_bins(samples, gain, bool(preview_path))
    print('PASS 997 Hz B1 receiver L/R %.3f %.3f dBFS, quiet start and tail, 0 missed periods' % tuple(levels[:2]))
    if preview_path:
        print('PASS simultaneous 1997 Hz headphone preview, B1 L/R upper readings %.3f %.3f dBFS' % tuple(levels[2:]))


if __name__ == '__main__':
    def rejected(check, name):
        try:
            check()
        except (ValueError, AssertionError):
            return
        raise AssertionError('False pass: ' + name)

    def report(line):
        return parse_report('RelayRoute2\tok\t' + line)

    attenuation = report('0\t0\t0\t-1\t0\t-6.25')
    for line in ['1\t1\t0\t-1\t0\t0', '0\t0\t1\t-1\t0\t0', '0\t0\t0\t-1\t1\t0',
                 '0\t0\t0\t-1\t-\t-', '0\t0\t0\t-1\t0\tNaN', '0\t0\t0\t-1\t0\t22']:
        rejected(lambda: report(line), line)

    def synthetic(f=LIVE, gain=attenuation, duration=RATE):
        result = array.array('h', [0]) * (RATE * 6)
        for i in range(duration):
            x = round(32768 * AMPLITUDE * 10**(gain/20) * math.sin(math.tau * i * f/RATE))
            result[RATE + 2*i] = result[RATE + 2*i+1] = x
        return result
    valid = synthetic()
    verify_bins(valid, attenuation, True)
    verify_bins(synthetic(gain=0), 0, False)
    rejected(lambda: verify_bins(valid, 0, False), 'wrong gain')
    rejected(lambda: verify_bins(synthetic(duration=BIN), attenuation, False), 'short burst')
    rejected(lambda: verify_bins(synthetic(duration=2*RATE), attenuation, False), 'long tone')
    rejected(lambda: verify_bins(synthetic(f=1200), attenuation, False), 'wrong frequency')
    leak = array.array('h', (x+y for x,y in zip(valid, synthetic(f=PRIVATE))))
    rejected(lambda: verify_bins(leak, attenuation, True), 'preview on B1')
    valid[1::2] = array.array('h', [0]) * (3*RATE)
    rejected(lambda: verify_bins(valid, attenuation, False), 'missing right side')
    print('PASS synthetic gain, channel, duration, level, leakage and idle checks. No devices opened.')
