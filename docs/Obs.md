# OBS Studio

Relay can follow your OBS program scene and show or hide a source on demand. Everything runs on the same PC. You can use this in either audio mode, including local playback with no microphone.

## Connect for this session

1. In OBS Studio, open **Tools → WebSocket Server Settings**. Enable the WebSocket server and authentication. Use a separate password for OBS.
2. Open **Preferences → OBS Studio** in Relay. Enter the port shown by OBS and its WebSocket password. The [OBS WebSocket 5 server](https://github.com/obsproject/obs-websocket) defaults to port 4455.
3. Choose **Connect**. Relay shows your program scene. OBS preview changes in Studio Mode leave your board alone.
4. You can close the panel and keep performing. To end the session, open the panel and choose **Disconnect** or quit Relay. Hiding Relay in the tray keeps the app running.

Relay connects only to IPv4 loopback on 127.0.0.1. It never follows a redirect, uses a proxy, connects on startup or automatically retries. It does not configure OBS or the Windows firewall. Enabling a server in OBS may make it available to other computers depending on your OBS and network settings. Keep authentication enabled.

## Follow your show

1. Put a scene on program in OBS.
2. Choose a saved board in Relay and press **Link board**. That opens the board now and whenever OBS returns to the scene.
3. Repeat for other scenes. Unlinked scenes leave your current board open. **Unlink** removes the current association. **Clear all links** removes them all.

Links live in memory until disconnect. Relay still remembers the last board you opened as usual. On OBS versions that supply scene UUIDs, links follow those IDs. Older versions identify a scene by name. Recheck links after a scene collection change. Following a scene triggers no sound, mic change or output arming.

## Show or hide one source

Choose **Refresh sources** and pick a top-level scene item. The number distinguishes two uses of the same source. Choose **Hide source** or **Show source** to make the change immediately in OBS. If your program is live, viewers can see that change. Disconnecting leaves the item in its new state.

Relay rechecks the scene, item and current visibility before writing, then reads the result back. A changed item requires a refresh. OBS processes separate requests, so avoid editing the scene at the same instant in another controller. If a disconnect interrupts confirmation, check the source in OBS. Groups appear as top-level items. Individual children inside a group are outside this picker.

## Troubleshooting

- If connection fails, confirm that both apps are on the same PC, WebSocket 5 is active, authentication is enabled and the port and password match. Relay clears the password field as soon as you connect. Enter it again to reconnect.
- If the connection drops, reconnect and link your boards again. A new scene clears the current source selection.
- Only a click on the visibility button can write to OBS. Relay never changes the OBS scene, starts or stops recording, or controls a stream.
- The [official OBS WebSocket protocol](https://github.com/obsproject/obs-websocket/blob/master/docs/generated/protocol.md) defines the authentication exchange, scene events and item requests used here. The password stays out of Relay settings, logs and network messages.

## Verification

Run the following command at the project root using Windows PowerShell or PowerShell with Visual Studio Build Tools installed.

~~~powershell
.\tests\ObsTests.ps1
~~~

The suite opens a private server on a temporary loopback port using a generated password. It exercises the real WPF panel offscreen, checks authenticated events and explicit visibility changes, rejects stale items and invalid handshakes, and checks session cleanup. Screenshots are written under `build/obs-tests`. The test uses no installed OBS instance, microphone or audio engine. A real OBS session remains a separate integration check.
