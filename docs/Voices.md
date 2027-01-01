# Voice studio and local timbre learning

Relay has Clean, 20 fixed DSP effects, three learned colors, one active personal timbre and a [customizable voice rack](Rack.md). The live path runs on the CPU. The optional CUDA provider is available for offline comparisons in Voice lab. Voice processing affects your selected microphone. The soundboard mixes afterwards, so a radio effect leaves clips intact.

## Hold a voice button

Open **Voice studio → Hold voice buttons**. Turn it on to make the non-Clean favorites and voice bank momentary. Choose your mic channel and enable output separately. Hold **Dispatch** with the left mouse button, or focus it and hold Space or Enter. Release to restore the previous voice. An active newer hold still has priority.

Closing the studio releases a studio hold. Leaving the window, losing capture or keyboard focus, disarming or losing the route also ends the relevant hold. **Clean** removes all voice effects. Releasing an old hold cannot undo Clean. Saved user presets remain explicit selections. Turn the switch off for the default click-to-select behavior. It starts off after an upgrade.

## Try your voice before going live

**Leave calls first.** Disarming Relay stops its live additions. Potato can still send the original B1 mix to applications. Keep other sources off B1, use headphones at low volume and confirm that A1 or the Windows monitor is private. Direct monitoring can cause a second copy of your own voice.

1. Connect the route and confirm your microphone channel in **Audio setup**. Leave output disarmed. Finish or discard other recordings and previews and turn off replay.
2. Open **Voice studio → Try my voice**. Pick a voice such as Dispatch. Choose **Record 3 seconds** once and speak a short phrase. Nothing plays automatically.
3. Use **Hear Clean** and **Hear voice** to compare in headphones. Choose **Stop preview** before switching. Change the voice to reuse the same phrase. This leaves your live selection alone. My timbre requires a working personal profile.
4. Choose **Discard take** to try again. Closing the panel, hiding the app, muting, losing the route or reaching 90 seconds from the recording request discards the phrase. Enabling output stays blocked while the temporary session is active.

The comparison uses the current controls and the enabled rack on the changed version. Both versions use a common integrated loudness target of at most −23 LUFS, limited by a +12 dB gain cap and −2 dBTP headroom for each. Silence or a reading below −65 LUFS stops the comparison. A short render can cut off echo tails. This offline CPU render excludes the live worker delay, Potato master, receiver, game and chat processing. Use [Mix check](Receiver.md) for a separate receiver test.

The app creates no pad, audio file or voice profile. A separate three-second tap keeps speech out of recording and replay history. The engine shares temporary samples through a current-user-only Windows memory mapping and clears that mapping on release. The native capture storage is scrubbed and can stay allocated for reuse until disconnect. Ordinary process memory can be paged by Windows. The app makes no secure-erasure guarantee for the operating system.

**Listen** monitors the live mic and needs an active output and a selected channel. It switches off on disarm. The separate pad monitor control can stay enabled.

Developers can run [PhraseTests.ps1](../tests/PhraseTests.ps1) after building the native helpers. The [native fixture](../tests/PhraseTests.cpp) compares individual samples at 44.1, 48 and 96 kHz. The [desktop fixture](../tests/PhraseTests.cs) uses a private simulator to exercise capture, comparison, command rejection, cleanup and four interface languages. These checks use generated signals without opening hardware.

## Hear a scene with your phrase

1. Save a [scene](Scenes.md). Try making it four seconds long. Start a loop at 0 ms, add a Dispatch voice cue at 300 ms, then add a second sound at 900 ms. Enable **Hold to run** and set a short **Release sound**.
2. Leave any call, select a private headphone monitor, connect and leave output off. Potato can still pass your original mic to B1. In **Voice studio → Try my voice**, record one phrase. **Scene mix** appears when you have a saved scene and a temporary take.
3. Pick the scene. The map shows the first three seconds. Upper marks indicate voice cues, lower marks show sound starts or stops, and the vertical line shows the end or release. Hover for names and times. **Release at** sets the simulated key-up on a held scene. Try moving it across the second cue. A release before that cue skips it.
4. Choose **Hear scene**. The mix starts with Clean unless you enable **Start with selected voice**, which uses the choice on the Voice tab. A scene voice temporarily takes precedence. The release ends held cues, restores the starting voice and can play one closing sound. **Stop preview** also cancels a render in progress. **Discard take** closes the temporary session.

This preview folds the two broadcast channels to mono in headphones. It uses saved edits, sends, loops, groups, ducking and the output limiter. A monitor-only pad is absent. The preview can lower the whole mix to limit loudness and peaks. A picked sound follows the next rehearsal choice without advancing it. The preview skips screen prompts and leaves live controls and usage history alone.

The isolated renderer uses 48 kHz audio and 1 ms blocks. Cues land on their specified millisecond, including odd values. Each distinct voice is prepared from the complete phrase, then switched at cue time. Live processing starts with its own buffers and can sound different at transitions. This estimate excludes actual key timing, worker delays, stereo placement, mixer master settings and call processing. For a live measurement, see [Mix check](Receiver.md).

Very dense scenes can exceed available playheads. Shorten a loop or remove a cue. Preparation stops after 20 seconds. The original 90-second phrase lifetime still applies. No new audio file, recording or transformed sound cache is needed. The [desktop trial](../tests/SceneAuditionTests.cs), [stream checks](../tests/SceneAuditionTests.py) and [edit comparisons](../tests/MediaPrefixTests.cs) use generated inputs.

## Recover after a paused voice

If a learned voice stops responding, **Voice lock** silences speech while Relay still controls the route. Pads can keep playing. For total silence, mute at your hardware or the mixer master. A disconnected Potato insert can pass the original microphone.

1. Leave the call or mute in the receiving app. Keep the existing Relay route connected.
2. Select the learned voice again. Moving a slider or pressing **Stop** leaves the voice paused. **Clean** deliberately restores your original voice.
3. If the selection fails, keep the call muted. Give the computer a moment, then select the voice again. You can also choose a direct effect such as **Dispatch**.
4. Stop the pads and speak a fresh phrase. Check that you hear the changed speech in headphones before returning to the call. For a [Mix check](Receiver.md), first leave the call, stop streaming and close other apps using B1.

In 0.9.4, Relay asks a paused converter to respond before accepting a retry. If the converter has exited, selecting a learned voice starts a replacement. A late reply cannot unpause speech on its own. The converter can answer before the new sound is ready, so allow a brief silence as Relay discards old audio and fills the new voice's buffers. See [how the engine handles a retry](Engine.md#live-worker-readiness-in-094).

If you're upgrading from 0.6.1, update before retrying a paused voice. That version could replay earlier input from a pre-voice delay. Version 0.6.2 cleared this history and restarted fallback pitch processing with fresh input.

## Start with a voice

For a private recording test first, open [Listen as caller](Caller.md) on any pad. Choose a voice, render it and compare it with the original on your headphone monitor while live output is disarmed.

1. In a private test session, connect the route, choose the correct microphone channel and enable the live send. **Enabling live output can make you audible to any app using B1.**
2. Open **Voice studio**. Choose **Dispatch** for a fast radio effect, **Giant** for a deeper pitch, or **Ember** for a warmer learned color.
3. Adjust **Amount**, **Pitch**, **Tone** and **Room**. Start at 100%, 0 semitones, 50% tone and 50% room. Save the settings as a preset. **Clean** removes processing. Stopping sounds does not remove a voice.
4. For a privacy mute, use the hardware microphone mute or Voicemeeter's B1 master mute. Stopping the audio host can restore the original dry microphone.

**Amount** blends a DSP effect or scales the learned spectral adjustment. For a pitched voice it also scales the pitch change. **Pitch** adds up to 12 semitones up or down. Total DSP shift is bounded to −16 to +17 semitones. **Tone** changes spectral balance and some modulation rates. **Room** changes reflections, modulation or smoothing according to the effect. Amount zero on a neural voice still has the model's buffering delay. Select Clean for the direct path.

## How quickly a voice starts

Check the delay under a preset before selecting it. Relay shows the higher p95 onset from two [synthetic default-preset tests](VoiceTiming.md) at 48 kHz and 512 frames. These figures exclude audio drivers, custom rack settings and network delay. A pitch change or even a different input can move the onset. The neural worker has separate buffering. To measure a complete path, use the [Listening test](Listening.md).

**Short words after a pause.** Automaton, Submarine and Tremolo keep the filtered start of a phrase at neutral modulation gain for 6 ms and blend back to their normal modulation over 4 ms. This applies at startup and after 40 ms at or below −60 dBFS. The oscillator keeps running. The effect is gentler on the first consonant.

The picker checks when the first samples change. **Listening test → Measure offline** also checks when the response stays strong enough for three consecutive 1 ms windows. These can differ considerably when a voice fades in and out. In 100 generated attacks at 48 kHz, Automaton's sustained onset improved from 12.91 ms p95 in 0.6.2 to 0.97 ms. Its picker still reads **<1 ms**. The same [attack check](../tests/ListeningTests.cs) measured 2.54 ms for Submarine and 0.31 ms for Tremolo.

**Lowering a neural voice.** The live pitch reader now uses the same restart point as the preview after 40 ms at or below −80 dBFS. In a 48 kHz / 512-frame simulation at −12 semitones, each neural voice previously lost 54 of 128 brief attacks. The updated [CPU model and packet test](../native/tests/VoiceTimingQuality.cpp) preserved all 128 on each voice, with p95 onset between 50.23 and 51.98 ms. The test uses a synthetic personal profile and supplies worker replies on time. Background noise above the threshold keeps the normal pitch cycle running.

**Worker reserve** shows the scheduled neural delay. With pitch active, Voice studio and Voice lab warn if that reserve plus a 35 ms pitch allowance could exceed 80 ms. For a closer estimate, run **Measure offline** with the chosen settings. It adds the measured offline p95 to the reserve and marks estimates above 80 ms **Delayed**. Try zero extra pitch or a direct DSP voice if timing matters. These estimates exclude microphone and chat latency.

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
| 25 | Rack only | Your reordered microphone processors without an additional character voice |

Open **Voice studio → Voice rack** to arrange 15 processors, audition a draft on a recording, or save and share a rack. **Rack only** always uses the applied rack. **Use with other voices** adds it to voices 1–24. The rack has its own controls. Amount, Pitch, Tone and Room adjust the character voice only. See [Voice rack](Rack.md) for private preview and live editing.

The name Clone means chorus doubling. No identity-cloning model or celebrity voices are included. The pitch shifter splices overlapping delayed copies using a short phase search. Extreme settings can sound grainy. The neural colors change the spectral envelope of your voice while preserving timing and articulation. They cannot reproduce a different speaker's exact performance. [VST3 effects](Vst.md) are available separately for offline pad rendering.

## Compare a recording in Voice lab

1. Open **Voice studio → Voice lab**. Choose a recorded pad between 0.4 and 60 seconds. If the library has more than eight eligible pads, search by name or board. The list shows up to 100 matches. The trimmed source before speed changes must fit 90 seconds.
2. Select **Ember**, **Glass**, **Hollow** or **My timbre**. Start with Amount 100%, Pitch +3 semitones, Tone 50% and Room 50%. Enable **Pitch-guided studio** to adjust the vowel envelope separately. Try Formant shift 0 and then +2 semitones.
3. Choose **Render** to rehearse the live effects on the recording. **Clean** plays the source. **Pitch** adds just the fast pitch effect. **Timbre** uses the selected voice and includes your applied [Voice rack](Rack.md) when **Use with other voices** is on. The first two samples always skip the rack. With zero pitch shift they sound the same.
4. Connect your private monitor and use the three headphone buttons. On Potato these audition on A1. Check that your own routing keeps A1 private. **Blind test** shuffles the labels and hides the waveforms. **Reveal voices** identifies the clips in the order you heard them. **Save timbre pad** stores the converted version on the source board with fresh trigger settings.
5. **Save setup** remembers the controls, studio switch and loss policy for this model. **Load setup** restores them in the lab. Personal presets are keyed by the SHA-256 digest of the active profile. They remain independent when you switch profiles. Regular Voice studio presets still store the four original controls.
6. To use the voice live, confirm the microphone channel and enable the live route on the desktop, then choose **Apply live** and confirm. This applies the selected voice, controls and loss policy. It keeps your current rack settings. Voice lab never arms a route. Existing microphone and soundboard activity can continue while the panel is open.

The comparison uses a 48 kHz mono recording. Relay matches loudness across the three samples, aiming at −23 LUFS with a +12 dB boost cap and −2 dBFS sample-peak limit. A quiet source can lower this target. The result lets you compare the effect of the rack on the voice. Live levels, audio delay, other mixer processing and the receiving app can change what listeners hear. A saved pad ends at the recording boundary, so leave a little silence for a long echo.

Changing the applied rack clears the previous comparison. Render again to hear the change. If Relay reports an invalid rack, open **Voice rack** and apply a valid recipe or turn off **Use with other voices** before returning to the lab. The comparison and **Apply live** both wait for a valid choice.

### Keep the ending of a word

Try a recording that ends in a short “s” or “t”. When Pitch and Amount produce a pitch change, **Detailed pitch** appears. It starts off. Turn it on and render again to try the offline effect. Both **Pitch** and **Timbre** now use the detailed effect and skip the rack. This mode shifts the low harmonics, gradually reduces the shift through the middle frequencies and leaves frequencies over 4.6 kHz in place. It also accounts for the time the effect needs to start and finish. The saved timbre pad keeps the length of your clip.

![Detailed pitch and the three level-matched recordings in Voice lab](images/detailed-pitch.png)

For a live rehearsal, turn **Detailed pitch** off and render again. Changing the switch clears the previous comparison. The fast effect can lose a very short ending in a recording. Large downward shifts can sound less steady in detailed mode. Try both on your own voice. **Pitch-guided studio** controls the vowel adjustments independently.

**Apply live** always uses the fast effect and your current rack settings. The detailed switch lasts for the current comparison panel. Loading a setup opens a new panel in live preview mode. Saving a voice setup or exporting a profile keeps your voice controls. To keep the actual detailed sound, choose **Save timbre pad**.

The [guidance stage](../native/dsp/Guidance.h) estimates fundamental frequency from a short normalized autocorrelation of a reduced-rate analysis signal. It adjusts the spectral envelope with a pitch-dependent smoothing width, then reduces the learned effect on unvoiced passages. Formant shift controls the intended resonance movement in semitones relative to the original voice. The algorithm tries to counteract resonance changes caused by pitch shifting before applying your offset. Amount scales both changes. It does not identify individual vowels or track exact vocal-tract dimensions. Noisy, breathy or very high and low voices can confuse the estimate. Disable studio to compare the original fast spectral path.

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

## Portable personal models

**Export profile** saves just the trained projection. To carry its controls as well, choose **My timbre → Export package** inside Voice lab. Select the declaration that describes your recordings. Use your own voice as the source and a reference you own or have permission to use. Treat the package as private. It carries voice-derived information.

**Import package** opens a local `.relayvoice` file in a separate verification process. Review the exporter's declaration and profile fingerprint before accepting. A confirmed import replaces the active personal profile, loads the saved controls into Voice lab and starts the lab with Voice lock enabled. Export the existing profile first if you need it later. A profile change can take effect on the next live voice request. For predictable switching, import while disarmed, then select **My timbre** again.

The [v1 package format](../native/dsp/Package.h) accepts one fixed 5,956-byte record and an exact generated JSON manifest, with a total size cap of 12 KiB. It records the profile and record digests, declared origin and personal use, fixed network layout and operators, sample rates, hop sizes, context, pitch mode, memory estimate, fit statistics, a synthetic CPU timing measurement and five control values. It includes no recordings or file paths. The worker checks size, shape, finite bounded parameters, both digests and manifest consistency and performs a test render. Activation rechecks the digest that was reviewed before writing the active file atomically. The UI limits inspection to 15 seconds. The digest detects a changed file. It cannot authenticate the exporter or verify consent.

Relay accepts its fixed projection format only. It never unpacks a voice archive or loads plug-ins, scripts, pickle objects, raw model graphs or third-party checkpoints as voice packages.

## CPU and optional CUDA

**Test CPU** and **Test CUDA** run the same synthetic studio pipeline for the selected model. The display reports startup including warm-up, median and 99th-percentile processing time per 256 samples at 48 kHz. A hop spans about 5,333 µs. Passing the test cannot guarantee an audio deadline under a game workload.

**Use CUDA offline** applies only to the converted branch of the comparison. The [CUDA provider](../native/dsp/CudaColor.h) loads the installed NVIDIA driver from System32 on explicit request. It uses a fixed Relay [PTX](https://docs.nvidia.com/cuda/parallel-thread-execution/index.html) kernel through the [CUDA Driver API](https://docs.nvidia.com/cuda/cuda-driver-api/group__CUDA__EXEC.html). The device needs SM 7.5 or later and PTX 7.0 support. No compiler, CUDA toolkit, Python package or model download is needed at runtime.

Both dense layers run on the GPU. The CPU applies the same activation function between them in both modes. This keeps small rounding differences from turning into different pitch effects at the end of a word. Pitch tracking, FFT, envelope shaping, overlap-add and output matching stay on the CPU. The worker allocates tensors once, warms the model and checks 32 input vectors against the CPU reference before processing audio. Prediction error above 0.012 dB, a missing provider or an invalid result stops that render. Turn off the CUDA switch to retry on CPU. The live worker never initializes CUDA.

### Example GPU comparison

One Windows x64 run on a Ryzen 7 7800X3D and RTX 5070 Ti with driver 621.47 used 512 measured studio hops per model. The times below include CPU analysis and synthesis, plus device transfer for the GPU path. They exclude mixer scheduling and audio devices.

| Model | CPU median / p99 | CUDA median / p99 | Maximum prediction difference |
|---|---:|---:|---:|
| Ember | 28.3 / 125.4 µs | 54.1 / 148.0 µs | 0.000098 dB |
| Glass | 29.0 / 36.0 µs | 91.6 / 339.3 µs | 0.000117 dB |
| Hollow | 28.7 / 123.5 µs | 46.3 / 221.8 µs | 0.000128 dB |
| Trained synthetic pair | 28.2 / 53.7 µs | 46.3 / 163.0 µs | 0.000012 dB |

CUDA startup took 64–71 ms in this run and about 187 ms on a separate first launch. CPU startup took about 1 ms. The compact CPU network was faster on this machine. A GPU is optional for the entire app.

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
.\native\tests\VoiceTiming.ps1
.\native\tests\WorkerWake.ps1
.\tests\WorkerStall.ps1
.\native\dsp\test.ps1
.\native\dsp\test.ps1 -DirectX
.\tests\VoiceLabTests.ps1
.\tests\VoiceLabTests.ps1 -Cuda
```

The voice timing script runs the DSP and live neural attack checks in memory. It also measures all 21 direct paths with 16 simultaneous pads. For the sustained attack checks, build the release helpers first and run `.\tests\ListeningTests.ps1 -OfflineOnly`.

The [worker tests](Engine.md#build-and-isolate-a-test) use generated audio. WorkerWake checks that old replies leave the queue while the new voice fills its buffers and fresh audio plays in order. WorkerStall freezes a running test converter, checks that a late reply cannot release Voice lock and listens for the old signal after an explicit retry. These tests run without a microphone or a call.

The DSP script compiles fresh binaries and writes results under `build\voice`. Use `-Onnx` instead of `-DirectX` for the CPU-only graph check. [export_colors.py](../native/dsp/export_colors.py) rebuilds the exact [manifest](../native/dsp/colors.json) and ONNX reference graph from Colors.h. The graph is only used for parity testing. The checker verifies size and SHA-256 before invoking Windows ML. The live worker uses compiled CPU coefficients with no external model dependencies. The optional [training script](../native/dsp/fit_colors.py) needs NumPy. Running it rewrites Colors.h, so use a separate checkout when experimenting.

Build the main app first for the Voice lab suite. It writes results under `build\lab`. Omit `-Cuda` on PCs without a compatible NVIDIA device. The [native fixture](../tests/VoiceLabNative.py) checks corrupt packages, profile activation, the pitch-guided converter and optional CPU/GPU agreement. The [desktop fixture](../tests/VoiceLabTests.cs) exercises the offscreen WPF panel, blind comparison, saved setups, the private monitor and voice commands through a simulated host.

### Example local measurements

One release-mode run on Windows x64 with a Ryzen 7 7800X3D produced the following results. Scheduling and background load change timings. No measurements below establish real microphone delay or human preference.

- [DSP tests](../native/dsp/voice_test.cpp) exercised all 21 direct paths at 44.1/48/96 kHz. The largest error in 135 sustained pure-tone pitch comparisons was 1.917 cents. Clean preserved sample identity. Instrumented C++ allocations stayed at zero after construction. The slowest per-preset p99 for 512 samples was 186.4 µs for voice processing alone.
- [Neural tests](../native/dsp/neural_test.cpp) measured 26.7 µs median and 194.7 µs p99 at 48 kHz for a 256-frame single-process spectral hop. The timed worker runs had zero deadline misses in the tested scenarios. Worker exit, locked silence, aligned substitute, restart, stale-history reset and a trained profile were checked separately.
- [Profile tests](../native/dsp/profile_test.py) used two generated six-second signals at 48 and 44.1 kHz. Training took 87.9 ms and 76.3 ms in opposite directions, including process startup. Truncated and modified profiles, short or silent audio and duplicate source files were rejected. These are synthetic inputs.
- [ONNX parity](../native/dsp/color_check.cpp) compared 256 input vectors. Both Windows ML CPU and DirectXHighPerformance differed from the compiled model by at most 0.000013 dB. Median evaluation with bindings was 21.3 µs CPU and 1,122.9 µs DirectX. DirectXHighPerformance is an OS-selected device preference. This run does not establish CUDA performance or actual GPU operator placement. The CPU worker keeps the live graph independent of graphics workload.

See the [ONNX schema](https://github.com/onnx/onnx/blob/main/onnx/onnx.proto) for export field definitions and [Microsoft's device descriptions](https://learn.microsoft.com/en-us/uwp/api/windows.ai.machinelearning.learningmodeldevicekind) for provider selection.

The studio test measured a low-band spectral centroid of 654, 710 and 841 Hz for a synthesized vowel at −5, 0 and +5 semitones of formant shift. The RMS difference between generated unvoiced noise and processed audio fell from 0.00577 to 0.00142 with guidance. Across four models, CPU and CUDA final waveforms differed by at most 0.00000020 RMS on the comparison phrase. These checks cover known signals and cannot establish subjective voice quality.

### Research and compatibility

[LLVC](https://arxiv.org/abs/2311.00873) reports a compact any-to-one CPU model operating at 16 kHz. Testing that architecture here would also require continuous rate conversion and an authorized model. [RVC](https://github.com/RVC-Project/Retrieval-based-Voice-Conversion-WebUI) uses separate feature-extraction assets, model weights and optional retrieval indices. [Seed-VC](https://github.com/Plachtaa/seed-vc) documents additional checkpoint, context, diffusion and buffering requirements. The release includes none of those runtimes or weights. Relay's measured CPU and CUDA results describe its own spectral converter.
