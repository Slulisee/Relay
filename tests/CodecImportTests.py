"""Black-box import tests with disposable marker files. No audio devices or downloads.

python -X utf8 tests/CodecImportTests.py build/Relay/RelayCodec.exe
Use --no-ffmpeg for the Python-only checks, --require-ffmpeg for all encoders.
"""
import argparse
import array
import math
from pathlib import Path
import random
import shutil
import struct
import subprocess
import tempfile
import wave


RATE = 48000


def check(ok, message):
    if not ok:
        raise AssertionError(message)


def markers(frames):
    """Separate stereo bursts cross a 4096-frame boundary and approach the tail."""
    samples = array.array('h', [0]) * (frames * 2)
    positions = [(0, 0), (frames - 147, 1)] if frames < 8192 else [
        (97, 0), (3947, 1), (frames // 2 + 37, 0), (frames - 533, 1)]
    rng = random.Random(127)
    for start, channel in positions:
        for i in range(start, min(frames, start + 417)):
            samples[2 * i + channel] = rng.randrange(-12000, 12001)
    return samples, positions


def wav(file, rate, channels, samples):
    with wave.open(str(file), 'wb') as stream:
        stream.setparams((channels, 2, rate, 0, 'NONE', ''))
        stream.writeframes(samples.tobytes())


def aiff(file, samples):
    # Standard big-endian AIFF with an extended-precision 48 kHz rate.
    pcm = samples[:]
    pcm.byteswap()
    comm = struct.pack('>HIH', 2, len(pcm) // 2, 16) + bytes.fromhex('400ebb80000000000000')
    audio = bytes(8) + pcm.tobytes()
    chunks = b'AIFFCOMM' + struct.pack('>I', len(comm)) + comm + b'SSND' + struct.pack('>I', len(audio)) + audio
    file.write_bytes(b'FORM' + struct.pack('>I', len(chunks)) + chunks)


def decode(exe, source, expected=0, prefer=False):
    target = source.parent / 'output é.f32'
    before = source.read_bytes() if source.exists() else None
    args = [exe, source, target] + (['--prefer-external'] if prefer else [])
    result = subprocess.run(args, capture_output=True, timeout=20)
    check(result.returncode == expected,
          f'{source.name}: exit {result.returncode}, expected {expected}, {result.stderr[:160]!r}')
    check((source.read_bytes() if source.exists() else None) == before, f'{source.name}: source modified')
    if expected:
        check(not target.exists(), f'{source.name}: failed decode left output')
        return
    pcm = array.array('f', target.read_bytes())
    target.unlink()
    check(len(pcm) > 0 and len(pcm) % 2 == 0 and all(math.isfinite(x) for x in pcm),
          f'{source.name}: invalid stereo PCM')
    return pcm


def aligned(pcm, source, positions, name):
    check(len(pcm) == len(source), f'{name}: expected {len(source)//2} frames, got {len(pcm)//2}')
    for start, channel in positions:
        clip = source[2 * start + channel:2 * (start + 417):2]
        observed = pcm[2 * start + channel:2 * (start + 417):2]
        # Check correlation at the exact intended frame. A delayed or swapped burst fails.
        dot = sum(a * b for a, b in zip(clip, observed))
        norm = math.sqrt(sum(x * x for x in clip) * sum(y * y for y in observed))
        check(norm > 0 and dot / norm > .4, f'{name}: misplaced marker at {start}, channel {channel}')


def basics(exe, root):
    source = root / 'Écho 汉字 01.WAV'
    for length in (1, 23, 479, 4095, 4096, 4097, 48001):
        samples = array.array('h', ((i * 193) % 65536 - 32768 for i in range(2 * length)))
        wav(source, RATE, 2, samples)
        pcm = decode(exe, source)
        check(len(pcm) == len(samples) and all(f == s / 32768 for s, f in zip(samples, pcm)),
              f'PCM16 differs at length {length}')
    print('PASS Unicode WAV, signed PCM, exact stereo frames across read boundaries')
    other = root / 'sample.aiff'
    aiff(other, samples)
    check(decode(exe, other) == pcm, 'AIFF byte order or scale changed')
    disguised = root / 'content.mp3'
    disguised.write_bytes(other.read_bytes())
    check(decode(exe, disguised) == pcm, 'decoder trusted the suffix over the AIFF header')
    print('PASS AIFF, content detection with misleading suffix')
    for rate in (8000, 16000, 22050, 32000, 44100, RATE, 88200, 96000, 192000, 384000):
        n = rate + 37
        samples = array.array('h', [0]) * n
        center = rate // 2
        samples[center] = 16384
        wav(source, rate, 1, samples)
        pcm = decode(exe, source)
        check(len(pcm) == 2 * ((n * RATE + rate // 2) // rate), f'{rate}: incorrect rounded duration')
        check(pcm[::2] == pcm[1::2], f'{rate}: mono did not reach both channels')
        check(pcm[RATE] > 0 and pcm.index(max(pcm)) == RATE, f'{rate}: impulse moved')
    # Above the target Nyquist frequency, a naive decimator aliases this into DC.
    wav(source, 96000, 1, array.array('h', [16384, -16384]) * 10000)
    check(max(map(abs, decode(exe, source)[512:-512])) < .001, 'downsampler aliases alternating samples')
    print('PASS mono conversion, exact resampled duration, aligned impulses at 10 rates, alias rejection')
    for original in (source, other):
        damaged = root / ('partial' + original.suffix)
        damaged.write_bytes(original.read_bytes()[:-2])
        decode(exe, damaged, 8)
    fp = root / 'float.wav'
    for value in (math.nan, math.inf, -math.inf, 33.0, .5):
        fp.write_bytes(struct.pack('<4sI4s4sIHHIIHH4sIff', b'RIFF', 44, b'WAVE', b'fmt ', 16,
                                   3, 2, RATE, RATE * 8, 8, 32, b'data', 8, value, -.125))
        if value == .5:
            check(list(decode(exe, fp)) == [.5, -.125], 'float PCM changed')
        else:
            decode(exe, fp, 8)
    print('PASS float WAV, infinities, NaN and extreme samples')
    broken = root / 'broken.ogg'
    for data in (b'', b'OggS' + bytes(63)):
        broken.write_bytes(data)
        decode(exe, broken, 8)
    decode(exe, root / 'absent.wav', 10)
    target = root / 'output é.f32'
    target.write_bytes(b'keep')
    result = subprocess.run([exe, source, target], capture_output=True, timeout=20)
    check(result.returncode == 5 and target.read_bytes() == b'keep', 'existing output was replaced')
    target.unlink()
    for header in (b'\x00\x00\x00\x18ftypisom', b'\x1a\x45\xdf\xa3' + bytes(8)):
        broken.write_bytes(header)
        decode(exe, broken, 9, prefer=True)
    print('PASS missing, empty and truncated inputs, failed output cleanup, no overwrite, external preference')


def compressed(exe, root, ffmpeg, required):
    if not ffmpeg:
        check(not required, 'FFmpeg required but missing')
        print('SKIP optional encoded fixtures. FFmpeg unavailable or disabled.')
        return
    available = subprocess.check_output([ffmpeg, '-hide_banner', '-encoders'], timeout=20).decode(errors='replace')
    encoders = {line.split()[1] for line in available.splitlines() if line.startswith(' A') and len(line.split()) >= 2}
    for ext, codec in [('flac', 'flac'), ('mp3', 'libmp3lame'), ('ogg', 'libvorbis'), ('opus', 'libopus')]:
        if codec not in encoders:
            check(not required, f'{codec} encoder required but missing')
            print(f'SKIP {codec}, encoder unavailable')
            continue
        file = root / ('marker.' + ext)
        for length in (479, 96000):
            samples, positions = markers(length)
            original = root / 'markers.wav'
            wav(original, RATE, 2, samples)
            subprocess.run([ffmpeg, '-nostdin', '-loglevel', 'error', '-y', '-protocol_whitelist', 'file,pipe',
                            '-i', original, '-c:a', codec, file], check=True, timeout=20)
            pcm = decode(exe, file, prefer=True)
            aligned(pcm, samples, positions, file.name)
            if ext == 'flac':
                check(all(x == y / 32768 for x, y in zip(pcm, samples)), 'lossless FLAC changed samples')
        encoded = file.read_bytes()
        damaged = root / ('partial.' + ext)
        # Keep format metadata (including any leading FLAC padding). Cut the
        # encoded tail after the decoder has obtained the advertised length.
        damaged.write_bytes(encoded[:-96])
        decode(exe, damaged, 8)
        if ext in ('opus', 'ogg'):
            damaged.write_bytes(encoded[:-1] + bytes([encoded[-1] ^ 1]))
            decode(exe, damaged, 8)
            damaged.write_bytes(encoded + b'\x00')
            decode(exe, damaged, 8)
        print(f'PASS {codec} 479 and 96000 frames, exact-position markers and corruption cleanup')
        if ext != 'opus':
            # Start from the 2-second reference. The second conversion must
            # align both mono copies even when the file's native rate differs.
            subprocess.run([ffmpeg, '-nostdin', '-loglevel', 'error', '-y', '-protocol_whitelist', 'file,pipe',
                            '-i', original, '-ar', '44100', '-ac', '1', '-c:a', codec, file],
                           check=True, timeout=20)
            pcm = decode(exe, file)
            check(pcm[::2] == pcm[1::2], f'{codec}: mono channels differ')
            aligned(pcm, samples, positions, file.name)
            print(f'PASS {codec} 44.1 kHz mono to aligned stereo')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('codec', type=Path)
    flags = parser.add_mutually_exclusive_group()
    flags.add_argument('--no-ffmpeg', action='store_true')
    flags.add_argument('--require-ffmpeg', action='store_true')
    args = parser.parse_args()
    codec_path = args.codec.resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix='relay-codec-') as tmp:
        basics(codec_path, Path(tmp))
        compressed(codec_path, Path(tmp), None if args.no_ffmpeg else shutil.which('ffmpeg'), args.require_ffmpeg)
