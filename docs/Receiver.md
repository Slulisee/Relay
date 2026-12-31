# Hear the B1 mix

Open **Audio setup → Mix check** to check what a Windows recording application can receive from Voicemeeter Potato. Choose the source before recording.

| Source | What you hear |
|---|---|
| **Relay mix** | Processed voice and live pads before the output fader. Private previews stay out. |
| **B1 receiver** | The Windows B1 recording endpoint after Potato's master processing. Every source routed to this bus can be present. |
| **Both signals** | Both recordings for comparison. Their clocks start independently. Compare levels and tone, avoid using them to measure latency or phase. |

Use **Relay mix** in standalone Windows mode. In Potato mode, the B1 receiver can check the existing bus while Relay output is disarmed. The two options that include the processed Relay mix require live output.

## Make a short check

1. Leave calls and stop streams first. Close any apps using B1, including a microphone settings page that keeps its meter running. Use [Check B1](RouteCheck.md) to look for active clients. Connect an unmuted route and finish any recording or preview.
2. Select **B1 receiver**, pick **1 s**, **3 s**, **5 s** or **10 s**, and press **Record B1**. For a comparison select **Both signals** and press **Record both**. Speak briefly. With output already armed you can also trigger a pad during the check. **Discard** cancels the recording.
3. Check the waveform, peak and loudness. If Relay mix looks good while B1 clips, inspect the Potato master gain, EQ and other inputs routed to B1. If B1 is silent, check the bus assignments and mute controls. Silence is a valid result.
4. **Disarm output** before listening. Check that A1 really reaches private headphones. Select **Recorded stereo** to hear the captured pair or a [caller simulation](Caller.md) to estimate the effect of mono, gating or compression. Press the name of the recording to audition it. Nothing plays automatically.
5. Select **Discard take** to clear the check. Closing or minimizing also discards it. No pad is added.

**Keep sensitive audio out of the test.** Disarming Relay can leave the ordinary microphone routed to B1. The check cannot stop another program from opening a stream. Windows may omit a session or deliver a change late. Other buses, hardware outputs, streaming software and remote listeners can be outside the check. A chat service can change the sound further through voice activation, noise suppression, gain control and encoding.

## How Relay checks the receiver

The [receiver helper](../native/receiver/WindowsCapture.h) opens a single shared WASAPI capture stream on explicit request. It has no playback stream, loopback flag, Potato login, route controls or network path. It reads only the first stereo pair, duplicating mono. Supported endpoint formats are 44.1, 48 or 96 kHz, one to eight channels, with 32-bit float or 16-, 24- or 32-bit PCM. The [converter](../native/receiver/Take.h) outputs stereo PCM16 at 48 kHz. Peaks beyond full scale saturate. The conversion uses a 48-tap windowed sinc for 44.1 and 96 kHz.

- Exactly one enabled recording endpoint must match **Voicemeeter Out B1** with an optional Windows device suffix or the complete legacy label **Voicemeeter Output (VB-Audio Voicemeeter VAIO)**. Renamed devices can fail this check. Relay never falls back to the default mic.
- The helper checks sessions before opening the stream and verifies its own unique active session and process before retaining audio. It subscribes to device and session changes, checks sessions about every 25 ms and rechecks endpoint identity and format about every 100 ms. It checks again at the end. Any reported competing client, unknown active owner, incomplete enumeration or new session blocks the take. Even an unrelated device change may conservatively cancel it.
- Gaps in sample positions, packet loss after the first packet, invalid samples, timestamp errors, drift above 40 ms and prolonged stalls discard the take. If the receiver reports a busy device, close other B1 clients and retry. For an unavailable device, check the exact name, Windows microphone access and supported format.
- The receiver buffers audio in memory, stops capture and verifies the result before returning audio over a private process pipe. The helper creates no files. The separate Relay mix and headphone playback paths may use temporary local files. The desktop discards results on cancellation or route interruption. If a crash interrupts a file transfer, Relay retries cleanup of its named mix check WAV and preview files in the local cache on the next launch. This is ordinary file deletion, with no promise of secure erasure.

The [desktop mix check](../desktop/MixReview/Session.cs) rechecks the live session before returning a take. The [engine](Engine.md) captures the actual stereo signal after the local output guard, with no extra A1-only preview and no change to dry microphone replay. In the review panel, Voice gate uses a fixed −36 dBFS threshold. The packaged app includes the [Opus preview](Caller.md). **Stop preview** ends the audition without saving a pad. **Stop sounds**, mute, changing the route, locking the session and sleep cancel an active check. Finishing a take leaves its private review available when you explicitly disarm. The original microphone may remain audible on Potato.

## Helper contract and verification

The [desktop client](../desktop/MixReview/Take.cs) starts `RelayReceiver.exe` with `--capture N` only for an explicit recording or `--fixture N scenario` for simulation. N is a decimal integer from 1 through 10. Redirect all three standard handles to separate pipes, drain output concurrently and keep input open until exit. No file or device argument is accepted.

| Channel | Contract |
|---|---|
| Standard input | Optional ASCII `STOP` or `CANCEL` followed by LF or CRLF. STOP can finish early after at least one frame. EOF during capture cancels the request. |
| Standard error | ASCII lines `READY` after setup, then `DONE` on success. A failure reports `ERR`, a tab and one of `args`, `cancelled`, `pipe`, `missing`, `ambiguous`, `unavailable`, `busy`, `changed`, `format`, `gap` or `empty`. |
| Standard output | One binary WAV of at most 1,920,044 bytes on success. Never accept bytes without a complete valid WAV, both success lines, exit code zero and a still-current request. Cancellation during transfer can leave bytes in the pipe without a successful final status. |

Run the [fixture suite](../tests/ReceiverTests.py) on Windows with Python 3 and the x64 MSVC C++20 Build Tools. The script builds in `build\receiver`. Pass `-Binary` with an existing executable path to skip compilation.

~~~powershell
.\tests\ReceiverTests.ps1
~~~

Fixtures generate tones and silence without initializing COM, opening an endpoint or playing audio. They cover device selection, session notifications, format and route changes, discontinuities, bad timing, cancellation, broken input, early stop, PCM levels, channel selection, resampling, alias suppression and the full ten-second limit. Live WASAPI behavior and private headphone routing need a separate check on the intended setup.
