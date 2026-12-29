# Voice rack

Open **Voice studio → Voice rack**. A rack is a line of microphone effects with one movable **Voice source**. You can shape what enters a voice, what comes out, or both. **Clean** skips the entire rack. Pads join the signal afterwards. On Potato, keep other strips off B1 because the input to Relay is the existing B1 mix.

## Try it privately

1. Connect the headphone monitor at low volume and leave live output disarmed. See the [routing guide](Handbook.md#voicemeeter-potato). The rack never changes Voicemeeter settings. Make sure A1 is private and is not captured elsewhere.
2. Select **Factory racks → Close mic**. Under **Private preview**, choose a recording and press **Preview rack**. This renders the draft locally on the recording, then plays to the private monitor. It applies the rack alone. The picker shows up to 100 recent, available sounds lasting at most 45 seconds, with a pre-speed duration up to 60 seconds. If no eligible sound exists, record or import a short phrase first.
3. **A → B** copies the current draft. Select **B**, choose a block, then switch its mode or try a **Block preset**. Use **↑** and **↓** to change the order. The arrows in the summary show the order of active effects. Select **A** to compare. Preview again after editing.
4. Choose **Apply** to keep the selected draft. This can change an active microphone if that microphone is already using the rack. Closing the panel discards uncommitted edits. A and B are temporary, so save both under separate names to keep them.
5. For an offline comparison with a character voice, enable **Use with other voices**, apply the rack, then choose the voice in [Listen as caller](Caller.md). Voice lab keeps its own reference comparison independent of the rack.

**Preview limits.** A recording is folded to mono at 48 kHz. Preview starts with fresh detector and delay states, ends at the original clip length and can truncate echoes. Device latency, the mixer, live pad ducking and the final B1 protection stage are outside this preview. A private preview does not silence a microphone that is already routed in Potato.

## Perform live

Confirm the input channel, test your route privately, then enable the live output. **Rack only** selects voice 25. This always applies the stored rack to the selected mono input without a character voice. The character voice controls Amount, Pitch, Tone and Room do not affect this mode. The confirmation in the rack editor applies the current draft before switching.

**Use with other voices** adds the rack to the [20 DSP and four local timbre voices](Voices.md#voice-bank). It is off by default. It affects all those voices, including voices selected by a hotkey or scene. Move **Voice source** to place a processor before or after their conversion. The source appears exactly once. No additional pitch stage or neural worker is started by the rack.

**Edit live** becomes available when an active voice is using the rack. While enabled, changes including A/B, imported patches and factory selections take effect immediately. Turn it off before experimenting. Leaving the panel stops live editing and leaves the last applied rack in place. Select **Clean** to remove all voice effects. **Stop sounds** stops pads and previews. Only the mute controls stop the microphone.

## Adjust a block

The selector lists all 16 positions, including the movable source. Each of the 15 processors has two presets. Selecting a preset changes that block's controls and keeps its mode.

| Mode | What you hear |
|---|---|
| ○ Off | This processor is removed. Its settings are retained. |
| ● On | The processed result. |
| ◌ Match | The processor runs for measurement. You hear its input scaled toward the output RMS level, limited to ±9 dB. |

Let a short phrase play before comparing **On** and **Match**. The meter uses roughly 240 ms averaging and ignores near-silence when updating the gain estimate. This is an RMS comparison, so pitch, dynamics, spectral balance and reverberation can still change perceived loudness. **Off** saves processing time. Use **Off** to compare absolute loudness, especially for trim. The source marker has no bypass switch. This keeps the selected voice in the path even when every other block is bypassed.

| Block | Useful starting point |
|---|---|
| Low cut | Try 85 Hz for desk vibration. Raise it if proximity bass is excessive. |
| Hum notch | Start at 50 or 60 Hz. Increase Q for a narrower cut. One notch addresses one frequency. |
| Expander | Reduces quiet input toward a floor. All six factory racks leave it off. Keep it off if your microphone strip already uses a gate. This is a level detector, so it cannot isolate speech from concurrent noise. |
| Compressor | Start at 3:1. Set the threshold so louder syllables are controlled, then add makeup gain cautiously. |
| De-esser | Start at a 5.1 kHz split. Lower the threshold if sharp S sounds still dominate. Reduction sets the maximum reduction of the detected high band. |
| Bell EQ | Use Presence near 2.75 kHz or Less mud near 290 Hz. Higher Q narrows the band. |
| High cut | Try 9.4 kHz for a darker voice or 3.4 kHz for a telephone effect. |
| Exciter | Adds saturated high frequencies above the split. Start with a low blend. |
| Drive | Adds soft saturation. Bias makes the distortion asymmetric. |
| Bit crusher | Reduces bit depth and holds a sample for several frames. Aliasing is intentional. |
| Tremolo / ring | Ring at zero gives amplitude movement. Raising it blends toward bipolar modulation. |
| Chorus | A moving delay mixes with the direct signal. Try Flange for the shorter comb effect. |
| Echo | Set the first repeat from 20–450 ms. Feedback and return are each capped at 75%. |
| Room reflections | Five damped taps and feedback create a room tail. It is an algorithmic effect. |
| Output trim | Adjust level from −18 to +9 dB. Keep it last for output gain or move it earlier to change how hard the next processor is driven. |

## Keep or share a rack

**Factory racks** offers Close mic, Soft speech, AM booth, Steel mask, Long hall and Blank rack. **Vary** makes bounded changes to enabled processors while retaining the order, bypass states, source and trim. It never switches on the expander.

Enter a name and choose **Save copy**. The library stores up to 128 named racks. Select a saved name to load it into the current draft. Use a new name to duplicate it. **Delete** removes the named copy after confirmation. The applied rack stays intact.

**Export** writes one local `.relayrack` file. **Import** validates and loads the file into the selected draft. A file carries versioned numeric settings and order only. It carries no recordings, models, file paths, executable code, arming state or routing information. Turn off **Edit live** before importing if you want to inspect it first.

## Implementation and verification

[Native processors](../native/dsp/Rack.h) run in series at 44.1, 48 or 96 kHz. Control-side validation checks a bounded, versioned list of unique block IDs, mode and three integer values per block. The engine receives the rack with the voice in one command. Existing 6-, 7- and 9-field VOICE messages still work. The optional tenth field is the rack string or a dash. The desktop validates file length up to 768 bytes, parameter ranges, canonical formatting and the mandatory source marker.

The control path prepares coefficients and removes inactive stages from the plan. Audio processing uses fixed state and delay memory allocated when the mixer is built. Continuous adjustments and matched bypass move over 10 ms. Changing the active block order or enabling or disabling a block fades down over 5 ms, replaces the plan, discards old delay history and fades up over 5 ms. Expect a momentary dip and a cut tail. The direct signal has no added lookahead buffer. Delay taps and any selected pitch or timbre conversion retain their own timing. Mute, Clean and route resets invalidate rack history. The same saved plan is split around the source for [offline rendering](../native/dsp/Render.h).

To run the tests on Windows with the C++ and .NET build tools, use PowerShell in the repository root.

```powershell
.\native\build.ps1 -Config RelWithDebInfo
.\tests\RackTests.ps1 -NativeConfig RelWithDebInfo
```

[Native tests](../tests/RackTests.cpp) measure frequency response, gain, echo timing, order changes, lock silence, invalid inputs and per-channel isolation. A mixer test exercises changing voices and overlapping pads while counting C++ heap allocations. [Desktop tests](../tests/RackTests.cs) cover rack files, persistence, the four localized panels, offline conversions, a disarmed private preview and live controls against an isolated synthetic audio host. They also run the local timbre worker during a rack reorder and verify that an invalid patch leaves the selected model active.

A development run on a Ryzen 7 7800X3D measured the full 15-block rack with an identity source. The test processed 10,000 blocks of 128 samples per rate. It varied the order while feeding synthetic harmonics, noise, a transient and silence. Fraction of budget divides mean elapsed time by the block duration. The benchmark excludes the actual voice model, hardware, driver and application mix.

| Sample rate | Mean | p99 | Max | Block budget | Mean fraction |
|---|---:|---:|---:|---:|---:|
| 44.1 kHz | 24.4 µs | 53.9 µs | 809.4 µs | 2,902.5 µs | 0.84% |
| 48 kHz | 24.9 µs | 74.7 µs | 505.6 µs | 2,666.7 µs | 0.93% |
| 96 kHz | 25.6 µs | 92.9 µs | 670.6 µs | 1,333.3 µs | 1.92% |

The callback probe observed zero C++ heap allocations. At 48 kHz a 100 Hz low cut measured −28.0 dB at 20 Hz and −0.001 dB at 900 Hz. The +6 dB bell measured +6.0 dB at its center, the 50 Hz notch measured −80.3 dB at 50 Hz, and a 125 ms echo returned at exactly 6,000 frames. Results are specific to this synthetic run. Physical Voicemeeter and headset latency and listening quality require separate checks.
