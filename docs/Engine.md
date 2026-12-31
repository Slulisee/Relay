# Relay native audio engine

## Voice worker and saved profiles

The controller passes the current library root to the audio host, trainer and offline renders. Saved timbres use a bounded, versioned record with a profile digest. The [store](../desktop/VoiceLab/TimbreLibrary.cs) validates dimensions, values, checksum, record length and identity before use. It stages a replacement, checks the active profile and any backup used for permission again, then replaces the active file. An offline preview renders against its own temporary profile folder. The controller checks the audio session, arm generation and pending voice request before a live change.

### Live worker readiness in 0.9.4

Ship `RelayEngine.exe` and `RelayNeural.exe` from the same build. The [shared memory layout](../native/dsp/Channel.h) now uses version `0x524E0004`. The desktop pipe commands and `STATUS` field positions stay unchanged. The `VSTAGE` ticket identifies a voice selection. A separate internal counter, `request`, identifies each request for a reply from the [conversion thread](../native/dsp/worker.cpp).

The [engine](../native/dsp/Neural.h) starts the live worker on demand. Only the live `--relay-worker` launch uses [DETACHED_PROCESS](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags) to avoid inheriting the parent's console. The worker watches the parent process, requests Windows multimedia scheduling and uses shared memory and two [auto-reset events](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-createeventw). The engine signals `.wake` for the worker. The worker writes `acknowledged` and signals `.ready` for the engine.

| State at an explicit neural selection | What the preparation thread does |
|---|---|
| First launch or confirmed process exit | Retire the previous generation on exit. Start one worker and [wait for its reply or process exit](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-waitformultipleobjects) with a 2,000 ms timeout. The wait begins after [CreateProcessW](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-createprocessw) returns. A startup timeout requests shutdown. |
| Warm, unpaused worker with a recent heartbeat | Reuse the process without waiting for a new reply. |
| Warm worker paused after three misses, or heartbeat older than 1,500 ms | Send a new request to the same worker. Allow 75 ms for its matching reply. A late reply to an earlier request cannot clear this pause. A timeout leaves the worker paused for a later explicit retry. |

The timeouts cover only the wait for a reply. Command time also includes scheduling and any profile checks or process creation. The device callback never waits for the worker, loads profiles or runs the [phone listener](Remote.md#phone-transport).

**What a reply proves.** A matching acknowledgement means the conversion thread answered. A successful `VCOMMIT` queues the selection. Audio still has to fill the reserve, reach the mixer and pass through the receiving device. Check the [actual mix](Voices.md#recover-after-a-paused-voice) before relying on the voice.

When three output deadlines are missed within two seconds, the audio client stops sending new packets for that voice. Relay does not launch a replacement in the background. Once a process exit is confirmed, the engine retires that generation even if the client has yet to count three misses. On a fresh selection, the [mixer](../native/Mixer.cpp) resets the paused or retired voice and its rack, including when the ID is unchanged.

While the new voice fills its reserve, the client discards old generations from the front of the 16-slot output queue. It stops at the first new reply and keeps it for its scheduled hop. At 48 kHz with 2,048-frame callbacks, ten old replies can otherwise leave only six slots for eight new replies. The client checks at most 16 slots per hop and counts no misses during this initial fill. See the [synthetic worker comparison](Testing.md#092-phone-and-timbre-checks) for earlier scheduling tests.

## Global Stop and Mute

When enabled, two keyboard shortcuts use [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) with a null window and repeat suppression. Windows delivers [WM_HOTKEY](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-hotkey) to the [registration thread](../desktop/EmergencyKeys.cs). The thread sleeps between messages and checks the registered ID and chord. It has no ordinary keyboard hook. [The controller](../desktop/EmergencyControl.cs) submits a cut on the emergency connection. WPF cancels ownership and delayed work, then sends the matching release behind old requests on the ordinary connection.

The [native control thread](../native/Commands.cpp) handles `CUT ticket 0` for Stop and `CUT ticket 1` for Mute. A positive integer ticket holds off PLAY, PLAYPADS, CLOCK, SOLO, PHRASE PLAY, arm and unmute until `CUTEND ticket` on the normal queue. This closes the race where an older start arrives after Stop. A stale release has no effect. If a client lost the reply, a new cut followed by its own release supersedes the old ticket. Releasing a ticket never unmutes or arms. The existing STOP and MUTE commands remain available.

The worker never sends an unmute. The desktop accepts it only on a fresh press after a confirmed muted status, while the binding and engine still match and the request is at most 250 ms old. A disabled window, editing a text field in Relay, assigning a shortcut or working in Clip Studio suppresses the worker. Other controls use their normal input paths.

## Live pad deadlines

The desktop and engine since 0.9.5 use the same local [performance counter](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps). The deadline is the press time plus the configured talk lead-in and a 250 ms allowance. This is a cutoff for starting a cue, not a promise about device latency. Private previews and [audio clock](#audio-clock) plans keep their own timing.

The desktop appends the absolute counter tick to a full live PLAY or PLAYPADS request after the loop crossfade or optional priority and protection fields. The writer checks it before sending. The engine requires a resident first frame and checks again before accepting and triggering. Earlier forms without a deadline keep their original response. Keep desktop and engine from the same package.

A deadline request returns a receipt identifying the submission. PLAYRESULT with that receipt returns 0 while pending, 1 for an active sound, 2 for expired, 3 for rejected or unknown, and 4 for a sound admitted but already finished. The mixer publishes successful decisions after its transport state. A pending reply received late is checked again. Only an active sound may take a linked voice. The callback never waits for a reply. Its fixed table retains 2,048 slots and verifies the entire submission number before returning an answer.

The optional `PLAYRESULT order TIME` form adds two fields to a successful state 1 or 4. The first is a [Windows performance counter](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps) timestamp sampled once after rendering a block with timed starts. Zero means unavailable. The second is the start frame in a concurrent internal mix take, or −1 without a matching open take. The frame is a proposed write location. Only a completed take can verify the samples there. Neither field guarantees an audible onset. Other states and the original two-argument query keep the short reply.

The desktop measures a direct, undelayed press from its playback handler using Stopwatch. It retains 100 durations in memory. An older engine can still answer the original query. The read-only retry never resubmits PLAY. A pending direct library load also checks that its source row still exists and is available before submitting audio after a library change.

## Audio clock

[Scene editor](Scenes.md#keep-short-cues-in-time) · [Desktop submission](../desktop/UI/SceneClock.cs) · [Control thread](../native/Commands.cpp) · [Callback](../native/Timeline.inl) · [Protocol tests](../native/tests/ClockProtocol.py)

The desktop resolves picks and rendered speech before submission. It keeps prompts on the UI. A live, unmuted route and matching sample rate are required. The controller validates the whole list, checks the cached trim is resident and retains a clip reference for each pending start. Admission reserves one of eight bounded plans. The desktop still limits the number of simultaneous held scenes to four. At least one Play is required. A full plan pool or 64 pending ordinary commands prevents admission. Playback capacity is evaluated at each start. A protected voice may still prevent a new copy.

| Command | Meaning |
|---|---|
| CLOCK handle durationMs rate events | Submit one live plan. Use a new positive handle. Length 100–180,000 ms. One to 64 sorted events. Separate these five top-level fields with tabs, individual events with semicolons and event fields with commas. |
| CLOCKINFO handle | Returns OK, elapsed frames and an unsigned decimal mask. Bit n means Play at event index n started. Pending plans report zero frames. Completed plans retain the result until slot reuse. An absent or cancelled handle returns −1 and a zero mask. |
| UNCLOCK handle | Idempotent cancellation of this plan. Pending starts are retired and active copies enter release. |

Each event begins with an integer millisecond offset strictly before the end, then PLAY with the 19 regular fields including priority and protection, STOPID with the pad ID, or RAMP with pad ID, linear target and fade time in ms. Preview must be zero. Tokens must be unique within the list. Times are rounded to the nearest frame from the first accepted callback. At equal offsets, input order wins. A scheduled stop or fade targets earlier copies of the given pad in that plan. Direct token, pad and group cancellation can also retire matching pending starts.

The callback splits rendering at event offsets and retains full-block metering. It does not allocate, decode files or wait for the UI. Stop, route invalidation, disarm, faults and teardown retire outstanding references. The end of a scene initiates the usual 3 ms release. Sample placement after admission is separate from controller latency and the receiving device clock.

## Per-copy level changes

[Scene editor](Scenes.md#lower-a-bed-for-a-spoken-line) · [Control thread](../native/Commands.cpp) · [Mixer](../native/Mixer.cpp) · [Tests](../native/tests/RampTests.inl)

The desktop resolves **Fade level** to the tokens owned by the active scene. A trigger and a fade can share a timestamp. The control thread accepts `RAMP token gain durationMs` for an already active copy or an earlier queued start. Gain is linear from 0 to 2. Duration is an integer from 1 to 180,000 ms. The mixer matches the token and its enqueue order. A recycled token cannot change an unrelated copy. With Audio clock disabled, the scheduled desktop start depends on the dispatcher and any pending load.

The ramp length is the nearest integer to durationMs × sample rate / 1,000. The first rendered sample takes one step and the final one lands on the requested target. A new ramp begins from the current level. Pause freezes progress. Manual LEVEL takes over using its normal smoothing. A release or terminal fade stops the ramp. Transport reports the target. An instruction to fade to zero keeps the source playing.

The private three-second [scene renderer](../native/SceneAudition.inl) also accepts cue 6. After the time, kind and zero-based sound index come two 32-bit integers for the target in thousandths and duration in ms. It affects active copies in that single render and uses one-millisecond blocks at 48 kHz. Physical callbacks still require at least 64 frames. A spoken cue enters the file as an ordinary play with rendered samples. No text to speech runs on the callback.

RelayEngine runs one independent 64-bit audio process for the signed-in user. Start it through the desktop for normal use. Opening the desktop does not register a callback, play a sound or arm a route. The [handbook](Handbook.md) explains how to set up a route.

The synthetic host schedules 512-frame blocks with a private, one-shot waitable timer. It requests [high resolution](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-createwaitabletimerexw) and uses [relative deadlines](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-setwaitabletimer) based on the steady clock. If the timer is unavailable, the host uses standard thread sleep. The hardware path never overrides the mixer or changes global timer resolution.

## Build and isolate a test

Use Windows x64, Visual Studio 2022 C++ Build Tools, the Windows SDK and PowerShell. From the project root run the following.

```powershell
.\native\build.ps1
.\native\out\Release\RelayTests.exe 3
.\native\out\Release\RelayTests.exe 3 stress
python .\native\tests\Smoke.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
```

The [build script](../native/build.ps1) locates MSVC using vswhere. Its default direct build links the static CRT. The optional [CMake project](../native/CMakeLists.txt) is also supplied. A local environment that blocks per-user named pipes can prevent the smoke test or a compiler service from starting. Run in an ordinary signed-in desktop session. No audio driver installation or change to the Windows default endpoint is needed to run tests.

For isolated performance and playback checks use the Test configuration.

```powershell
.\native\build.ps1 -Config Test
.\native\out\Test\RelayTests.exe --compare-paths
.\native\out\Test\RelayTests.exe --eight-hour-equivalent
.\native\out\Test\RelayTests.exe --diagnose-timing
.\tests\PriorityTests.ps1 -Config Test
.\tests\TransportTests.ps1 -Config Test
python .\native\tests\Smoke.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) --exe .\native\out\Test\RelayEngine.exe
python .\native\tests\MixTake.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) --exe .\native\out\Test\RelayEngine.exe
.\native\tests\MixExport.ps1
.\native\tests\MutedStrip.ps1
.\tests\PotatoTests.ps1
.\tests\EngineLifetimeTests.ps1 -UseBuiltEngine -Config Test
python .\native\tests\OwnerWatch.py .\native\out\Test\RelayEngine.exe ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
.\tests\RecoveryUiTests.ps1 -NativeConfig Test
.\native\tests\WorkerWake.ps1
.\tests\WorkerStall.ps1
```

[Performance tests](../native/tests/PerformanceTests.inl) compare the optimized mixer against its scalar reference over 2,250 deterministic blocks at 44.1, 48 and 96 kHz, including odd frame counts, independent sends, crossfades, limiter behavior, requests to stop and changes in gain. The check compares all 64 output planes bit for bit and instruments ordinary and aligned C++ allocation and deletion on the calling thread. Ring tests also cross two stream wraps.

`--compare-paths` times the current scalar and optimized paths separately for Clean and 16 or 32 ready clips with Dispatch. `--eight-hour-equivalent` renders 2,700,000 synthetic blocks at 48 kHz with 512 frames, Dispatch, ducking, 16 ready stereo clips and headphone monitoring. It checks untouched planes and finite samples every 1,000 blocks. The harness commits its timing log before collecting Windows private-byte readings at 10,000-block intervals. The timing report uses unrounded 20% and 35% period limits at p99 and p99.9, with any callback at or over one period counted as a miss. Check the printed budget result alongside the exit code. This accelerated run measures mixer code and includes scheduling delays during that code. It omits the physical host, endpoint transport, game workload and eight hours of elapsed wall time.

`--diagnose-timing` runs the same number of blocks separately on Windows. The harness reads the test thread's CPU cycle count on each side of the measured wall interval. It reports the mean, the slowest wall interval, the most cycles and the first 32 over-budget intervals, including whether each spans a source loop boundary. This instrumentation runs only in the test program. A long wall interval with a typical cycle count warrants investigating scheduling and system contention. The counters alone cannot identify the cause. The harness counts every missed period against the original wall-time budget.

### Development measurements for 0.4

The following local runs used the 2,700,000-block workload. Times are microseconds per block. The period is 10,666.67 µs. The archived 0.3.0 result and a repeat of the previous Test binary show run-to-run variation.

| Synthetic run | Median | p99 | p99.9 | Maximum | Period misses |
|---|---:|---:|---:|---:|---:|
| Archived 0.3.0 | 72.9 | 240.9 | 549.9 | 22,482.2 | 7 |
| Previous Test binary, repeated | 66.1 | 186.5 | 428.9 | 10,507.2 | 0 |
| Optimized Test build | 33.1 | 90.5 | 227.7 | 19,271.1 | 2 |
| Optimized Test build with cycle diagnostics | 33.2 | 98.8 | 241.7 | 15,213.4 | 2 |

The optimized median and p99 were about half the previous Test run. **Both optimized runs failed the zero-miss requirement.** Neither showed sampled private-memory growth after warmup. During the diagnostic run the two misses consumed 298,620 and 270,480 test-thread cycles, compared with a 165,041-cycle mean. Neither crossed a loop boundary. The largest cycle count occurred during a separate 362.3 µs loop-boundary block. Keep wall-time misses visible even when the cycle count is low. These results do not establish eight-hour live stability.

- [PreparationTests](../native/tests/PreparationTests.inl) verifies on-demand replay and mix storage. The controller allocates and touches new buffer pages before publishing them. Reusing the current connection can retain a previous larger reservation. A detached session releases it after the last callback and any existing export have finished. Cancelling and restarting uses a new capture identity, so finishing an older export cannot stop the replacement take.
- [RelayTests](../native/tests/MixerTests.cpp) owns a deterministic fake 64-plane host. It checks all 24 combinations of 44.1/48/96 kHz and 64/128/256/480/512/960/1024/2048 samples, cross-plane aliases, clean identity, preview isolation through arming, voice filtering before clips, mic capture, mute, saturated queues, release, invalid formats and sample bounds. Its optional numeric argument runs a processor benchmark for that many wall-clock seconds. A further argument selects 32 overlapping voices. The live default is 16. The printed timings measure block code only.
- [Smoke.py](../native/tests/Smoke.py) launches a uniquely named fake host beside any live instance. It uses two simultaneous pipe clients and a temporary directory, including a 351-second PCM fixture. It checks duplicate process refusal, commands, trim, group behavior, playback, mute, replay, recording, voice loss policy, stream lifetime and clean reconnect. Its fake source is a generated test signal. No sound devices or microphone are opened in that mode.
- [NeuralLatchTests.ps1](../tests/NeuralLatchTests.ps1) holds a separate test worker at startup using a named event. A synthetic host must play, release and stop a generated pad while the worker is still waiting. The test also checks locked speech, fast voice changes, rearming, edits during startup, profile replacement and worker loss. Timings include command and status polling on the fake host. They do not measure physical audio latency.
- [WorkerWake.ps1](../native/tests/WorkerWake.ps1) checks distinct startup and retry replies and reuse of a healthy worker. The [queue tests](../native/tests/WorkerWake.cpp) simulate active, paused and retired generations with ten replies still queued. They check silence during the initial fill, the order and timing of fresh samples across a ring wrap, and whether any new replies overflow or miss their deadline.
- [WorkerStall.ps1](../tests/WorkerStall.ps1) builds a simulated host and a [test worker](../tests/WorkerStall.cpp) that can pause its conversion loop after real processing. The [driver](../tests/WorkerStall.py) tries both recent and stale heartbeats, a delayed reply, Stop and Clean while a retry is pending. It checks for one worker, locked silence, deliberate recovery and any trace of the earlier signal in the recovered mix. Use `-Engine .\native\out\Test\RelayEngine.exe` to supply a matching engine instead of building one.
- Both suites passed locally, including 16 concurrent streamed instances, a seven-frame cold loop and a missing locked neural profile. The smoke test required a normal Windows pipe-capable process. These tests are separate from physical receiver, game-load, hardware and endurance testing.

### Explicit live diagnostics

For a passive Windows client count or optional endpoint level check, open [Check B1](RouteCheck.md). It can run independently of the audio engine. The following separate tools test the Voicemeeter integration itself.

Close an existing Relay engine before using the independent command-line diagnostics. Inspect reads the current running Potato instance and checks device identity. A pass test **attaches** an OUT callback for the requested 1–600 seconds with dry pass-through and reports the measured block size, callback count, mean, maximum and misses. It never arms pads, changes voice or writes a Voicemeeter parameter. Use an isolated audio session for these tests.

```powershell
.\native\out\Release\RelayEngine.exe --probe
.\native\out\Release\RelayEngine.exe --pass-test 10
```

Pass-through success alone does not establish that a remote caller received a pad. Confirm the capture endpoint and the target application's own gate separately. Exit the desktop normally to detach. If a separate test client owns the engine it should issue STOP, ARM 0, DETACH and QUIT.

## Routing and failure handling

The [Potato adapter](../native/Vm.cpp) resolves the installed x64 Voicemeeter Remote DLL by its registered install path. Its binding table contains read functions, login/logout and callback lifecycle functions. It does not expose a mixer setter. It accepts Potato type 3 and asks only for the output insert. When another client owns the callback the host returns an error, leaving that client in place.

Only physical strip 1 may feed B1. No strip may be soloed. Strip 1 must have direct A1 monitoring and Mono off. A1 and B1 must use normal mode with both masters unmuted and B1 Mono off. All four B1 effects returns must read exactly zero. Missing or invalid required readings block the route. Master gain and EQ are advisory. The adapter checks active Windows endpoint IDs and rejects missing, ambiguous or likely virtual devices. Name checks can reject ASIO-only devices and localized labels. Relay cannot detect every external loopback.

The route arrow appears only after verification. A fault lists the one-based strip numbers actually assigned to B1, or reports none or unknown. The strip 1 device name by itself does not imply a send. Re-arming rechecks the route and puts the latest microphone channel and settings in the first live block, even if mute or disarm just invalidated queued updates. If they cannot fit, output remains disarmed. Wait for controls to settle and enable output again.

On connection, the desktop compares the selected input with the previous verified capture endpoint. A different input, a change between Windows audio and Potato, or a saved channel from before endpoint verification clears mic centering, channel selection and the saved speech reference. Choose the channel again in **Audio setup**. A first explicit selection on a fresh setup is retained. The Windows default follows the device actually opened at connection time. Changing only the monitor leaves the microphone mapping intact.

The controller normally polls every 20 ms while attached. Without a change hint, it can reuse the previous route for 250 ms. It rechecks endpoint IDs on a forced poll, when a device name changes or on a refresh more than one second after the last device check. `INSPECT`, `INPUTID` and arming force a check. `STATUS` reads the current state. More than one second without observed callback progress faults the route. Scheduling can delay detection, and a switch that changes twice between reads can go unnoticed. After a fault, correct the source and reconnect.

The [mixer](../native/Mixer.cpp) snapshots inputs when copying across overlapping input and output buffers. Each stereo destination needs its own writable samples. The Windows adapter can share an unused destination only for identical dry transfers that are always muted together. If output spans conflict, Relay faults before adding a cue, voice or pad. It silences the shared samples and preserves unambiguous dry audio where possible. With the known 64-output map, a latched mute still silences each usable B1 plane when another plane or the sample rate is invalid. With a different output count Relay cannot identify B1 reliably. [Synthetic layout tests](../native/tests/PlaneSafetyTests.inl) exercise partial overlaps, missing buffers, changes in layout and recovery. The host must provide accessible storage for the declared length of each buffer.

### Muted microphone strip in 0.8.8

When only strip 1 is muted, `INSPECT` and `ATTACH` succeed. Each detected strip change clears playback, queued starts, voice effects, listening, recordings and replay. Relay stays attached and disarmed. A fresh preview adds sound only to A1 on planes 0/1, even during app mute. **A disarmed insert with app mute off passes the original B1 signal through.** App mute silences all eight B1 planes. Input meters read zero while the strip is muted. Check the separate pre-master mix reading for B1 activity.

While the strip is muted, Relay blocks ordinary live PLAY, voice effects, mic listening, recording, replay, phrase comparison, SOLO and audio clock plans. To send pads, explicitly arm a [pads-only session](#local-ipc-reference). Each valid callback clears B1 planes 40–47 before mixing approved pads into 40/41. Idle blocks stay silent on B1. Only a fresh `PLAYPADS` can start a live pad. A1 previews still use PLAY.

Stop keeps the session armed. Disarming, muting, restoring the strip, locking Windows or suspending the computer ends an armed pads-only session and latches app mute, even between sounds. After strip recovery, explicitly unmute to return to disarmed pass-through. Use `ARM 1` separately to resume ordinary live output. Old cues never restart.

`MUTE 0` forces a fresh check and succeeds only if the attachment is healthy and its state still matches the request. A route fault during pads-only operation latches mute and blocks unmute. Mute the physical mic before disconnecting, correct the fault and reconnect.

**App mute and pads-only isolation depend on valid callbacks.** Disconnecting, stopping the host or losing the engine can restore the dry mic. Use a hardware mic mute if privacy must survive a failure. Other programs can record A1. The [simulated route test](../native/tests/MutedStrip.cpp) checks the insert samples, command gates and fault handling. A separate receiver is needed to verify the downstream result.

### If the desktop closes unexpectedly

The [owner watcher](../native/OwnerWatch.h) observes the Windows process handle for the desktop that launched the engine with `--owner <PID>`. The desktop can be busy, minimized or unresponsive without triggering recovery. Once the process exits unexpectedly, the [controller](../native/Commands.cpp) stops sounds, invalidates playback and recording state and disarms output.

| State at owner loss | Engine behavior |
|---|---|
| Potato with ordinary B1 output armed, pads-only output armed or app mute set | Keep the OUT callback registered, latch app mute and silence all eight B1 planes on valid blocks. Report `fault`, armed 0, mute 1 and owner lost 1. |
| Potato disarmed with app mute off | Disconnect and exit. Potato can continue passing the original microphone. |
| Windows audio, even when armed or muted | Close the WASAPI streams and exit. Reopen through a normal connection. |

**The surviving engine must still receive valid callbacks.** Losing the engine itself, stopping Potato, losing the stream or releasing the insert can expose the dry mic. Use a hardware mic mute before attempting [recovery](Handbook.md#recover-after-a-desktop-crash). Detection and callback scheduling take time.

The [desktop](../desktop/Controller.cs) records the child process ID and start time in an exclusive file in its data directory. Each [pipe connection](../desktop/Link.cs) verifies the server PID. The watcher identifies the calling process from the pipe, retains a process handle and checks its Windows session. In an ordinary owned session the executable must be the matching Relay desktop. An independently launched command-line engine has its own lifetime.

The [recovery panel](../desktop/UI/RecoveryPanel.cs) offers **Recover while muted** and **Disconnect**. Recovery asks the surviving engine to accept a new desktop from the same executable path. The watcher allows a single claim on a fresh connection. Connections from the previous session cannot issue controls after the handoff. A failed claim leaves recovery available. The engine requires an unlocked session, a new callback after the request and a fresh Potato check with the same mic, B1 and A1 identities. Strip 1 can be muted if the rest of the route is valid.

On success the engine clears cached clips, keeps the callback in place and reports attached, muted and disarmed. The [new desktop](../desktop/Recovery.cs) verifies status and input identity before restoring controls. Unmute and arm remain separate operations. A confirmed **Disconnect** can release a held insert even when the route cannot pass recovery. The [recovery tests](Testing.md#091-recovery-while-muted) exercise these transitions with generated audio.

### Windows audio

The [Windows adapter](../native/standalone/Standalone.cpp) uses shared-mode WASAPI. It maps mic, local monitor and optional render output onto the same mixer planes. With no destination selected, the app provides local playback only. To use the processed sound as an input in other programs, an appropriate render-to-capture bridge must already exist, and the receiving program must choose its capture endpoint. Relay does not install a virtual microphone driver. Matching render and monitor destinations are rejected. Keep speakers and capture paths isolated to prevent feedback.

## Audio and storage

[The mixer](../native/Mixer.cpp) receives bounded commands through a 1,024-entry single-producer queue and consumes at most 64 per block. Mute, stop generation and route invalidation are independent of ordinary queue capacity. A trigger owns a clip reference until released, including while paused or fading. The control side retires media only after callback ownership ends. A dedicated 64-entry queue handles token releases, pad stops and group stops. The control producer marks earlier matching queued triggers. The callback takes its ordinary work count before handling releases so a later press cannot overtake the stop. Each cancelled entry releases its media reference when consumed. If the release queue itself fills, the engine requests a stop of all sounds. A sound cancelled before its first block stays silent. Stop fades for audible sounds use about 3 ms. Mute and route invalidation purge sends instead of allowing tails to replay.

The normal budget is 16 live slots, one preview and eight short release tails. The stress harness can run 32 live slots. After free and releasing slots, automatic replacement considers only unprotected sounds of equal or lower priority. A paused sound or one whose last block peaked below approximately −50 dBFS after pad gain and the louder send receives preference. Lower priority and then older start order resolve ties. A full tail pool can also reject a replacement. A pad's own copy limit and explicit stops take precedence over protection. The [desktop](../desktop/Transport/State.cs) surfaces the rejection counter as a message. The separate preview and emergency controls stay available.

Clean pass-through skips the output mix when no audio needs adding. Input meters and duck detection remain active. For steady live blocks the engine checks every source span before moving any cursor. It computes the voice and duck curve once, then accumulates interleaved stereo frames with baseline x64 SSE2 in playback order. Matching headphone and live sends share a sum. Independent sends have separate sums and retain their pan. The scalar path handles boundaries, release tails, gain transitions, private previews and stream wraps. Both paths use the same output guard and advance a given playhead only once.

A selected mic channel feeds one [voice processor](../native/dsp/Voice.h). Speech drives the duck envelope before clips enter. Each playback head advances once regardless of how many destinations hear it. The local mix limits the added signal against the existing A1 program. The live mix uses a sample guard followed by a stereo-linked, in-block estimate of intersample peaks at four times the host rate. This leaves dry-only frames untouched. It is an estimate, with an endpoint approximation at block boundaries. A downstream compressor, master gain, resampler, codec or unmodified dry signal can still clip.

[The controller](../native/Commands.cpp) reads interleaved stereo 48 kHz float32 little-endian files from absolute local paths. It validates finite PCM on read and resamples via a windowed-sinc table when the host rate differs. Source offsets always use 48 kHz frames. Clips up to eight seconds stay resident. For larger sources up to four hours the cache retains the first 250 ms at the requested trim start. The file remains open for later pages.

[The stream worker](../native/Streaming.cpp) supplies an independent 32,768-frame ring for each playing long clip. It handles wraps, short repeats and shifted trim positions off the callback. A cold seek outside the resident prefix may wait up to 250 ms. A sustained miss drops that playback and increments the drop counter. The resident PCM cache has a 128 MiB cap. [Keep ready](Library.md#keep-a-sound-ready) can reserve up to 64 entries and 64 MiB within it. A replacement LOAD, UNLOAD or disconnect ends a reservation. The [desktop](../desktop/LibraryTools/Ready.cs) confirms edits and reconnects against the engine. A missed PIN triggers a fresh load even when the desktop previously saw the entry. All reservation changes happen on the control thread. Worker page rings, necessary source metadata and an incoming load have separate costs. The application importer can impose its own format, edit and duration limits.

For CAPTURE END, SAVE and MIX END the engine writes a new, exclusive WAV with deletion pending. After flushing, the control thread rechecks whether the route and take are still valid. Cancellation observed at this point rejects the write and removes the staged file on close. A successful recording can be committed once. Saving replay leaves it running. Cancellation after a successful commit cannot retract an exported file. See [the interruption tests](../native/tests/MixExportTests.cpp).

Mic replay is opt-in. The ring stores pre-voice, pre-pad samples, with optional selected-channel centering. SAVE creates a new 16-bit stereo WAV at the current host rate. A new recording stops collecting after 30 seconds. Replay and explicit mic recording share the same ring. Starting or cancelling a recording changes the active history generation. Invalidation makes old samples inaccessible to the save path. It is not a secure physical memory erasure guarantee.

### Listen as caller · live mix before master

The explicit **MIX** diagnostic copies the already running live output after voice processing, pad summation and the stereo-linked peak guard. On Voicemeeter this is the B1 pre-master L/R pair. It excludes A1-only previews and monitoring. Voicemeeter's bus master, endpoint conversion, game voice gate and call codec can all change what a recipient hears. Use an isolated test session. MIX never arms, starts a pad, enables monitoring or returns audio to the microphone. The live route continues transmitting normally while this diagnostic runs.

The first request reserves and initializes up to 7.33 MiB on the control thread. A separate, non-wrapping stereo buffer receives only complete callbacks after the request begins, with the final callback trimmed to the requested count. Once full, it stays frozen in RAM until saved or cleared. Earlier samples cannot wrap around and replace the start of the take. Mic recording and replay remain independent. Stop sounds ends the sounds and leaves the mix capture running.

Cancel, reset, app mute, disarm, session lock, suspend, route or format loss, detach and normal shutdown invalidate a pending or ready take. Invalidation takes immediate effect through the capture generation. The control thread clears the reserved sample range, and a racing callback clears its own final span. Reconnecting, unmuting or arming again cannot resume an older take. A stopped process cannot promise physical erasure of memory, paging or filesystem traces.

END writes only to a new absolute local WAV path. The destination directory must exist. Conversion and file I/O run on the requesting pipe thread so route checks and emergency commands can continue. The file stays exclusive and marked for deletion until the data has flushed and the controller has rechecked the route, generation and rate. A reset or interruption before that check discards the output. A completed WAV is a separate file and should be removed when its private audition ends.

The [signal tests](../native/tests/MixTakeTests.inl) compare captured samples directly with the output planes for 44.1, 48 and 96 kHz and exercise overlapping live clips, A1-only previews, independent mic recording and replay, timed retention and fault handling. [Pipe tests](../native/tests/MixTake.py) verify actual PCM files from a synthetic host. [Export interruption tests](../native/tests/MixExport.ps1) build a separate test-only executable that inserts reset, mute, disconnect, lock or suspend between the file flush and final validation. It also checks that a second END cannot publish the same take, and that rejecting an old export preserves a newer recording.

## Local IPC reference

[The server](../native/main.cpp) accepts four simultaneous clients on `\\.\pipe\RelayB1-<current-user-SID>`. It applies a user-specific ACL, rejects remote clients and verifies the Windows session. Each persistent client sends one UTF-8 line terminated by LF and reads one response line before its next command. Use tabs between fields, invariant decimal numbers and no embedded control characters. Replies begin with OK or ERR, followed by any fields or the error message. Separate media loading from time-sensitive commands on different connections.

`--fake` starts the synthetic source in the normal pipe namespace. `--fake-test <hexTag>` adds `-test-<hexTag>` to the pipe name and single-instance key. Tags must have 1–32 hexadecimal digits. Synthetic mode refuses real Windows audio commands.

For a synthetic pads-only check, use a unique `--fake-test` tag. Send `ATTACH`, `SIMSTRIP 1`, `ARM PADS`, then `STATUS`. Expect fields 5 and 32 to be 1 and field 33 to be nonzero. Send `SIMSTRIP 0` and read `STATUS` again. Field 5 should be 0 and field 6 should be 1. Send `QUIT` to end the test. Spaces in these examples represent tabs.

| Command and ordered fields | Behavior |
|---|---|
| STATUS | Read the status record below. |
| RECOVER VM | Request ownership of an interrupted Potato session from a new matching desktop. Requires the retained mute and a fresh, verified route. Success keeps the current callback muted and output disarmed. |
| INPUTID | Returns OK and a 64-character hexadecimal SHA-256 token for the backend and verified capture endpoint. Muting strip 1 preserves its physical identity. Simulation and WASAPI with input `none` use fixed inputs to this calculation. |
| SIMSTRIP 0/1 | Attached, unlocked simulation only. Set the synthetic strip to unmuted or muted and force a route check. This never changes Potato. |
| HEALTH | Version 1 record. After OK and version come the recent attachment's observed callback count, histogram median, p99 and p99.9 upper bounds in microseconds, period misses, dropped plays, queue overflows, live guard gain, B1 master gain in dB, bus EQ flag, mic correlation, rate and frames. Standalone reports −1 for the unavailable EQ flag. |
| HEALTH PERIOD | Version 2 has 18 fields. It adds a period sample count and two delay bounds in thousandths of the corresponding callback periods. |
| HEALTH SIGNAL | Version 3 has 29 fields. It adds four simultaneous linear peaks, validity, a capture gap count, missing mic and send frames, discarded mic and send frames, then a Windows mode flag. See [Signal check](Signal.md) for units and receiver limits. |
| BACKEND VM or BACKEND WASAPI | Select a backend while disconnected. |
| WASAPI DEVICES | Returns triples of direction, endpoint ID, display name. |
| WASAPI CONFIG mic monitor output | A dash selects a default mic or headphones and disables the live destination. The input ID `none` means pads only. |
| INSPECT, ATTACH, DETACH, QUIT | Inspect configuration, connect disarmed, disconnect, or close and terminate. |
| ARM 0/1, MUTE 0/1, STOP | ARM 0 disarms. ARM 1 needs a normal route. MUTE 1 latches app mute. MUTE 0 returns to disarmed and is rejected while pads-only is armed. STOP ends clips without disarming. |
| ARM PADS | Requires a disarmed, unlocked Potato attachment with only strip 1 muted and app mute off. Clears old cues and returns OK. Read STATUS for the new session token. WASAPI with input `none` uses ordinary ARM 1 and PLAY. |
| PLAYPADS session id token 0 loop gain pan startFrame endFrame fadeInMs fadeOutMs group maxCopies … | Insert the current session token before the usual PLAY fields, including any optional groups. Preview must be 0. Use a distinct playback token for each copy. Stale sessions are rejected. |
| OPTIONS channel monitor listen liveGain localGain duckDb center | Channel 0 keeps stereo dry and blocks voice effects. 1 uses left, 2 right, 3 the average. Switches are 0/1. Gains are 0–4 linear. Ducking is 0–40 dB. |
| VOICE id amount pitch tone room [lock [studio formant [rack]]] | 0 Clean, 1–20 DSP, 21–24 neural color, 25 rack only. Amount, tone and room span 0–1, pitch −12 to +12 semitones. Lock defaults to 1. Locked warm-up or a missing profile can hold speech silent. Select Clean or another valid voice to clear. Lock 0 permits aligned fallback on neural misses. The optional studio flag and formant shift from −6 to +6 semitones apply to neural IDs only. |
| VSTAGE id amount pitch tone room [lock [studio formant [rack]]] | Reserve a neural selection, IDs 21–24, on the connection that orders pad controls, Clean and direct effects. Validates the same fields as VOICE, starts the requested speech lock when needed and returns a one-use numeric ticket. |
| VCOMMIT ticket | Submit the ticket on the desktop's fourth connection for [worker preparation](#live-worker-readiness-in-094). The engine checks the latest selection and route before and after the wait. Clean, a newer selection or disarm supersedes the pending request. A failed retry consumes the ticket. Stage a fresh selection only on user request. A direct neural VOICE remains synchronous on its own connection for older clients. |
| VADJUST id amount pitch tone room [lock [studio formant [rack]]] | Adjust an already selected neural color, IDs 21–24 only. Uses the same values and rack encoding as VOICE. Matching edits during startup update the pending selection. Adjustments preserve the loaded model and pause latch. Explicitly select a voice to retry or load an updated personal profile. |
| LOAD id path [startFrame], CACHED id, UNLOAD id | Load an .f32 clip, check current-rate availability or retire a cached clip. Active instances keep their reference. |
| PIN id, UNPIN id, PINNED id | PIN on a connected route protects an existing current-rate cache entry from eviction and returns its resident byte count. Zero requests a reload. Repeat requests are idempotent. PINNED reads the protected byte count without changing it. UNPIN releases protection without stopping a playing instance. |
| PLAY id token preview loop gain pan startFrame endFrame fadeInMs fadeOutMs group maxCopies [liveSend monitorSend duck otherPads crossfadeMs [priority protect]] | Positive ID and token. Preview 1 uses only A1, even when disarmed. Gain 0–4 linear. Local pan −1 to +1. End 0 means file end, otherwise exclusive. Group 0 means none. Maximum copies 1–32 within the active slot budget. Both sends use 0–2 linear, duck is 0 or 1, otherPads is 0 mix / 1 mute / 2 stop, crossfade spans 0–200 ms. The final optional pair selects priority 0 low / 1 normal / 2 high and protection 0 or 1. Defaults for the two extensions are 1, 1, 1, 0, 0 and 1, 0. |
| RELEASE token, STOPID id, STOPGROUP group, PAUSE id | Release one token, stop live copies of a clip, stop a positive live group, or toggle pause for live copies. |
| SEEK token frame | Jump inside this copy's current selection. The offset is measured in 48 kHz frames from the trim start, with an exclusive upper bound. The selected start, end and loop points survive the jump. |
| PAUSETOKEN token value | Set this copy's paused state explicitly, 1 paused or 0 running. Seeking a paused copy leaves it paused. |
| LEVEL token multiplier | Change the temporary playback multiplier, 0–2 linear. Applies to this copy's sends, independent of stored gain. The desktop enforces saved pad volume locks. |
| FADE token milliseconds | Linear fade to stop over 10–30000 ms. A paused copy ends immediately. RELEASE and STOP can end a fade early. |
| SOLO token privateToken | Fork a live playhead into the single private preview slot, using a distinct positive token. Requires a valid monitor, armed and unmuted route. See [Now playing](Transport.md). |
| REPLAY seconds, SAVE seconds path | Select 0, 5, 15 or 30 seconds of mic history. Save up to the last requested 1–30 seconds to a new .wav file. |
| MIX START seconds | Explicit 1–10 whole seconds on an attached, armed, unmuted route. Rejects a second start until the current recording is saved or reset. |
| MIX STATUS | OK, state (idle, capturing or ready), frames captured, target frames and callback rate in Hz. Idle has three zero values. |
| MIX END path | Save a new stereo PCM16 WAV. Returns OK, rate and frame count. At least one second must have arrived. Early END uses the completed prefix, and END after the timer uses exactly the frozen take. A successful export consumes the take. An invalid or occupied path leaves it available. |
| MIX CANCEL, MIX RESET | Idempotently discard the mix. Neither command starts a new capture or changes dry mic replay. |
| CAPTURE BEGIN, CAPTURE END path, CAPTURE CANCEL | Begin a mic recording, save as a new WAV, or discard. |
| LOCK, UNLOCK, SUSPEND | Local session transitions. Lock and suspend invalidate live playback and history. Unlock leaves playback disarmed. |

The [pad controls](PadMix.md) share a single playhead per trigger. Crossfaded loops consume the blended head at the seam. Streamed clips require the overlap to fit the 250 ms resident region. LOAD with the intended trim start before triggering a streamed crossfade.

STATUS reports these tab-delimited fields at zero-based positions.

| Index | Content |
|---|---|
| 0–4 | OK, phase (offline/ready/attached/fault), route or diagnostic note, host rate, block frames |
| 5–10 | Armed in either mode, app mute, left input peak, right input peak, B1 L/R peak, A1 L/R peak. Peaks are linear, pre-master. |
| 11–16 | Active live count, voice ID, preview active, deadline misses, last callback microseconds, comma-delimited active tokens |
| 17–20 | Neural state 0 offline / 1 warm / 2 paused, L/R correlation, dropped instances, command overflows |
| 21–26 | Total callbacks, peak callback microseconds, history mode (256 is recording), held speech silence, active stream rings, intersample guard gain |
| 27 | Comma-separated playheads. Each record is `token:position:frames:flags:level:fadeMs`. Position and duration use the trimmed 48 kHz timeline. Flags sum 1 paused, 2 looping, 4 preview, 8 solo, 16 fading. Level is the target multiplier in thousandths. Fade time remaining rounds up to whole milliseconds. Empty when idle. |
| 28 | Cumulative plays refused at capacity, also included in the dropped instance count. |
| 29–30 | Session interruption count and current lock state. |
| 31 | Optional. 1 means the engine is holding the interrupted Potato session after desktop owner loss. 0 precedes the muted-strip fields. |
| 32 | Optional. 1 means attached with strip 1 muted and the remaining route verified. |
| 33 | Optional. Unsigned decimal pads-only session token, or 0 when disarmed. Copy the exact string into PLAYPADS. |

Treat missing fields 31–33 as zero. Use a session token only while attached with fields 5 and 32 set, field 6 clear and field 33 nonzero. Discard it on disarm, interruption or disconnect. A session token can repeat across engine processes.

Read voice fields together. Field 17 describes the worker, which may remain warm or paused while a direct effect is active. When a locked selection fails, field 24 holds speech silent and the mixer reports voice ID 0 in field 12. In that state, ID 0 does **not** mean the dry mic is passing through. Independent pads can still move the mix meter.

Playback commands use the copy token from PLAY, PLAYPADS or SOLO. The client must issue distinct tokens for all active and queued copies, including previews. [Commands.cpp](../native/Commands.cpp) resolves the token to its published instance sequence and original clip. A streamed seek or solo allocates a new reader on the control thread, preserving the original trim range on subsequent loops. [Mixer.cpp](../native/Mixer.cpp) checks the sequence again before applying the request. Stops and route changes invalidate queued jumps. A released or replaced item cannot receive a late edit. A successful response means queued, with the result visible on a later STATUS poll.

The telemetry fields are individually atomic. An update between fields can give one snapshot mixed timing. A meter reading is not a calibrated latency measurement. The desktop should treat a failed command as uncommitted and avoid automatically resending it.

## Temporary microphone comparison

[Try my voice](Voices.md) uses [PHRASE](../native/Phrase.inl) with the same desktop owner as normal playback. `BEGIN` checks the route and selected channel before starting a three-second tap. The tap runs with output disarmed. The control process returns a random session key for a user-only Windows memory mapping. `TAKE` waits for the full input, then the desktop reads and clears the mono samples. It converts a copy to 48 kHz, applies the selected voice and matches loudness. `PLAY` reads one of these comparisons back through the same mapping for monitor playback only. `CHECK` keeps a live session open and reports playback state. `END` discards it. A route change, mute or lost heartbeat ends the session. The desktop limits the comparison to 90 seconds from the request.

The app never writes a phrase audio file. Windows can page process memory to disk. This workflow does not control other capture apps, existing B1 sends or hardware direct monitoring. Regular [capture and replay](Handbook.md) use a separate path with temporary files. See [phrase tests](../tests/PhraseTests.cs) and [recording review tests](../tests/CaptureReviewTests.cs).

## Local decoding

The [importer](../desktop/Media.cs) starts a separate [helper](../native/codec/Decode.cpp) for each file. Decoding, resampling, library writes and [caller preview](Caller.md) run outside the mixer callback.

- [Local readers](../native/codec/Local.cpp) inspect the header. dr_libs handles common WAV, AIFF, FLAC and MP3 streams. Xiph libraries handle Ogg Vorbis and Ogg Opus. A page scan checks Ogg continuity before decoding. A declared length or frame count helps detect truncated audio. Missing length information limits these checks.
- [Rate conversion](../native/codec/Resample.h) uses a windowed sinc filter and retains only a moving region of input. The output is stereo 48 kHz float PCM. Mono feeds both channels. A matching input rate skips filtering.
- The importer prefers a local FFmpeg for ISO media and EBML containers when available. It can apply track timing metadata. Windows Media Foundation can handle those files when the tool is absent or fails. Recognized damaged input and output write errors stop the import.
- The [Opus preview](../native/codec/Preview.cpp) reads 48 kHz mono float samples from a pipe. It encodes voice in 20 ms frames, flushes the lookahead and returns the original sample count followed by the packet byte count. No network service is involved.

See [component notices](../NOTICE.md) and [fixture results](Testing.md#096-import-and-caller-preview).
