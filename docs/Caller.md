# Listen as caller

Check a sound or a recorded phrase before sending it to a call. Relay renders the edited region offline. The panel never opens a microphone, enables live output or changes the live voice. Choose **Original** or **Caller** to hear a comparison on the connected headphone monitor. Both controls use the private preview slot. In Voicemeeter mode the destination is A1. Check that your own mixer routing keeps A1 private.

To compare the actual live mix and a Windows B1 return, open **Audio setup** → [Mix check](Receiver.md). This separate tool can record 1–10 seconds on request. The pad editor below always works from an existing sound.

## Compare a recording

1. Right-click a sound and select **Listen as caller**. From **Edit sound**, the same action carries your current trim and edits into the comparison.
2. Select a receiver simulation. Start with **Mono fold-down** to find stereo cancellation, then try **Voice gate** or an Opus setting.
3. Leave **Clean** selected for a soundboard test. To audition a recording through a voice effect, choose a voice and render it. The offline voice uses the current Amount, Pitch, Tone and Room controls from Voice studio. [My timbre](Voices.md) requires an active profile.
4. Choose **Render**. Read the resulting waveform and peak. A large negative mono level change means some of the left and right channels cancel. If the gate closes over quiet speech, try a lower threshold. Rendering plays nothing automatically.
5. Connect a monitor to compare **Original** and **Caller**. **Stop preview** and closing this panel end the audition. **Back to edit** keeps the draft intact.
6. **Save as new pad** adds the rendered audio to your board. The new pad has independent playback settings and no inherited shortcut, group or scene voice. The original remains unchanged. To save a WAV, use **Edit sound → Export WAV** on the new pad.

Keep live output disarmed when you only need a comparison. Existing live microphone or pad activity continues independently. Triggering a saved variant later follows normal soundboard routing.

## What changes in each test

| Test | Processing |
|---|---|
| Mono fold-down | Average the edited left and right channels at 48 kHz. Report the RMS change relative to average stereo power. |
| Phone | Cascade two 300 Hz high-pass sections and two 3,400 Hz low-pass sections with gentle saturation. |
| Voice gate | Detect energy every 10 ms and open above the selected threshold. A short hold, hysteresis and smooth ramps reduce chopped words. |
| Opus | Encode and decode mono audio locally with libopus in voice mode, 20 ms frames and variable bitrate targeting 16, 24 or 48 kb/s. The built-in path reports compressed packet bytes. This excludes network overhead. |
| Gate + Opus | Apply the speech gate before the 16 kb/s round trip. |

The render includes trim, reverse, speed, pad pitch, normalization, gain and fades. Pan affects the original headphone audition only, following the live B1 mix. Rendering keeps the selected duration. Long effect tails can end at the selection boundary. Add a little silence after a phrase to hear the full decay. The limit is 128 MiB of decoded stereo audio for each selection and rendered result, about 349 seconds each.

The result estimates one isolated clip at the receiver. It omits simultaneous sounds, live-bus gain, ducking, the final mix limiter, network transit, packet loss, echo cancellation, app-specific suppression and automatic gain changes. Listen in the intended chat app before relying on a particular result.

The download includes **RelayCodec.exe**. It passes samples through libopus locally and removes encoder delay and final padding before playback. No audio file is written for this round trip. If the helper is missing, Relay can use an existing FFmpeg with libopus on PATH. The fallback shows **KiB Ogg Opus**, which includes the Ogg container. Restore the matching helper from the download if Opus is unavailable. Mono, Phone and Voice gate work independently.

## Reproduce the checks

After building the native binaries, run this from the source root in PowerShell.

~~~powershell
.\tests\CallerTests.ps1 -RequireOpus
~~~

Omit the switch to skip the codec checks if both the helper and FFmpeg are absent. The harness uses a disposable library, generated signals and a synthetic mixer. It never opens an audio endpoint.

On a local Windows x64 run the suite passed all 30 checks. A 1.755-second synthetic clip produced 3,598, 5,054 and 14,967 encoded bytes for the three target bitrates. All 24 processed voices returned exactly 84,219 frames each, including a locally trained test profile. The fake host reported an unchanged B1 peak during a private preview while armed. These results cover the application paths and the installed codec, without measuring any actual call or physical headset.
