# Voice studio and local timbre learning

Relay has Clean, 20 fixed DSP effects, three learned colors and one active personal timbre. All run on the CPU. Voice processing affects your selected microphone. The soundboard mixes afterwards, so a radio effect leaves clips intact.

## Start with a voice

For a private recording test first, open [Listen as caller](Caller.md) on any pad. Choose a voice, render it and compare it with the original on your headphone monitor while live output is disarmed.

1. In a private test session, connect the route, choose the correct microphone channel and enable the live send. **Enabling live output can make you audible to any app using B1.**
2. Open **Voice studio**. Choose **Dispatch** for a fast radio effect, **Giant** for a deeper pitch, or **Ember** for a warmer learned color.
3. Adjust **Amount**, **Pitch**, **Tone** and **Room**. Start at 100%, 0 semitones, 50% tone and 50% room. Save the settings as a preset. **Clean** removes processing. Stopping sounds does not remove a voice.
4. For a privacy mute, use the hardware microphone mute or Voicemeeter's B1 master mute. Stopping the audio host can restore the original dry microphone.

**Amount** blends a DSP effect or scales the learned spectral adjustment. For a pitched voice it also scales the pitch change. **Pitch** adds up to 12 semitones up or down. Total DSP shift is bounded to −16 to +17 semitones. **Tone** changes spectral balance and some modulation rates. **Room** changes reflections, modulation or smoothing according to the effect. Amount zero on a neural voice still has the model's buffering delay. Select Clean for the direct path.

## Voice bank

| IDs | Presets | Character |
|---|---|---|
| 0 | Clean | Unchanged by the voice rack |
| 1–3 | Dispatch, Intercom, Broadcast | Compressed radio, resonant PA speaker, presence with de-essing |
| 4–6 | Automaton, Broken link, Underwater | Ring modulation, simulated packet loss, moving dark chorus |
| 7–9 | Giant, Tiny, Choir | Lower voice, brighter higher voice, two added harmony lines |
| 10–12 | Phantom, Velvet, Arcade | Breath and ducked echoes, gentle lower shift, pitched game effect |
| 13–16 | Clone, Helix, Cathedral, Submarine | Doubling, swept comb filter, diffuse echoes, resonant band |
| 17–20 | Tremolo, Tunnel, Pixel, Echo | Amplitude modulation, early reflections, sample hold, repeating delay |
| 21–23 | Ember, Glass, Hollow | Learned warmth, forward brightness, separated resonances |
| 24 | My timbre | A personalized output layer trained locally on your pair of recordings |

The name Clone means chorus doubling. No identity-cloning model or celebrity voices are included. The pitch shifter splices overlapping delayed copies using a short phase search. Extreme settings can sound grainy. The neural colors change the spectral envelope of your voice while preserving timing and articulation. They cannot reproduce a different speaker's exact performance. A separate pitch adjustment is available. The live rack does not implement full RVC, independent formant tracking or a CUDA model backend. [VST3 effects](Vst.md) are available separately for offline pad rendering.

## Train My timbre

Use two local recordings between 3 and 120 seconds. Record the **same phrase** in both clips with little background sound, similar pacing and no music or effects. For example, record your usual voice, then speak the same lines in a character voice you invent. Use only material you own or have permission to use. A 15–30 second phrase with a mix of vowels, consonants and pauses is a useful starting point.

1. Choose **Voice studio → Train or import My timbre**. Use **Export profile** first if you want to keep a previous result.
2. Select your normal recording under **Source** and the desired sound under **Reference**.
3. Choose **Train locally**. The worker decodes both recordings in memory, matches vocal frames and learns a small spectral transformation. It writes the resulting profile only after validation.
4. Select **My timbre** in Voice studio. Reselect it after changing a profile. Start with neutral pitch and tone. If the result is too strong, reduce Amount. If harsh noise dominates, retrain with clean recordings.
5. Use **Export profile** to keep named variations. **Import profile** replaces the single active profile after validation. A saved control preset referencing My timbre uses whichever profile is currently active.

The decoder uses Windows Media Foundation. A mono PCM WAV file at 48 kHz is a reliable choice if a codec is unavailable. The trainer rejects clips with too little active audio, recordings outside the duration range, heavy clipping, the same input file twice and very different amounts of speech. It does not recognize words or guarantee that the two phrases match. The spectral fit score measures agreement on the training pair. It cannot certify speech quality.

The active file is `%LOCALAPPDATA%\Relay\Profiles\Active.rvcprofile`. An explicit `RELAY_DATA` environment variable moves the profile root to `%RELAY_DATA%\Profiles`. The 5,912-byte v1 file contains a learned 30 × 49 projection, lengths in samples, fit statistics, a version and a corruption checksum. It contains no recording, filename, executable program or network locator. Treat a personal profile as private voice-derived data. Training never uploads audio. Original recordings remain where you saved them.

### Terminal workflow

Run these in PowerShell from the folder containing `RelayNeural.exe`. The CLI replaces an existing output profile atomically without a prompt. Choose a new filename to preserve earlier work.

```powershell
.\RelayNeural.exe --train ".\normal.wav" ".\character.wav" ".\character.rvcprofile"
.\RelayNeural.exe --validate ".\character.rvcprofile"
.\RelayNeural.exe --activate ".\character.rvcprofile"
```

Exit 0 indicates success. A decode, validation or save failure reports the reason on standard error. These commands do not connect to Voicemeeter or arm a live send.

## How the neural path works

The bundled [training generator](../native/dsp/fit_colors.py) makes 12,288 synthetic vocal-tract spectra and holds out another 1,024. It uses no recordings or pretrained model. A 30-input, 48-hidden-unit tanh network predicts three sets of 30 spectral gains. The [runtime](../native/dsp/Model.h) uses fixed local coefficients from [Colors.h](../native/dsp/Colors.h) and four overlapping sine-windowed FFT frames. The original weights, generator, DSP and tests are covered by the repository's [MIT license](../LICENSE). Windows Media Foundation and optional Windows ML use system APIs.

[Personal training](../native/dsp/Train.h) keeps the shared encoder fixed. A monotone dynamic-time-warping pass matches frames after removing average color. A regularized least-squares fit learns a new output layer, with bounded gain and reduced adjustment for weak bands. This can learn frequency balance and vowel-dependent coloration. It will also learn some room and microphone coloration when the recordings differ. A single recording cannot separate those effects.

[RelayNeural](../native/dsp/worker.cpp) starts on demand in an isolated process. The audio thread exchanges fixed-size packets through [bounded queues](../native/dsp/Channel.h). A packet carries its stream generation, frame index and profile revision. A stale packet cannot replace current speech. The render path does not wait for inference. Three missed output deadlines within two seconds latch the loss policy until the voice is reselected. Voice lock silences missing speech. An explicitly unlocked engine request uses delayed radio DSP as a substitute. Neither can protect a disconnected host.

The spectral timeline uses 256-sample hops at 44.1/48 kHz and 512-sample hops at 96 kHz. Scheduled delay is `(5 + ceil(callback frames / hop)) × hop / rate` seconds, including three hops of analysis history and a playout reserve. Pitch shifting adds its own delay. This calculation excludes physical I/O, mixer overhead, receiver processing and network time.

| Test rate | Callback frames | Scheduled delay |
|---|---:|---:|
| 44.1 kHz | 256 | 34.83 ms |
| 48 kHz | 512 | 37.33 ms |
| 48 kHz | 2,048 | 69.33 ms |
| 96 kHz | 1,024 | 37.33 ms |

## Reproduce the offline tests

Run from the repository root with Windows x64, MSVC 2022 Build Tools, Windows SDK and Python 3. The normal tests use only the Python standard library. The optional parity check uses C++/WinRT and Windows ML. All audio inputs are generated, no device is opened and profile checks use a temporary isolated library.

```powershell
.\native\dsp\test.ps1
.\native\dsp\test.ps1 -DirectX
```

The script compiles fresh binaries and writes results under `build\voice`. Use `-Onnx` instead of `-DirectX` for the CPU-only graph check. [export_colors.py](../native/dsp/export_colors.py) rebuilds the exact [manifest](../native/dsp/colors.json) and ONNX reference graph from Colors.h. The graph is only used for parity testing. The checker verifies size and SHA-256 before invoking Windows ML. The live worker uses compiled CPU coefficients with no external model dependencies. The optional [training script](../native/dsp/fit_colors.py) needs NumPy. Running it rewrites Colors.h, so use a separate checkout when experimenting.

### Example local measurements

One release-mode run on Windows x64 with a Ryzen 7 7800X3D produced the following results. Scheduling and background load change timings. No measurements below establish real microphone delay or human preference.

- [DSP tests](../native/dsp/voice_test.cpp) exercised all 21 direct paths at 44.1/48/96 kHz. The largest error in 135 sustained pure-tone pitch comparisons was 1.917 cents. Clean preserved sample identity. Instrumented C++ allocations stayed at zero after construction. The slowest per-preset p99 for 512 samples was 186.4 µs for voice processing alone.
- [Neural tests](../native/dsp/neural_test.cpp) measured 26.7 µs median and 194.7 µs p99 at 48 kHz for a 256-frame single-process spectral hop. The timed worker runs had zero deadline misses in the tested scenarios. Worker exit, locked silence, aligned substitute, restart, stale-history reset and a trained profile were checked separately.
- [Profile tests](../native/dsp/profile_test.py) used two generated six-second signals at 48 and 44.1 kHz. Training took 87.9 ms and 76.3 ms in opposite directions, including process startup. Truncated and modified profiles, short or silent audio and duplicate source files were rejected. These are synthetic inputs.
- [ONNX parity](../native/dsp/color_check.cpp) compared 256 input vectors. Both Windows ML CPU and DirectXHighPerformance differed from the compiled model by at most 0.000013 dB. Median evaluation with bindings was 21.3 µs CPU and 1,122.9 µs DirectX. DirectXHighPerformance is an OS-selected device preference. This run does not establish CUDA performance or actual GPU operator placement. The CPU worker keeps the live graph independent of graphics workload.

See the [ONNX schema](https://github.com/onnx/onnx/blob/main/onnx/onnx.proto) for export field definitions and [Microsoft's device descriptions](https://learn.microsoft.com/en-us/uwp/api/windows.ai.machinelearning.learningmodeldevicekind) for provider selection.
