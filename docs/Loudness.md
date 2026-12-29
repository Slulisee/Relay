# Clip loudness and peaks

Relay measures edited stereo audio locally at 48 kHz. A short effect can sound sharp even when its average level looks low. Check **true peak** before increasing gain and audition the sound alongside speech. A test tone in the verification suite reaches **+1.00 dBTP** despite a sample peak of **−2.01 dBFS**.

| Reading | Meaning | When it is available |
|---|---|---|
| Integrated · LUFS | Average K-weighted programme loudness after excluding quiet blocks. | At least 400 ms and at least one block above both gates. |
| Momentary max · LUFS | Highest energy over 400 ms. Useful for a quick stinger. | Any non-silent clip. Relay adds trailing silence for clips shorter than 400 ms. |
| Short-term max · LUFS | Loudest three seconds, including brief changes a programme average can hide. | At least three seconds of material with nonzero energy. |
| Sample peak · dBFS | Largest absolute left or right sample. | Any nonzero input. |
| True peak · dBTP | Highest estimated peak including interpolated values between samples. | Any nonzero input. Values above zero are possible. |

Empty and digitally silent clips return undefined readings. A very quiet clip can have measurable peaks and momentary loudness while every block falls below the integrated gate. Leave gain unchanged when the relevant level is undefined. For short clips, the padded momentary value includes silence, so listen before boosting. A clip check cannot predict summing with other pads, later EQ, a codec or the Potato master. Verify the final bus with [Mix check](Receiver.md).

## What the meter computes

The [implementation](../desktop/Levels/Loudness.cs) uses the 48 kHz coefficients in [ITU-R BS.1770-5, Annex 1](https://www.itu.int/rec/R-REC-BS.1770-5-202311-I/en). It applies both K-weighting stages separately to left and right, then adds the two channels' squared values. Equal but opposite channels therefore measure at their stereo level even when a mono fold would cancel them.

Integrated loudness uses complete 400 ms blocks starting 100 ms apart. The first gate removes blocks at or below −70 LUFS. The second keeps blocks above a threshold 10 LU below the loudness of the remaining blocks. Averaging uses linear energy at both stages. The meter discards any incomplete final block. These rules and the two ungated window lengths follow [EBU Tech 3341, sections 2.1–2.3](https://tech.ebu.ch/docs/tech/tech3341.pdf). [EBU R 128 s1](https://tech.ebu.ch/docs/r/r128s1v3_0.pdf) describes the value of maximum short-term loudness for short-form content.

Relay evaluates both maxima every millisecond. It also checks the last partial millisecond with any absent energy treated as zero. For an entire clip shorter than 400 ms, Relay feeds zeros through the K-weighting filter to complete one momentary window. This short-clip convention never creates an integrated or short-term reading.

The peak detector follows the four-times oversampling approach in [BS.1770-5, Annex 2](https://www.itu.int/rec/R-REC-BS.1770-5-202311-I/en). A floating-point, 32-sample Kaiser-windowed sinc interpolator estimates three positions between successive samples. The meter includes original samples and flushes the interpolation tail at the end of the clip. This is a finite-bandwidth estimate. Another meter can report a different maximum, particularly near the Nyquist frequency or at abrupt edits.

## Integrating the scanner

Call the scanner on a worker thread. Supply finite interleaved stereo floats in playback order after applying the desired edits. The scanner applies no pan, gain, normalization or output processing of its own.

~~~csharp
LevelReading reading = Loudness.Measure(samples, token);
~~~

For long clips, reuse a buffer and a fresh meter for each clip.

~~~csharp
var meter = new Loudness.Meter();
while ((frames = ReadStereo(buffer)) > 0) {
    meter.Append(buffer, 0, frames * 2, token);
}
LevelReading reading = meter.Finish(token);
~~~

`Append` takes an offset and count in **floats**, both even. `Frames` counts input stereo pairs before padding. All five numeric fields use `double.NegativeInfinity` for undefined. Check `double.IsNegativeInfinity` before computing a gain. A meter supports a single sequential scan. Discard it after cancellation, invalid input or finalization.

The meter stores a three-second ring of 3,000 energy values, short filter history and one double per accepted gating block. The latter adds at most 10 doubles per second of audio before list capacity overhead. It can reuse the caller's input buffer immediately after each append.

## Verification

Run the [test script](../tests/LoudnessTests.ps1) with x64 MSBuild and Roslyn. The production meter has no FFmpeg dependency. The optional cross-check requires an installed FFmpeg with the [ebur128 filter](https://ffmpeg.org/ffmpeg-filters.html#ebur128).

~~~powershell
.\tests\LoudnessTests.ps1 -RequireFFmpeg
.\tests\LoudnessTests.ps1 -OfflineOnly
~~~

The [synthetic tests](../tests/LoudnessTests.cs) generate all signals locally, without audio devices, playback or user files. They cover silence, near-silence, one-frame clips, an incomplete final gate, clipping between samples, polarity, repeatable random buffer boundaries, bad inputs and cancellation. The tests include 40 shifted momentary and short-term windows and nine synthetic phase and transient cases based on EBU Tech 3341. All nine peaks stayed within −0.4 to +0.2 dB of their targets. This is a focused stereo test suite. It does not certify the meter for broadcast compliance.

In a Windows x64 run, a one-minute generated stereo tone took 158 ms to scan in memory, excluding decoding and disk access. Processing random buffer sizes produced identical readings to scanning the whole fixture. The comparison below used FFmpeg 9.0.1. Each cell gives Relay's reading followed by FFmpeg's logged value.

| Synthetic fixture | Integrated | Momentary max | Short-term max | Sample peak | True peak |
|---|---:|---:|---:|---:|---:|
| 1 kHz stereo | −22.993 / −23.0 | −22.993 / −23.0 | −22.993 / −23.0 | −23.000 / −23.0 | −23.000 / −23.0 |
| 50 Hz stereo | −16.627 / −16.6 | −16.620 / −16.6 | −16.624 / −16.6 | −12.000 / −12.0 | −12.000 / −12.0 |
| 4 kHz left only | −18.737 / −18.7 | −18.733 / −18.7 | −18.733 / −18.7 | −19.000 / −19.0 | −19.000 / −19.0 |
| 12 kHz intersample peak | +4.348 / +4.3 | +4.352 / +4.4 | +4.352 / +4.4 | −2.010 / −2.0 | +1.001 / +1.0 |
| Stepped levels and relative gate | −20.694 / −20.7 | −19.363 / −19.4 | −19.363 / −19.4 | −19.000 / −19.0 | −19.000 / −19.0 |
| Synthesized voiced envelopes | −18.636 / −18.6 | −14.666 / −14.7 | −19.463 / −19.5 | −6.067 / −6.1 | −6.067 / −6.1 |

FFmpeg logs one decimal place and reports windows every 100 ms by default. Rapidly changing sounds can have higher maxima on Relay's finer grid. The suite compares complete windows and checks Relay's special short-clip behavior separately.
