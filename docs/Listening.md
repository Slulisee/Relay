# Listening test

Use **Voice studio → Listening test** to compare recordings on your own headphones. The **ABX** page asks whether X is a repeat of A or B. You can also say which you prefer. Repeated correct identifications help assess how easy it is to hear a difference. Your preference is a separate question.

## Start with one phrase

1. Choose a local recording containing one person speaking. Use **0.75–20 seconds** of trimmed audio. The section before speed changes must fit 30 seconds. A clear start, several vowels and some S and T sounds work well.
2. Connect your private monitor and **leave live output disarmed**. On Potato, audition through A1 and confirm your mixer keeps A1 separate from B1. Stop other playback, recording, loopback and private scenes. Disarming Relay can still leave your ordinary microphone audible through Potato.
3. Choose the recording. Search by pad name or board when there are more than eight eligible clips. The picker shows up to 100 matches. An empty queue uses only the selected clip. **Queue phrase** lets you assemble a set of up to ten. Once you queue one, only queued phrases run.
4. Choose **Local voice** and a comparison. Start with **All three pairs** and one repeat. Relay prepares a dry copy, a pitch-only DSP render and a render through that same pitch stage plus your chosen [local timbre](Voices.md#voice-bank). Every pair shares a source. The test uses CPU processing at full strength independently of the live rack. It never switches your live voice.
5. Press **Start blind test**. Play A, B and X in any order and replay as needed. X uses the exact samples of one of the first two. Each button gains a check after the engine reports that private preview token for at least 300 ms. The check confirms playback began. Relay cannot tell whether you heard it.
6. Choose **X = A** or **X = B**, then choose A, B or **Tie** for preference. **Rate both samples** optionally records clarity, naturalness, character fit and fatigue on a scale of 1–5. Higher fatigue means more tiring. Leave a rating blank to skip it. The comment menus offer fixed descriptions such as “Metallic” or “Weak attack.”
7. **Save vote** stores the answer and advances without revealing the identities. The results appear after the last vote. **End test** discards unfinished work and keeps submitted votes. Closing the panel stops its private preview.

If the start button is disabled, verify the connection, disarm live output and check the phrase count. A comparison of Clean against Pitch requires a nonzero shift. A missing personal profile needs [training or import](Voices.md#train-my-timbre). Use the same profile throughout a study.

## Calibrate for your speaking pitch

**Analyze voice** reads the selected recording. It estimates the typical fundamental frequency, the middle 80% of voiced pitch readings and the median level of voiced frames. **Target pitch → Set pitch** converts a target frequency to a quarter-semitone shift within ±12 semitones. For example, a 166 Hz voice aiming for 197 Hz starts near +3 semitones. The test starts at +3 when the current pitch is zero.

**Save reference** keeps one local numeric calibration for this library. **Clear reference** removes it. No voiceprint, audio or source identifier goes into this reference. This calibration helps set the pitch for the listening test. The separate speech level tool in Audio setup measures live input peaks for matching soundboard pads.

[The pitch estimator](../desktop/Listening/SpeechProbe.cs) filters and downsamples the signal to 8 kHz, then evaluates normalized autocorrelation over 48 ms frames every 20 ms. It considers 65–500 Hz and needs at least ten periodic frames and 8% voiced coverage. Noise, multiple speakers, music, breathy speech and strong harmonics can confuse it. If the channels almost cancel in mono, Relay uses the stronger channel. The saved library item stays untouched.

## Run a listening study

For a structured session, choose ten phrases that cover sustained vowels, sibilants, plosives, laughter, whispers, quiet endings and abrupt starts. Choose one repeat of all pairs for 30 trials per listener. Use **New listener** before handing the headphones to the next person. Keep the hardware, level, effects and phrase set consistent. Five people completing this plan produce 150 votes.

Relay randomizes phrase order, comparison order within each phrase, A/B assignment and the independent X choice. It renders one phrase at a time. The comparison uses the [Voice lab](Voices.md#compare-a-recording-in-voice-lab) loudness match, aligns detected attacks to a common 1 ms grid, trims all three to equal length, fades both edges over 4 ms and measures the levels again. It rejects onset differences over 45 ms, a final spread over 0.30 LU or peaks above the −2 dBFS target with a small rounding tolerance. This controls obvious level and timing cues. A listener can still recognize the effect itself.

**Results** filters by test, listener slot or model. The preferred count divides picks by appearances. A tie gives neither variant a pick. Scores exclude skipped ratings. Random guesses average 50% correct in ABX. Repeated answers from one listener are related observations. Listener slots are labels and do not verify unique people. Different profiles can occupy **My timbre** over time, so avoid pooling votes from different setups.

Immediately after a completed set, **Last phrase** shows the measured level spread, median pitch, crest factor and median absolute pitch error in cents on jointly voiced frames. The intended pitch for DSP and timbre is the dry pitch shifted by the selected semitones. One semitone equals 100 cents. Large errors can come from the pitch detector as well as the conversion. The blind vote list reveals each assignment, answer, preference, optional scores and comment tags. The four scores are ordered as in the questionnaire.

## Privacy and CSV

Answers are numeric rows in the local library database. The limit is 2,000 votes. The rows contain listener and run numbers, a phrase position within a set, model and control values, assignments, ratings and tag codes. No filenames, pad IDs, audio, transcript, account name or timestamp are included. A separate library backup may contain these rows. **Clear results** removes the active voting record without removing the saved pitch reference, existing backups or exported files.

Private playback uses the same temporary local PCM handoff as [Listen as caller](Caller.md). The desktop removes the temporary file after loading. The engine can keep decoded samples in its cache during the session. Nothing is sent to a service. There is no automatic export of the speech or its variants.

**Save CSV** writes only the filtered numeric votes to the file you choose. It omits the pitch reference. The columns `a` and `b` use 0 for Clean, 1 for Pitch and 2 for Timbre. The columns `x` and `guess` use 0 for A and 1 for B. `preference` also permits 2 for tie. Rating zero means unanswered. Tags 0–7 mean no comment, clear consonants, muffled, metallic, weak attack, hissy, pitch wobbles and easy to follow.

## Read the latency page

| Reading | What it covers |
|---|---|
| Host period | The observed callback size divided by the sample rate. This is the time available for one block. |
| Worker reserve | The configured live neural playout delay, calculated from the observed format. At 48 kHz and 512 frames this is 37.33 ms. |
| Measure offline | The attack displacement of 100 synthetic noise bursts processed in memory at 48 kHz. No output device is opened by this measurement. |
| Estimated live onset | The offline timbre p95 plus the worker reserve. This excludes the device, mixer, receiver and scheduling failures. |
| Added delay | The distribution of 100 individual processed-minus-baseline measurements from two synchronized stereo captures you supply. |

**Refresh timing** updates the format and reserve. Click **Measure offline** while disarmed to measure Clean, three fast effects, DSP pitch and the local timbre selected in ABX. The three fast effects use their default controls. Pitch and timbre use the current test settings. The offline worker removes its spectral overlap padding. Strong modulation, a softened attack or a changed waveform can move the detected onset even when a processor adds no buffering.

### Measure your own return path

1. **Make timing pad** asks for confirmation before adding a 28-second, 100-marker test signal to the current board. It never starts playback. Use **Export WAV** in the pad editor if you need a copy for a separate, synchronized recording system.
2. Work in a private session with public sends closed. Split the same test source onto two time-aligned capture channels. Capture the reference on the left and the return on the right. Never feed an output capture back into the same output. A pad triggered inside Relay joins after the voice processor, so it cannot test the microphone effects by itself.
3. Record the baseline with Relay detached. Repeat with the processed path and identical routing, clock, gain and signal. Preserve the two channels. Import both stereo recordings as separate pads. Keep each between 25 and 65 seconds and leave speed, pitch and reverse unchanged.
4. Reopen **Listening test → Latency**, select **Detached baseline** and **Processed path**, then choose **Compare captures**. Check p50, p95, p99, worst value and drift. Only this test includes the portion of the physical path present in your captures.

[The detector](../desktop/Listening/DelayProbe.cs) finds sustained envelope crossings in 1 ms windows. For a strongly correlated signal it refines the lag to individual samples within ±2 ms. Otherwise it keeps the envelope landmark. It requires exactly 100 separated markers per channel and plausible reference spacing. It rejects badly reversed or late returns outside −3 to 220 ms. Drift compares the first and last ten event medians. Drift over 2 ms or relative reference misalignment over 2 ms blocks subtraction. These checks cannot establish that two devices share a clock. Inspect the recordings and listen to ambiguous events.

## Verification

Run the following in PowerShell from the repository root after building Relay. The dedicated output folder is `build/listening`. Add `-OfflineOnly` to skip the synthetic host and UI.

```powershell
.\tests\ListeningTests.ps1
```

[The automated suite](../tests/ListeningTests.cs) uses synthesized vocal harmonics, noise, silence, anti-phase stereo, known shifts and numeric test votes. An offline run measured 166.03 Hz dry, 197.42 Hz with +3 semitones and 197.43 Hz through Glass. The pitch error stayed below 10 cents on this fixture. A known 694-frame delay difference was recovered from 100 paired markers. Missing markers and a deliberate clock offset change were rejected.

| Offline condition at 48 kHz | p50 onset | p95 onset | p99 onset | Worst onset |
|---|---:|---:|---:|---:|
| Clean | 0 ms | 0 ms | 0 ms | 0 ms |
| Dispatch | 0.75 ms | 1.61 ms | 2.74 ms | 2.83 ms |
| Broadcast | 0.02 ms | 0.12 ms | 0.13 ms | 0.18 ms |
| Automaton | 4.61 ms | 12.91 ms | 14.42 ms | 15.44 ms |
| Pitch +3 | 13.31 ms | 17.43 ms | 17.96 ms | 17.96 ms |
| Glass +3, pitch-guided | 13.34 ms | 17.44 ms | 17.96 ms | 17.96 ms |

The synthetic host verified private playback, refusal while armed, anonymous result storage and the four localized layouts. Simulated ballots exercise the scoring logic only. Human listener preference, physical B1 latency and end-to-end voice quality remain unmeasured.
