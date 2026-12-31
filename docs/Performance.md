# Large libraries and desktop responsiveness

## Five minutes with a full board

Two parallel 0.9.5 runs each loaded 50,000 entries. An instrumented desktop on a private Windows desktop used the release engine in simulation. The active board ran 16 stereo loops, Dispatch, ducking, the limiter and a simulated monitor at 48 kHz and 512 frames. The computer averaged 51.3% utilization across 16 logical processors during the test.

| Five-minute observation | Idle | Active |
|---|---:|---:|
| Average CPU, upper bound as a share of the whole computer | 0.272% | 0.444% |
| Highest sampled private memory including a console allowance | 109.36 MiB | 178.97 MiB |

Across 28,106 measured active blocks the engine missed no deadlines and reported no drops or queue overflows. Including warm-up, p99 was 304 µs, p99.9 was 724 µs and the longest block took 4,118 µs. Emergency mute cleared all pads and disarmed the route. Results cover a single shared-load run. Audio devices, games, imports, AI workers and the eight-hour test remain separate checks.

## Library rendering

Relay keeps pad settings and waveform peaks in the library database. Large boards draw the visible rows plus one extra row on either side. Searches reuse controls for visible positions, including any icons and artwork that still match. Names, colors, tooltips and actions update with each new result. A fresh query can run as soon as the board opens, while the ranking pass and cache refill continue.

## What to expect on upgrade

The first open of an older library reads the original JSON rows in batches. The app builds a disposable binary view in the same SQLite database, using small batches when the UI dispatcher is idle. Closing early leaves the remaining rows for a later open. The view added about 98 MiB to the 50,000-pad fixture below. Large libraries also use one media-directory listing to check whether the referenced assets are present. This check does not read or decode the audio.

The original `pads` table stays authoritative. The database version remains 1. SQLite triggers invalidate matching rows in `pad_view_1` on insert, update and deletion, including changes by older clients. Saves commit the original record and search index first. A failed optional cache write can leave a cache miss. The edit remains saved. Missing or corrupt view rows use the original record and are eligible for repair. An incompatible cache table disables the view. A damaged original record or settings file can still require restoration from backup.

The search engine uses the Windows SQLite trigram index when available and complete. Short terms, unsupported indexes and incomplete indexes use the in-memory metadata. Stable ties follow board order. The app refreshes the sort when the pad objects, play counts or last-used times change.

## Startup and search in 0.8.7

On one Windows PC, six pairs of fresh processes opened copies of a generated 50,000-pad library with separate media files, prebuilt waveform records and one ready pin. The trials alternated which version ran first. The same 48 kHz, 512-frame simulated engine ran in both. Each copy started with its version's normal indexes. Three separate 0.8.7 trials started without the new index to check the first upgrade.

| Median from managed startup | 0.8.6 | 0.8.7 first upgrade | 0.8.7 indexed |
| --- | ---: | ---: | ---: |
| Board drawn to an offscreen bitmap | 1,305 ms | 1,151 ms | 634 ms |
| Simulated engine ready | 1,416 ms | 1,262 ms | 740 ms |
| First pad confirmed on simulated B1 | 1,555 ms | 1,388 ms | 874 ms |

The test harness started the engine after drawing the board, connected, verified the first pinned sound and disarmed state, then explicitly armed and played it. It checked the playing ID and B1 meter, stopped and disarmed. The app itself never automatically arms. Confirmation ranged from 838 to 909 ms on the six indexed 0.8.7 starts. These times exclude process creation, physical devices, keyboard input, display presentation and receiving apps. Other workloads and computers can be slower.

For libraries with 500 or more sounds the UI thread builds the window from saved preferences and board names while a worker decodes rows. Only the worker accesses the [SQLite connection](https://www.sqlite.org/threadsafe.html) during this step. The UI waits for it even if window construction fails. Device setup and hotkeys come later. After a successful load, a [covering index](https://sqlite.org/queryplanner.html#covidx) on pad IDs lets SQLite check library membership and search coverage without scanning waveform data. It cost 528 KiB in this fixture. A failed index creation leaves ordinary table reads available.

A separate test used 50,000 pad entries across 20 boards sharing eight clips. It compared the original search code with just the ranking change. Each row below summarizes 30 warm text changes through offscreen drawing. The numbers are milliseconds at the 95th percentile on a shared machine.

| Pad scores changed before search | Original | Incremental |
| --- | ---: | ---: |
| None | 23.0 | 24.2 |
| One | 49.0 | 29.6 |
| Four | 53.7 | 26.3 |
| Sixteen | 63.6 | 33.5 |

After one play, updating just the order took a median 0.29 ms across 24 trials, down from 15.84 ms. That step allocated zero managed bytes in the probe, down from 400,112. Drawing and filtering still allocate. The app adjusts up to 64 scores in place and fully sorts larger changes or a rebuilt catalog. Equal scores keep their library order. See [test coverage](Testing.md#087-large-libraries).

## Search and drawing in 0.8.3

The [library](../desktop/Library.cs) now stores four 32-bit summaries per indexed sound. A missing three-character run can rule out a tag, board, group or filename. Possible matches still require comparison. Longer indexed terms can use a smaller set of candidates, with the original SQLite query available for ambiguous text. The [ordering tests](../tests/SearchMatchTests.cs) exercise indexed and unindexed searches, Unicode, sparse IDs and edits.

On a 50,000-entry test library, six warm passes alternated which version handled each query first. The same 236 queries returned 2,944,672 IDs in identical order. The median time for 100 searches dropped from 817.86 to 419.68 ms. Median p95 across those passes dropped from 18.15 to 9.23 ms. Managed allocations per pass dropped from 7.36 to 6.20 MB. The summaries cost about 0.8 MB for 50,000 rows. These measurements cover matching and sorting only.

The [pad controls](../desktop/UI/Board.cs) draw their menu, preview and status symbols as reusable [vector elements](../desktop/UI/Theme.cs). A colored pad needs just one rounded fill until an active outline is required. The buttons retain their keyboard actions and accessible labels. See the [WPF drawing guidance](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/optimizing-performance-2d-graphics-and-imaging) and [layout guidance](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/optimizing-performance-layout-and-design) for the trade-offs.

### Timings including drawing

This comparison kept the simulated 0.8.2 engine fixed to isolate desktop changes. It used the same 50,000-entry database, 16 looping sounds, Dispatch and two sets of 100 queries per run. Both versions ran on a shared Windows system. The CPU column covers the whole PC during the run, including other applications. Normal mode allows a background dispatcher turn after each query. Saturated mode submits the next query immediately after checking the last result.

| Order | Desktop | System CPU % | Normal p95 ms | Saturated p95 ms | Audio blocks | Audio p99.9 µs | Misses |
|---|---|---|---|---|---|---|---|
| 1 | 0.8.2 | 72.63 | 47.59 | 57.81 | 1104 | 1088 | 0 |
| 2 | 0.8.3 desktop | 78.52 | 87.44 | 42.10 | 1095 | 1952 | 0 |
| 3 | 0.8.3 desktop | 72.69 | 46.64 | 38.43 | 936 | 1568 | 0 |
| 4 | 0.8.2 | 69.11 | 47.11 | 69.76 | 1115 | 1152 | 0 |
| 5 | 0.8.2 | 77.78 | 75.72 | 71.53 | 1249 | 1728 | 0 |
| 6 | 0.8.3 desktop | 74.16 | 38.45 | 45.14 | 920 | 2432 | 0 |

All six measured passes completed with zero reported misses, drops or queue overflows. Search exceeded the 50 ms target on one of the six new desktop measurements. These short trials do not certify a high-load budget. During an earlier pair, the new desktop recorded 103.88 and 62.04 ms p95. That session reported zero misses but exceeded the separate callback p99.9 budget with 5,760 µs. The old desktop in that pair measured 64.39 and 82.47 ms. System load varied. The change in these drawing times cannot be attributed entirely to Relay.

## Measurements

These development measurements used one Windows x64 machine running build 26100 with 16 logical processors and .NET Framework WPF. Each run used 50,000 distinct pad records on 20 boards, with names, tags, source paths, usage history, transcripts and 320 waveform peaks per pad. The records shared eight original procedural audio assets. Trigram search was available.

### Startup

Time in milliseconds from the test program's managed entry point. The harness constructs the real controller and window, draws the board, starts the private simulated engine and explicitly attaches it. A ready pin means the loader acknowledged the first visible favorite. Playback remains disarmed.

| Library state | Controller loaded | First board bitmap | First pin acknowledged |
| --- | ---: | ---: | ---: |
| Before the read cache | 39,883.8 | 40,144.7 | 40,288.1 |
| 0.5 first pass with no cached rows | 1,737.8 | 2,039.5 | 2,264.0 |
| 0.5 warm reopen | 440.7 | 752.3 | 882.9 |
| 0.6 warm reopen A | 500.3 | 820.5 | 936.9 |
| 0.6 warm reopen B | 417.6 | 731.1 | 869.4 |
| 0.6 warm reopen C | 453.2 | 787.2 | 915.6 |

The idle refill finished at 2,750.1 ms in the first-pass run. These figures exclude process creation, the system tray and physical audio connections. The OS file cache was warm. These startup rows exclude a cold disk, 50,000 separate media files and actual Voicemeeter attachment.

### Search through drawing

Each pass submits 100 different queries through the WPF search box. The timer starts immediately before changing its text and ends after the board is measured, arranged and drawn into a 1,130 × 800 bitmap at 96 dpi. The mix includes quoted phrases, Unicode, two-character terms, tags, boards, hotkeys, groups, file names, duration and playback filters, no matches and all 50,000 matches. The test checks the result count and first ID against the original implementation, then checks the realized cards and their accessible names against the search results.

| Run | Median | p95 | p99 | Worst |
| --- | ---: | ---: | ---: | ---: |
| 0.6 normal A | 18.27 | **29.38** | 37.97 | 54.71 |
| 0.6 normal B | 18.36 | **30.57** | 42.95 | 45.31 |
| 0.6 normal C | 20.83 | **33.60** | 39.66 | 50.69 |
| 0.6 saturated A | 19.33 | **32.26** | 40.95 | 47.95 |
| 0.6 saturated B | 19.56 | **35.68** | 47.23 | 48.76 |
| 0.6 saturated C | 26.24 | **42.47** | 60.40 | 68.04 |
| 0.5 normal | 30.83 | 40.94 | 45.62 | 46.57 |
| 0.5 saturated | 34.84 | 87.25 | 92.11 | 97.51 |
| Original saturated | 125.54 | 147.62 | 162.97 | 181.13 |

All timings are milliseconds. The normal loop allows one WPF background-priority dispatcher turn between completed queries. The saturated loop submits the next query immediately after checking the previous frame. Both include the full search handler and software drawing for every query. The 50 ms p95 target held in all three 0.6 runs, including saturated input. A few frames still took longer than 50 ms. Only the saturated rows use the same pacing as the original baseline. The test measures completed offscreen drawing. Monitor presentation and physical keyboard latency are outside the measurement.

Across the three runs, saturated layout and drawing p95 ranged from 16.65 to 23.98 ms. A separate repeat query without drawing had a p95 of 10.06 to 17.32 ms. A foreground save followed by three searches took 44.5 to 62.4 ms. All runs verified undo, insert and delete for stale terms. Timing is reported separately from functional pass or failure.

### Why fast edits used to stall

The 0.5 saturated trace showed 23 long text assignments, all immediately after a garbage collection in the preceding iteration. A stack sample caught Windows text services waiting inside a selection notification. Reusing the visual controls cut allocations, but a trial with that change alone still measured 76.44 ms at p95.

Relay 0.6 asks the .NET runtime to release unused COM wrappers on the UI thread after it observes a new collection. The app skips this step during text composition. If cleanup delivers another edit or closes the window, the older callback cannot restart the previous search. The app does not force collections or turn off input methods. Common ASCII filters reuse folded metadata. Unicode queries retain the original case-insensitive comparison.

The input regression test sends 65 edits in a single burst, injects a nested edit and cancellation during cleanup, simulates a cleanup error, routes composition events and Escape, exercises text undo and redo, scrolls to a partial row and navigates to the last result. Run C also verifies that closing the window during cleanup cannot restart a pending timer. These are synthetic WPF events. Physical keyboard layouts and language-specific input method software still need hands-on testing.

## Search during a performance

Use `-Pressure` with the [responsiveness test](../tests/ResponsivenessTests.ps1) to connect the desktop to its own simulator. The test plays 16 stereo loops, applies Dispatch, ducking and headphone monitoring, draws the same 100 queries at both speeds, and verifies that emergency mute ends the sounds. Each memory reading is the sum of desktop and engine private bytes at a checkpoint. This is a short test, separate from the five-minute CPU average, tray idle target, eight-hour stability test and game frame time.

On the shared-asset fixture, the initial 0.6.1 run used 320.78 MiB with playback running and 358.51 MiB after the two passes. The first 0.6.2 development run used 204.50 and 216.14 MiB at those points. Initial idle memory after the offscreen board draw went from 269.09 to 155.36 MiB. That last value still exceeds 120 MiB. Results depend on OS caching and other activity.

On load, Relay reuses a waveform only when the asset, array length and every byte agree. The 50,000-pad fixture has eight distinct audio assets. An edit that analyzes new audio gets its own buffer. The pool is bounded, belongs to one open and keeps no names alive across sessions. A compact set of matching IDs reduces the cost of broad indexed searches. Sparse IDs outside the first 65,536 positions use a separate set. A collection with 50,000 distinct recordings will have fewer opportunities to share data.

## Memory in 0.6.3

The native audio process now prepares session data on connection. Replay, mic capture and mix review reserve their buffers when requested. A larger buffer can be reused during the connection. Disconnect releases the session once the callback and outstanding exports finish. Across five fresh synthetic launches the median idle engine used 2.38 MiB of private memory, down from 26.91 MiB in 0.6.2. The connected engine used 4.50 MiB, five-second replay 6.71 MiB and thirty-second replay followed by ten-second mix capture 19.59 MiB. Those numbers exclude the desktop.

On a warm reopen the desktop retains commonly reused waveform arrays and reads additional shapes from the database on demand. A checksum mismatch or missing cache row leads back to the original JSON record. Replacing a sound or removing it preserves the original peaks for undo. Full media paths can be derived from validated file identifiers. The first open of an older library still has to read its original records.

For large libraries the desktop keeps search ranking available across a tray restore. Once after startup it releases temporary maps and asks SQLite to return unused pages, provided the board stays hidden for a second with the mixer disconnected and no job running. Software drawing is the default. **GPU drawing after restart** in Appearance & language restores hardware drawing where Windows supports it.

In a 0.6.3 development run the shared-asset fixture drew its first board in 586 ms. The two processes used 106.68 MiB while disconnected, 159.12 MiB with the reference mix running and 178.53 MiB after 200 searches. The p95 times through drawing were 31.81 ms and 32.35 ms. The slowest query took 101.23 ms. The simulator reported zero missed periods, drops or overflows across 745 measured callbacks. This offscreen test does not measure a game or the Windows shell.

A separate warm reopen with **50,000 distinct files** drew the first board in 857 ms. The offscreen desktop alone used 120.79 MiB after hiding, with 49,872 waveforms still deferred. The test read and checked all 50,000 shapes after that measurement. This is a different fixture from the eight-asset pressure test above.

## Libraries with many different sounds in 0.6.4

The desktop now stores nondefault clip edits separately and shares a packed media ID with each deferred waveform. A clone carries an independent copy of the edits. Filename searches scan just the final component of the existing path. On libraries of 500 pads or more, Relay lists the media folder while it loads the database. The database and pack formats remain unchanged.

| Windows x64 development check | Observed |
|---|---|
| Warm launch, 50,000 rows sharing eight files | First offscreen board at 645.2 ms. The synthetic engine acknowledged the first pinned sound at 777.4 ms. |
| Dispatch, 16 loops, 100 queries at each pace | The 95th percentile from input through bitmap was 35.05 ms at normal pace and 44.64 ms under continuous input. Maximum 63.09 ms. Both processes used 175.77 MiB after the pass. Zero misses, drops or overflows across 876 audio blocks. |
| 50,000 distinct files, warm, desktop alone | First board at 859.9 ms. 102.79 MiB hidden with 49,872 waveforms deferred. All 50,000 waveforms verified afterwards. |
| Separate private Windows desktop, full program and simulated engine | The 0.6.3 ZIP used 132.906 MiB with the 50,000 distinct files. A development desktop paired with the prior engine used 114.027 MiB. Medians use three tray cycles at three seconds hidden each. |

The offscreen tests start the stopwatch inside the harness. The private desktop test includes process creation and waits for a visible, enabled pad. In the last development trial that took 1.073 seconds from launch and 72.44 ms when restoring from the tray. Its UI Automation clear action could take over two seconds. These timings do not establish cold disk speed, physical keystroke latency, long-clip decoding or performance while gaming.

## Search after 0.7.0

Relay now compares short ASCII filters using the two cases of the search term. It uses the runtime’s ordinal case-insensitive comparison for longer fields and Unicode. If a character cannot match any ASCII character, Relay can skip pads whose searchable fields are all ASCII. A single indexed term gives the result list its initial size. Quoted phrases still use the full SQLite trigram match when available.

The board reuses a printed pad’s drawing surface when search changes its shape. It caches up to 16 vector drawings for eight designs in two ink colors. The print scales to the current tile at draw time. The editor’s theme colors and Windows high contrast use the current brushes.

These are warm, offline runs on the same private copy of the 50,000-pad fixture with eight shared assets. Each row covers 100 different queries. The first four timing columns include the WPF search box, layout and a complete 1,130 × 800 bitmap. The final column is a separate repeat of the search without drawing. Times are milliseconds.

| Version and pace | Median | p95 | p99 | Worst | Search alone, median |
|---|---:|---:|---:|---:|---:|
| Before, normal A | 24.13 | 40.98 | 53.79 | 69.74 | 8.28 |
| Before, normal B | 25.95 | 42.12 | 49.48 | 55.72 | 8.44 |
| After, normal A | 23.65 | 43.90 | 63.56 | 75.00 | 4.81 |
| After, normal B | 23.09 | 40.28 | 45.44 | 55.98 | 4.68 |
| Final check, normal | 24.35 | 41.98 | 50.12 | 55.21 | 4.94 |
| Before, continuous A | 25.47 | 48.50 | 55.66 | 61.48 | 8.39 |
| Before, continuous B | 27.26 | 49.22 | 52.76 | 77.48 | 8.39 |
| After, continuous A | 24.55 | 41.54 | 74.14 | 80.04 | 4.50 |
| After, continuous B | 23.72 | 44.42 | 59.73 | 83.62 | 4.40 |
| Final check, continuous | 26.42 | 47.37 | 85.80 | 122.47 | 4.70 |

The two development runs and a final check after adding protection against duplicate IDs met the 50 ms p95 target. The worst frames still exceeded it. Drawing alone took 83.90 ms on the slowest final frame. On this shared machine, an intermediate run before the drawing change reached 65.93 ms at normal p95, with layout and drawing alone at 40.52 ms p95. The timing spread does not establish a consistent normal-pace improvement. These checks omit playback, monitor presentation and physical input.

A separate check compared the pixels of all 100 board images before and after the drawing change. All matched. Managed allocations on the UI thread during the 100 updates fell from 73.25 MB to 65.16 MB. These are cumulative allocations, separate from resident memory. The test also checks 224 field and phrase results against ordinal matching, 16 kinds of pad metadata changes and artwork reuse at 96 and 192 dpi.

## Restoring a 50,000-file library from the tray

The sidebar now exposes each destination as one named button. Previously, a second text entry repeated the same name for each button. The 20-board test library had 33 of these duplicate entries. The other 216 entries, including all 122 buttons, retained their names, order, focusability and visibility. User board names also stay literal when they match translated commands.

The trial launched Relay on a private Windows desktop with 50,000 distinct generated files and the simulated audio process. Each build ran twice with three restores per run. Each cycle used three seconds hidden, a restore through the same event as a second launch, and a search and clear. The observer verified that the first pad was on screen, enabled and supported the Invoke action. It never played the pad.

| Median over six restores | Packaged 0.8.0 | Updated sidebar |
|---|---:|---:|
| Window responded to a message | 17.45 ms | 18.66 ms |
| Windows UI Automation located the first pad | 155.02 ms | 98.31 ms |
| Restore request to verified usable pad | 173.10 ms | 118.64 ms |
| Combined private memory after three seconds hidden | 113.875 MiB | 113.242 MiB |

The visible gain was in finding controls through accessibility tools. This test does not measure when pixels reach the monitor. The slowest usable-pad checks were 226.87 ms and 171.01 ms, respectively. The separate UI Automation call to clear the search still took about two seconds in both builds. The small memory difference is within normal variation on this shared machine.

## Reproduce

Use the repository root in PowerShell with Visual Studio Build Tools and a matching native test or release build. The harness creates its own fixtures under `build\responsiveness-tests`. It never points the controller at the active library. Allow space for a roughly 560 MiB database plus transient SQLite files per fixture.

```powershell
./tests/ResponsivenessTests.ps1 -Mode legacy -Label upgrade
./tests/ResponsivenessTests.ps1 -Mode warm -Label upgrade -Saturated
./tests/ResponsivenessTests.ps1 -Mode bench -Label search -Offline -Saturated
./tests/ResponsivenessTests.ps1 -Mode warm -Label search -Offline -Saturated
./tests/ResponsivenessTests.ps1 -Mode faults
./tests/ResponsivenessTests.ps1 -Mode distinct -Label separate
./tests/ResponsivenessTests.ps1 -Mode distinct-warm -Label separate
```

- `legacy` writes 50,000 uncached records in a separate process and times the first reopen. The small fault fixture also verifies an older database without the optional cache schema.
- `warm` reuses the fixture identified by its label. Each normal pass writes `<label>-100.csv`. The additional stress pass writes `<label>-saturated-100.csv`. Reusing a label replaces the report.
- The default mode creates a fresh cached fixture and reopens it. `-Offline` omits engine startup and the pin acknowledgement. `-Configuration Test` selects the native Test build.
- `distinct` writes 50,000 separate 320-frame stereo impulse files and reopens the library. It draws one board, measures the hidden desktop, searches and checks both generated peaks in every row. It never starts the audio process. `distinct-warm` repeats verification on the same label. The fixture measures file count and waveform variety. It cannot predict decoding time for long recordings.
- `faults` checks migration, invalidation, damaged view bytes, an incomplete trigram index when available, malformed cache schema, invalid original records, rejected writes and a SQLite page-limited cache failure. It uses dedicated disposable database copies and never fills the physical disk.

The [test harness](../tests/ResponsivenessTests.cs) and [launcher](../tests/ResponsivenessTests.ps1) contain the exact query set and measurement code.
