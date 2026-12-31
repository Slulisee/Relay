# Signal check

Open **Audio setup → Signal check** or **Activity → Signal check**. Connect first. Leave live pads disarmed while you speak and check the input. Reading this panel plays nothing and saves no recording. In Potato, your normal microphone can still reach B1.

## Measure pad response

1. Choose **Audio setup → Signal check** and scroll to **Pad response**. For a private comparison use [Headphones only](Handbook.md#headphones-only) with **Enable Local**. When you enable a broadcast route the pad goes to that output.
2. Trigger the same pad directly at least 20 times. Leave a gap between presses. Disarm when finished and keep the route connected.
3. Check **Last pad** and **p95**. With 20 readings, p95 is the second slowest. The window keeps the latest 100 confirmed starts. **Reset pad timing** clears just these numbers. Disconnecting also clears them.
4. Try **Keep ready** on the same pad, wait for it to be ready and repeat with the same route, voice and buffer size. A first load can make a single press much slower than later presses.

![Pad response on the desktop with illustrative readings in Simulation](images/pad-response.png)

Relay starts the timer when the desktop processes a direct pad command. It stops after the engine renders the first block that accepted it. This includes file loading and queue time. A phone's network trip, physical key travel, driver buffers, headphones and chat are outside that measurement. The first block can contain silence. A start alone cannot tell you what another person heard.

Only confirmed direct starts count. Private previews, scenes, intentional speech waits, skipped requests and expired loads do not provide readings. Check the activity messages as well if a sound seems missing. **Copy anonymous report** includes the timing summary without pad names. These measurements require no audio recording.

## Read the signal

If Relay loses its route, the live meters and playing indicators clear. Check the connection status before interpreting zero as silence. Your original microphone may still reach Potato. The timing counters keep the history of the interruption. On a working route, muting the live output still allows input and headphone meters to move.

**Mixer levels** shows four peaks from one completed audio block. Each number is the louder channel in dBFS. A dash means no current reading. Minus infinity means silence. The bars decay between readings and short transients can fall between screen updates.

Turn on **Hold peaks for 1 s** to catch brief sounds. **Now** still shows the latest audio block. **1 s peak** shows each row’s highest reading over roughly the last second. These maxima can come from different blocks. For example, a short pad can still show a peak after its **Now** reading has gone silent. The switch starts off each time you open Signal check.

Relay keeps only the four peak numbers per 10 ms interval for this display. It records no audio. The window starts over when the route changes, you arm or disarm, or you mute or unmute. A lost connection or stalled clock clears the readings. During mute, new private previews can still move Monitor.

| Meter | What it measures |
|---|---|
| Speech | The mic contribution after any channel correction and voice processing. Clean retains the original stereo pair unless you enable centering. The meter includes any background noise in that signal. |
| Pads | The sum of the sounds sent live after fades, ducking, individual sends and the live level. Private previews and headphone-only pads stay out. |
| Mix · B1 | Speech and pads together after Relay’s limiter, before the Potato B1 master. The two sources can reinforce or cancel each other. Adding their separate peak values cannot predict this reading. |
| Monitor · A1 | The headphone mix including private previews, monitored pads, optional voice monitoring and any existing A1 sound. |

With Windows audio, **Mix** and **Monitor** are measured before the device queues and output gate. Mix can move when disarmed or playing locally. Sending requires a destination and live output. A moving meter cannot establish that the receiver chose the correct input.

- **L / R** show the peaks reaching Relay. If one side stays silent when you speak, use **Check microphone** to select the speaking channel.
- **Limiter** shows gain applied to Relay's modified mix. Zero dB means unity. A large reduction suggests lowering your sound or voice level.
- **Correlation** close to −1 with both channels active suggests that downmixing could cancel the voice. Listen in mono before selecting both channels.
- The Potato panel reads the **B1 master gain and EQ switch** when available. They can change the final level. Relay leaves them alone. Under [Check B1](RouteCheck.md), choose **Peak · 1 s** to check the Windows endpoint separately. A value within 0.1 dB of full scale is a reason to check for clipping. Silence can also mean that no stream is open.

## Read the timing

At 48 kHz, 512 frames last 10.67 ms. The callback has to finish before the next block. The numbers in this panel describe callback work in **microseconds** since connection. For example, p99 ≤ 160 means at least 99% of sampled blocks took at most 160 µs. A dash means no bound is available. The [fixed histogram](../native/CallbackStats.h) rounds up, with wider intervals for longer callbacks. Sampling a running host is approximate.

The **Share of each block’s period** line shows the fraction of time used by each callback, rounded up to a tenth of a percentage point. The panel evaluates p99 and p99.9 against budgets of 20% and 35% after at least 1,000 observations. Each block keeps its own deadline even when the frame count changes. For example, 400 µs uses 30% of a 64-frame block and 3.75% of a 512-frame block at 48 kHz. The frame count by the sample rate describes the latest block.

**Misses** count observed durations at or beyond each block’s deadline before display rounding. **Drops** include rejected or starved playback work. **Overflows** count full mixer command queues. Any nonzero count takes precedence over a good percentile. A clean run cannot establish mouth-to-ear delay, network behavior or device stability. For a paired return recording see [Listening test](Listening.md).

If counts climb, stop unnecessary simultaneous sounds, try Clean and reconnect to begin a new measurement. Compare under the same game load. **Copy anonymous report** copies diagnostic text to your clipboard locally. Review it before sharing.

## Windows audio queues

These counters cover Relay’s mic and optional send queues. They reset on connection. The monitor supplies the clock. A frame here holds one stereo sample pair at 48 kHz, so 480 frames last 10 ms.

- **Mic gap flags** counts capture packets marked discontinuous by Windows, including any flagged startup packet. A flag gives no duration.
- **Missing frames** counts silence inserted when a queue ran short. The first read after startup or a deliberate queue reset is excluded. A valid silent mic packet counts as received audio. Pads-only sessions have no mic queue reads. A disabled send has no send queue reads.
- **Discarded frames** counts queued samples dropped at a mic gap, on buffer overflow or when trimming excess latency above 1,920 frames. Deliberate route resets are excluded.

Watch whether the counts keep increasing. They can reveal mismatched delivery rates even when processing finishes on time. They do not measure hardware underruns, final receiver quality or time spent in a driver.

## Session controls

Mute uses its own control connection. Wait for the confirmed muted state. For privacy, use the hardware or mixer master mute. If Relay disconnects, an ordinary microphone can return. Mute, disarm, reconnect, Windows session lock and suspend discard the in-memory mic history. Unlocking does not arm live output. Turn on replay explicitly for each new session.

For a quick clip, choose **Capture → Instant replay → 5 s**. In **Hotkeys → Gestures**, assign **Save recent audio** to a press. With **Review before saving** on, the available microphone history opens as a private draft. With it off, the clip becomes a new pad. If **App replay** is active instead, the shortcut stops it and opens a private draft. You must still save that draft separately. This shortcut never enables capture. Choose **Off** to discard the buffer. Saved drafts remain in the library until removed.

## Test coverage

[Signal tests](../tests/SignalTests.cs) check the timing thresholds, interrupt a private simulated session, leave its ordinary command pipe waiting and check mute on a separate connection. [Potato tests](../tests/PotatoTests.cpp) cover changing block sizes and sub-microsecond deadline crossings. They inject route, mute, endpoint, ownership and clock failures through a test-only device adapter. The test binary never registers with a live mixer. These exercises do not lock Windows, unplug a device or alter mixer assignments.

[Mixer and queue tests](../native/tests/SignalTests.inl) combine generated signals that cancel exactly, verify independent peaks through processing, preview and mute, check concurrent reads, and feed generated packets through the same queues as Windows audio.

The same tests check a one-sample peak at 44.1, 48 and 96 kHz, window expiry, sparse updates and rapid session changes. The desktop simulation plays a 128-frame pad entirely between polls and checks that its held peak expires. The interface checks cover both audio modes in English, German, French and Spanish.

For integrations, `HEALTH` keeps its original 15 fields. `HEALTH PERIOD` returns version 2 with three more fields in order. These give the number of period samples and the nearest-rank p99 and p99.9 in thousandths of each period. A value of 1001 means over 100%. The time and period histograms are read separately, so a busy engine can show slightly different sample counts. With an older engine, Relay falls back to comparing elapsed times against the latest period.

`HEALTH SIGNAL` returns version 3 with 29 fields. It preserves the timing fields and appends speech, pads, mix and monitor linear peaks, a valid-block flag, capture discontinuities, missing mic and send frames, discarded mic and send frames, and a Windows audio flag. When the valid-block flag is zero all four peaks are cleared. Queue counts accumulate independently of the block snapshot. `STATUS` is unchanged.

`HEALTH HOLD` returns version 4 with 33 fields. It keeps all version 3 measurements and appends the independent speech, pads, mix and monitor maxima in linear units. A zero valid-block flag clears both sets. The [meter](../native/Signal.h) groups completed blocks by monotonic time. The control thread reads the current 10 ms interval and the previous 99 intervals. A peak therefore expires after 990–1,000 ms plus the next display refresh. Earlier engines keep their existing readings and hide the hold switch.

The implementation follows the [Voicemeeter Remote API](https://download.vb-audio.com/Download_CABLE/VoicemeeterRemoteAPI.pdf) and [callback header](https://github.com/vburel2018/Voicemeeter-SDK/blob/main/VoicemeeterRemote.h). Microsoft describes additional parts of the [Windows audio latency path](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio).
