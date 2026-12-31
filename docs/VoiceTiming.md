# Voice timing and short attacks

**Read the voice picker as a comparison with Clean.** At the default settings, Giant and Velvet take about 24 ms to produce a detectable response in the slower of two synthetic tests. The fastest voices start within 10 samples, about 0.21 ms. A reading of zero means the first changed sample fell on the input marker. Microphone, host buffers, device, game, network and receiver delays still apply.

## Reproduce the profiles

From the repository root in Windows PowerShell with Visual Studio C++ x64 Build Tools and a Windows SDK installed, run

```powershell
& .\native\tests\VoiceTiming.ps1
```

The [script](../native/tests/VoiceTiming.ps1) builds the production [mixer](../native/Mixer.cpp), streaming support and two synthetic tests with x64 MSVC, optimization enabled and precise floating point. It opens no microphone, audio output, Voicemeeter session or network connection. Results go to `native/out/Test/VoiceTiming/`. Read `profiles.csv` for the underlying numbers, `quality.txt` for short attack and Tone regressions, and `timing.txt` for the run summary. A signal assertion or missed timing target fails the command. The optional `-Blocks` parameter accepts multiples of four from 1,024 to 65,536 per voice. Use the default 8,192 for comparison with the table.

## Reference run at 48 kHz and 512 frames

The [harness](../native/tests/VoiceTiming.cpp) processes 16 simultaneous resident loops on every measured block, with distinct lengths, headphone positions, monitor sends and ducking. The left mic channel supplies synthetic speech-like tones. The monitor receives pads, with mic listening off. Each voice uses full amount, zero extra pitch, neutral Tone and Room, and the default rack. The guard is in the signal path.

Quiet and background show p95 added onset in frames. The picker uses the larger of those two figures divided by 48 for milliseconds. Worst is the largest observed onset in frames across both conditions. The last three columns measure time spent processing one whole mixer block in microseconds.

| ID | Voice | Quiet p95 | Background p95 | p95 ms | Worst | p99 µs | p99.9 µs | Max µs |
|---:|:---|---:|---:|---:|---:|---:|---:|---:|
| 0 | Clean | 0 | 0 | 0.000 | 0 | 149.2 | 282.8 | 411.3 |
| 1 | Dispatch | 0 | 0 | 0.000 | 0 | 177.7 | 284.3 | 421.3 |
| 2 | Intercom | 0 | 0 | 0.000 | 0 | 169.4 | 267.5 | 395.7 |
| 3 | Broadcast | 0 | 0 | 0.000 | 0 | 184.3 | 316.9 | 366.9 |
| 4 | Automaton | 1 | 1 | 0.021 | 4 | 195.2 | 328.1 | 703.0 |
| 5 | Broken link | 8 | 8 | 0.167 | 9 | 171.2 | 228.0 | 264.3 |
| 6 | Underwater | 1 | 1 | 0.021 | 1 | 177.2 | 229.5 | 373.2 |
| 7 | Giant | 719 | 1168 | 24.333 | 1200 | 175.3 | 278.0 | 384.7 |
| 8 | Tiny | 736 | 957 | 19.938 | 988 | 242.6 | 428.8 | 546.1 |
| 9 | Choir | 699 | 720 | 15.000 | 720 | 219.0 | 408.0 | 513.1 |
| 10 | Phantom | 0 | 0 | 0.000 | 0 | 195.1 | 326.5 | 528.4 |
| 11 | Velvet | 719 | 1167 | 24.313 | 1201 | 216.4 | 458.4 | 631.1 |
| 12 | Arcade | 678 | 882 | 18.375 | 921 | 215.6 | 343.8 | 479.1 |
| 13 | Clone | 0 | 0 | 0.000 | 0 | 168.2 | 231.8 | 585.4 |
| 14 | Helix | 0 | 0 | 0.000 | 0 | 173.5 | 209.0 | 368.4 |
| 15 | Cathedral | 0 | 0 | 0.000 | 0 | 188.7 | 330.8 | 506.4 |
| 16 | Submarine | 1 | 1 | 0.021 | 1 | 201.7 | 363.1 | 415.4 |
| 17 | Tremolo | 0 | 0 | 0.000 | 0 | 228.4 | 428.2 | 631.4 |
| 18 | Tunnel | 0 | 0 | 0.000 | 0 | 176.2 | 277.7 | 432.1 |
| 19 | Pixel | 10 | 10 | 0.208 | 10 | 171.7 | 232.1 | 475.1 |
| 20 | Echo | 0 | 0 | 0.000 | 0 | 180.0 | 224.6 | 496.8 |

Three full runs gave identical onset and pad results across all 21 profiles. No call missed a 10,666.67 µs block deadline in 516,096 timed calls. The table shows the first run. In the second run, the largest p99 was 199.9 µs and the largest p99.9 was 401.9 µs. A single Velvet block reached 8,095.3 µs. In the third run those figures were 231.5, 392.6 and 778.7 µs. Wall time varies with scheduling and other workloads, so repeat the test on the target machine and check the maximum along with the percentiles.

## What the tests measure

- **Onset.** Each preset gets 128 markers after silence and 128 against a continuous two-tone background. A four-tone marker starts at a different in-block offset after 1–37 warm-up blocks. A matched background-only pass removes the effect of the existing signal. Averaging the live bus pair removes the opposite-polarity pads, including their ducking. A response starts with a difference of at least 0.001 full scale, with at least six samples at that level in the next 24 including the first. Each trial subtracts the matching Clean onset, which must be zero. The test rejects early responses, missing markers and nonfinite differences. It counts first onset, leaving intentional echo repeats out of the measurement.
- **Block cost.** Each of four starting phases warms up for 64 calls and measures 2,048 calls by default. A steady clock wraps only `Mixer::process`. The inputs, marker positions and nearest-rank percentiles are deterministic. The test limits p99 to 20% and p99.9 to 35% of a block period, with zero periods missed. Default pitch or harmony profiles 7, 8, 9, 11 and 12 must meet 35 ms p95. Every other profile must meet 5 ms even for its worst marker.
- **Independent pads.** A separate pass disables ducking and uses unity headphone gain. It checks the full A1 stereo sum exactly and the B1 side signal within 0.000001 full scale, starting on frame zero of the trigger block. Two voice changes occur during playback. This checks processing after the trigger reaches the mixer. Key dispatch, loading, remote control and captured B1 latency need separate tests.
- **Worker loss.** A synthetic queue first proves that a valid reply reaches the live mix. Next it injects a previous-generation packet and a late reply from the current generation, then withholds further replies. The mixer must reject stale samples, pause after missed deadlines and emit only the expected pad mix with voice lock on. The test repeats with the link absent. A final trial enables the optional radio substitute and checks that it arrives after the configured delay without moving the pads. This exercises both [voice settings](Voices.md) without a worker process or GPU. Real worker termination, GPU contention, end-to-end live latency and extended soak tests remain separate.

## Short attacks and Tone

A downward pitch splice could skip an entire 4 ms burst after a quiet gap. At 48 kHz, the old code lost 21 of 128 bursts on Giant, 8 of 128 on Velvet and 59 of 128 on Giant with pitch at −12. The [voice processor](../native/dsp/Voice.h) now anchors the downward pitch reader after 40 ms at or below −80 dBFS, placing the returning attack inside a grain. The same change applies at startup. Continuous background above the threshold keeps the normal pitch cycle, which explains the larger background onset for these voices.

The [regression suite](../native/tests/VoiceTimingQuality.cpp) exercised 3,456 synthetic attacks across 44.1, 48 and 96 kHz. It covered the five default pitch or harmony voices, two extreme pitch adjustments, and Giant and Velvet after a previous phrase and low-level dither. All bursts produced a peak above 0.01 full scale and began within 35 ms. The existing [pitch tests](../native/dsp/voice_test.cpp) measured up to 1.867 cents of error over 135 pure-tone comparisons.

Choir also discarded the Tone adjustment when constructing its delayed lead. Tone now shapes that lead without feeding the direct input around its delay. The neutral setting preserves the original lead. The difference between minimum and maximum Tone previously measured zero on Choir. Across all 20 effects and three rates, the smallest RMS difference now exceeds 0.0296 full scale on the fixture.

These tests cover repeatable signal changes. They cannot establish listener preference, speech intelligibility in noise, or delays for arbitrary pitch, custom racks or neural profiles.

## Comparing live pitch readers

A synthetic 0.9.5 trial compared 17 settings with 6,144 measured blocks each at 48 kHz and 512 frames, with no full-period misses. Values below give the 95th percentile time to receive half the energy of a two-millisecond attack. Vowel error is the median absolute error over generated sustained vowels.

| Reader | −4 semitones | +5 semitones | Vowel error, down / up |
|---|---:|---:|---:|
| Relay | 15.31 ms | 18.04 ms | 0.178 / 0.184 cents |
| Rubber Band short | 50.46 ms | 52.12 ms | 0.002 / 0.020 cents |
| Signalsmith default | 120.06 ms | 120.15 ms | 0.700 / 0.657 cents |

Relay keeps its current live reader for short attacks. Rubber Band held steadier pitches. Signalsmith preserved high-band burst energy more closely. The comparison used separate experimental builds and synthetic mono samples. It leaves listener preferences, real consonants and end-to-end delay open. Neither comparison library ships in Relay.
