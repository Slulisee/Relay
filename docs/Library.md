# Find, organize and move sounds

Use **Preferences → Library tools** or the **…** beside the board name. A board contains pads. A board folder groups several boards in the sidebar. A saved search is a live list of matching sounds from any board. A watched folder imports local audio files. These are separate controls.

## Review an import

Drop local files or a folder on your board. Imported sounds stay silent until you choose to play them. Relay adds valid files even when other items fail. It counts matching names with identical decoded audio on the same board as duplicates.

1. Click **Review import** above the bottom controls if anything failed. You can also use **Activity → Import report** or **Library tools → Import report**.
2. Check the folder below the file name. Hover over the name for its full path. With more than eight failures, type part of a name or folder to filter the list. Use **Previous** and **Next** to change pages.
3. Close a program holding the file open or finish the download. Use the circular arrow to retry that row. The magnifying glass lets you choose another source for that row. It adds a sound without replacing an existing pad.
4. Choose **Retry failed files** to try all outstanding entries, including rows hidden by a filter. A failed folder is scanned again. A failed file in an otherwise successful folder is retried by itself. A new successful batch can be undone with **Ctrl+Z**.

![Two files named Laugh.wav, each with a separate folder, error and actions](images/import-report.png)

Switching boards leaves the destination intact. If the original board was renamed or removed, choose a destination before retrying. Reusing the old name does not authorize an old import. Counts accumulate across retries to the same destination. The skipped count includes repeated scans, unrelated file types, linked entries and internal media or cache folders. Empty or unsupported-only folders can be retried after adding supported files.

Closing the panel keeps the last manual report. **Dismiss**, a new manual import or exit clears or replaces it. The report contains local paths. Keep it private when screen sharing. Relay also attempts to write up to 250 recent error lines to `Last import.txt` in its data folder. That file can be stale if locked. The anonymous support report excludes the file list.

## Restore an existing sound

Right-click the pad, choose **Relink file…** and select an intact local source. Preview the result in headphones. The same pad keeps its shortcuts and edits. A file shorter than the saved cut is refused. Choose a longer recording or adjust the cut first. Changes made to that pad while decoding take precedence. Reselect the pad if Relay reports that it changed.

If the decoded audio is different, the previous transcript no longer applies and is cleared. Undo can restore the old pad. If the new audio matches the original hash exactly and the stored copy is damaged, Relay repairs the shared audio and keeps the previous bytes under `Damaged` in the data folder. All pads using that audio benefit. Undoing a pad edit keeps the repaired bytes. A normal import cannot overwrite a corrupt asset.

## Keep a sound ready

For a reaction you want available even after switching boards, open the sound’s **…** menu and choose **Keep ready**. You can also right-click the pad or focus it and press **Shift+F10**. To add several sounds, select them with Ctrl+click and choose **Edit batch → Keep ready**. This changes only the local ready list. You can still stop, mute, edit or remove those sounds normally.

1. Open **Preferences → Library tools → Ready list** to see all requested sounds. **Add favorites** adds up to the first four starred, available sounds in the current results. Starring alone leaves a sound eligible for normal cache eviction.
2. Connect your audio route. You can leave live output off. A hollow circle by the pad number means the sound was requested. A filled circle means the engine has confirmed that its audio is in memory. Loading the list never starts playback.
3. Before opening a game, wait for the count to reach the size of your list. A game profile can pause new loads. Previously confirmed sounds remain available while paused. If a sound cannot load, check the message beside it, fix the source or free space, then choose **Prepare again**.
4. Use **×** beside a sound to remove its reservation. The audio stays in your library and a playing instance can finish. Disconnecting releases reservations. Reconnecting prepares your saved list again. A board pack does not carry this preference to a different library.

![Two ready sounds, the reservation meter and the remove buttons in the simulator](../docs/images/ready-list.png)

The limits are **64 sounds** and **64 MiB** of reserved samples inside the engine’s 128 MiB cache. The remaining space lets you play other sounds. Audio up to eight seconds loads in full. Longer sources keep up to 250 ms from the trim point and stream the rest from disk. Reversing, changing speed or shifting pitch can require preparation first. An oversized item remains available for regular playback and shows a message on the list. The indicator describes cached audio only. It cannot confirm your chat mic or an open push-to-talk gate.

## Make a quick-reaction board

1. On a pad, choose **F2**, add the tag `reaction` and save. Repeat on another sound. You can also select pads with Ctrl+click and use **Edit batch**.
2. Press **Ctrl+K** and type `tag:reaction <3s`. Search always looks across the library.
3. Open **… → Save search** and call it *Quick reactions*. Clear the search field to see that saved view. It will update as you edit pads.
4. Choose the saved view, clear the search box and open **Library tools** to revise or remove its query. Removing a saved search leaves all pads in place. Importing while viewing search results on a virtual board uses your first ordinary board.

| Try | What it finds |
|---|---|
| `"glass ping"` | A phrase in names, tags, transcript, board, key or source filename |
| `board:"Sound FX" star:true` | Starred pads on a matching board |
| `folder:Game group:radio` | Pads in a matching board folder and playback group |
| `loop:true >5s` | Loops whose edited duration exceeds five seconds |
| `mode:restart key:F8` | Restart playback and an exact shortcut |
| `file:ding` | A filename containing *ding*. Imported packs omit the original filename. |
| `missing:true` | Missing library audio. Use **Relink file** for one sound or [recover from an archive](#recover-missing-audio). |

To group ordinary boards, choose one under **Board folders**, type a folder name and press **Apply folder**. Give other boards the same folder name. **Clear folder** takes the board out of the group.

## Pause background work during a game

1. Open **Hotkeys** and scroll to **App profiles**. Enter the executable name, such as `Game.exe`. Select a board, choose **Assign** and **Save shortcuts**. This works even with global hotkeys off.
2. Leave **Pause for app profiles** enabled. You can also change it in **Library tools → Background work** without adding a watched folder.
3. Switch to the linked app. Relay selects the board and shows **Background work paused**. Returning to Relay or another unlinked app resumes work. Moving directly between linked games keeps work paused.

The pause applies to automatic folder scans, the search and waveform caches, similarity and loudness scans, speech generation, dictation and stem separation. It also delays library imports, exports and backups. An in-progress file, render or external tool can finish its current step. Interrupted Windows speech starts the unfinished phrase or transcription again. You can cancel a pending speech request in its panel. A manual pause in stem separation remains in effect.

Live audio, ordinary pad triggers, foreground search and emergency controls stay available. Changing to a different board releases held keyboard actions so they cannot get stuck in the previous app. A scene with a release sound also ends silently when it loses focus. Changing focus never arms, unmutes or fires a sound. Relay keeps already loaded clips but defers speculative loading. The first play of an uncached sound may take longer.

Only explicitly linked apps trigger the pause. Relay checks the foreground window locally about every 200 ms. Windows scheduling can delay detection. You can switch the pause off and keep automatic board selection.

## Import new drops from a folder

1. Select the destination under **Board folders**. Choose whether to include subfolders. Click **Choose folder to watch** and pick a local folder containing only sounds you want in Relay. Existing audio files are included in the first scan.
2. Relay imports copies automatically while running. **Scan now** requests an early pass. A live output, a recording or another library job delays the scan. By default a foreground app with an assigned board delays it too.
3. Use **Paused** to suspend one folder or **Unwatch** to remove the rule. Removing the rule or deleting an original file leaves imported copies intact.

Relay supports twelve non-overlapping local folders outside its own data directory. It skips linked paths, hidden files and temporary files. File notifications are combined and a periodic scan catches missed events. The scanner compares the path, target board, time and size, waits for writes to settle, then compares decoded audio hashes within a board. Each pass considers up to 128 candidates. A changed file can add a new sound without replacing existing edits. If you undo an import, the unchanged file stays skipped. Import it manually to bring it back. Failed imports are reported locally in **Library tools** and `Last import.txt`. Reopen the panel for new errors. These messages can contain personal paths.

## Perform and export

- Open **… → Now playing** to see active pads across boards. Stop one pad or an exclusive group. **Stop sounds** also cancels upcoming cues. See [Pad mix](PadMix.md) and [Setlists](Setlists.md).
- Relay verifies the stored audio before rendering a WAV or pack. If the file changed on disk, recover the original from a backup or relink the sound first.
- For a single WAV, right-click the pad and choose **Export clip**. Choose **Prepare WAV drag** for a temporary file. Drag the dark button to a receiving app that copies files immediately. For DAWs that reference audio in place, export a permanent WAV first. Closing the panel removes the temporary file when possible.
- For many WAVs, Ctrl+click the pads and open **Edit batch → Export WAV files**. Choose a local parent folder outside Relay data and watched folders. Relay writes a new numbered folder. Multiple sounds with the same name retain their order.
- For a .relaypack, open **Export pack…** from a single pad, **Edit batch** or the board menu. The default [Share copy](Handbook.md#share-only-the-audio-you-selected) renders one pass of each cut. It uses generic titles unless you opt into pad names. A saved copy can contain the whole recording if you selected the whole file.
- Choose **Editable pack** only when the other person needs your complete sources, original labels, transcripts, tags and editable settings. Both formats omit keyboard shortcuts and local paths. An editable pack can help recover its matching source files. A rendered copy usually has different audio and a different digest.
- **Import pack** checks the manifest and media, then shows the proposed board name, overlaps, transcripts, linked voice changes and sample titles. Cancel to discard the staged media. Accept to create a new board without playing a sound. Limits are 5,000 pads, 16 MiB of manifest text, four hours per source and 8 GiB total uncompressed data.

## Back up and restore

**Library tools → Back up to ZIP** creates a personal archive of `Relay.db` and each referenced media file. It includes local paths, settings, watched folders, shortcuts and transcripts. Keep this archive private. A missing or damaged file can prevent the backup from finishing. Relink it and retry. Before upgrading an older library format, Relay saves a verified copy of the database in `Backups`. Keep the matching media and voice profiles separately. See [Restore a library snapshot](Handbook.md#restore-a-library-snapshot).

For a complete migration including personal voice profiles, quit Relay via the tray and copy the entire `%LOCALAPPDATA%\Relay` folder. Save the original on the destination PC before making changes. To restore a library ZIP, close Relay, keep the previous data folder under a different name, and extract your own ZIP into a fresh `%LOCALAPPDATA%\Relay` folder. Confirm that `Relay.db` and `Media` sit directly in that folder. Avoid mixing sidecar files from different databases. Review watched folders and selected devices on the new machine before enabling live output.

For troubleshooting, **Activity → Copy anonymous report** copies version, audio configuration type, sizes, counters and booleans. It excludes device names, window titles, transcripts, paths and free-form log messages. Check any screenshots before sharing them.

## Recover missing audio

Use this when the board is still there but some sounds no longer play.

1. Stop recording and disarm the output. Open **Preferences → Library tools → Private backup → Recover missing audio**.
2. Select **Choose archive** and pick a Relay library ZIP or a `.relaypack` board pack. Leave the file compressed. Relay scans the current media folder again.
3. Review the missing pad count, matching pads and space needed. Several pads can share one file. Relay lists up to eight matching names.
4. Choose **Recover missing audio** to verify and copy the matching files. **Show missing sounds** opens the `missing:true` search. Repeat with another archive or use **Relink file** for a different source.

Relay verifies the decoded audio's size and SHA-256 before copying. It skips existing files and ignores settings, pad names and the older database. A file with the same name and different audio cannot repair the pad. Cancel during verification to leave the library untouched. If copying has already started, any files already restored stay in place. Undoing a pad edit keeps the recovered audio.

## If a write fails

If an older version reports “unable to open database file” while backing up a deeply nested profile, update to 0.6.5 or later. Temporary files now use short independent names beside their destinations. If trouble persists, choose a short, writable local folder outside the library and watched folders and check free space.

If the database or disk is full, an edit can be rolled back automatically. Free space, retry the edit and check the result after reopening. If a pre-upgrade backup fails, Relay closes without replacing settings. Preserve the whole data folder before investigating. If a library file is unreadable, restore a verified backup into a fresh data directory with Relay closed. Never place an old database next to a different copy's log files.
