# Build, tests and remaining work

Relay 0.11.0 is a **Windows x64 preview**. The results below describe individual runs. The default build tests use generated audio. Hardware checks are separate.

## Build from a checkout

Install Visual Studio 2022 Build Tools with **Desktop development with C++**, **C++ CMake tools for Windows** (CMake and Ninja), the Windows SDK, MSBuild and Roslyn. Use Windows PowerShell or PowerShell 7, .NET Framework 4.8 and Python 3 for the test scripts. Open a shell in the project root.

```powershell
.\tools\Build.ps1 -Harness
.\tools\Test.ps1 -SkipBuild
.\build\Relay\Relay.exe --simulate
```

The last command opens a separate simulation library and synthetic host. Exit the simulator before replacing files. The app without the flag starts disarmed. See [the engine guide](Engine.md) for the IPC protocol and benchmarks. The normally installed folder is `%LOCALAPPDATA%\Programs\Relay`. The private library is under `%LOCALAPPDATA%\Relay`.

```powershell
.\tools\Test.ps1 -SkipBuild -Extensions
.\native\dsp\test.ps1 -DirectX
.\tools\Pack-StreamDeck.ps1 -InstallTools
.\tools\Package.ps1 -SkipBuild
```

The extensions suite runs 50 [OBS checks](../tests/ObsTests.cs) against a fake WebSocket server on loopback. It requires Node.js 22+ and free loopback ports 47632 and 47633. The VST3 build and packaging retrieve pinned interface headers on first use and check a fixed SHA-256 digest. The Stream Deck packaging command installs a pinned Elgato CLI under build. For the optional Windows ML comparison see [voice test requirements](Voices.md). The first native build downloads four Xiph source releases and three dr_libs headers, verifies the pinned SHA-256 digests and caches them under `native/out/xiph`. Both build paths use CMake and Ninja for the codec. The installed helper works offline. FFmpeg enables the additional compressed fixture tests. A Windows desktop speech recognizer enables dictation checks.

Packaging creates `dist\RelaySetup.exe`, a portable ZIP and SHA256SUMS.txt. The Stream Deck plugin is separate and included in the hashes if built first. Build the installer from a clean checkout. The installer refuses a staging payload whose file list disagrees with its allowlist.

## Library snapshots and interrupted upgrades

Run `.\tests\StorageFaultTests.ps1` from the project root. [CheckTransitions](../tests/StorageFaultTests.cs) builds a disposable library marked 0.3.0 and keeps a connection open so the latest saved settings remain in SQLite’s write-ahead log (WAL). The [upgrade code](../desktop/Storage.cs) uses `VACUUM INTO` to capture committed data and runs `PRAGMA quick_check` on the copy without installing the new schema.

* Block the backup folder. Opening the old library must fail before changing its schema or settings.
* Fail window construction, reject the release marker write and force SQLite to roll back a cache write in separate runs. Each failure must preserve the prior schema, release, pad counter, pad record and settings. The snapshot must include the settings saved in the WAL.
* Retry successfully and check the original media hash and next pad ID. Changing only the release marker to 0.9.3 and reopening twice must leave the snapshot count unchanged.

For a separate [restore check](Handbook.md#restore-a-library-snapshot), use a disposable library created by the older release. Open it with the newer build, then copy the automatic snapshot and matching media to a fresh test directory. Reopen that copy with the older release and compare the boards, settings and media hashes with the originals. The database integrity check alone cannot verify the audio files.

## 0.11.0 Performance controls and voice previews

- [Phone tests](../tests/PhoneTests.cs) use an encrypted loopback connection to a simulated engine. They request the same cue twice, reject obsolete snapshots, enter the outro and guard replacement runs. [Browser checks](../tests/PhoneWeb.cjs) exercise the served page with touch input, long titles, overlapping search results, all four languages and a 320-pixel viewport. See [how to run them](Remote.md#verify).
- [Desktop pad checks](../tests/BoardActionsTests.cs) cover next actions, pause state, accessibility text and compact layout. [Setlist tests](../tests/SetlistTests.cs) cover individual requests, chosen takes and loop overlaps.
- [Voice lab](../tests/VoiceLabTests.cs) compares the Timbre render to the live algorithm with an enabled rack. These are sample and control tests. Physical phone browsers, listener judgments, real call processing and hardware timing need separate checks.

## 0.10.2 Save errors and accessible controls

- [Two writers](../tests/StorageFaultTests.cs) opens a second connection to a disposable library. While it holds a write transaction, attempts to change a voice effects rack, a speech template, a pronunciation, a watched folder or the background pause setting must leave the saved values intact. After releasing the lock, the test saves an unrelated board and reopens the library. It also checks deliberate retries. Separate cases cover a read-only database and a database page limit.
- [Keyboard and accessibility](../tests/KeyboardTests.cs) checks what Windows reports for controls that scroll in and out of Voice studio, focus after **Done** or **Escape**, and notices for locked, full or read-only libraries in four languages. The checks use Windows automation peers. A screen reader and a user listening to its spoken feedback are separate tests.

Run the commands in [the keyboard test section](#0101-keyboard-navigation-and-save-recovery) with the current checkout. The tests use isolated data. They do not fill a physical drive or send audio into a call.

## 0.10.1 Keyboard navigation and save recovery

Use these commands from the checkout. The first two run on a private Windows desktop. They create their own libraries and use WPF events. The storage suite uses disposable data.

```powershell
.\tests\KeyboardTests.ps1
.\tests\AccessLayoutTests.ps1
.\tests\StorageFaultTests.ps1
```

- [Board navigation](../tests/KeyboardTests.cs) places focus on the last of 50,000 generated pads, returns home, pages in both directions and checks that the first press on a scrolled-away pad reaches no playback command. It also checks focus after clearing search and reads selected, muted, waiting, paused and fallback states through Windows UI Automation peers.
- [Small windows](../tests/AccessLayoutTests.cs) checks a 640 × 390 window, keyboard focus during resize, editor scrolling, selection and the visibility of Stop and Mute. The layout tests use four languages and separate offscreen renders at 192 DPI. These tests do not exercise a physical high-DPI monitor or a screen reader.
- [Rejected saves](../tests/StorageFaultTests.cs) uses SQLite's read-only mode and a page limit to force a real database-full error. After an unrelated save and restart, edited and deleted presets, scene cues, controller bindings, the scene ID counter, Voice lab controls and setlists must match the last successful save. The tests do not fill the Windows volume.

## 0.10.0 Quick pads and multiple touches

Run `tests\PhoneTests.ps1` for the local bridge and phone tests. To include [browser checks](../tests/PhoneWeb.cjs), install Playwright and its Chromium in your developer environment and run `& .\tests\PhoneTests.ps1 -BrowserScript tests/PhoneWeb.cjs`. The test uses a loopback-only certificate, a disposable library and simulated audio. It does not expose a server on Wi-Fi. Run `tests\RemoteTests.ps1 -RequireWeb` for the older local browser and Stream Deck clients.

Both servers returned six chosen sounds in order from a generated 50,008-pad library. The suite also checks deleted IDs, malformed headers, held sources and normal paging. Chromium tested silent selection, cross-page search, cancellation, filling an empty slot, a held pad and session clearing. Tests cover English, German, French and Spanish. The six positions cleared the fixed controls at 320 × 568, 844 × 390 and 810 × 1080.

Two touch failures reproduced on 0.9.9. A second finger could lift on Stop or Mute without a click. A refreshed page could remove a pad while its press timer or held source remained active. Eleven gesture trials now check that the correct commands and releases arrive, including a voice change while a pad stays held. A separate set of tests uses synthetic controller responses. Physical phones, browser-specific certificate displays, Wi-Fi interruptions and a real audio receiver remain separate field checks.

## 0.9.9 Detailed pitch

Run `tests\VoiceLabTests.ps1` after the native build. Add `-Cuda` to test an available NVIDIA device. The native suite includes 32 terminal bursts around 256-frame boundaries, high and low tones, malformed data, manual bypass and repeatable conversion of three factory voices and a fitted profile. The desktop suite switches renderers in four languages, compares levels and uses a simulated microphone.

An additional Windows CPU comparison used identical synthetic Ember clips. With the previous fast effect, 60 of 90 ending bursts fell more than 20 dB below the input. Detailed pitch kept all 90 above that threshold. At −6 and +6 semitones a noise band centered near 6 kHz measured 4.26 and 8.47 kHz with the fast effect and 6.01 and 6.04 kHz with Detailed pitch. At −12 semitones the 118 Hz vowel’s correlation near the intended period fell from 0.998 to 0.772. These tests measure timing and pitch. Listening preference remains open.

The offline worker uses [Signalsmith Stretch](https://github.com/Signalsmith-Audio/signalsmith-stretch/blob/a670068d9aeb64913331d5cc29337b19a457a7df/README.md) with a custom frequency map. It compensates both input and output latency and drains the processor to the requested sample count. CUDA runs both matrix products. Both modes use the same CPU activation function and separate rounding of products and sums. With a changing harmonic signal that switches to noise at frame 72,000, the previous CUDA and CPU paths produced different phase decisions. The new regression checks Glass at +3 semitones with formant −2.5 and Hollow at −5 with formant +2.5.

On one RTX 5070 Ti under shared load, all 18 detailed CPU and CUDA comparisons and three standard comparisons produced identical samples. The 1.75-second detailed clip took a median 55.8 ms on CPU and 191.2 ms with CUDA, including worker startup. Leave CUDA off for short clips unless your own tests show an advantage. Live audio retains the low-delay CPU path.

The separate [pitch tracker](../native/dsp/Guidance.h) checks strong ambiguous peaks against shorter fractional periods. A paired synthetic comparison over 84,852 hops per version at 44.1, 48 and 96 kHz corrected 1,501 failures and introduced none on that set. On 10,764 held-back weak-fundamental hops, failures fell from 1,064 to 33. At 3 dB signal-to-noise ratio 3,896 of 5,031 hops still failed. The [native regression](../native/tests/VoiceTimingQuality.cpp) covers 1,056 voiced hops. No change to a live mixer is needed to run it.

## 0.9.8 Direct pad timing and pending loads

```powershell
.\tests\ReadyPadTests.ps1
.\tests\PadRevisionTests.ps1
```

A delayed meter read can miss a complete 24 ms sound. In three experiments on 0.9.7, the meter observed all 12 immediate checks and none of the 36 checks delayed by 40 to 130 ms. The internal mix contained all 48 requested pulses. Twelve omitted presses stayed silent. An earlier timeout at pulse 70 ended before export, so its audio remains unknown.

The [new timing test](../tests/ReadyPadTests.cs) verifies the engine pin, sends 100 gestures and deliberately delays the observer four times. It matches each receipt to a 1,152-frame pulse in a separate ten-second PCM capture. It fails if the 95th gesture-to-render time exceeds one 512-frame period at 48 kHz plus 3 ms. One shared-load run measured 5.406 ms median, 10.679 ms p95, 13.284 ms p99 and 16.985 ms maximum. The desktop display starts slightly later at the playback handler. Physical keys, B1 capture and phone network latency require separate checks.

The [source replacement test](../tests/PadRevisionTests.cs) blocks the real load queue and examines the exported mix. Six obsolete starts on 0.9.7 produced 7,200 or 9,600 marker frames each. The new build emitted zero stale frames after edits, relinking during a remote press, undo, a held gesture losing its source and a missing file. The remote case calls the desktop handler directly. Controls include an unrelated edit, moving the same pad and a private draft.

## 0.9.7 Retry and repair

```powershell
.\tests\ImportReportTests.ps1
.\tests\RelinkTests.ps1
```

[Import checks](../tests/ImportReportTests.cs) use generated WAVs, broken media, a held file lock, duplicate names, empty and nested folders and 260 failed selections. They exercise single and batch retries and insert board changes during a real import. The checks include preserving the current view, rejecting a stale report, removing an orphan and recovering to a new board without playback.

[Relink checks](../tests/RelinkTests.cs) use the local decoder and a disposable SQLite library. They cover short replacements, concurrent edits, shared missing or corrupt media, a cached edit, transcript invalidation, undo, failed database writes and localized messages. [The recovery guide](Library.md#restore-an-existing-sound) explains the retained copy.

An earlier Windows storage trial with 0.9.6 forced real write failures by holding small byte ranges in private test files. Partial SQLite log writes rolled back. After releasing each lock, retrying the Opus preview reproduced the original bytes. A database page ceiling also rejected growth. These checks leave physical full-volume behavior unverified.

## 0.9.6 Import and caller preview

Run these from a built checkout. The first test needs only Python and the built helper. The second uses an existing FFmpeg to **generate** additional inputs. The decoder runs separately.

```powershell
python -X utf8 tests/CodecImportTests.py build/Relay/RelayCodec.exe --no-ffmpeg
python -X utf8 tests/CodecImportTests.py build/Relay/RelayCodec.exe --require-ffmpeg
.\tests\CallerTests.ps1 -RequireOpus
```

[Import checks](../tests/CodecImportTests.py) cover stereo markers, mono rate conversion, very short clips, malformed and incomplete files, and output cleanup. [Caller checks](../tests/CallerTests.cs) exercise four Opus modes with FFmpeg hidden and lengths either side of packet boundaries. See [the decoder](Engine.md#local-decoding) for format selection.

A separate Windows run compared generated clips and exported four WAV windows per successful import. The fixtures included mono and stereo markers, audio in video and very short inputs. Windows codecs and local FFmpeg builds vary.

| Observation | 0.9.5 | 0.9.6 |
|---|---:|---:|
| Valid files opened with FFmpeg hidden | 39/57 | 56/57 |
| Valid files opened with FFmpeg available | 57/57 | 57/57 |
| Start offset of the 48 kHz MP3 marker | +1,729 frames | 0 frames |
| Length of a 479-frame MP3 with gapless metadata | 2,928 frames | 479 frames |

The new importer rejected 11 malformed, missing or unsupported controls. All 452 exported windows matched the cached audio after 16-bit conversion. That comparison covers 741,748 frames. It checks trim accuracy separately from decoder timing.

**Remaining cases.** The MKV video needed FFmpeg here. With FFmpeg available, markers aligned for the MP4, M4A, MOV, M4V and WebM samples. An elementary AAC sample retained 1,024 leading frames. A WMA marker gave a weak match. One 23-frame MP3 decoded to 47 frames in both Relay and the reference decoder. No test establishes exact timing for arbitrary encoders. Damaged streams without length metadata may still open partially. Existing library audio stays unchanged until you reimport.

## 0.9.5 Live pad timing and setup

Run [LateCueTests](../tests/LateCueTests.ps1) and [CueOwnershipTests](../tests/CueOwnershipTests.ps1) after building the release engine. Both use a disposable library, the production desktop and simulated output. The first delays control traffic, reads generated PCM and checks both the one-millisecond tap and a late reply to an on-time start. The second holds a positive result while another press, a voice change or a Stop arrives. A separate [native suite](../native/tests/CueDeadlineTests.inl) stalls the render side, checks that existing audio and clock cues continue and exercises receipt reuse. These tests cover the decision to start. They do not measure headset or call latency.

[ExportBoundaryTests](../tests/ExportBoundaryTests.cs) compares 160 WAV exports to cropped controls. It also checks a held destination, cancellation and staging cleanup. The offline writer retries only [Windows error 1175](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew), where both filenames remain intact. The waits are 10, 20 and 40 ms. A sharing violation still fails immediately.

[SetupWindowTests](../tests/SetupWindowTests.ps1) checks Cancel, Escape, window close and accessibility activation in four languages. The [snapshot tests](#library-snapshots-and-interrupted-upgrades) cover migration failures.

## 0.9.4 Voice recovery

Use a matched engine and worker. The private memory layout changed. The default offline suite includes these checks.

* `native/tests/WorkerWake.ps1` fills the outgoing queue before 2,048-frame switches, live retries and replacement after an exit. The new voice must arrive with zero stale samples and no missing packets.
* `tests/WorkerStall.ps1` freezes the conversion loop while its process stays alive. A recent heartbeat or a late answer from the previous request must never release the lock. A later selection resumes the original worker. Stop and Clean remain available.
* `tests/NeuralLatchTests.ps1` exercises the desktop with a blocked startup, removed worker and damaged personal profile. It checks muted speech, radio fallback, stale and repeated clicks, then repairs the profile and retries.
* `tests/PackageRetry.py` times a deliberate reselection after worker exit using simulated audio frames. Its 100 ms limit is for the response to the selection. Device latency, the buffer filling with converted samples and recognition by a call receiver are separate measurements.

The large-buffer fixture on the 0.9.3 source lost two packets and returned 512 incorrect samples in each of three switch scenarios. The updated client had zero overflows, misses or wrong samples in all three. The first-press investigation also separated a late meter reading from the first audio block containing a pad. Relay now asks the .NET runtime to [prepare](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.compilerservices.runtimehelpers.preparemethod?view=netframework-4.8.1) the gesture handler and the [async method body](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.compilerservices.asyncstatemachineattribute?view=netframework-4.8.1) once during preloading. This background task never sends a play command. A press that arrives immediately can still incur compilation work.

## 0.9.3 Soundcheck, keyboard access and held scenes

Build the Release binaries first. Run these checks from the project root. The keyboard tests need permission to create a private Windows desktop. They leave the visible desktop in place.

```powershell
.\tests\SoundcheckTests.ps1
.\tests\InputCalibrationTests.ps1
.\tests\KeyboardTests.ps1
.\tests\AccessLayoutTests.ps1
.\tests\SceneStress.ps1
```

- [Soundcheck](../tests/SoundcheckTests.cs) verifies the generated three-second stereo pattern, including the silent gaps and equal-power center. A hidden panel uses the simulated engine to check monitor playback, unchanged dry B1 levels and cancellation during loading or on close. A generated right-channel reading requires confirmation and leaves output disarmed. The test rejects stale choices after changes to the input, connection or arm state. The [calibration tests](../tests/InputCalibrationTests.cs) cover additional meter patterns.
- [Keyboard navigation](../tests/KeyboardTests.cs) and [layout](../tests/AccessLayoutTests.cs) use generated libraries and WPF keyboard events. The layout test checks focus, scrolling, reduced motion and the path from **F1** to the handbook, Audio setup and Soundcheck in English, German, French and Spanish. It also checks labels, control sizes and accessible names at 200% in four window sizes from 612 × 482 to 1,150 × 810 logical pixels. Add `-Frames` to the layout or Soundcheck command to save offscreen views.
- The [held scene test](../tests/SceneStress.cs) runs 1,000 pairs on an isolated simulated engine. MIDI notes and gamepad button states enter the production input handlers directly. Each cycle releases the older scene, checks the surviving voice and loop, then simulates unplugging the other controller. Distinct pad levels identify the actual combination in the mix. Ten extra rounds cover unplugging the newer controller first, Clean while both pads continue, Stop, mute and explicit rearming. One full run verified 3,161 mix observations and 2,080 unique pad starts in 78 seconds. Use `-Smoke` for four cycles and one extra round.

These checks do not measure headphone wiring, speech intelligibility, physical USB disconnect timing or screen reader output. For a private listening check, follow [Soundcheck](Handbook.md#soundcheck). Test a screen reader separately with [keyboard navigation](Handbook.md#keyboard-and-controllers).

### Phone pairing and interrupted controls

Stop any running bridge first. Run `tests/PhoneTests.ps1` with loopback ports 47632 and 47633 available. For the optional Chromium check, follow [remote verification](Remote.md#verify).

- [Phone tests](../tests/PhoneTests.cs) exercise a real HTTPS connection on the local PC with simulated audio. They check that a malformed release from another client cannot stop a pad, a malformed release from the paired client clears its own holds and a release can still get through when ordinary requests reach the limit.
- [Browser tests](../tests/PhoneWeb.cjs) simulate three consecutive rate-limit responses. The browser must pause between attempts, keep the session, leave Stop and Mute available and recover without a new code. The browser uses a disposable loopback certificate and simulated touch.

To check desktop cancellation manually, start pairing in **Simulation** and choose **Cancel pairing** while **Preparing certificate…** is visible. A QR code should never appear for the cancelled attempt. After the QR code appears, closing the panel hides the code and leaves pairing open. Use **Cancel pairing** to end it. Simulation accepts connections only on this PC. Verification with a real phone, camera, Wi-Fi network and browser certificate viewer remains separate.

## 0.9.2 phone and timbre checks

These are generated-data observations on a Windows machine under shared load. They describe the recorded runs. The eight-hour run, an actual handset on a private subnet and live microphone comparisons are separate checks.

| Test | Result | Remaining check |
|---|---|---|
| [Phone transport](../tests/PhoneTests.cs) | A pinned test certificate on loopback, one-use code, five failures, distinct credentials, mute and arm restrictions, scene release, revocation and search across 50,008 generated pads passed. | Router isolation, Windows network prompt and certificate inspection on real devices |
| [Browser controller](../tests/PhoneWeb.cjs) | Headless Chromium with simulated touch, a generated library, four locales, light and dark themes, 320, 393, 810 and 844 pixel widths. Actual selection, hold, release, mute and disconnect passed. The browser fixture accepts its disposable loopback certificate. | Android and iOS, mobile browser chrome, assistive technology and hand comfort |
| Desktop pairing | 64 hidden WPF assertions. An independent QR reader decoded 16 complete screens in four languages, including the 612 × 482 layout. | Physical camera scan and end-to-end Wi-Fi |
| [Timbre files](../tests/TimbreLibraryTests.cs) and [controls](../tests/TimbreUiTests.cs) | Unicode names, 128 saved profiles, damaged records, denied overwrites, backup loss, guarded imports and simulated voice controls. | User recordings, native file dialogs and live voice quality |
| [Alternating timbres](../tests/TimbreSwitch.ps1) | Five runs of 100 selections and five disk-only controls. All 1,034,240 comparison frames matched within two PCM counts. An earlier worker produced genuine audio gaps. | Deadlines on the listener’s hardware, especially under heavy CPU load |
| [Worker wake](../native/tests/WorkerWake.ps1) | Two deliberately CPU-contended trials with a paced producer had zero of 480 late packets on the revised worker. The old worker had 327. The three-miss protection remains enabled. | Real scheduling, performance on other CPUs and microphone latency |

Run `tests/PhoneTests.ps1` after building Relay. For touch emulation with Playwright, see [remote verification](Remote.md#verify). To repeat the separate timing-sensitive voice trials, use `tests/TimbreSwitch.ps1 -RebuildWorker` and `native/tests/WorkerWake.ps1 -Load`. A stalled producer can change the outcome. Keep individual failures in the report.

## 0.9.1 recovery while muted

After building the Release engine, run these checks from the project root. They use generated signals, private test processes and an in-memory Potato fixture. They do not connect to the installed mixer.

```powershell
.\tests\PotatoTests.ps1
.\tests\EngineLifetimeTests.ps1 -UseBuiltEngine -Config Release
python .\native\tests\OwnerWatch.py .\native\out\Release\RelayEngine.exe ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
.\tests\RecoveryUiTests.ps1 -NativeConfig Release
```

- The [Potato fixture](../tests/PotatoTests.cpp) checks disarmed shutdown and two recoveries after armed or muted desktop loss. Three clients issue concurrent requests. It checks all eight B1 planes for silence, verifies that the callback stays registered and rejects a stopped clock, changed routes, a locked session and duplicate claims.
- The [lifetime test](../tests/EngineLifetimeTests.cs) starts actual desktop and engine test processes with simulated audio. It exercises normal shutdown, duplicate refusal and abrupt desktop exit. It checks the original engine process survives a second desktop loss while muted and requires a separate unmute and arm.
- The [pipe test](../native/tests/OwnerWatch.py) races two new desktops, leaves 1,024 status replies queued on another connection and checks that stale commands cannot unmute or quit the replacement session. It repeats recovery after the winning process exits and tests a different executable path.
- The [recovery UI test](../tests/RecoveryUiTests.ps1) checks the recovery panel in English, German, French and Spanish at 1,150 × 810 and 612 × 482. It checks accessible button names, the disconnect warning, cancelling release, recovery in the original process and confirmed disconnection. Add `-Frames` to save the offscreen views.
- The [app replay UI test](../tests/AppReplayUiTests.cs) checks full and compact status text, tooltip and accessible help for route changes during recording. It exercises mute, faults and active voice states in four languages.

For manual checks, follow [Recover after a desktop crash](Handbook.md#recover-after-a-desktop-crash). A surviving audio engine and valid callbacks are essential. These fixtures cannot demonstrate downstream privacy if the engine or mixer itself stops.

### Measuring accessible search

On one private, non-input Windows desktop the unmodified 0.9.0 package took about two seconds to accept **SetValue** or **Invoke** through both managed and native Windows UI Automation. A second observer still received at least 129 window replies and 129 search-value reads during each of ten automated actions. Disabling automatic focus or changing the client connection timeout to 250 ms left the delay in place.

In two matched trials with 50,000 distinct files, the median time to find the expected enabled pad was 2,197 ms over 20 automated actions and 123 ms over 20 text or Escape messages sent directly to the focused private window. Both paths checked the result through UI Automation. Report the two paths separately. Neither tests a physical keyboard, a screen reader on the interactive desktop or the time when pixels reach the screen.

## 0.9.0 app replay

The default suite checks 5, 15 and 30 seconds of stereo history, ring wrap, gaps, startup and stop boundaries, dropped timestamps, source identity and exit, rejected transfers, the review and save steps, and the board and tray commands in four languages. The native and desktop tests use synthetic sources. The tray tests exercise the menu in memory.

For a separate Windows check, use a spare, idle playback device disconnected from any call, stream or live mixer. Supply its exact name. The first command mutes only the generated sessions and expects no clip. The second **plays three quiet markers** and tests both channels, exclusion of a sibling process, expiry of old audio during silence and target exit.

```powershell
.\tests\ReplayIsolation.ps1 -Endpoint "Exact playback device name"
.\tests\ReplayIsolation.ps1 -Endpoint "Exact playback device name" -QuietPlayback -LongWindow
```

On one Windows PC both runs passed on an independent loop-back output. Two child processes played 600 and 940 Hz while a separate source played 1380 Hz. On both channels the selected signals measured above 6 PCM units and the excluded signals below 0.02 in the first measurement. Windows returned up to one PCM16 unit of noise for muted sessions. The app rejects windows containing only values from −1 to +1 and preserves those samples inside a real clip.

[Windows process loopback](https://learn.microsoft.com/en-us/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/) needs build 20348 or later. A process tree can include several tabs or windows. Test the specific app before relying on it. These tests do not establish compatibility with every browser, game, protected source, physical tray, sleep transition or audio driver.

## 0.8.9 sharing and trim boundaries

After building Relay, run the sharing fixtures from the repository root.

```powershell
.\tests\ShareTests.ps1
```

- [WAV boundary tests](../tests/ExportBoundaryTests.cs) compare 160 renders against independently cropped controls. They exercise tiny and long sources, warm and deliberately incorrect caches, equal-length shifts, speed, pitch, reverse and fades. A positive end that rounds to zero frames is rejected. Only an explicit zero end represents the rest of the source.
- [Pack tests](../tests/SharePackTests.cs) compare 224,000 stereo sample values, reopen a separate recipient library, reset edits and check whether original media or text leaked. They exercise a damaged later source, cancellation, reimport, private audition and stopping during preparation.
- [Manifest checks](../tests/PackManifestTests.cs) reject repeated keys, including escaped and case variants, null rows and invalid IDs before the import dialog. A valid editable board still round-trips with shared media.
- [Offscreen tests](../tests/ShareUiTests.cs) exercise the export controls on temporary data. Simulated playback checks cannot establish headphone isolation on a physical device.

The new UI defaults to rendered copies. Previously exported WAV files and editable packs keep their original contents. Follow the [sharing guide](Handbook.md#share-only-the-audio-you-selected) to create a fresh file.

## 0.8.8 muted microphone strip

Build the current engine first. To repeat just the new [Potato workflow](Handbook.md#play-pads-while-your-mic-strip-is-muted), run the following from the root.

```powershell
.\native\tests\MutedStrip.ps1
.\tests\StripRouteTests.ps1
```

- A simulated host exercises 131,526 combinations of routing, mute, solo, return levels and failed reads. A nonzero test signal on every B1 plane makes any dry leak during pad playback visible. The test compares over 11 million output samples, including the stop fade, private A1 preview and 17 fault cases.
- The mixer suite compares more than 84 million samples across layouts and sample rates. It tests stale unmute requests, 64 concurrent exits and a full 1,024-trigger queue.
- Controller and offscreen desktop tests cover consent, reconnect, cancellation of previously delayed pads, four languages, compact mode, microphone controls, App mute and explicit recovery. The remote browser fixture also checks the pads-only label and voice selector.

The new checks need no live audio hardware. Receiving-app isolation with a muted physical strip, timing of real mixer updates and the result of losing the host still require supervised tests. An insert cannot maintain mute once the host stops calling it.

## 0.8.7 large libraries

- [Offscreen desktop tests](../tests/DesktopUiTests.cs) open real 499-pad and 500-pad fixtures on both sides of the startup threshold. They check German preferences, saved board order, ready pins, missing audio, deferred peaks and disarmed state. An invalid ID must abort without leaving a window or overwriting settings.
- [Storage tests](../tests/StorageFaultTests.cs) compare the old checksum, multibyte names, malformed cache entries and the original JSON. The tests also cover 64-bit IDs that would look like valid pads if truncated, unavailable indexes and incomplete search data.
- [Search tests](../tests/SearchMatchTests.cs) compare incremental ranking with a complete sort, including ties, large batches, edits and undo. The [timing examples](Performance.md#startup-and-search-in-087) use generated libraries and a simulated engine.

## 0.8.6 global shortcuts, pad numbers and meters

- [Signal tests](../native/tests/SignalTests.inl) publish 200,000 changing sets of input levels, correlation and output peaks. The status panel now reads them and the calibration sample number from one audio block. Previously, a poll during a callback could show different input and B1 levels during [private scene playback](../tests/SceneAuditionTests.cs).

- [Emergency control](../tests/EmergencyTests.cs) sends Stop and Mute to the same entry point as the global keyboard worker, with the WPF dispatcher deliberately blocked. A second connection observes the simulated engine. The test covers old previews, overlapping commands, exit and disconnect warnings, the first Mute immediately after reconnect, delayed loading, stale unmute attempts, preserving a selected voice and explicit rearming. It runs without registering keys.
- [Native command ordering](../native/tests/CutBarrier.py) delays the normal control connection and checks 1,024 status replies and 516 stale commands per action. A newer ticket supersedes the older one. The test also checks disconnect, lost ownership, a private phrase and recovery.
- A separate private Windows desktop trial posted Windows hotkey messages directly to Relay's own registered targets. During a 500 ms UI stall, the 0.8.5 baseline let a 293 ms cue play. The 0.8.6 candidate stopped before the cue for both shortcuts. This isolates message delivery and simulated mixing. Physical key latency, the audio device and the receiving app remain separate checks.
- [Pad identity](../tests/PadIdentityTests.cs) checks a deleted highest pad across restart, legacy scene and controller references, imports, undo, failed writes, reserved identifiers and folder scans. Rejected audio and board imports must remove newly copied audio while preserving existing files through a cold restart. A deleted number known only to an external application cannot be recovered during migration.

## 0.8.5 scene timing

- [Mixer tests](../native/tests/TimelineTests.inl) compare every output sample across 66 combinations of sample rate, callback size and rendering path. They cover same-frame order, direct and overlapping copies, all 64 start bits, queue pressure, retained references, cancellation and fault recovery. The private 48-frame renderer is independent of the 64-frame minimum for physical blocks.
- [Protocol tests](../native/tests/ClockProtocol.py) check actual simulated mixer output, malformed commands, atomic validation, cache replacement, deadlines, protected voices and interrupt paths. [Offline audition](../tests/SceneAuditionTests.py) checks odd milliseconds and fades down to one millisecond.
- [Desktop tests](../tests/SceneClockTests.cs) switch clocks in four languages, open a fade from its marker, delay preparation and evict a clip. A deliberate 500 ms UI pause covers the second start, ramp and stop. All 48,500 sampled positions must match the generated right-channel mix within 0.000080, accounting for the simulated microphone and 16-bit recording. These checks cover relative timing after submission. Physical keys during a UI stall, real output latency and game performance still need independent testing.

## 0.8.4 holds, capture and calibration

- [Held pad tests](../tests/PadHoldTests.cs) use generated audio. Two inputs can control the same pad. Check that release, cooldown, an unfinished load, a delayed start, a new scene, mute and reconnect all respect the original press. A missing note-off or unplug on a physical controller needs a separate trial.
- [WAV commit tests](../native/tests/MixExportTests.cpp) interrupt a file after flushing the samples, before publishing it. The engine rechecks the recording ticket, route and owner. A rejected export closes its staged file with deletion pending. This does not guarantee secure erasure on storage.
- [Channel checks](../tests/InputCalibrationTests.cs) exercise a live route, pending arm requests, the wait for fresh status, cancellation on close, invalidation and opposite polarity using synthetic meter windows. The test never opens hardware.
- [Keyboard checks](../tests/KeyboardTests.cs) inspect the pad menu, its commands and focus behavior. [Storage tests](../tests/StorageFaultTests.cs) limit SQLite pages in a disposable library to trigger a failed save without filling a disk.

## 0.8.3 scenes and search

- [Scene level tests](../tests/SceneRampTests.ps1) exercise the editor, late locks, overlapping starts, private rehearsal, a synthetic live mix, an offline audition and restart. [Mixer cases](../native/tests/RampTests.inl) measure sample-counted transitions. [Scene rendering](../tests/SceneAuditionTests.py) checks complete and malformed data.
- [Spoken cues](../tests/SceneSpeechTests.ps1) exercise the template editor and use an installed desktop speech voice for local rendering when available. They require no physical output.
- [Search comparisons](../tests/SearchMatchTests.ps1) check exact ordered results. [Responsiveness tests](Performance.md#reproduce) include a separate pressure workload. The performance targets remain open under heavy load.

## 0.8.2 cancellation and timing

- [CancellationTests.ps1](../tests/CancellationTests.ps1) issues a play and a release before the next callback on live and private paths. With 0, 63 and 512 intervening control changes an earlier simulation produced 144, 656 and 4,240 unintended frames respectively. At 1,023 the release was rejected. All four cases now accept the release and produce silence. The test also covers delayed stream delivery, reference lifetime, 1,200 concurrent stop and retrigger trials, generation changes, wraparound and heap use.
- [VoiceHoldTests.ps1](../tests/VoiceHoldTests.ps1) exercises momentary selection, keyboard events, capture loss, Clean, nested holds and disconnection. The offscreen fixture does not establish physical mouse acquisition.
- [TalkTimingTests.ps1](../tests/TalkTimingTests.ps1) checks a generated marker after a 300 ms delay, interrupted cold loads, mute, disarm, gestures and silent practice. It does not measure a chat service or physical key.
- [KeepReadyTests.ps1](../tests/KeepReadyTests.ps1) checks reservations for a whole performance, including 768 candidate references, missing files, memory projections and retained choices. The menu and panels are checked in four languages.

## 0.8.1 output isolation and ready sounds

The [native layout tests](../native/tests/PlaneSafetyTests.inl) provide synthetic buffers with shared and partially overlapping destinations, invalid inputs and the Windows adapter’s silent sinks. These cases check that private cues cannot enter B1 through a shared destination, that invalid layouts stop new playback, and that app mute still silences identifiable B1 outputs when a different plane fails. The tests do not establish how a real driver behaves after it loses a callback.

Run `./tests/KeepReadyTests.ps1` after building. The [cache trial](../native/tests/PinCache.py) loads 44 eight-second clips into a simulated engine. At 48 kHz their samples exceed 128 MiB. The oldest protected entry must stay resident and the oldest unprotected entry must leave. Other cases include the reservation limit, short file tails and playback during removal. The [desktop suite](../tests/KeepReadyTests.cs) exercises game pauses, replacing a trim, rapidly cancelling requests, reconnecting without playback and four localized panels.

The [offscreen board tests](../tests/DesktopUiTests.cs) now set and restore their own thread’s modifier state around clicks. Ctrl-click and Shift-click should select. A plain click while disconnected should show the connection message. All three must keep playback off.

## 0.8.0 private scene mix and short peaks

- [Scene rehearsal](../tests/SceneAuditionTests.ps1) combines a synthetic temporary phrase with a saved scene. It checks private monitoring, arm rejection, cancellation, unchanged usage counts and a second audition. The native stream tests cover isolated trigger timing, gain, linked voice priority, held endings, malformed data and capacity errors.
- [Prefix tests](../tests/MediaPrefixTests.ps1) compare bounded reads with normal pad preparation. They cover short clips, long sources, reverse, speed and pitch changes. [Scene actions](../tests/SceneActionTests.ps1) check deterministic random choices, prompts, overlapping holds and cancellation.
- [Signal tests](../tests/SignalTests.cs) check the optional one-second maxima across mute, route changes and gaps. [Search measurements](Performance.md) distinguish search cost from drawing the first board image.

The new scene worker opens no audio devices. The simulator tests do not establish end-to-end delay, real controller timing, private hardware monitoring or remote call delivery.

## 0.7.0 comparisons, mixer levels and profiles

The following checks run with the offline suite. Use `-RequireSpeech` on [ProfileWorkTests.ps1](../tests/ProfileWorkTests.ps1) to require an installed US English recognizer and a Windows voice.

- [Quick editor](../tests/QuickCompareTests.cs) uses a private desktop for keyboard focus and the simulated audio engine for monitor isolation. A generated 48,000-frame B1 test checks that comparison audio stays out of the send. Three synthetic A/B pairs match within 0.0001 LUFS in the test fixture. Real perceived loudness can differ.
- [Signal check](../tests/SignalTests.cs) verifies old and new replies, stale data and four languages. [Mixer tests](../native/tests/SignalTests.inl) include simultaneous readers and generated Windows queue interruptions.
- [Held endings](../tests/SceneEndTests.cs) check the synthetic mix, overlapping scenes, 1,000 cancel and re-press cycles, stale releases, focus and simulated controller loss.
- [App profiles](../tests/ProfileWorkTests.cs) exercise two different mapped boards, a busy loader, 1,000 changes to the foreground match, cancellation, queued speech, private backup cleanup and live controls while offline work waits. Inputs are simulated. No actual game, controller or Windows device is measured here.

## 0.6.5 backup paths

A clean rebuild in a deeply nested directory produced a 253-character temporary database name. In the 0.6.4 desktop process, Windows SQLite could open a 251-character target but failed at 252 on the test PC. The new backup uses a short random sibling filename in the same folder. [Storage tests](../tests/StorageFaultTests.cs) replace and reopen a long database name. [Library tests](../tests/LibraryTests.cs) replace and restore a ZIP with a long destination name. Normal Windows limits still apply to the full destination, its directory and the media tree.

## 0.6.4 recording, recovery and emergency controls

The standard suite includes the [phrase controller](../tests/PhraseTests.cs), [tap and preview planes](../tests/PhraseTests.cpp) and [capture review](../tests/CaptureReviewTests.cs). The selected-app fixture substitutes a local helper that generates a WAV. These checks do not capture real applications. Run individual checks after building the release.

```powershell
.\tests\PhraseTests.ps1
.\tests\CaptureReviewTests.ps1
.\tests\LibraryTests.ps1
.\tests\StorageFaultTests.ps1
.\tests\Test-DesktopUI.ps1 -WithScenes
```

- **Temporary rehearsal** checks three rates and three channel choices. Nine generated cases preserved 116,441,856 samples bit for bit while exercising the private tap, playback and interruptions. Tests also cover denied arming, silence, changed route, expired session and no phrase files.
- **Review before saving** checks sample-accurate range export, cancellation during a save, disarm, lock, replay, restarting a recording quickly and stale file cleanup. Closing the review keeps it available for later in the session. Closing the voice comparison discards its temporary phrase.
- **Recovery** tests linked sounds, deleted media, wrong hashes, late collisions, cancellation and retention of editor state. The [memory trial](Performance.md#libraries-with-many-different-sounds-in-064) describes the two 50,000-pad fixtures.
- **Clean** failed a new test with 1,024 queued voice changes on the previous implementation. The updated mixer restores dry stereo with both a live pad and a private preview still playing. A newer voice lock still takes priority. Overlapping scenes keep their sounds until release or Stop. [Signal check](Signal.md) estimates load using each individual block's period.

An early five-minute run stopped after one 19.43 ms callback against a 10.67 ms period. The failure appeared by 153 seconds with 14,572 active callbacks while other suites were running. No drops or overflows were reported. The measurement includes scheduling delays. It does not isolate a cause or establish what a caller would hear.

## 0.6.3 short sounds and idle memory

- [Voice timing](../native/tests/VoiceTimingQuality.cpp) checks 1,408 short neural attacks against the direct pitch reader and the local CPU worker. It varies silence before a 4 ms impulse. It also checks sustained onset after a quiet gap for Automaton, Submarine and Tremolo. This measures a generated signal inside Relay. End-to-end call latency and speech quality require a separate listening test.
- [Audio preparation](../native/tests/PreparationTests.inl) covers 44.1, 48 and 96 kHz, wraparound at each replay length, capture, overlapping reads, disconnection and reuse. [Host tests](../tests/PotatoTests.cpp) include a callback that outlives a failed startup.
- [Library recovery](../tests/StorageFaultTests.cs) tests missing and damaged waveform rows, replacement before first view, deletion, undo and serialization. [Large-library trials](Performance.md#reproduce) include an optional 50,000-file check. [Keyboard checks](../tests/KeyboardTests.cs) exercise the drawing preference and [integration](../tests/Integration.cs) verifies persistence.
- These are short, isolated tests. The eight-hour run remains a separate opt-in check. A simulated host does not verify a physical mic, downstream game processing, graphics load during a game or the experience of using a screen reader.

## 0.6.2 worker recovery and controls

The [native regression](../native/tests/VoicePrivacyTests.inl) interrupts a synthetic learned voice. It checks both rack orders, held audio in the pitch processor, explicit fallback, a pending selection, and a continuously playing pad. The [package trial](../tests/PackageRetry.py) checks the engine and worker extracted from the release. It verifies the archive against the hash you supply, starts a private synthetic host and interrupts only its own temporary worker. Use a trusted package and release checksum. The test never opens a microphone.

~~~powershell
$archive = '.\dist\Relay-Windows-x64.zip'
$sum = ((Get-Content .\dist\SHA256SUMS.txt | Where-Object { $_ -match '  Relay-Windows-x64\.zip$' }) -split ' ')[0]
python .\tests\PackageRetry.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) $archive $sum
.\tests\KeyboardTests.ps1
.\tests\StorageFaultTests.ps1
.\tests\ResponsivenessTests.ps1 -Label performance -Pressure
~~~

The synthetic input is 200 Hz. During the outage only, a 125 Hz modulator before Echo creates 75 and 325 Hz components. The program checks for silence during the pause and the return of a healthy carrier. In the first recovery window the larger component must stay below 2% of the fresh carrier. The original 0.6.1 package failed this test. The separate native trial uses silent input after the retry to isolate residual audio.

The keyboard suite exercises narrow layouts, explicit selection state, names in four languages, trim and level controls, keyboard focus and status notifications through Windows automation. This checks what the app exposes. Listening with Narrator or NVDA remains a separate trial. The Potato test uses a fixture to verify that an invalid route clears old levels and playback positions. It leaves the installed mixer alone.

## 0.6.1 microphone, focus and recovery

A private Windows B1 receiver test found a false failure in the old fixed-level assertion. The device had its own recording attenuation. The [replacement](../tests/B1Levels.py) predicts the receiver level from the generated pad and the measured Windows gain. It requires a flat, unmuted Potato master, checks both channels, rejects incorrect duration or a missing quiet interval and checks the private cue separately. It never writes a recording. The detector's default run is synthetic.

In one isolated pre-release trial the one-second cue arrived on both B1 channels within 0.01 dB of the prediction. During the transition from preview to armed playback a different headphone-only frequency stayed more than 50 dB below the live cue on both channels. A separate supervised trial confirmed speech at the Windows receiver during Clean and Dispatch, including an overlapping pad. The first attempt lacked enough speech in the second interval and was repeated with an explicit Start button. These are local receiver observations. They do not measure intelligibility at a remote listener, game latency or suppression inside a calling app.

~~~powershell
.\tests\EngineLifetimeTests.ps1 -UseBuiltEngine -Config Release
.\tests\NeuralLatchTests.ps1
.\tests\KeyboardTests.ps1
.\tests\InputCalibrationTests.ps1
.\tests\StabilityTests.ps1 -Seconds 300
~~~

Keyboard tests require permission to create a private Windows desktop. They use synthetic keyboard events, automation peers and WPF rendering at 96 and 192 DPI. The program never switches the visible desktop. The worker and lifetime tests interrupt only their own test processes.

The [stability harness](../tests/StabilityTests.ps1) runs two hidden synthetic sessions in a unique build directory. One is idle. The second runs Dispatch with 16 stereo loops, ducking and monitoring. Each logs total machine CPU percentage, private memory, callback counts, timing bounds and overruns. The active session also checks emergency mute. A full unattended run uses **-EightHours** after building the release. Use **-Build** to compile first. Keep Windows awake. Interrupted runs fail. The simulator does not open the microphone or replace a separate test under an actual game workload.

## 0.6.0 levels, voices and rapid search

Run these tests separately after the regular build. Leave the studio offline. All use generated audio or temporary test library entries.

~~~powershell
.\tests\LoudnessTests.ps1 -RequireFFmpeg
.\tests\MatchingTests.ps1
.\native\tests\VoiceTiming.ps1
.\tests\TimingLabels.ps1
.\tests\ResponsivenessTests.ps1 -Mode legacy -Label firstpass
.\tests\ResponsivenessTests.ps1 -Mode warm -Label firstpass -Saturated
~~~

- The [loudness reference tests](Loudness.md) compare integrated, momentary, short-term, sample peak and true peak readings against FFmpeg on six generated files. All 30 readings matched within 0.05 of the displayed LU or dB value. The [level matcher tests](../tests/MatchingTests.cs) exercise trimmed sections, steady loops with fades and overlapping seams, silent or missing pads, changes to the saved level, undo, A/B and localized controls.
- [Voice timing](VoiceTiming.md) measures the microphone onset separately from the time spent processing a block. All 3,456 brief attacks passed on the fixed processor. Three profile runs of 21 × 8,192 blocks each had zero periods over budget with 16 concurrent sounds. The picker [label check](../tests/TimingLabels.ps1) reads the generated CSV. These numbers exclude the physical audio path.
- The separate accelerated eight-hour-equivalent run of 2.7 million blocks had a 33.2 µs median, 94.9 µs p99 and 232.4 µs p99.9. Sampled private bytes stayed at 50,290,688 after warmup. One block reached 17.36 ms, missing the 10.67 ms period. That fails the zero-miss target.
- [Rapid search measurements](Performance.md) include all visible WPF cards. A further run during concurrent tests measured 31.11 ms p95 normally and 44.55 ms p95 for continuous input. The first board drew at 898.9 ms. The first pin was acknowledged at 1,041.5 ms, which exceeded the 1 s goal. Timings vary with other workloads.

## 0.5.0 recording, clock and large boards

The [mix tests](../native/tests/MixTakeTests.inl) compare a take against the processed stereo output with live sounds and an independent private preview. The [export interruption test](../native/tests/MixExportTests.cpp) interrupts after the file flush. The [receiver suite](../tests/ReceiverTests.py) exercises WASAPI guard logic with generated input. The [panel test](../tests/MixReviewTests.cs) verifies paired captures and requires disarming for private review. These tests run without any active hardware. See [Mix check](Receiver.md) for a manual receiver trial.

The earlier, pre-0.9.8 gesture benchmark sent 100 presses through the desktop gesture dispatcher to a ready cached pad. It timestamped the first observed output peak and checked the actual sample position in a ten-second simulated recording. The observation includes polling delay and excludes physical key input, driver and receiver latency. The original software clock measured 16.45 ms at p95. A [private high-resolution timer](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-createwaitabletimerexw) measured 10.31 ms at p95 on the same host, compared with a 13.67 ms target. Both runs produced exactly 100 distinct pulses. The change only affects simulation. Actual device callbacks remain on the device clock.

A 2,700,000-block optimized run in development measured p50 34.4 µs, p99 98 µs, p99.9 228 µs and a maximum of 12.06 ms. One block exceeded its period. The zero-miss target remains open. In a separate five-minute real-time simulation the active app and host averaged 0.143% of total CPU over 16 logical processors and peaked at 116.7 MiB private memory. One of 28,392 callbacks was late. The idle sample averaged 0.082% and peaked at 98.9 MiB. See [large-library measurements](Performance.md) for the separate startup and interaction tests.

A disarmed ten-second Potato pass reported 940 callbacks at 48 kHz / 512 frames, mean 13 µs and peak 129 µs, with no processing misses. Windows local monitoring and a separate A1-only preview completed with B1 disarmed. In an isolated Windows render test a quiet 997 Hz cue in the mix snapshot and the independent application capture agreed within 0.011 dB. Muting reduced the captured peak at the test frequency from approximately −65 to −132 dBFS. These checks do not establish B1 delivery to a caller. The receiver guard tests use simulated sessions.

A regression test holds the preview loader while discarding a playing check. It requires the old take to stop even while a replacement is waiting, then verifies that a failed replacement cannot block the next check.

## 0.4.0 routing and processing

The [Potato fixture](../tests/PotatoTests.cpp) runs the production adapter against controlled answers, including invalid assignments and a callback owned by another program. [Signal tests](../tests/SignalTests.cs) check the timing report, mute with a stalled control pipe, session interruption and replay privacy. [Priority tests](../tests/PriorityTests.cs) cover overload. See [Listening test](Listening.md) for known-delay and blind-playback checks and [Stem separation](Stems.md) for optional offline model checks. The ordinary suite can run without weights.

A disarmed Potato trial on the development system processed 940 callbacks at 48 kHz / 512 in ten seconds, averaging 15 µs with a 116 µs peak and no observed misses. Private A1 playback and the Windows local monitor worked. The independent receiver check is separate.

The Release build matched its scalar reference in 2,250 block comparisons across 64 planes, with no observed C++ heap calls during processing. With 16 looping sounds the median fell from 86.0 to 33.6 µs in a short comparison. Both paths missed one period in that comparison. A longer optimized run processed 2,700,000 blocks with a 33.3 µs median, 100.7 µs p99, 258.5 µs p99.9, a 16.15 ms maximum and **seven periods over budget**. Sampled private bytes stayed at 49,967,104 after warmup. This failed the zero-miss target. Neither a low median nor a passing functional exit code overrides that result. See the [benchmark details](Engine.md).

## 0.3.0 controls and performance

The default suite also covers [clip editing](../tests/ClipStudioTests.cs), the [voice rack](../tests/RackTests.cs), [copy transport](../tests/TransportTests.cs), [gesture cancellation](../tests/GestureTests.cs), offline handbook search and layered scenes. The UI harness cycles 1,000 pairs of held scenes in alternating release orders. An isolated simulated host separately verifies two sounds with different voice holds, then early release of the older one.

To run through eight hours of **sample data**, use `.\native\out\Release\RelayTests.exe --eight-hour-equivalent` after building. The 48 kHz, 512-frame fixture processes 2,700,000 blocks with 16 looping sounds, Dispatch, ducking and monitoring. Every thousand blocks it also checks pad count, voice, finite stereo outputs and preserved planes. This advances audio as fast as the CPU permits. It cannot measure eight hours of wall-clock stability, device drift, human-perceived quality or gaming impact.

A development run during other build and test work took 252.4 seconds. It measured 72.9 µs median, 240.9 µs p99 and 549.9 µs p99.9. Seven blocks exceeded the 10.67 ms period, with a maximum of 22.48 ms. A concurrent five-minute synthetic app run reported one missed deadline across 26,308 callbacks. The hidden app and host averaged 0.183% of total CPU across 16 logical processors and peaked at 117.2 MiB private memory. These are measurements from one machine. The zero-miss target remains open.

## 0.2.1 storage checks

[Storage fault tests](../tests/StorageFaultTests.cs) impose a small SQLite page limit in a disposable library. They cover an automatic full-database rollback, read-only media backup, missing assets, a blocked pre-upgrade snapshot, failed settings parsing and recovery. No system volume is filled. A failed startup closes the connection before shutdown can overwrite settings.

The 0.3.0 UI run rendered 70 offscreen WPF views with 2,720 checks. A separate layout sweep across 176 cases found no clipped critical controls in 2,000 checks. The Clip Studio suite ran 123 checks and 20 offscreen views. The installer was exercised in a disposable directory. An isolated upgrade test opened the same simulated library in 0.1.0, 0.2.0, 0.2.1, 0.3.0 and again in 0.3.0, preserving eight media hashes.

The development system’s disarmed 0.3.0 Potato run returned 940 callbacks at 48 kHz / 512, mean 33 µs, peak 355 µs, zero reported misses and successful detach. A1 private playback and Windows local monitor checks passed. The Windows application render contained the expected −65 dBFS test signal and returned to baseline on mute. This establishes process output only. That trial did not cover live B1 delivery. See the 0.6.1 trial above.

## Earlier preview evidence

| Check | Observed on the development system | Boundary |
|---|---|---|
| Native [mixer](../native/tests/MixerTests.cpp) | 24 rate/block combinations, 64 planes, preview across arm, mute under queue load, clipping guard and route invalidation | Synthetic host |
| 48 kHz, 512 frames, Dispatch, 16 ready stereo loops, duck and monitor | A release build ran 16,391 synthetic blocks, median 57.3 µs, p99 119.1 µs, maximum 285.2 µs, zero measured deadline misses | One short run. Excludes converters, OS capture and call pipeline. |
| Seven-minute process sample, 16 stereo loops plus Dispatch | Active averaged 0.124% of total machine CPU on 16 logical processors and peaked at 116.0 MiB sampled private memory. Idle averaged 0.064% and peaked at 97.7 MiB. The simulator reported 36,778 active callbacks and zero processing misses. | Controller and engine, hidden WPF window. No driver, tray or game. The simulated clock is slower than the hardware clock. |
| [Desktop](../tests/DesktopUiTests.cs) | 65 offscreen views and 2,527 checks, including four language choices, narrow windows, pad label bounds, 50,000 rows and simulated controller events | No accessibility certification, physical MIDI or gamepad validation |
| [Controller](../tests/Integration.cs) and [scene worker](../tests/SceneTests.cs) | Real SQLite, synthetic pipes, edit and restart, long WAV export, path rejection, local TTS and scene cancellation | Private test libraries |
| [Voice DSP](Voices.md), [caller](Caller.md), [discovery](Discover.md) | Offline pitch, profile and worker tests, Opus path, 7/7 words in one generated English phrase, assisted slicing, mid/side and phase fixtures | Generated fixtures do not establish listener preference or general recognition accuracy |
| [VST3](Vst.md) and [remotes](Remote.md) | Generated plugin delay, crash, timeout and cleanup. Actual loopback API, simulated browser DOM and Stream Deck events. | Third-party effects, physical phone and Stream Deck still need field tests |
| Potato | A disarmed ten-second pass-through at 48 kHz/512 recorded 941 callbacks with no reported deadline misses. Private A1 playback ran with B1 disarmed. | During that earlier run, active clients prevented live delivery verification |
| Windows | Separate 48 kHz/480 local-only run, selected app capture recovered the private test marker, identical output devices rejected | No independent confirmation from a second chat client |
| Installer | 12 offscreen layouts across four languages. Isolated install, reinstall, shortcut, uninstall and unrelated-file retention | No clean-VM certification or code signing |

Additional 0.2 checks include [watcher and backup tests](../tests/LibraryTests.cs), [playback and volume locks](../tests/PadPlaybackTests.cs), [setlist transport](../tests/SetlistTests.cs), [B1 client fixtures](../tests/RouteCheckTests.cs) and [Voice lab](../tests/VoiceLabTests.cs). The standard tests use CPU voice rendering. To verify the optional CUDA path on a compatible NVIDIA device run `.\tests\VoiceLabTests.ps1 -Cuda`.

## Hardware test boundaries

The optional [equipment harness](../tests/WindowsAudio.py) requires a closed Relay app. Its default invocation enumerates devices. Only use the live signal option in a private, isolated session with receiving applications closed. The explicit **--isolated-b1** option sends one quiet second at 997 Hz if all checks pass. Adding **--with-private-cue** also plays a 1997 Hz headphone cue before and during arming. Check that A1 reaches private headphones. The shipping receiver monitors sessions during the three-second test. A new client can appear before detection. Only test in a private environment. Never run this in continuous integration.

Compile the client meter in a Visual Studio x64 developer PowerShell at the repository root.

```powershell
New-Item -ItemType Directory -Force build\Test
cl /std:c++20 /utf-8 /EHsc /O2 /MT /W4 /DNOMINMAX tests\EndpointMeter.cpp /Fobuild\Test\meter.obj /Febuild\Test\EndpointMeter.exe
.\build\Test\EndpointMeter.exe 'Voicemeeter Out B1' clients
```

If the result is nonzero, leave B1 alone. Counts are snapshots. A call app can reconnect. The following command lists devices only.

```powershell
python .\tests\WindowsAudio.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) --list
```

## What still needs field evidence

The most important checks are remote call delivery, hardware mute recovery with an independent receiver, a matched speech comparison, a long gaming soak, driver changes, physical controllers, screen readers and first-time user trials. The device period shown in the UI is **not** end-to-end delay. No claim is made that Relay has beaten other products.

The current version uses CPU spectral timbre conversion and an offline VST3 helper. It lacks a bundled virtual mic driver, real-time third-party plugin graph, arbitrary live neural voice model hosting and a bundled neural separation model. CUDA is optional for offline comparison of the built-in timbre models. Watched folders import new content one way. The [handbook](Handbook.md) describes the available routes and controls.
