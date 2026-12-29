# Match levels

A whispered reaction, a door slam and a looping bed need different levels. Start with a few sounds, listen privately and keep the changes you like. Relay changes the **Gain** setting on each approved pad. Your audio files, microphone gain, routing, sends, pan and normalization settings stay unchanged.

## Try it on three pads

1. Leave the live output disarmed. Select the checkmark by the search box, choose three pads, then **Edit batch → Match levels**. To scan the current results instead, open **Preferences → Library tools → Match levels**.
2. Keep **Loudness target** and start at −23 LUFS. Select **Scan sounds**. Scanning plays nothing. Use **Cancel** or close the panel to abandon the scan.
3. Results show the estimated level before and after each change. The number beside A is the gain adjustment. Select a sound name to see loudness and peak measurements. Use the sliders button to change the target without rescanning.
4. Connect your private headphones with broadcast output still disarmed. Press **A** to audition the saved pad. Press **B** for the suggested gain. A loop repeats until you stop or replace it. The square button stops the preview.
5. Turn off the checkmark for any change you dislike. Review the other pages before pressing **Apply gains**. The count includes all pages. **Ctrl+Z** immediately after applying undoes the entire batch.

An amber number means Relay has left at least half a decibel between the result and the target. For example, a short clip with a loud click can reach the peak ceiling before it reaches the loudness target. Keep the lower level or open Clip Studio to inspect the click.

## Choose a reference

| Selection | What it does |
|---|---|
| Loudness target | Compares the edited sounds with a target from −36 to −14 LUFS. |
| Match first sound | Keeps the first sound in the displayed order unchanged. Uses its predicted live loudness as the target, including current gain, normalization and live send. |
| Speech | Aims for an individual true peak 3 dB below the saved active speech peak. |
| Impact | Leaves 6 dB below the same speech peak. |
| Ambience | Leaves 12 dB below the speech peak. |

The last three choices need a saved [speech reference](SpeechLevel.md) for the current input and channel. That check measures microphone **peaks**. It cannot provide an integrated LUFS target. If your source or preamp changes, measure again. A first sound used as a reference must be audible and have a live send. A volume lock may protect a reference sound.

## What the numbers cover

- The [meter](Loudness.md) reads edited stereo at 48 kHz after trimming, speed, pitch, reversal and fades. I is integrated loudness. M and S are the loudest 400 ms and three seconds. TP estimates true peak. A dash means no reading. For one-shots under 400 ms, the target uses maximum momentary loudness with trailing silence added to the measurement.
- Loop and Hold loop include the attack, a repeat and the next seam. Short loops run through at least three seconds of sample data. Crossfades consume the corresponding part of the next head. Ordinary releases differ from crossfaded loop endings.
- Before and after values predict one pad on the live path at steady gain, including the live send and master. Headphone A/B uses monitor pan and private preview level. A/B compares **the same pad** at two gains. A monitor mix can balance different pads differently from the live bus.
- Relay limits positive gain and the increase from the saved gain to 6 dB per application. It accounts for automatic normalization and reserves at least 3 dB of estimated true-peak headroom on the individual live, monitor, private preview and unity paths. In loudness modes it also limits the predicted short-term maximum to 5 LU above target. Suggestions round down to half a decibel. The analysis does not modify the source waveform or apply a new limiter.
- Volume locks, unavailable files, silent material, disabled live sends and impossible gain ranges can leave a pad unchanged. If a relevant pad, level or reference changes while reviewing, repeat the scan. Normalization uses the original source metadata. The level match uses the actual edit.
- These predictions precede voice and pad summation. Ducking, loop modulation, resampling, other pads, a device master, Voicemeeter and chat software can change the result. Check the combined signal with [Mix check](Receiver.md) in a private session.

## Reproduce the checks

Run `tests/MatchingTests.ps1` after building Relay. Its temporary library uses generated tones and the procedural starter pads. Tests cover a loud intro removed by trimming, pitch and speed changes, crossfades, gating, peak constraints, stale settings, per-row exclusions, original file integrity, undo and private preview with a simulated host. Run `tests/LoudnessTests.ps1 -RequireFFmpeg` to compare with a separate meter. No physical listening test is implied by these checks.
