"""Synthetic-only receiver contract. No operation here selects a Windows device."""
import array
import concurrent.futures
import io
import math
import os
import pathlib
import subprocess
import sys
import tempfile
import time
import wave


EXE = pathlib.Path(sys.argv[1]).resolve(strict=True)


def verify(condition, detail):
    if not condition:
        raise AssertionError(detail)


def invoke(scenario, seconds="1", commands=(), close_input=False, early=False):
    args = [str(EXE), "--fixture", str(seconds), scenario]
    with tempfile.TemporaryDirectory() as work, concurrent.futures.ThreadPoolExecutor(2) as pool:
        p = subprocess.Popen(
            args, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
            cwd=work, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        try:
            data = pool.submit(p.stdout.read)
            first = pool.submit(p.stderr.readline).result(timeout=5)
            start = time.monotonic()
            if not early:
                verify(first == b"READY\n", (args, first))
            for delay, payload in commands:
                time.sleep(delay)
                p.stdin.write(payload)
                p.stdin.flush()
            if close_input:
                p.stdin.close()
            rc = p.wait(timeout=15)
            elapsed = time.monotonic() - start
            status = (first + p.stderr.read()).decode("ascii").splitlines()
            output = data.result(timeout=3)
            verify(not os.listdir(work), f"unexpected files in {work}")
            return rc, status, output, elapsed
        finally:
            if p.poll() is None:
                p.kill()
                p.wait(timeout=4)
            p.stdin.close()
            p.stdout.close()
            p.stderr.close()


def reject(scenario, why, ready=False, **kwargs):
    rc, status, output, _ = invoke(scenario, early=not ready, **kwargs)
    expected = (["READY"] if ready else []) + ["ERR\t" + why]
    verify(rc != 0 and not output and status == expected, (scenario, rc, status, len(output)))


def read_wave(scenario, seconds=1, **kwargs):
    rc, status, output, elapsed = invoke(scenario, seconds, **kwargs)
    verify((rc, status) == (0, ["READY", "DONE"]), (scenario, rc, status))
    with wave.open(io.BytesIO(output), "rb") as wav:
        n = wav.getnframes()
        verify(0 < n <= seconds * 48000 and len(output) == 44 + n * 4, (scenario, n))
        verify(int.from_bytes(output[4:8], "little") == len(output) - 8, "RIFF length")
        verify((wav.getframerate(), wav.getnchannels(), wav.getsampwidth(), wav.getcomptype()) ==
               (48000, 2, 2, "NONE"), "unexpected wave format")
        pcm = array.array("h", wav.readframes(n))
    if not kwargs:
        verify(n == seconds * 48000, f"{scenario} duration")
        verify(elapsed >= seconds - 0.25, "fixture should permit a real cancellation window")
    return pcm


def rms(a):
    return math.sqrt(sum(x * x for x in a) / len(a)) / 32768


def tone(scenario):
    samples = read_wave(scenario)
    left, right = samples[::2], samples[1::2]
    if scenario == "silent":
        verify(not any(samples), "silent packet did not produce digital silence")
        return
    verify(abs(rms(left) - .18 / math.sqrt(2)) < .00025, scenario + " left level")
    if scenario == "mono":
        verify(left == right, "mono duplication")
    else:
        verify(abs(rms(right) - .09 / math.sqrt(2)) < .00025, scenario + " right level")
    crossings = sum(a <= 0 < b for a, b in zip(left, left[1:]))
    verify(abs(crossings - 430) <= 1, (scenario, "resampling frequency", crossings))


def late_cancel():
    # Hold the binary reader after a prefix, cancel and resume. Even a complete
    # WAV received in this race must be ignored when the child withholds DONE.
    with tempfile.TemporaryDirectory() as work, concurrent.futures.ThreadPoolExecutor(1) as pool:
        p = subprocess.Popen(
            [str(EXE), "--fixture", "1", "ok"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            stderr=subprocess.PIPE, cwd=work, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        try:
            verify(pool.submit(p.stderr.readline).result(timeout=5) == b"READY\n", "expected READY")
            verify(pool.submit(p.stdout.read, 4).result(timeout=5) == b"RIFF", "expected wave prefix")
            p.stdin.write(b"CANCEL\n")
            p.stdin.flush()
            rest = pool.submit(p.stdout.read)
            verify(p.wait(timeout=5) != 0, "late cancel reported success")
            rest.result(timeout=3)
            verify(p.stderr.read() == b"ERR\tcancelled\n", "late cancellation was committed")
            verify(not os.listdir(work), "late cancellation wrote a file")
        finally:
            if p.poll() is None:
                p.kill()
                p.wait(timeout=4)
            p.stdin.close()
            p.stdout.close()
            p.stderr.close()


def main():
    for argument in ("0", "11", "2.5", "-1", " 3", "05", "1\t", "abc", ""):
        reject("ok", "args", seconds=argument)
    reject("not-a-fixture", "args")
    print("PASS strict fixture arguments, duration 1..10 seconds")
    for scenario in ("missing", "ambiguous", "unavailable", "format", "busy", "unknown"):
        reject(scenario, "busy" if scenario == "unknown" else scenario)
    print("PASS exact B1 identity, unavailable metadata, invalid format, unknown and active clients")
    late = {
        "latebusy": "busy", "lateunknown": "busy", "newsession": "busy", "devicechange": "changed",
        "changed": "changed", "lateambiguous": "ambiguous", "gap": "gap", "drift": "gap",
        "badtime": "gap", "badfloat": "format", "empty": "empty",
        "lateformat": "changed", "discontinuity": "gap",
    }
    with concurrent.futures.ThreadPoolExecutor(6) as pool:
        list(pool.map(lambda name: reject(name, late[name], ready=True), late))
    print("PASS mid-take callbacks, new client, route changes, gaps, faulty timestamps and bad float discard every byte")
    reject("ok", "cancelled", ready=True, commands=[(.13, b"CANCEL\r\n")])
    reject("ok", "cancelled", ready=True, commands=[(.08, b"CA"), (.04, b"NCEL\n")])
    reject("ok", "cancelled", ready=True, commands=[(.10, b"STOP\nCANCEL\n")])
    reject("ok", "pipe", ready=True, commands=[(.15, b"")], close_input=True)
    reject("ok", "args", ready=True, commands=[(.08, b"S\n")])
    reject("ok", "args", ready=True, commands=[(.08, b"STOP\nSTOP\n")])
    reject("ok", "args", ready=True, commands=[(.08, b"STOP NOW\n")])
    reject("ok", "args", ready=True, commands=[(.08, b"CANC")])
    print("PASS CANCEL, parent pipe loss, fragmented input, malformed and incomplete commands produce no stdout")
    late_cancel()
    print("PASS cancellation during binary transfer prevents DONE")
    short = read_wave("ok", 4, commands=[(.17, b"ST"), (.06, b"OP\r\n")])
    verify(4800*2 <= len(short) < 48000*2, "early STOP should trim the take")
    print(f"PASS explicit STOP after {len(short)//2} frames returns a complete WAV")
    with concurrent.futures.ThreadPoolExecutor(6) as pool:
        list(pool.map(tone, ("ok", "legacy", "surround", "mono", "44k", "96k", "s16", "s24", "s32", "silent")))
    print("PASS current/legacy, mono/stereo/8-channel, 44.1/48/96 kHz, integer/float, speech levels, silent packets")
    anti_alias = read_wave("ultrasonic")
    verify(rms(anti_alias[256:-256:2]) < .0002, "96 kHz conversion leaked an ultrasonic alias")
    print("PASS downsampling attenuates a 32 kHz component")
    longest = read_wave("ok", 10)
    verify(len(longest)*2 + 44 == 1920044, "10 second size ceiling")
    print("PASS 10-second ceiling, 1,920,044 bytes, no files in working directory")


if __name__ == "__main__":
    main()
