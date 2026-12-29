# Find similar sounds, transcribe and edit

Right-click a pad and choose **Find similar or transcribe** to open Discover. All analysis is optional and runs on the PC. You can compare, transcribe or create new pads with the audio engine disconnected. Headphone previews use the private monitor. On Potato, this is A1. Check that your own monitor routing is private.

## Find a sound by example

1. Open a pad with the sound you want to match and choose **Find similar sounds**. Relay compares its trimmed source against the other pads on every board.
2. Review up to twelve matches. The percentage is a ranking score based on shared spectral energy, its evolution over time, loudness changes and duration. It does not estimate a probability of identical content.
3. Use the headphone button for a private audition. The adjacent menu opens the matching pad's editor. **Cancel** or close the panel to stop the scan.

The first scan reads up to 32 short sections of each selected source range. It computes a 1,024-point FFT with a Hann window and groups energy into 40 frequency bands. The index caches up to 4,096 source and trim signatures in memory during the session. No background scan starts when Relay opens.

This comparison intentionally ignores pad names, gain, reverse, speed and pitch changes. It favors related sounds and near duplicates. Short events in long recordings can fall between sampled sections. Trim to the important event first. Very quiet, missing, unreadable and extremely short recordings can be skipped.

## Make a searchable transcript

1. Select the Windows desktop recognizer matching the spoken language. Choose **Transcribe**. Relay reads the edited selection, including reverse, speed and pitch. Keep both the source selection and resulting duration under 90 seconds. Avoid voice effects and background audio for a clearer result.
2. Correct the draft. The confidence number is the recognizer's average over accepted segments. It cannot verify spelling or flag every omission. If no suitable recognizer is installed, type the transcript yourself.
3. Choose **Save transcript** to update the original pad. Search for any word using **Ctrl+K**. Undo restores the previous text. Transcripts are pad metadata and can travel with exported packs.

Relay supplies an in-memory 16 kHz mono stream to the installed [Windows desktop recognition engine](https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.speechrecognitionengine.setinputtoaudiostream?view=netframework-4.8). It uses the engine's [dictation grammar](https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.dictationgrammar?view=netframework-4.8.1). This path never selects a microphone. Available recognizers depend on the local Windows installation. Having a text-to-speech voice installed does not guarantee a recognizer for that language.

## Slice, isolate & tag

Choose **Slice, isolate & tag** inside Discover. The analysis reflects the saved trim, reverse, speed and pitch settings. The waveform shows the edited timeline. Levels and mono checks precede the output gain and fades.

### Check the channels

Left and right are RMS levels in dBFS. Correlation close to +1 means the channels vary together. Values close to −1 indicate opposite polarity. Mono change reports the RMS loss when combining the channels. A large drop can make a loud stereo pad almost disappear in a voice call.

| Mix | Output |
|---|---|
| Stereo width | 0% collapses to mono, 100% preserves the image, above 100% boosts the differences. |
| Center | The average of the two channels, sent equally left and right. |
| Sides | Half the left-minus-right difference, sent equally left and right so the result survives mono playback. |
| Left or Right | The chosen channel in both ears. Useful when one side is missing, noisy or inverted. |
| Invert right | Reverses the polarity of the right channel. Audition the original and the result before saving. |

Channel arithmetic can emphasize centered or off-center material. It cannot isolate arbitrary vocals, remove every background sound or separate mixed instruments into stems. Compare results with [Listen as caller](Caller.md), especially after widening a sound.

Choose **Preview** to hear the full transformed selection. **Save new pad** adds one independent recording. The same channel choice applies to individual slices. Relay applies the original pad gain and fades once, with a common attenuation if the transformed peak exceeds full scale. **Level each result** aims for −23 LUFS with a −2 dBFS sample-peak limit and at most 6 dB boost. Very quiet material is left alone. Short cuts have approximate loudness measurements.

### Split a recording into pads

1. For a spoken recording with pauses, use **Phrases · silence gaps**. Set **Signal floor** below the softest syllable and **Minimum gap** longer than ordinary pauses inside a phrase.
2. For separate impacts or onsets over a continuous bed, use **Hits · transients**. Increase **Minimum rise** if too many hits are detected. Increase **Minimum gap** to merge nearby events.
3. Choose **Suggest cuts**. Each row has an inclusion switch, private audition and editable start and end in seconds relative to the rendered selection. Disable false detections. If there are more than 64 suggestions, trim a smaller region or adjust the detector. Changing detector settings clears the proposed ranges.
4. Choose **Save selected**. The resulting pads go to the original board with fresh IDs, no inherited shortcuts and no scene voice. Undo removes the batch in one step. The original source stays intact.

The detectors analyze 5 ms windows. Phrase suggestions keep about 5 ms before the signal and up to 20 ms after it. Transient detection measures changes in energy and first differences against a local envelope. A continuous leading bed can become the first region. New internal boundaries get up to 4 ms of fade. Both the selection and rendered result must fit the 128 MiB stereo edit limit, roughly 349 seconds each. Cancelling during a batch prevents a partial board update. Completed media blobs can remain in the local media store.

### Review suggested tags

Relay proposes simple signal descriptions such as `short`, `wide`, `bright`, `phase-risk`, `pauses` and `multi-hit`. These are measurements and heuristics. They do not identify people, words or instruments. Edit the proposed tags, then choose **Save tags** to update only the original pad. Leaving the panel without saving does not apply the suggestions.

## Verify the features

Run the following checks after building Relay on Windows.

~~~powershell
.\tests\DiscoverTests.ps1 -RequireSpeech
.\tests\AssistedTests.ps1
~~~

The speech check needs an installed English (US) desktop recognizer and synthesizer. Omit the switch to skip that part when they are unavailable. Both tests use isolated libraries and generated signals with no microphone, speakers or Voicemeeter connection.

In one local run, 194 comparisons including 180 new fingerprints took 183 ms. Repeating the search took 1 ms. The local English recognizer returned every word of a 5.94-second synthesized phrase in 509 ms, without punctuation. This small synthetic test cannot predict accuracy on a real recording. Additional checks covered transcript search, Undo, stale edits, reopen, cancellation, phase cancellation, three silence-separated phrases, three transients over a continuous bed, 48,000 sample-level stereo comparisons, peak protection, leveling, batch creation and manual tag review.
