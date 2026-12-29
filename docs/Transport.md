# Now playing

Open **Now playing** with **Ctrl+J** to see a separate row for each running copy, including overlaps and private previews. The number beside the title identifies one playback. The clock comes from the audio engine. It shows elapsed time inside the selected trim range and the length of that selection. A seek or loop wrap moves the clock accordingly.

## Adjust one copy

- **Pause** freezes the position. **Resume** continues from that point. A second copy keeps playing.
- Drag **Seek position**, then press **Seek** to jump. Until you confirm, only the displayed destination changes. Select **×** beside Seek to cancel. A paused copy stays paused during a seek. The arrow keys move one tenth of a second and Page Up or Page Down moves one second.
- **Copy level** changes this playback from 0% to 200% of its starting gain. Both of its sends follow the change. Levels above 100% can trigger the live output limiter. A volume lock on the pad hides this control. A new play starts at the saved level.
- Pick a fade time, then press **Fade stop**. A running copy fades linearly to silence and stops. A natural end can finish sooner. **Stop** ends this copy with a short de-click ramp. Use **Stop group** to end all live sounds in its saved group or **Stop sounds** to end all sounds.
- These controls leave the library, trim selection and original media unchanged. Scene and setlist timers keep running. A future scheduled cue can still start.

## Listen privately

**Solo** starts an independent preview at the latest reported position of a live copy. The other Relay pads remain on the live output. Their normal headphone sends fade down during solo, so you can seek, pause or change the preview level without changing what the live audience hears. Other apps, the mic and existing headphone routing can still be heard. A paused solo temporarily restores normal pad monitoring.

Solo uses the pad's base gain, copy level, headphone pan and the app's local volume. It bypasses the pad's live and headphone send multipliers, speech ducking and other-pad rules. It requires a working private monitor. Use headphones and begin at low local volume.

There is one preview slot. Starting solo replaces the current preview and ends a private scene or setlist. Select **End solo**, stop the **Private solo** row or close the panel to release the audition. The live source can end independently. A later preview from another action belongs to that action.

## Timing and verification

The mixer applies edits at callback boundaries. The panel updates at the status polling rate. A solo starts from a snapshot, so the two playheads can differ by a few milliseconds. Very short clips can finish between two polls. Playback uses a short transition at the seek point. Streamed files need disk access and a free read-ahead buffer. An unavailable buffer rejects the command, and an unreadable or starved stream can end that copy.

[Engine protocol](Engine.md) describes the commands and progress fields. [Mixer tests](../native/tests/TransportTests.inl) compare exact resident and streamed samples after jumps, validate the fade envelope and verify that canceling a pending jump releases all readers. [Pipe smoke tests](../native/tests/Smoke.py) cover seeking an active 351-second source after cache replacement. [Desktop tests](../tests/TransportTests.ps1) exercise the real panel and a synthetic host using an isolated data directory. These tests require no audio endpoint.
