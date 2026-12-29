# Signal check

Open **Audio setup → Signal check** or **Activity → Signal check**. Connect first. Leave live pads disarmed while you speak and check the input. Reading this panel plays nothing and saves no recording. In Potato, your normal microphone can still reach B1.

## Read the signal

If Relay loses its route, the live meters and playing indicators clear. Check the connection status before interpreting zero as silence. Your original microphone may still reach Potato. The timing counters keep the history of the interruption. On a working route, muting the live output still allows input and headphone meters to move.

- **L / R** show the peaks reaching Relay. If one side stays silent when you speak, use **Check microphone** to select the speaking channel.
- **B1 / A1** show levels at the engine. With Windows audio these positions become **OUT / MON**. A moving meter cannot establish that the receiver chose the correct input.
- **Limiter** shows gain applied to Relay's modified mix. Zero dB means unity. A large reduction suggests lowering your sound or voice level.
- **Correlation** close to −1 with both channels active suggests that downmixing could cancel the voice. Listen in mono before selecting both channels.
- The Potato panel reads the **B1 master gain and EQ switch** when available. They can change the final level. Relay leaves them alone. Under [Check B1](RouteCheck.md), choose **Peak · 1 s** to check the Windows endpoint separately. A value within 0.1 dB of full scale is a reason to check for clipping. Silence can also mean that no stream is open.

## Read the timing

At 48 kHz, 512 frames last 10.67 ms. The callback has to finish before the next block. The numbers in this panel describe callback work in **microseconds** since connection. For example, p99 ≤ 160 means at least 99% of sampled blocks took at most 160 µs. A dash means no bound is available. The [fixed histogram](../native/CallbackStats.h) rounds up, with wider intervals for longer callbacks. Sampling a running host is approximate.

The **Share of each block’s period** line shows the fraction of time used by each callback, rounded up to a tenth of a percentage point. The panel evaluates p99 and p99.9 against budgets of 20% and 35% after at least 1,000 observations. Each block keeps its own deadline even when the frame count changes. For example, 400 µs uses 30% of a 64-frame block and 3.75% of a 512-frame block at 48 kHz. The frame count by the sample rate describes the latest block.

**Misses** count observed durations at or beyond each block’s deadline before display rounding. **Drops** include rejected or starved playback work. **Overflows** count full mixer command queues. Any nonzero count takes precedence over a good percentile. A clean run cannot establish mouth-to-ear delay, network behavior or device stability. For a paired return recording see [Listening test](Listening.md).

If counts climb, stop unnecessary simultaneous sounds, try Clean and reconnect to begin a new measurement. Compare under the same game load. **Copy anonymous report** copies diagnostic text to your clipboard locally. Review it before sharing.

## Session controls

Mute uses its own control connection. Wait for the confirmed muted state. For privacy, use the hardware or mixer master mute. If Relay disconnects, an ordinary microphone can return. Mute, disarm, reconnect, Windows session lock and suspend discard the in-memory mic history. Unlocking does not arm live output. Turn on replay explicitly for each new session.

For a quick clip, choose **Capture → Instant replay → 5 s**. In **Hotkeys → Gestures**, assign **Save recent audio** to a press. It saves the available microphone history as a new private pad. This shortcut never enables capture. Choose **Off** to discard the buffer. Saved drafts remain in the library until removed.

## Test coverage

[Signal tests](../tests/SignalTests.cs) check the timing thresholds, interrupt a private simulated session, leave its ordinary command pipe waiting and check mute on a separate connection. [Potato tests](../tests/PotatoTests.cpp) cover changing block sizes and sub-microsecond deadline crossings. They inject route, mute, endpoint, ownership and clock failures through a test-only device adapter. The test binary never registers with a live mixer. These exercises do not lock Windows, unplug a device or alter mixer assignments.

For integrations, `HEALTH` keeps its original 15 fields. `HEALTH PERIOD` returns version 2 with three more fields in order. These give the number of period samples and the nearest-rank p99 and p99.9 in thousandths of each period. A value of 1001 means over 100%. The time and period histograms are read separately, so a busy engine can show slightly different sample counts. With an older engine, Relay falls back to comparing elapsed times against the latest period.

The implementation follows the [Voicemeeter Remote API](https://download.vb-audio.com/Download_CABLE/VoicemeeterRemoteAPI.pdf) and [callback header](https://github.com/vburel2018/Voicemeeter-SDK/blob/main/VoicemeeterRemote.h). Microsoft describes additional parts of the [Windows audio latency path](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio).
