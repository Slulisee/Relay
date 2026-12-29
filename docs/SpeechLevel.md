# Speech reference

Use a ten-second level check to choose a starting gain for an individual pad. The check reads Relay's existing mic meters. It opens no new audio stream and saves no audio. The result is a peak estimate. Speech loudness, receiver processing and microphone sensitivity vary.

## Measure

1. Open **Audio setup**, connect the intended route and confirm the mic channel. Leave the board disarmed and unmuted. Stop previews, playback and recording. **A disarmed board can still pass a live microphone to other programs.** Use a private test.
2. Open **Speech reference**. Select **Measure · 10 s** and keep Relay visible.
3. Stay quiet for the first 1.5 seconds. At **Speak normally**, say several short phrases at your usual distance. Pause briefly between phrases.
4. Review the typical active peak. Select **Use reference** to store it. **Cancel** or closing the panel discards the candidate and leaves any existing reference intact.
5. Repeat after changing microphones, preamp gain, Voicemeeter input processing or your Windows default capture device. Use **Clear reference** to remove the saved estimate.

Changing the route or channel, muting, arming, previewing, recording or losing the connection during measurement invalidates the run. The saved setting contains the reference level, channel number and a token for the verified input. No time series is written to the library. Relay clears a previous reference when you change the selected channel or reconnect with a different capture endpoint, including a changed Windows default. A reference from before input verification must be measured again. Changing gain or processing on the same endpoint can also require a new measurement.

## Match a pad

Open **Edit pad → Match speech level**. This option appears when a saved reference matches the selected input and channel. Choose **Below speech** from 0 to 12 dB. Start with 3 dB below speech. Select **Set draft gain** to update the gain slider. Audition privately and save the pad when satisfied. Closing the editor without saving discards the edit.

Locked pads, missing media, silent or very quiet sources and pads with no live send are skipped. The suggestion includes normalization, the live send and master level, the headphone send and preview level. It limits a boost to 6 dB, reserves headroom and rounds down to the editor's half-decibel step. Repeating the same action does not stack boosts. A conservative limit can put a pad below the requested target. The feature never changes mic gain, voice processing, output routing or arm state.

The estimate uses the full file's peak. A trimmed section may be quieter, and speed or pitch edits can shift peaks. Speech ducking, overlapping pads, downstream master controls and receiver gates all affect the final mix. Preview and check the receiver before a performance.

## Use a reference with a whole set

In **Edit batch → [Match levels](Matching.md)** the Speech, Impact and Ambience choices use the saved microphone peak as a starting point. This workflow measures edited clips and true peaks. The individual editor suggestion above uses original file peaks. The measured values and suggested gains can differ.

## How the check works

The [estimator](../desktop/SpeechLevel/Reference.cs) groups left and right meter readings into 250 ms intervals. It uses the selected channel or the arithmetic mean of both channel peaks. That mean cannot detect stereo phase cancellation. Each populated interval contributes its 75th-percentile peak, which limits the influence of a single spike. The final reference is the median of active intervals.

The check requires at least 120 readings, five populated quiet intervals and 28 populated speech-phase intervals. Each populated interval needs three readings. The quiet baseline must be at or below −34 dBFS. An active interval must reach both −46 dBFS and 12 dB above the baseline. At least twelve active intervals must span roughly four seconds. The check rejects a nearly constant level, sustained clipping and a median above −6 dBFS. These checks reduce false matches, though changing background noise can still resemble speech.

The [panel](../desktop/SpeechLevel/Panel.cs) operates on existing meter notifications and discards the temporary windows after estimation or cancellation. The [synthetic test harness](../tests/SpeechLevelTests.cs) does not start the audio service, access a microphone or generate audio. It supplies simulated peak values directly to the off-screen interface.

~~~powershell
.\tests\SpeechLevelTests.ps1
~~~

All 34 checks passed, including a ten-second simulated session, a −18 dBFS reference, left/right selection, rejection of noisy or sparse readings, saved settings, locking, repeated-click protection, the real editor slider and three translated interfaces. Physical microphone accuracy and receiver loudness were not tested by this suite.
