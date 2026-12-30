# Relay for Stream Deck

This optional plugin controls an open copy of Relay on the same Windows computer. It supports keypad buttons in Stream Deck 7.1 or later. No separate Node installation is needed for use. The [manifest](io.relay.audio.sdPlugin/manifest.json) selects the Node 24 runtime supplied by [Stream Deck](https://docs.elgato.com/streamdeck/sdk/introduction/plugin-environment/).

1. Open **Relay.streamDeckPlugin** from the release alongside the desktop installer. Confirm installation in Stream Deck.
2. In Relay open **Preferences → Remote control**, select **Start bridge**, then **Copy token**. Keep the token private.
3. In Stream Deck drag **Relay → Relay control** to a key. Expand **Pair with Relay**, paste the session token and press **Pair**. Clear the clipboard after pairing.
4. Choose a behavior and press **Assign key**. Search by name if your library has more than 180 sounds. Repeat on other keys. Each binding follows the pad or voice ID even if the name changes.
5. Connect and enable live output in Relay before performing. Start with low gain in a private receiver. Selecting a key can immediately send audio to the active microphone route.

| Behavior | Result |
| --- | --- |
| Play sound | Follows the pad's playback mode. A Hold pad stops on release. The key lights while pressed or playing. |
| Select voice | Keeps that voice selected. Assign Clean to another key for a quick reset. During a voice interruption the key light turns off, the label keeps its action and the inspector shows the voice warning. Effects require a selected mic channel. |
| Stop sounds | Stops playing pads while keeping the current voice. |
| Mute output | Latches mute on an attached output. Clear mute in Relay. |

**Pair Relay** means the session token is missing or expired. Pair once each time Stream Deck, the plugin or Relay's bridge restarts. **Offline** means the bridge cannot be reached. **Missing** means a saved ID is absent from Relay's current library. Assign a new target. If a button flashes an alert, verify that Relay is connected and armed, the sound still exists, and the mic channel is configured.

## Local access

The [plugin](io.relay.audio.sdPlugin/plugin.js) and [property inspector](io.relay.audio.sdPlugin/settings.html) use the [plugin WebSocket](https://docs.elgato.com/streamdeck/sdk/references/websocket/plugin/) and [inspector WebSocket](https://docs.elgato.com/streamdeck/sdk/references/websocket/ui/) provided by Stream Deck. Only the key behavior and ID go into action settings. The plugin holds the session token in memory and sends it in the Authorization header to Relay at http://127.0.0.1:47632. **Forget token** unpairs all Relay keys on this computer. **Stop bridge** in Relay invalidates the session token. With a valid token, a local client can read sound names and trigger live actions. This plugin cannot arm a route or clear mute.

Relay checks a per-client heartbeat and expires abandoned holds after about four seconds. The plugin also sends releases when switching profiles, disconnecting a device or closing its host connection. If a release request fails, it retires the old client ID so an orphaned hold can expire. Use **Stop sounds** to interrupt loops or unexpected playback.

## Build and verification

Run the following from the project root. Node 22 or 24, npm and PowerShell are needed for packaging. The first command installs the pinned [Elgato CLI](https://docs.elgato.com/streamdeck/sdk/introduction/distribution/) under build, runs the ten Node tests, validates the manifest, creates the package and checks all 12 packaged files against the source. Omit -InstallTools on later runs.

~~~powershell
.\tools\Pack-StreamDeck.ps1 -InstallTools
python .\streamdeck\smoke.py
node .\streamdeck\inspector.cjs
~~~

- [Key tests](test.cjs) check rapid taps, release ordering, profile changes, failed releases, state lights, token handling, disarmed gates and library search.
- [Package smoke test](smoke.py) uses Python 3 and websockets 14.2. Stop the desktop bridge first so port 47632 is free. The test extracts the packaged JavaScript into a temporary directory, launches Node and drives a simulated Stream Deck host over a real local WebSocket. A mock HTTP receiver checks authorization, press and release identity, voice, stop, mute and host disconnect.
- [Inspector test](inspector.cjs) requires Playwright and Chromium. Set CHROMIUM to a Chromium executable if needed. It checks pairing, malformed tokens, key mappings and narrow layout using a simulated inspector connection.

All three tests and Elgato CLI 1.10.8 validation passed on the development machine. Physical Stream Deck hardware and installation into a running Stream Deck desktop app were not tested.
