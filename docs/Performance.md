# Large libraries and desktop responsiveness

Relay keeps pad settings and waveform peaks in the library database. Large boards display only the rows near the viewport. Searches reuse the controls for visible positions and update their names, artwork, tooltips and actions together. A fresh query can run as soon as the board opens. It does not have to wait for the background ranking pass or the cache refill.

## What to expect on upgrade

The first open of an older library reads the original JSON rows in batches. The app builds a disposable binary view in the same SQLite database, using small batches when the UI dispatcher is idle. Closing early leaves the remaining rows for a later open. The view added about 98 MiB to the 50,000-pad fixture below. Large libraries also use one media-directory listing to check whether the referenced assets are present. This check does not read or decode the audio.

The original `pads` table stays authoritative. The database version remains 1. SQLite triggers invalidate matching rows in `pad_view_1` on insert, update and deletion, including changes by older clients. Saves commit the original record and search index first. A failed optional cache write can leave a cache miss. The edit remains saved. Missing or corrupt view rows use the original record and are eligible for repair. An incompatible cache table disables the view. A damaged original record or settings file can still require restoration from backup.

The search engine uses the Windows SQLite trigram index when available and complete. Short terms, unsupported indexes and incomplete indexes use the in-memory metadata. Stable ties follow board order. The app refreshes the sort when the pad objects, play counts or last-used times change.

## Measurements

These development measurements used one Windows x64 machine running build 26100 with 16 logical processors and .NET Framework WPF. Each run used 50,000 distinct pad records on 20 boards, with names, tags, source paths, usage history, transcripts and 320 waveform peaks per pad. The records shared eight original procedural audio assets. Trigram search was available.

### Startup

Time in milliseconds from the test program's managed entry point. The harness constructs the real controller and window, draws the board, starts the private simulated engine and explicitly attaches it. A ready pin means the loader acknowledged the first visible favorite. Playback remains disarmed.

| Library state | Controller loaded | First board bitmap | First pin acknowledged |
| --- | ---: | ---: | ---: |
| Before the changes | 39,883.8 | 40,144.7 | 40,288.1 |
| First pass with no cached rows | 1,737.8 | 2,039.5 | 2,264.0 |
| Reopen with 50,000 cache hits | 440.7 | 752.3 | 882.9 |

The idle refill finished at 2,750.1 ms in the first-pass run. These figures exclude process creation, the system tray and physical audio connections. The OS file cache was warm. A cold disk, 50,000 separate media files and actual Voicemeeter attachment remain unmeasured.

### Search through drawing

Each pass submits 100 different queries through the WPF search box. The timer starts immediately before changing its text and ends after the board is measured, arranged and drawn into a 1,130 × 800 bitmap at 96 dpi. The mix includes quoted phrases, Unicode, two-character terms, tags, boards, hotkeys, groups, file names, duration and playback filters, no matches and all 50,000 matches. The test checks the result count and first ID against the original implementation, then checks the realized cards and their accessible names against the search results.

| Run | Median | p95 | p99 | Worst |
| --- | ---: | ---: | ---: | ---: |
| Warm, normal dispatcher loop | 30.83 | **40.94** | 45.62 | 46.57 |
| Warm, saturated loop | 34.84 | **87.25** | 92.11 | 97.51 |
| Before the changes, saturated loop | 125.54 | 147.62 | 162.97 | 181.13 |

All timings are milliseconds. The normal loop allows one WPF background-priority dispatcher turn between completed queries. The saturated loop submits the next query immediately after checking the previous frame. Both include the full search handler and software drawing for every query. The 50 ms p95 target held in the normal loop. Saturated input exceeded it. Only the saturated rows use the same pacing as the original baseline. The test measures completed offscreen drawing. Monitor presentation and physical keyboard latency are outside the measurement.

In the warm normal run, layout plus drawing had a p95 of 24.11 ms. A separate repeat query without drawing had a p95 of 15.36 ms. A foreground save followed by three searches took 59.4 ms in the final run. The test also checks undo, insert and delete for stale terms. Timing is reported separately from functional pass or failure.

## Reproduce

Use the repository root in PowerShell with Visual Studio Build Tools and a matching native test or release build. The harness creates its own fixtures under `build\responsiveness-tests`. It never points the controller at the active library. Allow space for a roughly 560 MiB database plus transient SQLite files per fixture.

```powershell
./tests/ResponsivenessTests.ps1 -Mode legacy -Label upgrade
./tests/ResponsivenessTests.ps1 -Mode warm -Label upgrade -Saturated
./tests/ResponsivenessTests.ps1 -Mode faults
```

- `legacy` writes 50,000 uncached records in a separate process and times the first reopen. The small fault fixture also verifies an older database without the optional cache schema.
- `warm` reuses the fixture identified by its label. Each normal pass writes `<label>-100.csv`. The additional stress pass writes `<label>-saturated-100.csv`. Reusing a label replaces the report.
- The default mode creates a fresh cached fixture and reopens it. `-Offline` omits engine startup and the pin acknowledgement. `-Configuration Test` selects the native Test build.
- `faults` checks migration, invalidation, damaged view bytes, an incomplete trigram index when available, malformed cache schema, invalid original records, rejected writes and a SQLite page-limited cache failure. It uses dedicated disposable database copies and never fills the physical disk.

The [test harness](../tests/ResponsivenessTests.cs) and [launcher](../tests/ResponsivenessTests.ps1) contain the exact query set and measurement code.
